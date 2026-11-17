using System;
using System.Collections.Generic;
using System.Linq;
using Game.MapEditor;
using SignalsEverywhere.Data;
using Track.Signals;
using UI.Builder;

namespace SignalsEverywhere.MapEditor.Inspectors;

public static class InterlockingInspector
{
    private static readonly string[] _trafficDirNames = { "Left", "Right" };
    private static readonly string[] _switchFilterNames = Enum.GetNames(typeof(SwitchFilter));

    public static void Build(MapEditorWindow window, UIPanelBuilder builder, MapEditorInspectorContext context, SignalsDataDTO data, string sectionName, string moduleName)
    {
        if (!data.Signals.TryGetValue(sectionName, out var modules) ||
            !modules.TryGetValue(moduleName, out var module) ||
            module.Interlocking == null)
        {
            builder.AddLabel($"Interlocking no longer exists in {sectionName}/{moduleName}");
            return;
        }

        var interlocking = module.Interlocking;
        builder.AddTitle($"Interlocking: {moduleName}", $"Module {moduleName} ({sectionName})");

        var issues = SignalsValidator.ValidateAll(data)
            .Where(i => i.SectionName == sectionName && i.ModuleName == moduleName && i.ComponentType == "Interlocking")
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

        builder.AddSection("General Settings", sec =>
        {
            DtoSignalsPanel.AddStackedField(sec, "Display Name", null, row =>
            {
                row.AddInputField(interlocking.DisplayName ?? moduleName, val =>
                {
                    interlocking.DisplayName = val;
                    SignalsEditorManager.SaveData();
                });
            });
        });

        var allSwitches = SignalsEditorManager.GetAllSwitchIds();
        var allBlocks = SignalsEditorManager.GetAllBlockIds();

        // Switch Sets
        builder.AddSection("Switch Sets", sec =>
        {
            interlocking.SwitchSets ??= new List<List<string>>();

            sec.HStack(h =>
            {
                h.AddLabel($"Switch Sets: {interlocking.SwitchSets.Count}");
                h.AddButtonCompact("+ Add Switch Set", () =>
                {
                    interlocking.SwitchSets.Add(new List<string>());
                    SignalsEditorManager.SaveData();
                    context.Rebuild();
                });
            });

            for (int i = 0; i < interlocking.SwitchSets.Count; i++)
            {
                int setIdx = i;
                var swSet = interlocking.SwitchSets[setIdx];

                sec.VStack(setBox =>
                {
                    setBox.HStack(header =>
                    {
                        header.AddLabel($"<b>Switch Set {setIdx + 1}</b>");
                        header.Spacer();
                        header.AddButtonCompact("Remove", () =>
                        {
                            interlocking.SwitchSets.RemoveAt(setIdx);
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
            interlocking.Outlets ??= new List<OutletDTO>();

            sec.HStack(h =>
            {
                h.AddLabel($"Outlets: {interlocking.Outlets.Count}");
                h.AddButtonCompact("+ Add Outlet", () =>
                {
                    interlocking.Outlets.Add(new OutletDTO
                    {
                        Direction = "Left",
                        Blocks = new List<string>()
                    });
                    SignalsEditorManager.SaveData();
                    context.Rebuild();
                });
            });

            for (int i = 0; i < interlocking.Outlets.Count; i++)
            {
                int outIdx = i;
                var outlet = interlocking.Outlets[outIdx];

                sec.VStack(outBox =>
                {
                    outBox.HStack(outHeader =>
                    {
                        outHeader.AddLabel($"<b>Outlet {outIdx}</b>");
                        outHeader.Spacer();
                        outHeader.AddButtonCompact("Remove", () =>
                        {
                            interlocking.Outlets.RemoveAt(outIdx);
                            SignalsEditorManager.SaveData();
                            context.Rebuild();
                        });
                    });

                    DtoSignalsPanel.AddStackedField(outBox, "Direction", null, row =>
                    {
                        int dIdx = string.Equals(outlet.Direction, "Right", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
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

        // Routes
        builder.AddSection("Routes", sec =>
        {
            interlocking.Routes ??= new List<RouteDTO>();

            sec.HStack(h =>
            {
                h.AddLabel($"Routes: {interlocking.Routes.Count}");
                h.AddButtonCompact("+ Add Route", () =>
                {
                    var r = new RouteDTO
                    {
                        SwitchFilters = new List<SwitchFilter>(),
                        OutletLeft = 0,
                        OutletRight = 0
                    };
                    for (int s = 0; s < (interlocking.SwitchSets?.Count ?? 0); s++)
                    {
                        r.SwitchFilters.Add(SwitchFilter.None);
                    }
                    interlocking.Routes.Add(r);
                    SignalsEditorManager.SaveData();
                    context.Rebuild();
                });
            });

            for (int i = 0; i < interlocking.Routes.Count; i++)
            {
                int rIdx = i;
                var route = interlocking.Routes[rIdx];

                sec.VStack(rBox =>
                {
                    rBox.HStack(rHeader =>
                    {
                        rHeader.AddLabel($"<b>Route {rIdx + 1}</b>");
                        rHeader.Spacer();
                        rHeader.AddButtonCompact("Remove", () =>
                        {
                            interlocking.Routes.RemoveAt(rIdx);
                            SignalsEditorManager.SaveData();
                            context.Rebuild();
                        });
                    });

                    route.SwitchFilters ??= new List<SwitchFilter>();
                    int setCnt = interlocking.SwitchSets?.Count ?? 0;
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
                });
            }
        });

        builder.AddSection("Actions", sec =>
        {
            sec.AddButton("Delete Interlocking", () =>
            {
                module.Interlocking = null;
                SignalsEditorManager.SaveData();
                context.RefreshOutline();
                SignalsEditorManager.Select(window, $"signals/module/{sectionName}/{moduleName}");
            });
        });
    }
}
