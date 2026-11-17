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
using Map.Runtime;
using Model.Database;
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
        
        Messenger.Default.Register<MapDidLoadEvent>(this, _ => RegisterSignals());
        Messenger.Default.Register<MapWillUnloadEvent>(this, _ => ResetSignals());
        Messenger.Default.Register<CTCFeatureChange>(this, _ => CTCPanel.Shared?.TryRebuild());
        Messenger.Default.Register<ProgressionStateDidChange>(this, _ => CTCPanel.Shared?.TryRebuild());
    }

    public IEnumerable<TypedContainerItem<SignalsDefinition>> GetSignalsDefinitions()
    {
        var activeMapId = ActiveMapDefinition.Identifier;
        if (activeMapId == null) yield break;

        var definitions = AssetPackManager.Shared.AllDefinitionInfosOfType<SignalsDefinition>();
        logger.Information("Found {DefinitionsCount} definitions with active map id {mapId}", definitions.Count(), activeMapId);
        foreach (var def in definitions)
        {
            logger.Information("Checking definition {DefinitionId}", def.Identifier);
            logger.Information("MapSets: {MapSets}", def.Definition.MapSets);
            if (def.Definition.MapSets == null || def.Definition.MapSets.Count == 0 || def.Definition.MapSets.Contains(activeMapId))
            {
                logger.Information("Applying definition {DefinitionId}", def.Identifier);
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
                var text = ReadAssetReference(def.Definition.SignalsData, def.Identifier);
                if (string.IsNullOrEmpty(text)) continue;
                var json = JObject.Parse(text);
                json.Remove("$schema");
                patchHelper.ApplyPatch(def.Identifier, json);
            }
            catch (Exception e)
            {
                logger.Error(e, $"Error merging signals definition {def.Identifier}");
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

    public IEnumerable<TypedContainerItem<CTCPanelDefinition>> GetPanelDefinitions()
    {
        var activeMapId = ActiveMapDefinition.Identifier;
        if (activeMapId == null) yield break;

        var definitions = AssetPackManager.Shared.AllDefinitionInfosOfType<CTCPanelDefinition>();
        foreach (var def in definitions)
        {
            if (def.Definition.MapSets == null || def.Definition.MapSets.Count == 0 || def.Definition.MapSets.Contains(activeMapId))
            {
                yield return def;
            }
        }
    }

    public static string? ReadAssetReference(AssetReference? reference, string? contextualDefinitionIdentifier = null)
    {
        if (reference == null || reference.IsEmpty) return null;
        try
        {
            if (AssetPackManager.Shared != null)
            {
                string path = AssetPackManager.Shared.GetDataAssetPath(reference, contextualDefinitionIdentifier ?? "");
                if (File.Exists(path))
                {
                    return File.ReadAllText(path);
                }
            }
        }
        catch (Exception ex)
        {
            Log.ForContext(typeof(SignalsEverywhere)).Warning(ex, "Failed to resolve data asset path for {Reference} (context: {Context})", reference, contextualDefinitionIdentifier);
        }
        return null;
    }

    private CTCPanelLayoutDTO? LoadPanelLayout()
    {
        var baseJson = new JObject();
        PatchHelper patchHelper = new(baseJson);

        foreach (var def in GetPanelDefinitions())
        {
            try
            {
                var text = ReadAssetReference(def.Definition.PanelData, def.Identifier);
                if (string.IsNullOrEmpty(text)) continue;

                var json = JObject.Parse(text);
                json.Remove("$schema");
                patchHelper.ApplyPatch(def.Identifier, json);
            }
            catch (Exception e)
            {
                logger.Error(e, $"Error loading panel definition {def.Identifier}");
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
    
    public void ResetSignals()
    {
        _signalCreator.Reset();
    }

    public void RegisterSignals()
    {
        BuildSignals();
    }

    public void BuildSignals(CTCPanelController? instance = null)
    {
        if (instance == null)
        {
            instance = CTCPanelControllerFactory.GetOrCreate();
        }

        if (instance == null)
        {
            logger.Warning("Couldn't find or create CTC Panel");
            return;
        }

        SignalPrefabStore.Shared.EnsurePrefabsLoaded();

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
        var instance = CTCPanelControllerFactory.GetOrCreate();
        if (instance == null)
        {
            return "The CTC feature isn't enabled";
        }
        try
        {
            ResetSignals();
            BuildSignals(instance);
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
                MapEditor.SignalsEditorManager.ReloadData();
                var mapEditorWindow = WindowManager.Shared.GetWindow<Game.MapEditor.MapEditorWindow>();
                if (mapEditorWindow != null)
                {
                    mapEditorWindow.GetComponent<UI.Windows.Window>()?.ShowWindow();
                }
                else
                {
                    var customWindow = WindowManager.Shared.GetCustomWindow("MapEditorSignals");
                    customWindow?.Show();
                }
            });

            sec.AddButton("Reload Signal Definitions", () =>
            {
                try
                {
                    ResetSignals();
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
