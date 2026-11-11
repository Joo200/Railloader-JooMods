using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Linq;
using Serilog;
using GalaSoft.MvvmLight.Messaging;
using Game;
using Game.Events;
using HarmonyLib;
using Network.Messages;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SignalsEverywhere.Data;
using SignalsEverywhere.Panel;
using SignalsEverywhere.Patching;
using SignalsEverywhere.Signals;
using StrangeCustoms;
using Track;
using Model.Definition;
using Model.Definition.Data;
using Track.Signals;
using UI;
using UI.Builder;
using UI.Common;
using UnityEngine;
using Object = UnityEngine.Object;
using UI.Windows;
using Timer = System.Threading.Timer;

namespace SignalsEverywhere;

// Railroader loads this mod via ModEntryPoint. The debug command is a game console handler
// (SignalDebugCommand.cs), and the mod tab's buttons are /signaldebug subcommands.
public class SignalsEverywhere
{
    public static SignalsEverywhere Shared { get; private set; } = null!;

    private const string HarmonyId = "joo/signals-everywhere";

    private readonly string _modDirectory;
    private readonly Func<string, bool> _isLoaded;

    internal SignalCreator SignalCreator => _signalCreator;

    Serilog.ILogger logger = Log.ForContext<SignalsEverywhere>();

    private readonly Timer syncTimer;
    
    private CTCKeyValueObserver? _ctcObserver;
    
    private readonly SignalCreator _signalCreator;

    public string ModDirectory => _modDirectory;

    public CTCPanelLayoutDTO? PanelLayout { get; private set; }
    
    public SignalsEverywhere(string modDirectory, Func<string, bool> isLoaded)
    {
        Shared = this;
        Messenger.Default.Send(this);

        logger.Information("Started");
        _modDirectory = modDirectory;
        _isLoaded = isLoaded;
        _signalCreator = new SignalCreator(this);

        var harmony = new Harmony(HarmonyId);
        harmony.PatchAll(Assembly.GetExecutingAssembly());
        
        Messenger.Default.Register<GraphDidChangeEvent>(this, _ => RegisterSignals());
        Messenger.Default.Register<CTCFeatureChange>(this, _ => CTCPanel.Shared?.TryRebuild());
        Messenger.Default.Register<ProgressionStateDidChange>(this, _ => CTCPanel.Shared?.TryRebuild());
    }

    public IEnumerable<SignalsDefinition> GetSignalsDefinitions()
    {
        var activeMapId = GetActiveMapIdentifier();
        if (activeMapId == null) yield break;

        var definitions = GetDefinitions();
        foreach (var def in definitions.OfType<SignalsDefinition>())
        {
            if (def.MapSets == null || def.MapSets.Count == 0 || def.MapSets.Contains(activeMapId))
            {
                yield return def;
            }
        }
    }

    public SignalsDataDTO GetMergedSignalsData()
    {
        var definitions = GetSignalsDefinitions().ToList();
        var baseJson = new JObject();
        
        // If we have original data from the game, start with that
        if (_signalCreator.OriginalData != null)
        {
            baseJson = (JObject)_signalCreator.OriginalData.DeepClone();
        }
        
        PatchHelper patchHelper = new(baseJson);
        foreach (var def in definitions)
        {
            try
            {
                var text = ReadAssetReference(def.SignalsData);
                if (string.IsNullOrEmpty(text)) continue;
                var json = JObject.Parse(text);
                json.Remove("$schema");
                patchHelper.ApplyPatch(def.SignalsData.ToString(), json);
            }
            catch (Exception e)
            {
                logger.Error(e, $"Error merging signals definition {GetDefinitionIdentifier(def)}");
            }
        }
        
        return patchHelper.Value.ToObject<SignalsDataDTO>(_signalCreator.Serializer) ?? new SignalsDataDTO();
    }

    public void SaveSignalsData(SignalsDataDTO data)
    {
        // For now, we just update the in-memory PatchedData so it can be dumped
        var json = JObject.FromObject(data, _signalCreator.Serializer);
        // We could trigger a rebuild of the signals in game here if we wanted live updates.
    }

    public IEnumerable<CTCPanelDefinition> GetPanelDefinitions()
    {
        var activeMapId = GetActiveMapIdentifier();
        if (activeMapId == null) yield break;

        var definitions = GetDefinitions();
        foreach (var def in definitions.OfType<CTCPanelDefinition>())
        {
            if (def.MapSets == null || def.MapSets.Count == 0 || def.MapSets.Contains(activeMapId))
            {
                yield return def;
            }
        }
    }

    private IEnumerable<ObjectDefinition> GetDefinitions()
    {
        var type = typeof(ObjectDefinition).Assembly.GetType("Model.Definition.DefinitionStore");
        if (type != null)
        {
            var shared = type.GetProperty("Shared", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            var definitions = type.GetProperty("Definitions", BindingFlags.Public | BindingFlags.Instance)?.GetValue(shared) as IEnumerable<ObjectDefinition>;
            if (definitions != null) return definitions;
        }
        return Enumerable.Empty<ObjectDefinition>();
    }

    private string? GetActiveMapIdentifier()
    {
        // Try various ways to get the active map identifier in Railroader 2026.1
        var mapStore = typeof(ObjectDefinition).Assembly.GetType("Model.Definition.MapStore");
        if (mapStore != null)
        {
            var shared = mapStore.GetProperty("Shared", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            var activeMap = mapStore.GetProperty("ActiveMap", BindingFlags.Public | BindingFlags.Instance)?.GetValue(shared);
            if (activeMap != null)
            {
                var id = activeMap.GetType().GetProperty("Identifier", BindingFlags.Public | BindingFlags.Instance)?.GetValue(activeMap) as string;
                if (id == null)
                {
                    // Maybe it's a field
                    id = activeMap.GetType().GetField("identifier", BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(activeMap) as string;
                }
                return id;
            }
        }
        return null;
    }

    private string? ReadAssetReference(AssetReference reference)
    {
        var method = reference.GetType().GetMethod("ReadAllText", BindingFlags.Public | BindingFlags.Instance);
        return method?.Invoke(reference, null) as string;
    }

    private string GetDefinitionIdentifier(ObjectDefinition def)
    {
        return def.GetType().GetProperty("Identifier", BindingFlags.Public | BindingFlags.Instance)?.GetValue(def) as string 
               ?? def.GetType().GetField("identifier", BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(def) as string 
               ?? "unknown";
    }

    private CTCPanelLayoutDTO? LoadPanelLayout()
    {
        var baseJson = new JObject();
        PatchHelper patchHelper = new(baseJson);

        foreach (var def in GetPanelDefinitions())
        {
            try
            {
                var text = ReadAssetReference(def.PanelData);
                if (string.IsNullOrEmpty(text)) continue;

                var json = JObject.Parse(text);
                json.Remove("$schema");
                patchHelper.ApplyPatch(def.PanelData.ToString(), json);
            }
            catch (Exception e)
            {
                logger.Error(e, $"Error loading panel definition {GetDefinitionIdentifier(def)}");
            }
        }

        try
        {
            var result = patchHelper.Value.ToObject<CTCPanelLayoutDTO>();
            PanelLayout = result;
            return result;
        }
        catch (Newtonsoft.Json.JsonSerializationException e)
        {
            logger.Error(e, "Error loading CTC Panel layout, dump json file");
            var path = Path.Combine(ModDirectory, "ctcpanel-failed.json");
            using (StreamWriter streamWriter = new StreamWriter(path))
                using (var jsonWriter = new JsonTextWriter(streamWriter) { Formatting = Formatting.Indented })
                    _signalCreator.Serializer.Serialize(jsonWriter, patchHelper.Value);
            return null;
        }
    }

    private void RebuildCtcPanel()
    {
        if (CTCPanel.Shared == null)
            InitializeCtcPanel();
        else
            CTCPanel.Shared?.TryRebuild();
    }
    
    private bool _loaded = false;
    public void RegisterSignals()
    {
        CTCPanelController instance = Object.FindAnyObjectByType<CTCPanelController>(FindObjectsInactive.Include);
        if (instance == null)
        {
            logger.Warning("Couldn't find CTC Panel");
            return;
        }
        logger.Information("Patching signals");
        _signalCreator.CreateSignals(GetSignalsDefinitions(), instance);
        _loaded = true;
    }

    public void BuildSignals(CTCPanelController instance)
    {
        if (!_loaded)
        {
            _signalCreator.CreateSignals(GetSignalsDefinitions(), instance);
            _loaded = true;
        }
        
        try
        {
            _signalCreator.BuildSignals(instance, GetSignalsDefinitions());
        }
        catch (Exception ex)
        {
            logger.Error(ex, $"Error building signals: {ex.Message}");
        }

        try
        {
            RebuildCtcPanel();
        }
        catch (Exception ex)
        {
            logger.Error(ex, $"Error rebuilding CTC panel: {ex.Message}");
        }
        
        logger.Information("Adding CTC KeyValueObserver to observe custom buttons");
        if (instance.GetComponent<CTCKeyValueObserver>() == null)
            instance.gameObject.AddComponent<CTCKeyValueObserver>();
    }
    
    private void InitializeCtcPanel()
    {
        try
        {
            CTCPanel.CreateInstance();
        }
        catch (Exception ex)
        {
            logger.Error(ex, $"Error loading CTC config: {ex.Message}");
        }
    }

    private readonly List<string> _segmentTokens = new();

    public void OnEnable()
    {
        var harmony = new Harmony(HarmonyId);
        harmony.PatchCategory("SignalsEverywhere");
    }

    public void OnDisable()
    {
        var harmony = new Harmony(HarmonyId);
        harmony.UnpatchAll(HarmonyId);
    }
    
    // The mod tab's "Reload Signal Definitions" and "Rebuild CTCPanel", for /signaldebug.
    public string ReloadSignals()
    {
        if (CTCPanelController.Shared == null)
        {
            return "The CTC feature isn't enabled";
        }
        try
        {
            RegisterSignals();
            BuildSignals(CTCPanelController.Shared);
            return "Signals reloaded";
        }
        catch (Exception e)
        {
            logger.Error(e, "Error reloading signals");
            return "Failed to reload signals; see the log";
        }
    }

    public string ReloadPanel()
    {
        LoadPanelLayout();
        InitializeCtcPanel();
        return "CTCPanel reloaded";
    }

    public void ModTabDidOpen(UIPanelBuilder builder)
    {
        if (CTCPanelController.Shared == null)
        {
            builder.AddSection("CTC is not enabled", s =>
            {
                builder.AddLabel("The CTC Feature is not enabled. There is nothing to see here.");
                builder.AddLabel("Buy the progressions for signals (Company mode) or enable the CTC MapFeature (Sandbox mode) first.");
            });
            return;
        }
        
        builder.AddSection("CTCPanel", sec =>
        {
            sec.AddButton("Rebuild CTCPanel", () =>
            {
                LoadPanelLayout();
                InitializeCtcPanel();
                Console.Log("CTCPanel reloaded");
            });

            sec.AddButton("Dump CTCPanel", () =>
            {
                var result = DebugCommand.DumpPanel(_signalCreator);
                Alert alert = new Alert(AlertStyle.Toast, AlertLevel.Info, result, TimeWeather.Now.TotalSeconds);
                WindowManager.Shared.Present(alert);
            });
        });
        builder.AddSection("Signals", sec =>
        {
            sec.AddButton("Map Editor", () =>
            {
                var window = MapEditor.MapEditorSignalsWindow.Shared;
                if (window != null)
                {
                    window.TryRebuild();
                    WindowManager.Shared.GetCustomWindow("MapEditorSignals")?.Show();
                }
                else
                {
                    // If not created via keybind yet, we might need to trigger the same logic as GameInput_Awake_Patch
                    // But for now, let's assume it should be there if keybind was pressed or just ignore if it's not setup.
                }
            });

            sec.AddButton("Reload Signal Definitions", () =>
            {
                try
                {
                    RegisterSignals();
                    BuildSignals(CTCPanelController.Shared);
                    Console.Log("Signals reloaded");
                }
                catch (Exception e)
                {
                    logger.Error(e, "Error reloading signals");
                    Alert alert = new Alert(AlertStyle.Toast, AlertLevel.Error, "Failed to reload signals. Check log for details", TimeWeather.Now.TotalSeconds);
                    WindowManager.Shared.Present(alert);
                }
            });

            sec.AddButton("Dump Signals", () =>
            {
                var result = _signalCreator.DumpData();
                Alert alert = new Alert(AlertStyle.Toast, AlertLevel.Info, result, TimeWeather.Now.TotalSeconds);
                WindowManager.Shared.Present(alert);
            });
        });
        
        IReadOnlyDictionary<string, CTCBlock> storedBlocks = CTCPanelController.Shared.AllBlocks;
        builder.AddSection("Blocks", sec =>
        {
            sec.AddDropdown(storedBlocks.Keys.ToList(), 0, selected =>
            {
                _segmentTokens.ForEach(SegmentIndicatorController.Shared.Remove);
                _segmentTokens.Clear();
                var block = storedBlocks.ElementAt(selected).Value;
                _segmentTokens.Add(SegmentIndicatorController.Shared.Add(block.GetComponentsInChildren<TrackSpan>().Select(s => s.id)));
            });
        });
    }

    public void ModTabDidClose()
    {
        _segmentTokens.ForEach(SegmentIndicatorController.Shared.Remove);
        _segmentTokens.Clear();
    }
}
