using System;
using System.Collections.Generic;
using System.Linq;
using Serilog;
using SignalsEverywhere.Data;
using StrangeCustoms.Tracks;
using Track;
using Track.Signals;
using UnityEngine;
using UnityEngine.Assertions;

namespace SignalsEverywhere.Signals;

public class SerializedCTCPredicateSignal : SerializedCTCSignal
{
    public List<HeadPredicatesDTO> Heads { get; set; } = new();

    public SerializedCTCPredicateSignal() {}
    
    public SerializedCTCPredicateSignal(CTCPredicateSignal signal) : base(signal)
    {
        Heads = signal.heads.Select(h => new HeadPredicatesDTO
        {
            NextCtcSignal = h.nextSignal?.id,
            Predicates = h.predicates.Select(p => new PredicateDTO
            {
                Type = p.type.ToString(),
                SwitchNode = p.switchNode?.id,
                SwitchSetting = p.switchSetting.ToString(),
                Blocks = p.blocks?.Select(b => b.id).ToList(),
                Interlocking = p.interlocking?.id,
                Direction = p.direction.ToString()
            }).ToList()
        }).ToList();
    }

    public void CreateFor(GameObject parent, CTCPatchingContext ctx)
    {
        GameObject prefab = SignalPrefabStore.Shared.GetSignalType(ModelType, HeadConfiguration);
        CTCPredicateSignal signal = UnityEngine.Object.Instantiate(prefab, parent.transform, false).AddComponent<CTCPredicateSignal>();

        if (!signal)
        {
            ctx.Logger.Warning("Unable to instantiate new signal on " + parent.name);
            return;
        }
        base.ApplyTo(signal, ctx);
        ApplyTo(signal, ctx);
        ctx.PredicateSignals[signal.id] = signal;
        signal.gameObject.SetActive(true);
    }

    public void ApplyTo(CTCPredicateSignal signal, CTCPatchingContext ctx)
    {
        var coPresent = signal.GetComponentInParent<CTCCrossover>(true) != null;
        var extension = signal.gameObject.GetComponent<CTCPredicateSignalCrossoverExtension>();
        if (coPresent && extension == null)
        {
            Log.Information("SerializedCTCPredicateSignal: ApplyTo with crossover");
            extension = signal.gameObject.AddComponent<CTCPredicateSignalCrossoverExtension>();
        }
        extension?.heads.Clear();
        
        signal.heads = new();
        foreach (var headDto in Heads)
        {
            CTCPredicateSignalCrossoverExtension.HeadCrossoverPredicates? extensionHeads = null;
            if (extension != null)
            {
                extensionHeads = new CTCPredicateSignalCrossoverExtension.HeadCrossoverPredicates();
                extension.heads.Add(extensionHeads);
            }
            
            CTCPredicateSignal.HeadPredicates headPredicates = new();
            headPredicates.predicates = new();
            foreach (var predicateDto in headDto.Predicates)
            {
                var predicate = ApplyPredicate(predicateDto, ctx, extensionHeads);
                if (predicate != null)
                    headPredicates.predicates.Add(predicate);
            }
            headPredicates.nextSignal = ctx.GetSignal(headDto.NextCtcSignal);
            signal.heads.Add(headPredicates);
        }
    }

    private CTCPredicateSignal.Predicate? ApplyPredicate(PredicateDTO dto, CTCPatchingContext ctx, CTCPredicateSignalCrossoverExtension.HeadCrossoverPredicates? extensionHeads)
    {
        CTCPredicateSignal.Predicate predicate = new CTCPredicateSignal.Predicate();
        if (Enum.TryParse<CTCPredicateSignal.PredicateType>(dto.Type, out var type))
            predicate.type = type;
        
        predicate.switchNode = dto.SwitchNode != null ? Graph.Shared.GetNode(dto.SwitchNode) : null;
        
        if (Enum.TryParse<Track.Signals.SwitchSetting>(dto.SwitchSetting ?? "Normal", out var setting))
            predicate.switchSetting = setting;
        
        predicate.blocks = ctx.GetBlocks(dto.Blocks);
        predicate.interlocking = dto.Interlocking != null && ctx.Interlockings.TryGetValue(dto.Interlocking, out var interlocking) ? interlocking : null;
        
        if (Enum.TryParse<SignalDirection>(dto.Direction ?? "Left", out var dir))
            predicate.direction = dir;
        
        if (extensionHeads != null)
        {
            extensionHeads.predicates.Add(new CTCPredicateSignalCrossoverExtension.CrossoverPredicate
            {
                original = predicate,
                crossoverGroupId = dto.CrossoverGroup ?? ""
            });
        }
        
        return predicate;
    }
}