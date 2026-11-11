using System;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Serilog;
using Track;

// Railroader has no StrangeCustoms. These shims allow signal data to keep reading the same.
// Warnings are logged if validation fails, instead of throwing exceptions.
namespace StrangeCustoms.Tracks;

public class PatchingContext(Serilog.ILogger logger, IReadOnlyDictionary<string, string>? changedEntries)
{
    public Serilog.ILogger Logger { get; } = logger;

    public IReadOnlyDictionary<string, string> TouchedKeys { get; } = changedEntries ?? new Dictionary<string, string>();

    public Dictionary<string, TrackNode> NodesById { get; set; } = new();

    public Dictionary<string, TrackSegment> SegmentsById { get; set; } = new();

    public Dictionary<string, TrackSpan> SpansById { get; set; } = new();

    public TrackSpan? GetSpan(string id) => SpansById.TryGetValue(id, out TrackSpan span) ? span : null;
}
