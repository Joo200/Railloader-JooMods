using System;
using System.Reflection;
using HarmonyLib;
using Helpers;
using SignalsEverywhere.Data;
using StrangeCustoms.Tracks;
using Track;
using Track.Data;
using Track.Signals;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SignalsEverywhere.Signals;

public abstract class SerializedCTCSignal
{
    private static readonly AccessTools.FieldRef<TrackMarker, SerializableLocation> _location = AccessTools.FieldRefAccess<TrackMarker, SerializableLocation>(nameof (_location));
    
    private static readonly AccessTools.FieldRef<CTCSignalModelController, bool[]> _activeByDefault = AccessTools.FieldRefAccess<CTCSignalModelController, bool[]>(nameof(_activeByDefault));
    
    public string Id { get; set; } = "";
    public string ModelType { get; set; } = SignalPrefabStore.DefaultType;
    public SignalHeadConfiguration HeadConfiguration { get; set; }
    public CTCDirection Direction { get; set; }
    public LocationDTO? Location { get; set; }

    public bool LeftSide { get; set; } = false;
    public int Offset { get; set; } = 3;
    
    public SerializedCTCSignal() {}

    public SerializedCTCSignal(CTCSignal signal)
    {
        Id = signal.id;
        HeadConfiguration = signal.headConfiguration;
        Direction = signal.direction;
        Location = new LocationDTO((Location)signal.GetComponent<TrackMarker>().Location);
    }

    internal void ApplyTo(CTCSignal signal, PatchingContext ctx)
    {
        if (Location == null)
        {
            ctx.Logger.Warning("Signal " + Id + " is missing location");
            return;
        }

        signal.transform.name = Id;
        signal.id = Id;
        signal.headConfiguration = HeadConfiguration;
        signal.direction = Direction;

        var marker = signal.GetComponent<TrackMarker>() ?? signal.gameObject.AddComponent<TrackMarker>();
        marker.id = "signal_" + Id;
        marker.Location = Graph.Shared.ResolveLocationString(Location.locationString);
        var posRot = Graph.Shared.GetPositionRotation((Location)marker.Location);
        Vector3 offset = posRot.Rotation * Vector3.right * (Offset * (LeftSide ? -1.2F : 1));
        signal.transform.position = posRot.Position.GameToWorld() + offset;
        var rotation = posRot.Rotation * Quaternion.Euler(0, 180, 0);
        signal.transform.rotation = rotation;
        
        RemoveSignalColorizers(signal.gameObject, ctx);

        signal.modelController = signal.gameObject.GetComponentInChildren<CTCSignalModelController>();
        if (signal.modelController != null)
        {
            _activeByDefault(signal.modelController) = null; // reset head configuration
        }
    }
    
    private static void RemoveSignalColorizers(GameObject root, PatchingContext ctx)
    {
        // Get all MonoBehaviour components in this object and its children
        // (We use MonoBehaviour because we can't reference the specific class type)
        var components = root.GetComponentsInChildren<MonoBehaviour>(true);

        foreach (var comp in components)
        {
            if (comp == null) continue;

            // Check if the type name matches the one we want to remove
            if (comp.GetType().FullName == "MapEnhancer.MapEnhancer+SignalIconColorizer")
            {
                ctx.Logger.Information($"Compatibility Fix: Removing {comp.GetType().FullName} from {root.name}");
                UnityEngine.Object.DestroyImmediate(comp);
            }
        }
    }

    static void CallValidate(LocationDTO location, string id, PatchingContext ctx)
    {
    }
}