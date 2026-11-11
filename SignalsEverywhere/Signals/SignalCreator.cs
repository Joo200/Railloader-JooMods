using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Model.Definition;
using Model.Definition.Data;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using SignalsEverywhere.Data;
using SignalsEverywhere.Patching;
using SignalsEverywhere.Signals;
using Track;
using Track.Signals;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SignalsEverywhere;

public class SignalCreator
{
    private static readonly Serilog.ILogger logger = Serilog.Log.ForContext<SignalCreator>();

    public JsonSerializer Serializer;
    
    public JObject? OriginalData { get; private set; }
    public JObject? PatchedData { get; private set; }
    
    private SignalsEverywhere _instance;
    
    public SignalCreator(SignalsEverywhere instance)
    {
        _instance = instance;
        JsonSerializerSettings serializerSettings = new JsonSerializerSettings();
        DefaultContractResolver contractResolver = new DefaultContractResolver();
        CamelCaseNamingStrategy caseNamingStrategy = new CamelCaseNamingStrategy();
        caseNamingStrategy.ProcessDictionaryKeys = false;
        contractResolver.NamingStrategy = caseNamingStrategy;
        serializerSettings.ContractResolver = contractResolver;
        serializerSettings.Converters = new List<JsonConverter>(1)
        {
            new StringEnumConverter()
        };
        Serializer = JsonSerializer.CreateDefault(serializerSettings);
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

    public void CreateSignals(IEnumerable<SignalsDefinition> definitions, CTCPanelController instance)
    {
        Transform? root = GetCtcRoot(instance);
        if (root == null)
        {
            logger.Error("Couldn't find CTC root");
            return;
        }

        foreach (var def in definitions)
        {
            try
            {
                var text = ReadAssetReference(def.SignalsData);
                if (string.IsNullOrEmpty(text)) continue;
                var json = JObject.Parse(text);
                foreach (var section in json.Properties())
                {
                    var old = root.Find(section.Name + " Module");
                    if (old != null)
                    {
                        if (old.gameObject.GetComponent<CTCMapFeatureTarget>() == null)
                            old.gameObject.AddComponent<CTCMapFeatureTarget>();
                        logger.Debug($"Found existing feature target '{section.Name} Module'");
                    }
                    else
                    {
                        GameObject go = new GameObject(section.Name + " Module");
                        go.transform.SetParent(root, false);
                        go.AddComponent<CTCMapFeatureTarget>();
                        logger.Debug($"Creating feature target '{section.Name} Module'");
                    }
                }
            }
            catch (Exception e)
            {
                logger.Error(e, $"Error loading signals definition {GetDefinitionIdentifier(def)}");
            }
        }
    }

    private Transform? GetCtcRoot(CTCPanelController instance)
    {
        var storage = instance.GetComponentInParent<SignalStorage>(true);
        if (storage == null)
        {
            logger.Error("Couldn't find SignalStorage");
            return null;
        }
        return storage.transform;
    }

    private CTCPatchingContext CreateContext(IReadOnlyDictionary<string, string>? touchers = null)
    {
        CTCPatchingContext ctx = new CTCPatchingContext(logger, touchers);
        foreach (CTCBlock block in Object.FindObjectsByType<CTCBlock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            ctx.Blocks[block.id] = block;
        foreach (CTCPredicateSignal signal in Object.FindObjectsByType<CTCPredicateSignal>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            ctx.PredicateSignals[signal.id] = signal;
        foreach (CTCAutoSignal signal in Object.FindObjectsByType<CTCAutoSignal>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            ctx.AutoSignals[signal.id] = signal;
        foreach (CTCIntermediate intermediate in Object.FindObjectsByType<CTCIntermediate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            ctx.Intermediates[intermediate.name] = intermediate;
        foreach (CTCInterlocking interlocking in Object.FindObjectsByType<CTCInterlocking>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            ctx.Interlockings[interlocking.id] = interlocking;

        ctx.NodesById = new();
        // Track nodes and segments are plain objects in Railroader 2026.1, held by the graph.
        foreach (TrackNode node in Graph.Shared.Nodes)
            ctx.NodesById[node.id] = node;
        ctx.SegmentsById = new();
        foreach (TrackSegment segment in Graph.Shared.AllSegments)
            ctx.SegmentsById[segment.id] = segment;
        ctx.SpansById = new();
        foreach (TrackSpan span in Object.FindObjectsByType<TrackSpan>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (span.id != null)   // spans other mods create without an id (they can't be named in signal data anyway)
                ctx.SpansById[span.id] = span;

        return ctx;
    }

    public JObject? Deserialize()
    {
        Transform? root = GetCtcRoot(CTCPanelController.Shared);
        if (root == null)
        {
            logger.Error("Couldn't find CTC root");
            return null;
        }
        return Deserialize(root);
    }
    
    public JObject Deserialize(Transform root)
    {
        SplitModules(root);
        SignalsDataDTO signalsData = new();
        foreach (var featureTarget in root.GetComponentsInChildren<CTCMapFeatureTarget>(true))
        {
            var sectionName = featureTarget.gameObject.name.Replace(" Module", "");
            logger.Debug($"Found feature target: {sectionName}");
            Dictionary<string, ModuleDTO> modules = new();
            for (int i = 0; i < featureTarget.transform.childCount; i++)
            {
                var dir = featureTarget.transform.GetChild(i);
                logger.Debug($"Deserializing module {dir.name}");
                
                var serializedModule = new SerializedCTCModule(dir.gameObject);
                
                ModuleDTO moduleDto = new()
                {
                    Blocks = serializedModule.Blocks.ToDictionary(b => b.Key, b => new BlockDTO { Locations = b.Value.Spans }),
                    AutoSignals = serializedModule.AutoSignals.ToDictionary(s => s.Key, s => new AutoSignalDTO
                    {
                        ModelType = s.Value.ModelType,
                        HeadConfiguration = s.Value.HeadConfiguration.ToString(),
                        Direction = s.Value.Direction.ToString(),
                        Location = s.Value.Location,
                        LeftSide = s.Value.LeftSide,
                        Offset = s.Value.Offset,
                        Blocks = s.Value.Blocks,
                        InterlockingRouteMapping = s.Value.InterlockingRouteMapping
                    }),
                    PredicateSignals = serializedModule.PredicateSignals.ToDictionary(s => s.Key, s => new PredicateSignalDTO
                    {
                        ModelType = s.Value.ModelType,
                        HeadConfiguration = s.Value.HeadConfiguration.ToString(),
                        Direction = s.Value.Direction.ToString(),
                        Location = s.Value.Location,
                        LeftSide = s.Value.LeftSide,
                        Offset = s.Value.Offset,
                        Heads = s.Value.Heads
                    })
                };
                
                if (serializedModule.Interlocking != null)
                {
                    moduleDto.Interlocking = new InterlockingDTO
                    {
                        DisplayName = serializedModule.Interlocking.DisplayName,
                        SwitchSets = serializedModule.Interlocking.SwitchSets,
                        Outlets = serializedModule.Interlocking.Outlets,
                        Routes = serializedModule.Interlocking.Routes
                    };
                }
                
                if (serializedModule.Intermediate != null)
                {
                    moduleDto.Intermediate = new IntermediateDTO
                    {
                        Blocks = serializedModule.Intermediate.Blocks,
                        Signals = serializedModule.Intermediate.Signals,
                        SignalLeft = serializedModule.Intermediate.SignalLeft,
                        SignalRight = serializedModule.Intermediate.SignalRight
                    };
                }
                
                if (serializedModule.Crossover != null)
                {
                    moduleDto.Crossover = new CrossoverDTO
                    {
                        DisplayName = serializedModule.Crossover.DisplayName,
                        SwitchSets = serializedModule.Crossover.SwitchSets,
                        Outlets = serializedModule.Crossover.Outlets,
                        Routes = serializedModule.Crossover.Routes,
                        SignalGroups = serializedModule.Crossover.SignalGroups
                    };
                }
                
                modules.Add(dir.name, moduleDto);
            }
            signalsData.Signals.Add(sectionName, modules);
        }
        logger.Information($"Deserialized {signalsData.Signals.Count} features with {signalsData.Signals.Sum(f => f.Value.Count)} modules");
        return JObject.FromObject(signalsData, Serializer);
    }

    // A module only holds one interlocking. Some modules contain more than one (e.g. AJ has aj-e and aj-w as
    // child objects), so every interlocking after the first is moved up to the feature as a module of its own.
    // Only the parent changes; positions and references stay intact. This runs before each build, since
    // OriginalData is reused when the scene is loaded again.
    private void SplitModules(Transform root)
    {
        for (int f = 0; f < root.childCount; f++)
        {
            var feature = root.GetChild(f);
            if (feature.GetComponent<CTCMapFeatureTarget>() == null)
                continue;

            var modules = new List<Transform>();
            for (int i = 0; i < feature.childCount; i++)
                modules.Add(feature.GetChild(i));

            foreach (var module in modules)
            {
                var interlockings = module.GetComponentsInChildren<CTCInterlocking>(true);
                if (interlockings.Length < 2)
                    continue;

                // The one SerializedCTCModule keeps for this module.
                var kept = module.GetComponentInChildren<CTCInterlocking>(true);
                foreach (var interlocking in interlockings)
                {
                    if (interlocking == kept)
                        continue;
                    var own = interlocking.transform;
                    if (own == module || kept.transform.IsChildOf(own))
                    {
                        logger.Warning($"Module {module.name} has interlockings {kept.id} and {interlocking.id} on one object; only {kept.id} can be patched");
                        continue;
                    }
                    if (feature.Find(own.name) != null)
                        own.name = interlocking.id.ToUpper();
                    if (feature.Find(own.name) != null)
                    {
                        logger.Warning($"Can't move interlocking {interlocking.id} out of module {module.name}: a module named {own.name} already exists");
                        continue;
                    }
                    own.SetParent(feature, true);
                    logger.Information($"Moved interlocking {interlocking.id} out of module {module.name} into its own module {own.name}");
                }
            }
        }
    }

    public void BuildSignals(CTCPanelController instance, IEnumerable<SignalsDefinition> definitions)
    {
        Transform? root = GetCtcRoot(instance);
        if (root == null)
        {
            logger.Error("Couldn't find CTC root");
            return;
        }
        
        if (OriginalData == null)
        {
            OriginalData = Deserialize(root);
        }
        else
        {
            logger.Information("Reusing original signals data");
            SplitModules(root);
        }
        
        var baseJson = (JObject)OriginalData.DeepClone();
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
                logger.Error(e, $"Error loading signals definition {GetDefinitionIdentifier(def)}");
            }
        }

        PatchedData = patchHelper.Value;
        var ctx = CreateContext(patchHelper.TouchedByPath);
        
        List<GameObject> gos = new();

        var signalsData = patchHelper.Value.ToObject<SignalsDataDTO>();
        if (signalsData == null)
            throw new Exception("Couldn't deserialize signals");
        
        // TODO: This is some ugly and wonky implementation. But it's needed.
        // Triple signals in ALJ have their second head removed so we force br-we here.
        var triplePrefab = Object.FindObjectsOfType<CTCPredicateSignal>(true)
            .FirstOrDefault(s => s.id == "br-we");
        if (triplePrefab != null)
            SignalPrefabStore.Shared.StorePrefab(triplePrefab, SignalPrefabStore.DefaultType, SignalHeadConfiguration.Triple);
        else
            logger.Warning("Couldn't find triple prefab for triple signal");
        
        foreach (var section in signalsData.Signals)
        {
            var go = root.Find(section.Key + " Module");
            if (go == null)
            {
                logger.Error($"Couldn't find feature target '{section.Key} Module'");
                continue;
            }
            foreach (var module in section.Value)
            {
                if (ctx.ElementModified(section.Key + "." + module.Key))
                {
                    var resultGo = CreateModule(go, ctx, module.Key, new SerializedCTCModule(module.Value), section.Key + "." + module.Key);
                    if (resultGo != null)
                        gos.Add(resultGo);
                }
            }
        }

        foreach (var section in signalsData.Signals)
        {
            foreach (var module in section.Value)
            {
                if (module.Value != null)
                {
                    new SerializedCTCModule(module.Value).Finalize(ctx, section.Key + "." + module.Key);
                }
            }
        }
        
        foreach (var go in gos)
        {
            go.SetActive(true);
        }
        
        // Rebuilt signals and blocks first (live objects), then the intermediates beside a patched-in interlocking.
        ReferenceRepair.Apply();
        IntermediateRepair.Apply();

        Graph.Shared.RebuildCollections();
        AccessTools.Field(typeof(CTCPanelController), "_cachedBlocks").SetValue(instance, null);
        AccessTools.Field(typeof(CTCPanelController), "_cachedInterlockings").SetValue(instance, null);
        
        logger.Information($"Finished creating signals: Created {gos.Count} modules, {ctx.Blocks.Count} blocks, " +
                           $"{ctx.PredicateSignals.Count} predicate signals, {ctx.AutoSignals.Count} auto signals, " +
                           $"{ctx.Interlockings.Count} interlockings, {ctx.Crossovers.Count} crossovers, " +
                           $"{ctx.Intermediates.Count} intermediates");
    }

    private GameObject? CreateModule(Transform root, CTCPatchingContext ctx, string id, SerializedCTCModule? module, string jsonPath)
    {
        GameObject go;
        if (root.Find(id) != null)
        {
            logger.Debug($"Reusing module {id}");
            go = root.Find(id).gameObject;
            go.SetActive(false);
            if (go.GetComponent<CTCMapFeatureTarget>() == null)
                go.AddComponent<CTCMapFeatureTarget>();
        }
        else
        {
            logger.Debug($"Creating module {id}");
            go = new GameObject(id);
            go.SetActive(false);
            go.transform.SetParent(root, false);
            go.AddComponent<CTCMapFeatureTarget>();
        }

        if (module == null)
        {
            Object.DestroyImmediate(go);
            return null;
        }
        
        module.Id = id;
        
        try
        {
            module.Initialize(go, ctx, jsonPath);
        }
        catch (Exception ex)
        {
            logger.Error($"Unable to create module {id}: {ex.Message}: {ex}");
        }

        return go;
    }

    public string DumpData()
    {
        if (OriginalData == null)
            return "No signals loaded. Check the logs for errors.";
        var path = Path.Combine(SignalsEverywhere.Shared.ModDirectory, "signal-old.json");
        using (StreamWriter streamWriter = new StreamWriter(path))
        using (var jsonWriter = new JsonTextWriter(streamWriter) { Formatting = Formatting.Indented })
            Serializer.Serialize(jsonWriter, OriginalData);

        if (PatchedData == null)
            return "Dumped original data. Patched data contains errors.";
            
        path = Path.Combine(SignalsEverywhere.Shared.ModDirectory, "signal-patched.json");
        using (StreamWriter streamWriter = new StreamWriter(path))
        using (var jsonWriter = new JsonTextWriter(streamWriter) { Formatting = Formatting.Indented })
            Serializer.Serialize(jsonWriter, PatchedData);
            
        return "Successfully dumped signals to mod directory";
    }
}
