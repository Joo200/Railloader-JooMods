using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using Game.MapEditor;
using HarmonyLib;
using Model.Ops;
using Model.Ops.Data;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using SignalsEverywhere.Data;
using Track;
using Track.Data;
using UI.Builder;
using UI.Common;

namespace SignalsEverywhere.MapEditor;

public enum SignalSpanEndpoint
{
    None,
    Lower,
    Upper
}

public static class SignalsEditorManager
{
    private static SignalsDataDTO? _workingData;
    private static bool _isDirty;
    private static TrackSpanDTO? _activeSelectedSpan;

    public static TrackSpanDTO? ActiveSelectedSpan
    {
        get => _activeSelectedSpan;
        set => _activeSelectedSpan = value;
    }

    public static bool IsDirty
    {
        get => _isDirty;
        set => _isDirty = value;
    }

    public static SignalsDataDTO Data
    {
        get
        {
            if (_workingData == null)
            {
                if (SignalsEverywhere.Shared != null)
                {
                    _workingData = SignalsEverywhere.Shared.GetMergedSignalsData();
                }
                else
                {
                    _workingData = new SignalsDataDTO();
                }
            }
            return _workingData;
        }
    }

    public static void Reset()
    {
        _workingData = null;
        _isDirty = false;
        _activeSelectedSpan = null;
        Disarm();
        SignalPropManager.ClearProps();
    }

    public static string ResolveModDirectory(string mapDir)
    {
        if (string.IsNullOrEmpty(mapDir)) return mapDir;

        // Check if Definition.json or Definitions.json is in mapDir
        if (File.Exists(Path.Combine(mapDir, "Definition.json")) || File.Exists(Path.Combine(mapDir, "Definitions.json")))
        {
            return mapDir;
        }

        // Check parent directory (e.g. if mapDir is Mods/MyMod/Data)
        var parent = Directory.GetParent(mapDir);
        if (parent != null && (File.Exists(Path.Combine(parent.FullName, "Definition.json")) || File.Exists(Path.Combine(parent.FullName, "Definitions.json"))))
        {
            return parent.FullName;
        }

        // If directory name is "Data" (case-insensitive), mod root is parent
        if (parent != null && string.Equals(Path.GetFileName(mapDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)), "Data", StringComparison.OrdinalIgnoreCase))
        {
            return parent.FullName;
        }

        return mapDir;
    }

    public static void TryLoadFromDirectory(string mapDir)
    {
        string modDir = ResolveModDirectory(mapDir);
        string signalsPath = Path.Combine(modDir, "Signals.json");
        if (!File.Exists(signalsPath))
        {
            signalsPath = Path.Combine(mapDir, "Signals.json");
        }

        if (File.Exists(signalsPath))
        {
            try
            {
                string json = File.ReadAllText(signalsPath);
                var settings = CreateSerializerSettings();
                _workingData = JsonConvert.DeserializeObject<SignalsDataDTO>(json, settings) ?? new SignalsDataDTO();
                _isDirty = false;
                SignalPropManager.UpdateProps(_workingData);
                return;
            }
            catch (Exception ex)
            {
                Serilog.Log.Error(ex, "Failed to load Signals.json from {Path}", signalsPath);
            }
        }
        ReloadData();
        _isDirty = false;
        SignalPropManager.UpdateProps(_workingData);
    }

    public static void ReloadData()
    {
        if (SignalsEverywhere.Shared != null)
        {
            _workingData = SignalsEverywhere.Shared.GetMergedSignalsData();
        }
        SignalPropManager.UpdateProps(_workingData);
    }

    public static void SaveData()
    {
        _isDirty = true;
        if (_workingData != null && SignalsEverywhere.Shared != null)
        {
            SignalsEverywhere.Shared.SaveSignalsData(_workingData);
        }
        SignalPropManager.UpdateProps(_workingData);
    }

    public static void SaveToFile(string mapDir)
    {
        if (_workingData == null || _workingData.Signals == null || _workingData.Signals.Count == 0)
        {
            return;
        }

        try
        {
            string modDir = ResolveModDirectory(mapDir);
            string signalsPath = Path.Combine(modDir, "Signals.json");
            var settings = CreateSerializerSettings();
            string json = JsonConvert.SerializeObject(_workingData, Formatting.Indented, settings);
            File.WriteAllText(signalsPath, json);
            Serilog.Log.Information("SignalsEditor: Saved Signals.json to {Path}", signalsPath);

            RegisterInDefinitions(modDir);
            _isDirty = false;
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "SignalsEditor: Failed to save signals for {MapDir}", mapDir);
        }
    }

    private static void RegisterInDefinitions(string modDir)
    {
        string defPath = Path.Combine(modDir, "Definition.json");
        if (!File.Exists(defPath) && File.Exists(Path.Combine(modDir, "Definitions.json")))
        {
            defPath = Path.Combine(modDir, "Definitions.json");
        }

        JObject root;
        string defaultMapId = Path.GetFileName(modDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? "custom-map";
        if (File.Exists(defPath))
        {
            root = JObject.Parse(File.ReadAllText(defPath));
        }
        else
        {
            root = new JObject
            {
                ["identifier"] = defaultMapId,
                ["objects"] = new JArray()
            };
        }

        if (root["objects"] is not JArray objectsArray)
        {
            objectsArray = new JArray();
            root["objects"] = objectsArray;
        }

        bool hasSignals = false;
        foreach (var item in objectsArray)
        {
            if (item is JObject jObj)
            {
                var def = jObj["definition"];
                if (def != null)
                {
                    var kind = def["kind"]?.ToString() ?? def["Kind"]?.ToString();
                    if (string.Equals(kind, "Signals", StringComparison.OrdinalIgnoreCase) || def["signalsData"] != null)
                    {
                        hasSignals = true;
                        break;
                    }
                }
            }
        }

        if (!hasSignals)
        {
            string mapId = root["identifier"]?.ToString() ?? defaultMapId;
            var signalsDef = new JObject
            {
                ["identifier"] = $"{mapId}/signals",
                ["metadata"] = new JObject
                {
                    ["name"] = "Signals"
                },
                ["definition"] = new JObject
                {
                    ["kind"] = "Signals",
                    ["signalsData"] = "./Signals.json"
                }
            };
            objectsArray.Add(signalsDef);
            File.WriteAllText(defPath, root.ToString(Formatting.Indented));
            Serilog.Log.Information("SignalsEditor: Added Signals ObjectDefinition to {Path}", defPath);
        }
    }

    private static JsonSerializerSettings CreateSerializerSettings()
    {
        var serializerSettings = new JsonSerializerSettings();
        var contractResolver = new DefaultContractResolver
        {
            NamingStrategy = new CamelCaseNamingStrategy
            {
                ProcessDictionaryKeys = false
            }
        };
        serializerSettings.ContractResolver = contractResolver;
        serializerSettings.NullValueHandling = NullValueHandling.Ignore;
        serializerSettings.Converters = new List<JsonConverter>
        {
            new StringEnumConverter()
        };
        return serializerSettings;
    }

    // Picker state
    private static (TrackSpanDTO span, SignalSpanEndpoint end)? _armedSpanEndpoint;
    private static Action<Location>? _armedLocationCallback;

    public static bool IsArmed => _armedSpanEndpoint.HasValue || _armedLocationCallback != null;
    public static bool IsLocationPickerArmed => _armedLocationCallback != null;

    public static bool IsSpanEndpointArmed(TrackSpanDTO span, SignalSpanEndpoint end)
    {
        return _armedSpanEndpoint.HasValue && _armedSpanEndpoint.Value.span == span && _armedSpanEndpoint.Value.end == end;
    }

    public static void ArmSpanEndpoint(TrackSpanDTO span, SignalSpanEndpoint end)
    {
        _armedLocationCallback = null;
        _armedSpanEndpoint = (span, end);
    }

    public static void ArmLocation(Action<Location> callback)
    {
        _armedSpanEndpoint = null;
        _armedLocationCallback = callback;
    }

    public static void Disarm()
    {
        _armedSpanEndpoint = null;
        _armedLocationCallback = null;
    }

    public static void HandleLocationPicked(Location location)
    {
        if (_armedSpanEndpoint.HasValue)
        {
            var (span, end) = _armedSpanEndpoint.Value;
            string locStr = Graph.LocationToString(location);
            if (end == SignalSpanEndpoint.Lower) span.lower = locStr;
            else if (end == SignalSpanEndpoint.Upper) span.upper = locStr;

            NormalizeSpan(span);

            SaveData();
            Disarm();
            Toast.Present($"Set {(end == SignalSpanEndpoint.Lower ? "lower" : "upper")} endpoint");
        }
        else if (_armedLocationCallback != null)
        {
            var callback = _armedLocationCallback;
            Disarm();
            callback(location);
            SaveData();
            Toast.Present("Set signal location");
        }
    }

    public static bool TryResolveLocation(string? str, out Location location, Graph? graph = null)
    {
        graph ??= Graph.Shared;
        location = default;
        if (graph == null || string.IsNullOrEmpty(str)) return false;
        return TrackSpanReferences.TryResolveLocation(graph, str, out location);
    }

    public static bool TryParseLocationString(string? str, out string segmentId, out float distance)
    {
        segmentId = "";
        distance = 0f;
        if (string.IsNullOrEmpty(str)) return false;

        var graph = Graph.Shared;
        if (graph != null && TrackSpanReferences.TryResolveLocation(graph, str, out var loc))
        {
            segmentId = loc.segment?.id ?? "";
            distance = loc.distance;
            return true;
        }

        return false;
    }

    public static void NormalizeSpan(TrackSpanDTO span)
    {
        if (string.IsNullOrEmpty(span.lower) || string.IsNullOrEmpty(span.upper))
            return;

        var graph = Graph.Shared;
        if (graph != null && TrackSpanReferences.TryNormalizeSpanEndpoints(graph, span.lower, span.upper, out var normLower, out var normUpper))
        {
            span.lower = normLower;
            span.upper = normUpper;
        }
    }

    public static string CalculateSpanLength(TrackSpanDTO span)
    {
        if (string.IsNullOrEmpty(span.lower) || string.IsNullOrEmpty(span.upper))
            return "(incomplete)";

        var graph = Graph.Shared;
        if (graph != null && TrackSpanReferences.TryResolveSpanLength(graph, span, out float length))
        {
            return $"{length:F1} m";
        }
        return "(unresolved)";
    }

    public static string CreateSignalGroup(out string sectionName)
    {
        int index = 1;
        while (Data.Signals.ContainsKey($"Signal Group {index}") || Data.Signals.ContainsKey($"New Section {index}"))
        {
            index++;
        }
        sectionName = $"Signal Group {index}";
        Data.Signals[sectionName] = new Dictionary<string, ModuleDTO>();
        SaveData();
        return sectionName;
    }

    public static string CreateModule(string sectionName, out string moduleName)
    {
        if (!Data.Signals.TryGetValue(sectionName, out var modules))
        {
            modules = new Dictionary<string, ModuleDTO>();
            Data.Signals[sectionName] = modules;
        }

        int index = 1;
        while (modules.ContainsKey($"Module {index}") || modules.ContainsKey($"module_{index}"))
        {
            index++;
        }
        moduleName = $"Module {index}";
        modules[moduleName] = new ModuleDTO();
        SaveData();
        return moduleName;
    }

    private static readonly FieldInfo? _outlineSelectionField = AccessTools.Field(typeof(MapEditorWindow), "_outlineSelection");

    public static List<string> GetAllBlockIds()
    {
        var list = new List<string>();
        if (Data.Signals != null)
        {
            foreach (var section in Data.Signals.Values)
            {
                if (section == null) continue;
                foreach (var mod in section.Values)
                {
                    if (mod?.Blocks != null)
                    {
                        foreach (var k in mod.Blocks.Keys)
                        {
                            if (!string.IsNullOrEmpty(k) && !list.Contains(k))
                                list.Add(k);
                        }
                    }
                }
            }
        }
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    public static List<string> GetAllSignalIds()
    {
        var list = new List<string>();
        if (Data.Signals != null)
        {
            foreach (var section in Data.Signals.Values)
            {
                if (section == null) continue;
                foreach (var mod in section.Values)
                {
                    if (mod?.AutoSignals != null)
                    {
                        foreach (var k in mod.AutoSignals.Keys)
                        {
                            if (!string.IsNullOrEmpty(k) && !list.Contains(k))
                                list.Add(k);
                        }
                    }
                    if (mod?.PredicateSignals != null)
                    {
                        foreach (var k in mod.PredicateSignals.Keys)
                        {
                            if (!string.IsNullOrEmpty(k) && !list.Contains(k))
                                list.Add(k);
                        }
                    }
                }
            }
        }
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    public static List<string> GetAllSwitchIds()
    {
        var list = new List<string>();
        if (Graph.Shared?.Nodes != null)
        {
            foreach (var node in Graph.Shared.Nodes)
            {
                if (node != null && Graph.Shared.SegmentsConnectedTo(node).Count >= 3 && !string.IsNullOrEmpty(node.id) && !list.Contains(node.id))
                {
                    list.Add(node.id);
                }
            }
        }
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    public static List<string> GetAllInterlockingNames()
    {
        var list = new List<string>();
        if (Data.Signals != null)
        {
            foreach (var section in Data.Signals.Values)
            {
                if (section == null) continue;
                foreach (var modKvp in section)
                {
                    string modKey = modKvp.Key;
                    var mod = modKvp.Value;
                    if (mod?.Interlocking != null)
                    {
                        if (!list.Contains(modKey)) list.Add(modKey);
                        if (!string.IsNullOrEmpty(mod.Interlocking.DisplayName) && !list.Contains(mod.Interlocking.DisplayName))
                            list.Add(mod.Interlocking.DisplayName);
                    }
                }
            }
        }
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    public static void Select(MapEditorWindow window, string identifier)
    {
        if (_outlineSelectionField?.GetValue(window) is UIState<string> selectionState)
        {
            selectionState.Value = identifier;
        }
        window.MarkOutlineStale();
        window.RefreshSelection();
    }
}
