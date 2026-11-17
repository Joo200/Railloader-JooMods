using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Track.Data;
using Track.Signals;

namespace SignalsEverywhere.Data;

public class SignalsDataDTO
{
    [JsonProperty("signals")]
    public Dictionary<string, Dictionary<string, ModuleDTO>> Signals { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public class ModuleDTO
{
    public Dictionary<string, BlockDTO> Blocks { get; set; } = new();
    public Dictionary<string, AutoSignalDTO> AutoSignals { get; set; } = new();
    public Dictionary<string, PredicateSignalDTO> PredicateSignals { get; set; } = new();
    public InterlockingDTO? Interlocking { get; set; }
    public IntermediateDTO? Intermediate { get; set; }
    public CrossoverDTO? Crossover { get; set; }
}

public class BlockDTO
{
    public List<Model.Ops.Data.TrackSpanDTO> Locations { get; set; } = new();
}

public abstract class SignalDTO
{
    public string ModelType { get; set; } = "Vanilla";
    public string HeadConfiguration { get; set; } = "Single";
    public string Direction { get; set; } = "Left";
    public LocationDTO? Location { get; set; }
    public bool LeftSide { get; set; }
    public int Offset { get; set; } = 3;
}

public class AutoSignalDTO : SignalDTO
{
    public List<string> Blocks { get; set; } = new();
    public List<int> InterlockingRouteMapping { get; set; } = new();
}

public class PredicateSignalDTO : SignalDTO
{
    public List<HeadPredicatesDTO> Heads { get; set; } = new();
}

public class HeadPredicatesDTO
{
    public List<PredicateDTO> Predicates { get; set; } = new();
    public string? NextCtcSignal { get; set; }
}

public class PredicateDTO
{
    public string Type { get; set; } = "None";
    public string? SwitchNode { get; set; }
    public string? SwitchSetting { get; set; }
    public List<string>? Blocks { get; set; }
    public string? Interlocking { get; set; }
    public string? Direction { get; set; }
    public string? CrossoverGroup { get; set; }
}

public class InterlockingDTO
{
    public string? DisplayName { get; set; }
    public List<List<string>> SwitchSets { get; set; } = new();
    public List<OutletDTO> Outlets { get; set; } = new();
    public List<RouteDTO> Routes { get; set; } = new();
}

public class OutletDTO
{
    public string Direction { get; set; } = "Left";
    public List<string> Blocks { get; set; } = new();
    public string? NextSignal { get; set; }
}

public class RouteDTO
{
    public List<SwitchFilter> SwitchFilters { get; set; } = new();
    public int OutletLeft { get; set; }
    public int OutletRight { get; set; }
}

public class IntermediateDTO
{
    public List<string> Blocks { get; set; } = new();
    public List<string> Signals { get; set; } = new();
    public string? SignalLeft { get; set; }
    public string? SignalRight { get; set; }
}

public class CrossoverDTO
{
    public string? DisplayName { get; set; }
    public List<List<string>> SwitchSets { get; set; } = new();
    public List<OutletDTO> Outlets { get; set; } = new();
    public List<CrossoverRouteDTO> Routes { get; set; } = new();
    public List<SignalGroupDTO> SignalGroups { get; set; } = new();
}

public class CrossoverRouteDTO
{
    public List<SwitchFilter> SwitchFilters { get; set; } = new();
    public int OutletLeft { get; set; }
    public int OutletRight { get; set; }
    public List<string> UsedBlocks { get; set; } = new();
}

public class SignalGroupDTO
{
    public string GroupId { get; set; } = "";
    public List<string> Signals { get; set; } = new();
    public string AllowedDirection { get; set; } = "Left";
    public List<int> AllowedRoutes { get; set; } = new();
}
