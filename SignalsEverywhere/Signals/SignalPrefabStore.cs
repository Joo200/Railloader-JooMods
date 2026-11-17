using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Track.Signals;
using UI.Menu;
using UnityEngine;
using UnityEngine.SceneManagement;
using Serilog;
using Object = UnityEngine.Object;

namespace SignalsEverywhere.Signals;

public class SignalPrefabStore
{
    public const string DefaultType = "Vanilla";
    public const string DefaultMapIdentifier = "rr/bushnell-whittier";
    public const string DefaultSceneName = "BushnellWhittier-MapManager";
    public const string DefaultSceneAssetPath = "Assets/Scenes/BushnellWhittier-MapManager.unity";

    public static SceneDescriptor DefaultMapSceneDescriptor => SceneDescriptor.BushnellWhittier;

    // Target object paths in the default map scene hierarchy
    public const string SingleSignalPath = "CTC/BK-AJ-HW Module/BK-E/BK-E Main";
    public const string DoubleSignalPath = "CTC/BK-AJ-HW Module/BK-W/BK-W Enter";
    public const string TripleSignalPath = "CTC/BR-EL-GI-WH Module/BR-W/Signal BR-W Enter";

    public const string SingleSignalName = "BK-E Main";
    public const string DoubleSignalName = "BK-W Enter";
    public const string TripleSignalName = "Signal BR-W Enter";

    private readonly Serilog.ILogger _logger = Log.ForContext<SignalPrefabStore>();
    private readonly Dictionary<(string type, SignalHeadConfiguration config), GameObject> _prefabs = new();

    public static SignalPrefabStore Shared { get; } = new();

    private SignalPrefabStore() { }

    public bool HasAllDefaultPrefabs()
    {
        return _prefabs.ContainsKey((DefaultType, SignalHeadConfiguration.Single)) &&
               _prefabs.ContainsKey((DefaultType, SignalHeadConfiguration.Double)) &&
               _prefabs.ContainsKey((DefaultType, SignalHeadConfiguration.Triple));
    }

    /// <summary>
    /// Ensures that signal prefabs are loaded and ready synchronously.
    /// Loads the specific signal prefabs directly from binary asset files on disk,
    /// with fallback to world discovery if already present.
    /// </summary>
    public void EnsurePrefabsLoaded()
    {
        if (HasAllDefaultPrefabs())
        {
            return;
        }

        // 1. Primary approach: Load directly from game binary asset files (level4 / sharedassets4)
        if (SignalAssetLoader.TryLoadSignalPrefabs(out var single, out var doubleP, out var triple))
        {
            RegisterExtractedPrefabs(single!, doubleP!, triple!);
            if (HasAllDefaultPrefabs())
            {
                return;
            }
        }

        // 2. Fallback: Try discovering any prefabs in the current scene/world if available
        foreach (SignalHeadConfiguration config in Enum.GetValues(typeof(SignalHeadConfiguration)))
        {
            var key = (DefaultType, config);
            if (!_prefabs.ContainsKey(key) || _prefabs[key] == null)
            {
                var prefab = CreatePrefabFromWorld(null, config);
                if (prefab != null)
                {
                    _prefabs[key] = prefab;
                }
            }
        }

        if (HasAllDefaultPrefabs())
        {
            return;
        }

        // 3. Fallback: Extract specific signal prefabs by target object path from active scene or loaded assets
        ExtractPrefabsByPath();
    }

    public GameObject GetSignalType(string? type, SignalHeadConfiguration config)
    {
        EnsurePrefabsLoaded();

        string effectiveType = type ?? DefaultType;
        var key = (effectiveType, config);

        if (_prefabs.TryGetValue(key, out var prefab) && prefab != null)
        {
            return prefab;
        }

        prefab = CreatePrefabFromWorld(effectiveType, config);
        if (prefab != null)
        {
            _prefabs[key] = prefab;
            return prefab;
        }

        // Fallback to default for config
        var fallbackKey = (DefaultType, config);
        if (_prefabs.TryGetValue(fallbackKey, out var fallbackPrefab) && fallbackPrefab != null)
        {
            _logger.Warning("Could not find signal prefab of type {Type} with config {Config}. Falling back to default for config.", effectiveType, config);
            return fallbackPrefab;
        }

        throw new System.Exception($"Could not find any signal prefab for configuration {config}");
    }

    public void RegisterExtractedPrefabs(
        GameObject singlePrefab,
        GameObject doublePrefab,
        GameObject triplePrefab)
    {
        if (singlePrefab != null)
        {
            _prefabs[(DefaultType, SignalHeadConfiguration.Single)] = singlePrefab;
            Object.DontDestroyOnLoad(singlePrefab);
        }

        if (doublePrefab != null)
        {
            _prefabs[(DefaultType, SignalHeadConfiguration.Double)] = doublePrefab;
            Object.DontDestroyOnLoad(doublePrefab);
        }

        if (triplePrefab != null)
        {
            _prefabs[(DefaultType, SignalHeadConfiguration.Triple)] = triplePrefab;
            Object.DontDestroyOnLoad(triplePrefab);
        }
    }

    /// <summary>
    /// Extracts the 3 specific signal prefabs by their object paths/names
    /// without activating unwanted parent objects or scene managers.
    /// </summary>
    public bool ExtractPrefabsByPath()
    {
        if (HasAllDefaultPrefabs())
        {
            return true;
        }

        _logger.Information("Extracting signal prefabs by object path: Single='{Single}', Double='{Double}', Triple='{Triple}'",
            SingleSignalPath, DoubleSignalPath, TripleSignalPath);

        // 1. If default map scene is active, locate signals directly from hierarchy
        if (DefaultMapSceneDescriptor.IsLoaded)
        {
            Scene scene = DefaultMapSceneDescriptor.Scene;
            if (scene.IsValid() && scene.isLoaded)
            {
                var roots = scene.GetRootGameObjects();
                ExtractFromHierarchy(roots);
                if (HasAllDefaultPrefabs())
                {
                    return true;
                }
            }
        }

        // 2. Search all loaded GameObjects across scene/resources by name or full path
        var allSignals = Resources.FindObjectsOfTypeAll<CTCSignal>();
        if (allSignals != null && allSignals.Length > 0)
        {
            foreach (var sig in allSignals)
            {
                if (sig == null) continue;

                var go = sig.gameObject;
                string fullName = GetGameObjectPath(go);

                if (!_prefabs.ContainsKey((DefaultType, SignalHeadConfiguration.Single)) &&
                    (fullName.EndsWith(SingleSignalPath) || go.name == SingleSignalName || sig.headConfiguration == SignalHeadConfiguration.Single))
                {
                    _prefabs[(DefaultType, SignalHeadConfiguration.Single)] = PreparePrefab(sig, DefaultType, SignalHeadConfiguration.Single);
                    _logger.Information("Found Single signal prefab at {Path}", fullName);
                }

                if (!_prefabs.ContainsKey((DefaultType, SignalHeadConfiguration.Double)) &&
                    (fullName.EndsWith(DoubleSignalPath) || go.name == DoubleSignalName || sig.headConfiguration == SignalHeadConfiguration.Double))
                {
                    _prefabs[(DefaultType, SignalHeadConfiguration.Double)] = PreparePrefab(sig, DefaultType, SignalHeadConfiguration.Double);
                    _logger.Information("Found Double signal prefab at {Path}", fullName);
                }

                if (!_prefabs.ContainsKey((DefaultType, SignalHeadConfiguration.Triple)) &&
                    (fullName.EndsWith(TripleSignalPath) || go.name == TripleSignalName || sig.id == "br-we" || sig.headConfiguration == SignalHeadConfiguration.Triple))
                {
                    _prefabs[(DefaultType, SignalHeadConfiguration.Triple)] = PreparePrefab(sig, DefaultType, SignalHeadConfiguration.Triple);
                    _logger.Information("Found Triple signal prefab at {Path}", fullName);
                }
            }
        }

        return HasAllDefaultPrefabs();
    }

    private void ExtractFromHierarchy(GameObject[] rootObjects)
    {
        foreach (var root in rootObjects)
        {
            if (root == null) continue;

            // Direct path search under CTC root if present
            Transform? singleTrans = root.transform.Find("BK-AJ-HW Module/BK-E/BK-E Main") 
                                     ?? FindChildByPath(root.transform, SingleSignalPath);
            if (singleTrans != null)
            {
                var sig = singleTrans.GetComponent<CTCSignal>();
                if (sig != null && !_prefabs.ContainsKey((DefaultType, SignalHeadConfiguration.Single)))
                {
                    _prefabs[(DefaultType, SignalHeadConfiguration.Single)] = PreparePrefab(sig, DefaultType, SignalHeadConfiguration.Single);
                    _logger.Information("Extracted Single signal from {Path}", SingleSignalPath);
                }
            }

            Transform? doubleTrans = root.transform.Find("BK-AJ-HW Module/BK-W/BK-W Enter")
                                     ?? FindChildByPath(root.transform, DoubleSignalPath);
            if (doubleTrans != null)
            {
                var sig = doubleTrans.GetComponent<CTCSignal>();
                if (sig != null && !_prefabs.ContainsKey((DefaultType, SignalHeadConfiguration.Double)))
                {
                    _prefabs[(DefaultType, SignalHeadConfiguration.Double)] = PreparePrefab(sig, DefaultType, SignalHeadConfiguration.Double);
                    _logger.Information("Extracted Double signal from {Path}", DoubleSignalPath);
                }
            }

            Transform? tripleTrans = root.transform.Find("BR-EL-GI-WH Module/BR-W/Signal BR-W Enter")
                                     ?? FindChildByPath(root.transform, TripleSignalPath);
            if (tripleTrans != null)
            {
                var sig = tripleTrans.GetComponent<CTCSignal>();
                if (sig != null && !_prefabs.ContainsKey((DefaultType, SignalHeadConfiguration.Triple)))
                {
                    _prefabs[(DefaultType, SignalHeadConfiguration.Triple)] = PreparePrefab(sig, DefaultType, SignalHeadConfiguration.Triple);
                    _logger.Information("Extracted Triple signal from {Path}", TripleSignalPath);
                }
            }
        }
    }

    private static Transform? FindChildByPath(Transform parent, string path)
    {
        string[] parts = path.Split('/');
        Transform current = parent;
        int startIndex = 0;

        if (parts.Length > 0 && current.name == parts[0])
        {
            startIndex = 1;
        }

        for (int i = startIndex; i < parts.Length; i++)
        {
            current = current.Find(parts[i]);
            if (current == null) return null;
        }

        return current;
    }

    private static string GetGameObjectPath(GameObject go)
    {
        string path = go.name;
        Transform current = go.transform.parent;
        while (current != null)
        {
            path = current.name + "/" + path;
            current = current.parent;
        }
        return path;
    }

    /// <summary>
    /// Coroutine to extract prefabs asynchronously or synchronously ensure loaded.
    /// </summary>
    public IEnumerator ExtractPrefabsFromDefaultSceneCoroutine(Action? onComplete = null)
    {
        EnsurePrefabsLoaded();
        yield return null;
        onComplete?.Invoke();
    }

    /// <summary>
    /// Coroutine to extract prefabs from a scene descriptor.
    /// </summary>
    public IEnumerator ExtractPrefabsFromSceneCoroutine(SceneDescriptor? descriptor = null, Action? onComplete = null)
    {
        EnsurePrefabsLoaded();
        yield return null;
        onComplete?.Invoke();
    }

    private GameObject? CreatePrefabFromWorld(string? type, SignalHeadConfiguration config)
    {
        _logger.Information("Searching world for signal prefab: Type={Type}, Config={Config}", type ?? "Any", config);

        var signals = Resources.FindObjectsOfTypeAll<CTCSignal>();
        if (signals == null || signals.Length == 0)
        {
            signals = Object.FindObjectsOfType<CTCSignal>(true);
        }
        CTCSignal? target = null;

        if (type != null && type != DefaultType)
        {
            target = signals.FirstOrDefault(s => s.headConfiguration == config && s.name == type);
            if (target == null)
            {
                target = signals.FirstOrDefault(s =>
                    s.headConfiguration == config && s.name.Replace("(Clone)", "").Trim() == type);
            }
        }

        if (target == null)
        {
            if (config == SignalHeadConfiguration.Triple)
            {
                target = signals.FirstOrDefault(s => s.id == "br-we") ??
                         signals.FirstOrDefault(s => s.name == TripleSignalName) ??
                         signals.FirstOrDefault(s => s.headConfiguration == config);
            }
            else if (config == SignalHeadConfiguration.Single)
            {
                target = signals.FirstOrDefault(s => s.name == SingleSignalName) ??
                         signals.FirstOrDefault(s => s.headConfiguration == config);
            }
            else if (config == SignalHeadConfiguration.Double)
            {
                target = signals.FirstOrDefault(s => s.name == DoubleSignalName) ??
                         signals.FirstOrDefault(s => s.headConfiguration == config);
            }
            else
            {
                target = signals.FirstOrDefault(s => s.headConfiguration == config);
            }
        }

        if (target == null)
        {
            return null;
        }

        _logger.Information("Found source signal: {Name}", target.name);
        return PreparePrefab(target, type, config);
    }

    public void StorePrefab(CTCSignal prefab, string type, SignalHeadConfiguration config)
    {
        var prepared = PreparePrefab(prefab.GetComponent<CTCSignal>(), type, config);
        var key = (type, config);
        _prefabs[key] = prepared;
    }

    public GameObject PreparePrefab(CTCSignal target, string? type, SignalHeadConfiguration config)
    {
        bool wasActive = target.gameObject.activeSelf;
        target.gameObject.SetActive(false);
        GameObject copy = Object.Instantiate(target.gameObject);

        copy.name = (type ?? DefaultType) + "_" + config;
        copy.SetActive(false);
        Object.DontDestroyOnLoad(copy);

        StripComponents(copy);
        target.gameObject.SetActive(wasActive);
        return copy;
    }

    private void StripComponents(GameObject root)
    {
        // Strip CTCAutoSignal or CTCPredicateSignal (both are CTCSignals)
        var ctcSignal = root.GetComponent<CTCSignal>();
        if (ctcSignal != null)
        {
            _logger.Information("Stripping {ComponentType} from prefab", ctcSignal.GetType().Name);
            Object.DestroyImmediate(ctcSignal);
        }

        // Strip MapEnhancer.MapEnhancer+SignalIconColorizer
        var components = root.GetComponentsInChildren<MonoBehaviour>(true);
        foreach (var comp in components)
        {
            if (comp == null) continue;
            if (comp.GetType().FullName == "MapEnhancer.MapEnhancer+SignalIconColorizer")
            {
                _logger.Information("Stripping {ComponentType} from prefab", comp.GetType().FullName);
                Object.DestroyImmediate(comp);
            }
        }
    }
}
