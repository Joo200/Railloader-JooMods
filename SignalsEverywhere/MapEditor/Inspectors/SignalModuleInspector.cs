using System;
using System.Collections.Generic;
using System.Linq;
using Game.MapEditor;
using SignalsEverywhere.Data;
using UI.Builder;

namespace SignalsEverywhere.MapEditor.Inspectors;

public static class SignalModuleInspector
{
    public static void Build(MapEditorWindow window, UIPanelBuilder builder, MapEditorInspectorContext context, SignalsDataDTO data, string sectionName, string moduleName)
    {
        if (!data.Signals.TryGetValue(sectionName, out var modules) || !modules.TryGetValue(moduleName, out var module))
        {
            builder.AddLabel($"Module no longer exists: {sectionName}/{moduleName}");
            return;
        }

        builder.AddTitle($"Module: {moduleName}", $"Signal Logic Layer ({sectionName})");

        // Module validation issues
        var moduleIssues = SignalsValidator.ValidateAll(data)
            .Where(i => i.SectionName == sectionName && i.ModuleName == moduleName)
            .ToList();

        if (moduleIssues.Count > 0)
        {
            builder.AddSection("Validation Issues", sec =>
            {
                foreach (var issue in moduleIssues)
                {
                    string color = issue.Severity == ValidationSeverity.Error ? "#e74c3c" : "#f39c12";
                    sec.HStack(row =>
                    {
                        row.AddLabel($"<color={color}>[!] <b>{issue.ComponentType} {issue.ComponentId}</b>: {issue.Message}</color>").FlexibleWidth(1f);
                        if (!string.IsNullOrEmpty(issue.SelectionIdentifier))
                        {
                            row.AddButtonCompact("Go to", () =>
                            {
                                SignalsEditorManager.Select(window, issue.SelectionIdentifier);
                            });
                        }
                    });
                }
            });
        }

        builder.AddSection("Module Settings", sec =>
        {
            DtoSignalsPanel.AddStackedField(sec, "Module Name", null, row =>
            {
                row.AddInputField(moduleName, newName =>
                {
                    if (string.IsNullOrWhiteSpace(newName) || newName == moduleName) return;
                    if (modules.ContainsKey(newName)) return;

                    modules.Remove(moduleName);
                    modules[newName] = module;
                    SignalsEditorManager.SaveData();
                    context.RefreshOutline();
                    SignalsEditorManager.Select(window, $"signals/module/{sectionName}/{newName}");
                });
            });
        });

        builder.AddSection("Add Components", sec =>
        {
            sec.HStack(h =>
            {
                h.AddButtonCompact("+ Block", () =>
                {
                    module.Blocks ??= new Dictionary<string, BlockDTO>();
                    string id = "Block " + (module.Blocks.Count + 1);
                    while (module.Blocks.ContainsKey(id)) id += "_1";
                    module.Blocks[id] = new BlockDTO { Locations = new List<Model.Ops.Data.TrackSpanDTO>() };
                    SignalsEditorManager.SaveData();
                    context.RefreshOutline();
                    SignalsEditorManager.Select(window, $"signals/block/{sectionName}/{moduleName}/{id}");
                });

                h.AddButtonCompact("+ Auto Signal", () =>
                {
                    module.AutoSignals ??= new Dictionary<string, AutoSignalDTO>();
                    string id = "AS " + (module.AutoSignals.Count + 1);
                    while (module.AutoSignals.ContainsKey(id)) id += "_1";
                    module.AutoSignals[id] = new AutoSignalDTO
                    {
                        ModelType = "Vanilla",
                        HeadConfiguration = "Single",
                        Direction = "Left"
                    };
                    SignalsEditorManager.SaveData();
                    context.RefreshOutline();
                    SignalsEditorManager.Select(window, $"signals/auto_signal/{sectionName}/{moduleName}/{id}");
                });

                h.AddButtonCompact("+ Predicate Signal", () =>
                {
                    module.PredicateSignals ??= new Dictionary<string, PredicateSignalDTO>();
                    string id = "PS " + (module.PredicateSignals.Count + 1);
                    while (module.PredicateSignals.ContainsKey(id)) id += "_1";
                    module.PredicateSignals[id] = new PredicateSignalDTO
                    {
                        ModelType = "Vanilla",
                        HeadConfiguration = "Single",
                        Direction = "Left",
                        Heads = new List<HeadPredicatesDTO>
                        {
                            new HeadPredicatesDTO { Predicates = new List<PredicateDTO>() }
                        }
                    };
                    SignalsEditorManager.SaveData();
                    context.RefreshOutline();
                    SignalsEditorManager.Select(window, $"signals/predicate_signal/{sectionName}/{moduleName}/{id}");
                });
            });

            sec.HStack(h =>
            {
                h.AddButtonCompact("+ Interlocking", () =>
                {
                    module.Interlocking ??= new InterlockingDTO();
                    SignalsEditorManager.SaveData();
                    context.RefreshOutline();
                    SignalsEditorManager.Select(window, $"signals/interlocking/{sectionName}/{moduleName}");
                });

                h.AddButtonCompact("+ Intermediate", () =>
                {
                    module.Intermediate ??= new IntermediateDTO();
                    SignalsEditorManager.SaveData();
                    context.RefreshOutline();
                    SignalsEditorManager.Select(window, $"signals/intermediate/{sectionName}/{moduleName}");
                });

                h.AddButtonCompact("+ Crossover", () =>
                {
                    module.Crossover ??= new CrossoverDTO
                    {
                        DisplayName = moduleName,
                        SwitchSets = new List<List<string>>(),
                        Outlets = new List<OutletDTO>(),
                        Routes = new List<CrossoverRouteDTO>(),
                        SignalGroups = new List<SignalGroupDTO>()
                    };
                    SignalsEditorManager.SaveData();
                    context.RefreshOutline();
                    SignalsEditorManager.Select(window, $"signals/crossover/{sectionName}/{moduleName}");
                });
            });
        });

        builder.AddSection("Summary", sec =>
        {
            sec.AddLabel($"Blocks: {module.Blocks?.Count ?? 0}");
            sec.AddLabel($"Auto Signals: {module.AutoSignals?.Count ?? 0}");
            sec.AddLabel($"Predicate Signals: {module.PredicateSignals?.Count ?? 0}");
            sec.AddLabel($"Interlocking: {(module.Interlocking != null ? "Configured" : "None")}");
            sec.AddLabel($"Intermediate: {(module.Intermediate != null ? "Configured" : "None")}");
            sec.AddLabel($"Crossover: {(module.Crossover != null ? "Configured" : "None")}");
        });

        builder.AddSection("Actions", sec =>
        {
            sec.AddButton("Delete Module", () =>
            {
                modules.Remove(moduleName);
                SignalsEditorManager.SaveData();
                context.RefreshOutline();
                SignalsEditorManager.Select(window, $"signals/section/{sectionName}");
            });
        });
    }
}
