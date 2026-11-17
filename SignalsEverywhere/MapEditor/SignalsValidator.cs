using System;
using System.Collections.Generic;
using System.Linq;
using Model.Ops;
using SignalsEverywhere.Data;
using Track;
using Track.Data;

namespace SignalsEverywhere.MapEditor;

public enum ValidationSeverity
{
    Info,
    Warning,
    Error
}

public class ValidationIssue
{
    public ValidationSeverity Severity { get; set; }
    public string SectionName { get; set; } = "";
    public string ModuleName { get; set; } = "";
    public string ComponentType { get; set; } = "";
    public string ComponentId { get; set; } = "";
    public string SelectionIdentifier { get; set; } = "";
    public string Message { get; set; } = "";
}

public static class SignalsValidator
{
    public static List<ValidationIssue> ValidateAll(SignalsDataDTO data, Graph? graph = null)
    {
        var issues = new List<ValidationIssue>();
        graph ??= Graph.Shared;

        // Collect all declared items
        var allBlockIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var allSignalIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var allInterlockingNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (data.Signals != null)
        {
            foreach (var sectionKvp in data.Signals)
            {
                if (sectionKvp.Value == null) continue;
                foreach (var modKvp in sectionKvp.Value)
                {
                    if (modKvp.Value == null) continue;
                    var m = modKvp.Value;

                    if (m.Blocks != null)
                    {
                        foreach (var k in m.Blocks.Keys) allBlockIds.Add(k);
                    }
                    if (m.AutoSignals != null)
                    {
                        foreach (var k in m.AutoSignals.Keys) allSignalIds.Add(k);
                    }
                    if (m.PredicateSignals != null)
                    {
                        foreach (var k in m.PredicateSignals.Keys) allSignalIds.Add(k);
                    }
                    if (m.Interlocking != null)
                    {
                        allInterlockingNames.Add(modKvp.Key);
                        if (!string.IsNullOrEmpty(m.Interlocking.DisplayName))
                            allInterlockingNames.Add(m.Interlocking.DisplayName);
                    }
                }
            }
        }

        HashSet<string>? trackSwitchIds = null;
        if (graph != null && graph.Nodes != null)
        {
            trackSwitchIds = new HashSet<string>(
                graph.Nodes.Where(n => n != null && graph.SegmentsConnectedTo(n).Count >= 3).Select(n => n.id),
                StringComparer.OrdinalIgnoreCase
            );
        }

        if (data.Signals == null) return issues;

        foreach (var sectionKvp in data.Signals)
        {
            string sectionName = sectionKvp.Key;
            var modules = sectionKvp.Value;
            if (modules == null) continue;

            foreach (var modKvp in modules)
            {
                string moduleName = modKvp.Key;
                var module = modKvp.Value;
                if (module == null) continue;

                // 1. Validate Blocks
                if (module.Blocks != null)
                {
                    foreach (var blockKvp in module.Blocks)
                    {
                        string blockId = blockKvp.Key;
                        var block = blockKvp.Value;
                        string blockSel = $"signals/block/{sectionName}/{moduleName}/{blockId}";

                        if (block.Locations == null || block.Locations.Count == 0)
                        {
                            issues.Add(new ValidationIssue
                            {
                                Severity = ValidationSeverity.Error,
                                SectionName = sectionName,
                                ModuleName = moduleName,
                                ComponentType = "Block",
                                ComponentId = blockId,
                                SelectionIdentifier = blockSel,
                                Message = "Track span is not configured."
                            });
                        }
                        else
                        {
                            for (int sIdx = 0; sIdx < block.Locations.Count; sIdx++)
                            {
                                var span = block.Locations[sIdx];
                                if (span == null) continue;

                                bool lowerValid = false;
                                bool upperValid = false;

                                if (string.IsNullOrEmpty(span.lower))
                                {
                                    issues.Add(new ValidationIssue
                                    {
                                        Severity = ValidationSeverity.Error,
                                        SectionName = sectionName,
                                        ModuleName = moduleName,
                                        ComponentType = "Block",
                                        ComponentId = blockId,
                                        SelectionIdentifier = blockSel,
                                        Message = $"Span {sIdx + 1} lower endpoint is not set."
                                    });
                                }
                                else if (graph != null && !TrackSpanReferences.TryResolveLocation(graph, span.lower, out _))
                                {
                                    issues.Add(new ValidationIssue
                                    {
                                        Severity = ValidationSeverity.Error,
                                        SectionName = sectionName,
                                        ModuleName = moduleName,
                                        ComponentType = "Block",
                                        ComponentId = blockId,
                                        SelectionIdentifier = blockSel,
                                        Message = $"Span {sIdx + 1} lower endpoint '{span.lower}' could not be resolved in map graph."
                                    });
                                }
                                else
                                {
                                    lowerValid = true;
                                }

                                if (string.IsNullOrEmpty(span.upper))
                                {
                                    issues.Add(new ValidationIssue
                                    {
                                        Severity = ValidationSeverity.Error,
                                        SectionName = sectionName,
                                        ModuleName = moduleName,
                                        ComponentType = "Block",
                                        ComponentId = blockId,
                                        SelectionIdentifier = blockSel,
                                        Message = $"Span {sIdx + 1} upper endpoint is not set."
                                    });
                                }
                                else if (graph != null && !TrackSpanReferences.TryResolveLocation(graph, span.upper, out _))
                                {
                                    issues.Add(new ValidationIssue
                                    {
                                        Severity = ValidationSeverity.Error,
                                        SectionName = sectionName,
                                        ModuleName = moduleName,
                                        ComponentType = "Block",
                                        ComponentId = blockId,
                                        SelectionIdentifier = blockSel,
                                        Message = $"Span {sIdx + 1} upper endpoint '{span.upper}' could not be resolved in map graph."
                                    });
                                }
                                else
                                {
                                    upperValid = true;
                                }

                                if (lowerValid && upperValid && graph != null)
                                {
                                    if (!TrackSpanReferences.TryResolveSpanLength(graph, span, out _))
                                    {
                                        issues.Add(new ValidationIssue
                                        {
                                            Severity = ValidationSeverity.Warning,
                                            SectionName = sectionName,
                                            ModuleName = moduleName,
                                            ComponentType = "Block",
                                            ComponentId = blockId,
                                            SelectionIdentifier = blockSel,
                                            Message = $"Span {sIdx + 1} track path between endpoints could not be traversed."
                                        });
                                    }
                                }
                            }
                        }
                    }
                }

                // 2. Validate Auto Signals
                if (module.AutoSignals != null)
                {
                    foreach (var sigKvp in module.AutoSignals)
                    {
                        string sigId = sigKvp.Key;
                        var autoSig = sigKvp.Value;
                        string sigSel = $"signals/auto_signal/{sectionName}/{moduleName}/{sigId}";
                        ValidateSignalLocation(issues, sectionName, moduleName, "Auto Signal", sigId, sigSel, autoSig.Location, graph);

                        if (autoSig.Blocks != null)
                        {
                            foreach (var b in autoSig.Blocks)
                            {
                                if (!string.IsNullOrEmpty(b) && !allBlockIds.Contains(b))
                                {
                                    issues.Add(new ValidationIssue
                                    {
                                        Severity = ValidationSeverity.Warning,
                                        SectionName = sectionName,
                                        ModuleName = moduleName,
                                        ComponentType = "Auto Signal",
                                        ComponentId = sigId,
                                        SelectionIdentifier = sigSel,
                                        Message = $"Referenced block '{b}' does not exist in any module."
                                    });
                                }
                            }
                        }
                    }
                }

                // 3. Validate Predicate Signals
                if (module.PredicateSignals != null)
                {
                    foreach (var predKvp in module.PredicateSignals)
                    {
                        string sigId = predKvp.Key;
                        var predSig = predKvp.Value;
                        string sigSel = $"signals/predicate_signal/{sectionName}/{moduleName}/{sigId}";
                        ValidateSignalLocation(issues, sectionName, moduleName, "Predicate Signal", sigId, sigSel, predSig.Location, graph);

                        if (predSig.Heads == null || predSig.Heads.Count == 0)
                        {
                            issues.Add(new ValidationIssue
                            {
                                Severity = ValidationSeverity.Info,
                                SectionName = sectionName,
                                ModuleName = moduleName,
                                ComponentType = "Predicate Signal",
                                ComponentId = sigId,
                                SelectionIdentifier = sigSel,
                                Message = "No signal heads defined."
                            });
                        }
                        else
                        {
                            for (int hIdx = 0; hIdx < predSig.Heads.Count; hIdx++)
                            {
                                var head = predSig.Heads[hIdx];
                                if (head == null) continue;

                                if (!string.IsNullOrEmpty(head.NextCtcSignal) && !allSignalIds.Contains(head.NextCtcSignal))
                                {
                                    issues.Add(new ValidationIssue
                                    {
                                        Severity = ValidationSeverity.Warning,
                                        SectionName = sectionName,
                                        ModuleName = moduleName,
                                        ComponentType = "Predicate Signal",
                                        ComponentId = sigId,
                                        SelectionIdentifier = sigSel,
                                        Message = $"Head {hIdx + 1} references next CTC signal '{head.NextCtcSignal}' which is not found."
                                    });
                                }

                                if (head.Predicates == null) continue;
                                for (int pIdx = 0; pIdx < head.Predicates.Count; pIdx++)
                                {
                                    var pred = head.Predicates[pIdx];
                                    if (pred == null) continue;

                                    if (pred.Type == "Switch" && !string.IsNullOrEmpty(pred.SwitchNode) && trackSwitchIds != null && !trackSwitchIds.Contains(pred.SwitchNode))
                                    {
                                        issues.Add(new ValidationIssue
                                        {
                                            Severity = ValidationSeverity.Warning,
                                            SectionName = sectionName,
                                            ModuleName = moduleName,
                                            ComponentType = "Predicate Signal",
                                            ComponentId = sigId,
                                            SelectionIdentifier = sigSel,
                                            Message = $"Head {hIdx + 1} references unknown switch '{pred.SwitchNode}'."
                                        });
                                    }
                                    else if (pred.Type == "Block" && pred.Blocks != null)
                                    {
                                        foreach (var b in pred.Blocks)
                                        {
                                            if (!string.IsNullOrEmpty(b) && !allBlockIds.Contains(b))
                                            {
                                                issues.Add(new ValidationIssue
                                                {
                                                    Severity = ValidationSeverity.Warning,
                                                    SectionName = sectionName,
                                                    ModuleName = moduleName,
                                                    ComponentType = "Predicate Signal",
                                                    ComponentId = sigId,
                                                    SelectionIdentifier = sigSel,
                                                    Message = $"Head {hIdx + 1} references unknown block '{b}'."
                                                });
                                            }
                                        }
                                    }
                                    else if ((pred.Type == "InterlockingTrafficDirection" || pred.Type == "InterlockingTrafficDirectionIsNot") &&
                                             !string.IsNullOrEmpty(pred.Interlocking) && !allInterlockingNames.Contains(pred.Interlocking))
                                    {
                                        issues.Add(new ValidationIssue
                                        {
                                            Severity = ValidationSeverity.Warning,
                                            SectionName = sectionName,
                                            ModuleName = moduleName,
                                            ComponentType = "Predicate Signal",
                                            ComponentId = sigId,
                                            SelectionIdentifier = sigSel,
                                            Message = $"Head {hIdx + 1} references unknown interlocking '{pred.Interlocking}'."
                                        });
                                    }
                                }
                            }
                        }
                    }
                }

                // 4. Validate Interlocking
                if (module.Interlocking != null)
                {
                    string itlSel = $"signals/interlocking/{sectionName}/{moduleName}";
                    var itl = module.Interlocking;

                    if (itl.SwitchSets != null && trackSwitchIds != null)
                    {
                        for (int sIdx = 0; sIdx < itl.SwitchSets.Count; sIdx++)
                        {
                            var set = itl.SwitchSets[sIdx];
                            if (set == null) continue;
                            foreach (var sw in set)
                            {
                                if (!string.IsNullOrEmpty(sw) && !trackSwitchIds.Contains(sw))
                                {
                                    issues.Add(new ValidationIssue
                                    {
                                        Severity = ValidationSeverity.Warning,
                                        SectionName = sectionName,
                                        ModuleName = moduleName,
                                        ComponentType = "Interlocking",
                                        ComponentId = moduleName,
                                        SelectionIdentifier = itlSel,
                                        Message = $"Switch Set {sIdx + 1} references switch '{sw}' not found in map graph."
                                    });
                                }
                            }
                        }
                    }

                    if (itl.Outlets != null)
                    {
                        for (int oIdx = 0; oIdx < itl.Outlets.Count; oIdx++)
                        {
                            var outlet = itl.Outlets[oIdx];
                            if (outlet?.Blocks != null)
                            {
                                foreach (var b in outlet.Blocks)
                                {
                                    if (!string.IsNullOrEmpty(b) && !allBlockIds.Contains(b))
                                    {
                                        issues.Add(new ValidationIssue
                                        {
                                            Severity = ValidationSeverity.Warning,
                                            SectionName = sectionName,
                                            ModuleName = moduleName,
                                            ComponentType = "Interlocking",
                                            ComponentId = moduleName,
                                            SelectionIdentifier = itlSel,
                                            Message = $"Outlet {oIdx} references unknown block '{b}'."
                                        });
                                    }
                                }
                            }
                        }
                    }

                    if (itl.Routes != null)
                    {
                        for (int rIdx = 0; rIdx < itl.Routes.Count; rIdx++)
                        {
                            var route = itl.Routes[rIdx];
                            if (route == null) continue;

                            if (itl.Outlets != null && (route.OutletLeft < 0 || route.OutletLeft >= itl.Outlets.Count || route.OutletRight < 0 || route.OutletRight >= itl.Outlets.Count))
                            {
                                issues.Add(new ValidationIssue
                                {
                                    Severity = ValidationSeverity.Error,
                                    SectionName = sectionName,
                                    ModuleName = moduleName,
                                    ComponentType = "Interlocking",
                                    ComponentId = moduleName,
                                    SelectionIdentifier = itlSel,
                                    Message = $"Route {rIdx + 1} references invalid outlet indices."
                                });
                            }
                        }
                    }
                }

                // 5. Validate Intermediate
                if (module.Intermediate != null)
                {
                    string itmSel = $"signals/intermediate/{sectionName}/{moduleName}";
                    var itm = module.Intermediate;

                    if (!string.IsNullOrEmpty(itm.SignalLeft) && !allSignalIds.Contains(itm.SignalLeft))
                    {
                        issues.Add(new ValidationIssue
                        {
                            Severity = ValidationSeverity.Warning,
                            SectionName = sectionName,
                            ModuleName = moduleName,
                            ComponentType = "Intermediate",
                            ComponentId = moduleName,
                            SelectionIdentifier = itmSel,
                            Message = $"Signal Left references unknown signal '{itm.SignalLeft}'."
                        });
                    }

                    if (!string.IsNullOrEmpty(itm.SignalRight) && !allSignalIds.Contains(itm.SignalRight))
                    {
                        issues.Add(new ValidationIssue
                        {
                            Severity = ValidationSeverity.Warning,
                            SectionName = sectionName,
                            ModuleName = moduleName,
                            ComponentType = "Intermediate",
                            ComponentId = moduleName,
                            SelectionIdentifier = itmSel,
                            Message = $"Signal Right references unknown signal '{itm.SignalRight}'."
                        });
                    }

                    if (itm.Blocks != null)
                    {
                        foreach (var b in itm.Blocks)
                        {
                            if (!string.IsNullOrEmpty(b) && !allBlockIds.Contains(b))
                            {
                                issues.Add(new ValidationIssue
                                {
                                    Severity = ValidationSeverity.Warning,
                                    SectionName = sectionName,
                                    ModuleName = moduleName,
                                    ComponentType = "Intermediate",
                                    ComponentId = moduleName,
                                    SelectionIdentifier = itmSel,
                                    Message = $"Intermediate references unknown block '{b}'."
                                });
                            }
                        }
                    }

                    if (itm.Signals != null)
                    {
                        foreach (var sig in itm.Signals)
                        {
                            if (!string.IsNullOrEmpty(sig) && !allSignalIds.Contains(sig))
                            {
                                issues.Add(new ValidationIssue
                                {
                                    Severity = ValidationSeverity.Warning,
                                    SectionName = sectionName,
                                    ModuleName = moduleName,
                                    ComponentType = "Intermediate",
                                    ComponentId = moduleName,
                                    SelectionIdentifier = itmSel,
                                    Message = $"Intermediate references unknown signal '{sig}'."
                                });
                            }
                        }
                    }
                }

                // 6. Validate Crossover
                if (module.Crossover != null)
                {
                    string xSel = $"signals/crossover/{sectionName}/{moduleName}";
                    var xover = module.Crossover;

                    if (xover.SwitchSets != null && trackSwitchIds != null)
                    {
                        for (int sIdx = 0; sIdx < xover.SwitchSets.Count; sIdx++)
                        {
                            var set = xover.SwitchSets[sIdx];
                            if (set == null) continue;
                            foreach (var sw in set)
                            {
                                if (!string.IsNullOrEmpty(sw) && !trackSwitchIds.Contains(sw))
                                {
                                    issues.Add(new ValidationIssue
                                    {
                                        Severity = ValidationSeverity.Warning,
                                        SectionName = sectionName,
                                        ModuleName = moduleName,
                                        ComponentType = "Crossover",
                                        ComponentId = moduleName,
                                        SelectionIdentifier = xSel,
                                        Message = $"Switch Set {sIdx + 1} references switch '{sw}' not found in map graph."
                                    });
                                }
                            }
                        }
                    }

                    if (xover.Outlets != null)
                    {
                        for (int oIdx = 0; oIdx < xover.Outlets.Count; oIdx++)
                        {
                            var outlet = xover.Outlets[oIdx];
                            if (outlet?.Blocks != null)
                            {
                                foreach (var b in outlet.Blocks)
                                {
                                    if (!string.IsNullOrEmpty(b) && !allBlockIds.Contains(b))
                                    {
                                        issues.Add(new ValidationIssue
                                        {
                                            Severity = ValidationSeverity.Warning,
                                            SectionName = sectionName,
                                            ModuleName = moduleName,
                                            ComponentType = "Crossover",
                                            ComponentId = moduleName,
                                            SelectionIdentifier = xSel,
                                            Message = $"Outlet {oIdx} references unknown block '{b}'."
                                        });
                                    }
                                }
                            }
                        }
                    }

                    if (xover.Routes != null)
                    {
                        for (int rIdx = 0; rIdx < xover.Routes.Count; rIdx++)
                        {
                            var route = xover.Routes[rIdx];
                            if (route == null) continue;

                            if (xover.Outlets != null && (route.OutletLeft < 0 || route.OutletLeft >= xover.Outlets.Count || route.OutletRight < 0 || route.OutletRight >= xover.Outlets.Count))
                            {
                                issues.Add(new ValidationIssue
                                {
                                    Severity = ValidationSeverity.Error,
                                    SectionName = sectionName,
                                    ModuleName = moduleName,
                                    ComponentType = "Crossover",
                                    ComponentId = moduleName,
                                    SelectionIdentifier = xSel,
                                    Message = $"Route {rIdx + 1} references invalid outlet indices."
                                });
                            }

                            if (route.UsedBlocks != null)
                            {
                                foreach (var b in route.UsedBlocks)
                                {
                                    if (!string.IsNullOrEmpty(b) && !allBlockIds.Contains(b))
                                    {
                                        issues.Add(new ValidationIssue
                                        {
                                            Severity = ValidationSeverity.Warning,
                                            SectionName = sectionName,
                                            ModuleName = moduleName,
                                            ComponentType = "Crossover",
                                            ComponentId = moduleName,
                                            SelectionIdentifier = xSel,
                                            Message = $"Route {rIdx + 1} references unknown block '{b}'."
                                        });
                                    }
                                }
                            }
                        }
                    }

                    if (xover.SignalGroups != null)
                    {
                        for (int gIdx = 0; gIdx < xover.SignalGroups.Count; gIdx++)
                        {
                            var group = xover.SignalGroups[gIdx];
                            if (group?.Signals != null)
                            {
                                foreach (var sig in group.Signals)
                                {
                                    if (!string.IsNullOrEmpty(sig) && !allSignalIds.Contains(sig))
                                    {
                                        issues.Add(new ValidationIssue
                                        {
                                            Severity = ValidationSeverity.Warning,
                                            SectionName = sectionName,
                                            ModuleName = moduleName,
                                            ComponentType = "Crossover",
                                            ComponentId = moduleName,
                                            SelectionIdentifier = xSel,
                                            Message = $"Signal Group {group.GroupId} references unknown signal '{sig}'."
                                        });
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        return issues;
    }

    private static void ValidateSignalLocation(List<ValidationIssue> issues, string sectionName, string moduleName, string compType, string sigId, string selId, LocationDTO? loc, Graph? graph)
    {
        if (loc == null || string.IsNullOrEmpty(loc.locationString))
        {
            issues.Add(new ValidationIssue
            {
                Severity = ValidationSeverity.Error,
                SectionName = sectionName,
                ModuleName = moduleName,
                ComponentType = compType,
                ComponentId = sigId,
                SelectionIdentifier = selId,
                Message = "Signal location is not set."
            });
            return;
        }

        // TODO: DescribeEndpointProblem
        if (graph != null && !TrackSpanReferences.TryResolveLocation(graph, loc.locationString, out _))
        {
            issues.Add(new ValidationIssue
            {
                Severity = ValidationSeverity.Error,
                SectionName = sectionName,
                ModuleName = moduleName,
                ComponentType = compType,
                ComponentId = sigId,
                SelectionIdentifier = selId,
                Message = $"Signal location '{loc.locationString}' could not be resolved in map graph."
            });
        }
    }
}
