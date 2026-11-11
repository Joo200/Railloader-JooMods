using System;
using System.Collections.Generic;
using System.Linq;
using SignalsEverywhere.Data;
using Track.Signals;
using UnityEngine;

namespace SignalsEverywhere.Signals;

public class SerializedCTCCrossover
{
    public string Id { get; set; } = "";
    public string? DisplayName { get; set; }

    public List<List<string>> SwitchSets { get; set; } = new();
    public List<OutletDTO> Outlets { get; set; } = new();
    public List<CrossoverRouteDTO> Routes { get; set; } = new();
    public List<SignalGroupDTO> SignalGroups { get; set; } = new();

    public SerializedCTCCrossover() { }

    public SerializedCTCCrossover(CTCCrossover crossover)
    {
        Id = crossover.id;
        DisplayName = crossover.displayName;

        SwitchSets = (crossover.switchSets)
            .Select(s => (s.switchNodes).Select(n => n.id).ToList())
            .ToList();

        Outlets = (crossover.outlets)
            .Select(o => new OutletDTO
            {
                Direction = o.direction.ToString(),
                Blocks = (o.blocks).Select(b => b.id).ToList(),
                NextSignal = o.nextSignal?.id
            })
            .ToList();

        Routes = (crossover.routes)
            .Select(r => new CrossoverRouteDTO
            {
                SwitchFilters = r.switchFilters,
                OutletLeft = r.outletLeft,
                OutletRight = r.outletRight,
                UsedBlocks = (r.usedBlocks).Select(b => b.id).ToList(),
            })
            .ToList();

        SignalGroups = (crossover.signalGroups)
            .Select(g => new SignalGroupDTO
            {
                GroupId = g.groupId,
                Signals = (g.signals).Select(s => s.id).ToList(),
                AllowedDirection = g.allowedDirection.ToString(),
                AllowedRoutes = g.allowedRoutes
            })
            .ToList();
    }

    public void CreateFor(GameObject parent, CTCPatchingContext ctx)
    {
        if (string.IsNullOrEmpty(Id))
        {
            ctx.Logger.Error("CTCCrossover has no ID");
            return;
        }

        var crossover = parent.GetComponent<CTCCrossover>() ?? parent.AddComponent<CTCCrossover>();
        crossover.id = Id;
        crossover.displayName = DisplayName ?? "";
        
        ctx.Crossovers[Id] = crossover;
    }

    public void ApplyTo(CTCCrossover crossover, CTCPatchingContext ctx)
    {
        crossover.switchSets = new();
        foreach (var set in SwitchSets)
        {
            CTCCrossover.SwitchSet ss = new();
            ss.switchNodes = set.Select(s => ctx.NodesById.TryGetValue(s, out var node) ? node : null).Where(n => n != null).ToList()!;
            crossover.switchSets.Add(ss);
        }

        crossover.outlets = new();
        foreach (var oDto in Outlets)
        {
            CTCCrossover.Outlet outlet = new();
            outlet.blocks = ctx.GetBlocks(oDto.Blocks);
            if (Enum.TryParse<CTCDirection>(oDto.Direction, out var dir))
                outlet.direction = dir;
            outlet.nextSignal = ctx.GetSignal(oDto.NextSignal);
            crossover.outlets.Add(outlet);
        }

        crossover.routes = new();
        foreach (var rDto in Routes)
        {
            CTCCrossover.Route route = new();
            route.switchFilters = rDto.SwitchFilters;
            route.outletLeft = rDto.OutletLeft;
            route.outletRight = rDto.OutletRight;
            route.usedBlocks = ctx.GetBlocks(rDto.UsedBlocks);
            crossover.routes.Add(route);
        }

        crossover.signalGroups = new();
        foreach (var gDto in SignalGroups)
        {
            CTCCrossover.SignalGroup group = new();
            group.groupId = gDto.GroupId;
            group.signals = (gDto.Signals ?? new List<string>())
                .Select(ctx.GetSignal)
                .Where(s => s != null)
                .ToList()!;
            if (Enum.TryParse<SignalDirection>(gDto.AllowedDirection, out var dir))
                group.allowedDirection = dir;
            group.allowedRoutes = gDto.AllowedRoutes;
            crossover.signalGroups.Add(group);
        }
    }
}
