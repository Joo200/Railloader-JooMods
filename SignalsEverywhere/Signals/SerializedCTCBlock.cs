using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Model.Ops.Data;
using SignalsEverywhere.Data;
using StrangeCustoms.Tracks;
using Track;
using Track.Data;
using Track.Signals;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SignalsEverywhere.Signals;

public class SerializedCTCBlock
{
    private static readonly AccessTools.FieldRef<CTCBlock, TrackSpan[]> _spans = AccessTools.FieldRefAccess<CTCBlock, TrackSpan[]>(nameof(_spans));
    
    public string Id { get; set; } = "";
    public List<TrackSpanDTO> Spans { get; set; } = new();
    public bool ThrownSwitchesSetOccupied { get; set; } = true;
    public bool CreateInverse { get; set; } = false;

    public SerializedCTCBlock() { }
    
    public SerializedCTCBlock(CTCBlock block)
    {
        Id = block.id;
        Spans = block.GetComponentsInChildren<TrackSpan>().Select(s => new TrackSpanDTO { lower = s.lower.ToString(), upper = s.upper.ToString() }).ToList();
        ThrownSwitchesSetOccupied = block.thrownSwitchesSetOccupied;
    }

    public void CreateFor(GameObject parent, CTCPatchingContext ctx)
    {
        CTCBlock ctcBlock = parent.GetComponent<CTCBlock>() ?? parent.AddComponent<CTCBlock>();
        ctcBlock.id = Id;
        ctcBlock.thrownSwitchesSetOccupied = ThrownSwitchesSetOccupied;
        
        ApplySpans(ctcBlock, ctx);

        ctx.Blocks[Id] = ctcBlock;
    }

    public void ApplySpans(CTCBlock block, CTCPatchingContext ctx)
    {
        block.GetComponents<TrackSpan>().ToList().ForEach(Object.DestroyImmediate);
        int index = 0;
        foreach (var serializedSpan in Spans)
        {
            index++;
            var trackSpan = block.gameObject.AddComponent<TrackSpan>();
            trackSpan.id = $"{block.name}-span-{index}";
            trackSpan.name = $"{block.name}-span-{index}";
            try
            {
                ApplyTrackSpan(serializedSpan, trackSpan.name, ctx, trackSpan);
            }
            catch (Exception e)
            {
                ctx.Logger.Error(e, $"Failed to apply span {index}");
                Object.DestroyImmediate(trackSpan);
            }
        }
        _spans(block) = null;
        
        if (CreateInverse)
            CreateInverseFor(block, ctx);
    }

    private void ApplyTrackSpan(TrackSpanDTO dto, string id, PatchingContext ctx, TrackSpan trackSpan)
    {
        var lower = Graph.Shared.ResolveLocationString(dto.lower);
        var upper = Graph.Shared.ResolveLocationString(dto.upper);
        if (lower == null || upper == null)
        {
            ctx.Logger.Warning($"Invalid span for '{id}': Lower={dto.lower}, Upper={dto.upper}");
            return;
        }

        trackSpan.id = id;
        trackSpan.lower = lower;
        trackSpan.upper = upper;
    }

    private Location? ParseLocation(string locationStr, PatchingContext ctx)
    {
        // Simple parser for "segmentId[distance]End" format or similar.
        // But the game usually has its own parser or we should use SerializableLocation.
        // For now, let's assume it's just the segment ID for simplicity or try to match StrangeCustoms logic.
        // Actually, StrangeCustoms.SerializedLocation had SegmentId, Distance, End.
        // If we want to match TrackSpanDTO layout, it's just strings.
        
        // Let's use a helper to parse the string.
        if (string.IsNullOrEmpty(locationStr)) return null;
        
        // Assuming format "SegmentID:Distance:End"
        var parts = locationStr.Split(':');
        if (parts.Length < 2) return null;
        
        string segmentId = parts[0];
        if (!ctx.SegmentsById.TryGetValue(segmentId, out var segment)) return null;
        
        if (!float.TryParse(parts[1], out float distance)) return null;
        
        TrackSegment.End end = TrackSegment.End.A;
        if (parts.Length > 2 && parts[2].Equals("End", StringComparison.OrdinalIgnoreCase))
        {
            end = TrackSegment.End.B;
        }

        return new Location(segment, distance, end);
    }

    private void CreateInverseFor(CTCBlock block, CTCPatchingContext ctx)
    {
        if (ctx.Blocks.ContainsKey($"{block.id}-inv"))
            return;
        
        CTCBlock inv = Object.Instantiate(block, block.transform.parent.transform, false);
        inv.id = $"{block.id}-inv";
        foreach (var s in inv.GetComponentsInChildren<TrackSpan>())
            s.id += "-inv";
        ctx.Blocks[inv.id] = inv;
        var inversed = block.transform.parent.gameObject.AddComponent<CTCInversedBlock>();
        inversed.A = block;
        inversed.B = inv;
    }
}
