using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using SignalsEverywhere.Data;
using SignalsEverywhere.Signals;
using Track;
using Track.Data;
using Track.Signals;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SignalsEverywhere.MapEditor;

public static class SignalPropManager
{
    private class PropEntry
    {
        public GameObject GameObject = null!;
        public string? ModelType;
        public SignalHeadConfiguration HeadConfig;
        public string? LocationString;
        public bool LeftSide;
        public int Offset;
    }

    private static GameObject? _propsContainer;
    private static readonly Dictionary<string, PropEntry> _spawnedProps = new(StringComparer.OrdinalIgnoreCase);


    private static GameObject EnsureContainer()
    {
        if (_propsContainer == null)
        {
            _propsContainer = new GameObject("[SignalsEditor_PreviewProps]");
            _propsContainer.AddComponent<WorldTransformerTarget>();

            var scene = SceneManager.GetActiveScene();
            if (scene.IsValid() && scene.isLoaded)
            {
                SceneManager.MoveGameObjectToScene(_propsContainer, scene);
            }
            Object.DontDestroyOnLoad(_propsContainer);
        }
        return _propsContainer;
    }

    public static void ClearProps()
    {
        foreach (var kvp in _spawnedProps)
        {
            if (kvp.Value?.GameObject != null)
            {
                DestroyObject(kvp.Value.GameObject);
            }
        }
        _spawnedProps.Clear();

        if (_propsContainer != null)
        {
            DestroyObject(_propsContainer);
            _propsContainer = null;
        }
    }

    private static void DestroyObject(Object? obj)
    {
        if (obj == null) return;
        if (Application.isPlaying)
        {
            Object.Destroy(obj);
        }
        else
        {
            Object.DestroyImmediate(obj);
        }
    }

    public static void UpdateProps(SignalsDataDTO? data)
    {
        if (data?.Signals == null || Graph.Shared == null)
        {
            ClearProps();
            return;
        }

        SignalPrefabStore.Shared.EnsurePrefabsLoaded();

        var container = EnsureContainer();
        var activeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var section in data.Signals.Values)
        {
            if (section == null) continue;
            foreach (var module in section.Values)
            {
                if (module == null) continue;

                if (module.AutoSignals != null)
                {
                    foreach (var sigKvp in module.AutoSignals)
                    {
                        string sigId = sigKvp.Key;
                        var sig = sigKvp.Value;
                        activeIds.Add(sigId);

                        if (!Enum.TryParse<SignalHeadConfiguration>(sig.HeadConfiguration, out var headConfig))
                            headConfig = SignalHeadConfiguration.Single;

                        UpdateSignalProp(container, sigId, sig.ModelType, headConfig, sig.Location, sig.LeftSide, sig.Offset);
                    }
                }

                if (module.PredicateSignals != null)
                {
                    foreach (var sigKvp in module.PredicateSignals)
                    {
                        string sigId = sigKvp.Key;
                        var sig = sigKvp.Value;
                        activeIds.Add(sigId);

                        if (!Enum.TryParse<SignalHeadConfiguration>(sig.HeadConfiguration, out var headConfig))
                            headConfig = SignalHeadConfiguration.Single;

                        UpdateSignalProp(container, sigId, sig.ModelType, headConfig, sig.Location, sig.LeftSide, sig.Offset);
                    }
                }
            }
        }

        // Clean up removed signals
        var toRemove = _spawnedProps.Keys.Where(k => !activeIds.Contains(k)).ToList();
        foreach (var key in toRemove)
        {
            RemoveProp(key);
        }
    }

    private static void UpdateSignalProp(GameObject container, string sigId, string? modelType, SignalHeadConfiguration headConfig, LocationDTO? location, bool leftSide, int offsetVal)
    {
        if (location == null || string.IsNullOrEmpty(location.locationString))
        {
            RemoveProp(sigId);
            return;
        }

        try
        {
            var loc = Graph.Shared.ResolveLocationString(location.locationString);
            var posRot = Graph.Shared.GetPositionRotation(loc);
            Vector3 offset = posRot.Rotation * Vector3.right * (offsetVal * (leftSide ? -1.2f : 1f));
            Vector3 worldPos = posRot.Position.GameToWorld() + offset;
            Quaternion rotation = posRot.Rotation * Quaternion.Euler(0, 180, 0);

            if (_spawnedProps.TryGetValue(sigId, out var existing) && existing?.GameObject != null)
            {
                // If model or head configuration changed, rebuild the prop
                if (existing.ModelType != modelType || existing.HeadConfig != headConfig)
                {
                    DestroyObject(existing.GameObject);
                    GameObject? newProp = CreateProp(container, sigId, modelType, headConfig, worldPos, rotation);
                    if (newProp == null)
                    {
                        _spawnedProps.Remove(sigId);
                        return;
                    }

                    existing.GameObject = newProp;
                    existing.ModelType = modelType;
                    existing.HeadConfig = headConfig;
                    existing.LocationString = location.locationString;
                    existing.LeftSide = leftSide;
                    existing.Offset = offsetVal;
                    return;
                }

                // Otherwise update transform
                existing.GameObject.transform.position = worldPos;
                existing.GameObject.transform.rotation = rotation;
                existing.LocationString = location.locationString;
                existing.LeftSide = leftSide;
                existing.Offset = offsetVal;
                return;
            }

            GameObject? prop = CreateProp(container, sigId, modelType, headConfig, worldPos, rotation);
            if (prop != null)
            {
                _spawnedProps[sigId] = new PropEntry
                {
                    GameObject = prop,
                    ModelType = modelType,
                    HeadConfig = headConfig,
                    LocationString = location.locationString,
                    LeftSide = leftSide,
                    Offset = offsetVal
                };
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "Failed to update signal preview prop for {Id}", sigId);
        }
    }

    public static void RemoveProp(string sigId)
    {
        if (_spawnedProps.TryGetValue(sigId, out var entry) && entry != null)
        {
            if (entry.GameObject != null)
            {
                DestroyObject(entry.GameObject);
            }
            _spawnedProps.Remove(sigId);
        }
    }

    private static GameObject? CreateProp(GameObject container, string sigId, string? modelType, SignalHeadConfiguration headConfig, Vector3 worldPos, Quaternion rotation)
    {
        GameObject? prefab = null;
        try
        {
            prefab = SignalPrefabStore.Shared.GetSignalType(modelType, headConfig);
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "Failed to get signal prefab for {ModelType} {Config}", modelType, headConfig);
            return null;
        }

        if (prefab == null)
        {
            return null;
        }

        GameObject copy = Object.Instantiate(prefab, container.transform, false);
        copy.name = $"SignalPreview_{sigId}";
        copy.transform.position = worldPos;
        copy.transform.rotation = rotation;
        copy.AddComponent<WorldTransformerTarget>();

        // Strip logic components to avoid interfering with game/editor state
        foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb is CTCSignal || mb.GetType().Name == "CTCAutoSignal" || mb.GetType().Name == "CTCPredicateSignal" || mb.GetType().Name == "TrackMarker" || mb.GetType().FullName?.Contains("SignalIconColorizer") == true)
            {
                DestroyObject(mb);
            }
        }

        // Remove colliders so clicking on track isn't blocked by preview signals
        foreach (var col in copy.GetComponentsInChildren<Collider>(true))
        {
            DestroyObject(col);
        }

        // Ensure renderers are active and visible
        var renderers = copy.GetComponentsInChildren<Renderer>(true);
        foreach (var r in renderers)
        {
            r.enabled = true;
        }

        // Ensure all hierarchy objects are enabled
        foreach (Transform child in copy.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.SetActive(true);
        }

        copy.SetActive(true);
        return copy;
    }
}
