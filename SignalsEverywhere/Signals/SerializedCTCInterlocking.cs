using System;
using System.Collections.Generic;
using System.Linq;
using SignalsEverywhere.Data;
using StrangeCustoms.Tracks;
using Track;
using Track.Signals;
using UnityEngine;

namespace SignalsEverywhere.Signals;

public class SerializedCTCInterlocking
{
    public string Id { get; set; } = "";
    public string? DisplayName { get; set; }
    public List<List<string>> SwitchSets { get; set; } = new();
    public List<OutletDTO> Outlets { get; set; } = new();
    public List<RouteDTO> Routes { get; set; } = new();
    
    public SerializedCTCInterlocking() {}
    
    public SerializedCTCInterlocking(CTCInterlocking interlocking)
    {
        Id = interlocking.id;
        DisplayName = interlocking.displayName;
        SwitchSets = interlocking.switchSets.Select(s => s.switchNodes.Select(n => n.id).ToList()).ToList();
        Outlets = interlocking.outlets.Select(o => new OutletDTO
        {
            Direction = o.direction.ToString(),
            Blocks = o.blocks.Select(b => b.id).ToList(),
            NextSignal = o.nextSignal?.id
        }).ToList();
        Routes = interlocking.routes.Select(r => new RouteDTO
        {
            SwitchFilters = r.switchFilters,
            OutletLeft = r.outletLeft,
            OutletRight = r.outletRight
        }).ToList();
    }

    public void CreateFor(GameObject parent, CTCPatchingContext ctx)
    {
        if (string.IsNullOrEmpty(Id))
        {
            ctx.Logger.Error("Interlocking has no ID");
            return;
        }
        // Built-in modules can keep their interlocking on a child object (AJ/AJ-E); patch that one instead of
        // adding a second interlocking with the same id.
        CTCInterlocking interlocking = parent.GetComponentsInChildren<CTCInterlocking>(true).FirstOrDefault(i => i.id == Id)
                                       ?? parent.GetComponent<CTCInterlocking>()
                                       ?? parent.AddComponent<CTCInterlocking>();
        interlocking.id = Id;
        interlocking.displayName = DisplayName ?? "";
        ctx.Interlockings[Id] = interlocking;
    }

    public void ApplyTo(CTCInterlocking interlocking, CTCPatchingContext ctx)
    {
        interlocking.switchSets = new();
        foreach (var SwitchSet in SwitchSets)
        {
            CTCInterlocking.SwitchSet set = new();
            set.switchNodeIds = SwitchSet.Select(s => ctx.NodesById.TryGetValue(s, out var node) ? node.id : s).ToList();
            interlocking.switchSets.Add(set);
        }

        interlocking.outlets = new();
        foreach (var outletDto in Outlets)
        {
            CTCInterlocking.Outlet outlet = new();
            outlet.blocks = ctx.GetBlocks(outletDto.Blocks);
            if (Enum.TryParse<CTCDirection>(outletDto.Direction, out var dir))
                outlet.direction = dir;
            outlet.nextSignal = ctx.GetSignal(outletDto.NextSignal);
            interlocking.outlets.Add(outlet);
        }

        interlocking.routes = new();
        foreach (var routeDto in Routes)
        {
            CTCInterlocking.Route route = new();
            route.switchFilters = routeDto.SwitchFilters;
            route.outletLeft = routeDto.OutletLeft;
            route.outletRight = routeDto.OutletRight;
            interlocking.routes.Add(route);
        }
    }
}