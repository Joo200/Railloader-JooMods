using System;
using System.Collections.Generic;
using System.Linq;
using Game.MapEditor;
using SignalsEverywhere.Data;
using Track.Signals;
using UI.Builder;

namespace SignalsEverywhere.MapEditor.Inspectors;

public static class CrossoverInspector
{
    private static readonly string[] _trafficDirNames = { "Left", "Right", "None" };
    private static readonly string[] _switchFilterNames = Enum.GetNames(typeof(SwitchFilter));

    public static void Build(MapEditorWindow window, UIPanelBuilder builder, MapEditorInspectorContext context, SignalsDataDTO data, string sectionName, string moduleName)
    {
        if (!data.Signals.TryGetValue(sectionName, out var modules) ||
            !modules.TryGetValue(moduleName, out var module) ||
            module.Crossover == null)
        {
            builder.AddLabel($"Crossover no longer exists in {sectionName}/{moduleName}");
            return;
        }

        var crossover = module.Crossover;
        builder.AddTitle($"Crossover: {moduleName}", $"Module {moduleName} ({sectionName})");

        var issues = SignalsValidator.ValidateAll(data)
            .Where(i => i.SectionName == sectionName && i.ModuleName == moduleName && i.ComponentType == "Crossover")
            .ToList();

        if (issues.Count > 0)
        {
            builder.AddSection("Validation Issues", sec =>
            {
                foreach (var issue in issues)
                {
                    string color = issue.Severity == ValidationSeverity.Error ? "#e74c3c" : "#f39c12";
                    sec.AddLabel($"<color={color}>[!] {issue.Message}</color>");
                }
            });
        }

        // General
        builder.AddSection("General Settings", sec =>
        {
            DtoSignalsPanel.AddStackedField(sec, "Display Name", null, row =>
            {
                row.AddInputField(crossover.DisplayName ?? moduleName, val =>
                {
                    crossover.DisplayName = val;
                    SignalsEditorManager.SaveData();
                });
            });
        });

        var allSwitches = SignalsEditorManager.GetAllSwitchIds();
        var allBlocks = SignalsEditorManager.GetAllBlockIds();
        var allSignals = SignalsEditorManager.GetAllSignalIds();

        // Switch Sets
        builder.AddSection("Switch Sets", sec =>
        {
            crossover.SwitchSets ??= new List<List<string>>();

            sec.HStack(h =>
            {
                h.AddLabel($"Switch Sets: {crossover.SwitchSets.Count}");
                h.AddButtonCompact("+ Add Switch Set", () =>
                {
                    crossover.SwitchSets.Add(new List<string>());
                    SignalsEditorManager.SaveData();
                    context.Rebuild();
                });
            });

            for (int i = 0; i < crossover.SwitchSets.Count; i++)
            {
                int setIdx = i;
                var swSet = crossover.SwitchSets[setIdx];

                sec.VStack(setBox =>
                {
                    setBox.HStack(header =>
                    {
                        header.AddLabel($"<b>Switch Set {setIdx + 1}</b>");
                        header.Spacer();
                        header.AddButtonCompact("Remove", () =>
                        {
                            crossover.SwitchSets.RemoveAt(setIdx);
                            SignalsEditorManager.SaveData();
                            context.Rebuild();
                        });
                    });

                    SignalsCommonInspector.BuildChecklistField(
                        setBox,
                        "Switch",
                        swSet,
                        allSwitches,
                        () => SignalsEditorManager.SaveData(),
                        () => context.Rebuild()
                    );
                });
            }
        });

        // Outlets
        builder.AddSection("Outlets", sec =>
        {
            crossover.Outlets ??= new List<OutletDTO>();

            sec.HStack(h =>
            {
                h.AddLabel($"Outlets: {crossover.Outlets.Count}");
                h.AddButtonCompact("+ Add Outlet", () =>
                {
                    crossover.Outlets.Add(new OutletDTO
                    {
                        Direction = "Left",
                        Blocks = new List<string>()
                    });
                    SignalsEditorManager.SaveData();
                    context.Rebuild();
                });
            });

            for (int i = 0; i < crossover.Outlets.Count; i++)
            {
                int outIdx = i;
                var outlet = crossover.Outlets[outIdx];

                sec.VStack(outBox =>
                {
                    outBox.HStack(outHeader =>
                    {
                        outHeader.AddLabel($"<b>Outlet {outIdx}</b>");
                        outHeader.Spacer();
                        outHeader.AddButtonCompact("Remove", () =>
                        {
                            crossover.Outlets.RemoveAt(outIdx);
                            SignalsEditorManager.SaveData();
                            context.Rebuild();
                        });
                    });

                    DtoSignalsPanel.AddStackedField(outBox, "Direction", null, row =>
                    {
                        int dIdx = Array.IndexOf(_trafficDirNames, outlet.Direction ?? "Left");
                        if (dIdx < 0) dIdx = 0;
                        row.AddDropdown(_trafficDirNames.ToList(), dIdx, idx =>
                        {
                            outlet.Direction = _trafficDirNames[idx];
                            SignalsEditorManager.SaveData();
                        });
                    });

                    outlet.Blocks ??= new List<string>();
                    SignalsCommonInspector.BuildChecklistField(
                        outBox,
                        "Block",
                        outlet.Blocks,
                        allBlocks,
                        () => SignalsEditorManager.SaveData(),
                        () => context.Rebuild()
                    );

                    outBox.HStack(row =>
                    {
                        SignalsCommonInspector.BuildSignalDropdown(row, "Next Signal", outlet.NextSignal, val =>
                        {
                            outlet.NextSignal = val;
                            SignalsEditorManager.SaveData();
                        });
                    });
                });
            }
        });

        // Crossover Routes
        builder.AddSection("Crossover Routes", sec =>
        {
            crossover.Routes ??= new List<CrossoverRouteDTO>();

            sec.HStack(h =>
            {
                h.AddLabel($"Routes: {crossover.Routes.Count}");
                h.AddButtonCompact("+ Add Route", () =>
                {
                    var r = new CrossoverRouteDTO
                    {
                        SwitchFilters = new List<SwitchFilter>(),
                        OutletLeft = 0,
                        OutletRight = 0,
                        UsedBlocks = new List<string>()
                    };
                    for (int s = 0; s < (crossover.SwitchSets?.Count ?? 0); s++)
                    {
                        r.SwitchFilters.Add(SwitchFilter.None);
                    }
                    crossover.Routes.Add(r);
                    SignalsEditorManager.SaveData();
                    context.Rebuild();
                });
            });

            for (int i = 0; i < crossover.Routes.Count; i++)
            {
                int rIdx = i;
                var route = crossover.Routes[rIdx];

                sec.VStack(rBox =>
                {
                    rBox.HStack(rHeader =>
                    {
                        rHeader.AddLabel($"<b>Route {rIdx + 1}</b>");
                        rHeader.Spacer();
                        rHeader.AddButtonCompact("Remove", () =>
                        {
                            crossover.Routes.RemoveAt(rIdx);
                            SignalsEditorManager.SaveData();
                            context.Rebuild();
                        });
                    });

                    route.SwitchFilters ??= new List<SwitchFilter>();
                    int setCnt = crossover.SwitchSets?.Count ?? 0;
                    while (route.SwitchFilters.Count < setCnt)
                    {
                        route.SwitchFilters.Add(SwitchFilter.None);
                    }

                    for (int f = 0; f < route.SwitchFilters.Count; f++)
                    {
                        int filterIdx = f;
                        var currentFilter = route.SwitchFilters[filterIdx];
                        rBox.HStack(fRow =>
                        {
                            fRow.AddLabel($"Set {filterIdx + 1} Filter:").MinWidth(120f);
                            int fSel = (int)currentFilter;
                            if (fSel < 0 || fSel >= _switchFilterNames.Length) fSel = 0;
                            fRow.AddDropdown(_switchFilterNames.ToList(), fSel, idx =>
                            {
                                route.SwitchFilters[filterIdx] = (SwitchFilter)idx;
                                SignalsEditorManager.SaveData();
                            }).FlexibleWidth(1f);
                        });
                    }

                    rBox.HStack(row =>
                    {
                        row.AddLabel("Outlet Left:").MinWidth(90f);
                        row.AddInputField(route.OutletLeft.ToString(), val =>
                        {
                            if (int.TryParse(val, out int o))
                            {
                                route.OutletLeft = o;
                                SignalsEditorManager.SaveData();
                            }
                        }).MinWidth(60f);

                        row.AddLabel("Outlet Right:").MinWidth(90f);
                        row.AddInputField(route.OutletRight.ToString(), val =>
                        {
                            if (int.TryParse(val, out int o))
                            {
                                route.OutletRight = o;
                                SignalsEditorManager.SaveData();
                            }
                        }).MinWidth(60f);
                    });

                    route.UsedBlocks ??= new List<string>();
                    SignalsCommonInspector.BuildChecklistField(
                        rBox,
                        "Used Block",
                        route.UsedBlocks,
                        allBlocks,
                        () => SignalsEditorManager.SaveData(),
                        () => context.Rebuild()
                    );
                });
            }
        });

        // Signal Groups
        builder.AddSection("Signal Groups", sec =>
        {
            crossover.SignalGroups ??= new List<SignalGroupDTO>();

            sec.HStack(h =>
            {
                h.AddLabel($"Signal Groups: {crossover.SignalGroups.Count}");
                h.AddButtonCompact("+ Add Signal Group", () =>
                {
                    crossover.SignalGroups.Add(new SignalGroupDTO
                    {
                        GroupId = $"Group {crossover.SignalGroups.Count + 1}",
                        AllowedDirection = "Left",
                        Signals = new List<string>(),
                        AllowedRoutes = new List<int>()
                    });
                    SignalsEditorManager.SaveData();
                    context.Rebuild();
                });
            });

            for (int i = 0; i < crossover.SignalGroups.Count; i++)
            {
                int gIdx = i;
                var group = crossover.SignalGroups[gIdx];

                sec.VStack(gBox =>
                {
                    gBox.HStack(gHeader =>
                    {
                        gHeader.AddLabel($"<b>Signal Group: {group.GroupId}</b>");
                        gHeader.Spacer();
                        gHeader.AddButtonCompact("Remove", () =>
                        {
                            crossover.SignalGroups.RemoveAt(gIdx);
                            SignalsEditorManager.SaveData();
                            context.Rebuild();
                        });
                    });

                    DtoSignalsPanel.AddStackedField(gBox, "Group ID", null, row =>
                    {
                        row.AddInputField(group.GroupId, val =>
                        {
                            group.GroupId = val;
                            SignalsEditorManager.SaveData();
                        });
                    });

                    DtoSignalsPanel.AddStackedField(gBox, "Allowed Direction", null, row =>
                    {
                        int dIdx = Array.IndexOf(_trafficDirNames, group.AllowedDirection ?? "Left");
                        if (dIdx < 0) dIdx = 0;
                        row.AddDropdown(_trafficDirNames.ToList(), dIdx, idx =>
                        {
                            group.AllowedDirection = _trafficDirNames[idx];
                            SignalsEditorManager.SaveData();
                        });
                    });

                    group.Signals ??= new List<string>();
                    SignalsCommonInspector.BuildChecklistField(
                        gBox,
                        "Signal",
                        group.Signals,
                        allSignals,
                        () => SignalsEditorManager.SaveData(),
                        () => context.Rebuild()
                    );

                    group.AllowedRoutes ??= new List<int>();
                    DtoSignalsPanel.AddStackedField(gBox, "Allowed Routes (e.g. 0, 1)", null, row =>
                    {
                        row.AddInputField(string.Join(", ", group.AllowedRoutes), val =>
                        {
                            group.AllowedRoutes = SignalsCommonInspector.ParseIntList(val);
                            SignalsEditorManager.SaveData();
                        });
                    });
                });
            }
        });

        builder.AddSection("Actions", sec =>
        {
            sec.AddButton("Delete Crossover", () =>
            {
                module.Crossover = null;
                SignalsEditorManager.SaveData();
                context.RefreshOutline();
                SignalsEditorManager.Select(window, $"signals/module/{sectionName}/{moduleName}");
            });
        });
    }
}
