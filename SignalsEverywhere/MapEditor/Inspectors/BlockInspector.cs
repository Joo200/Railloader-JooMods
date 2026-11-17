using System;
using System.Collections.Generic;
using System.Linq;
using Game.MapEditor;
using Model.Ops;
using Model.Ops.Data;
using SignalsEverywhere.Data;
using Track;
using Track.Data;
using UI.Builder;
using UI.Common;

namespace SignalsEverywhere.MapEditor.Inspectors;

public static class BlockInspector
{
    public static void Build(MapEditorWindow window, UIPanelBuilder builder, MapEditorInspectorContext context, SignalsDataDTO data, string sectionName, string moduleName, string blockId)
    {
        if (!data.Signals.TryGetValue(sectionName, out var modules) ||
            !modules.TryGetValue(moduleName, out var module) ||
            module.Blocks == null ||
            !module.Blocks.TryGetValue(blockId, out var block))
        {
            builder.AddLabel($"Block no longer exists: {blockId}");
            return;
        }

        block.Locations ??= new List<TrackSpanDTO>();
        SignalsEditorManager.ActiveSelectedSpan = block.Locations.FirstOrDefault();

        builder.AddTitle($"Block: {blockId}", $"Module {moduleName} ({sectionName})");

        // Validation banner if any
        var blockIssues = SignalsValidator.ValidateAll(data)
            .Where(i => i.SectionName == sectionName && i.ModuleName == moduleName && i.ComponentType == "Block" && i.ComponentId == blockId)
            .ToList();

        if (blockIssues.Count > 0)
        {
            builder.AddSection("Validation Issues", sec =>
            {
                foreach (var issue in blockIssues)
                {
                    string color = issue.Severity == ValidationSeverity.Error ? "#e74c3c" : "#f39c12";
                    sec.AddLabel($"<color={color}>[!] {issue.Message}</color>");
                }
            });
        }

        builder.AddSection("Block Settings", sec =>
        {
            DtoSignalsPanel.AddStackedField(sec, "Block ID", null, row =>
            {
                row.AddInputField(blockId, newId =>
                {
                    if (string.IsNullOrWhiteSpace(newId) || newId == blockId) return;
                    if (module.Blocks.ContainsKey(newId)) return;

                    module.Blocks.Remove(blockId);
                    module.Blocks[newId] = block;
                    SignalsEditorManager.SaveData();
                    context.RefreshOutline();
                    SignalsEditorManager.Select(window, $"signals/block/{sectionName}/{moduleName}/{newId}");
                });
            });
        });

        builder.AddSection("Track Spans", sec =>
        {
            sec.HStack(h =>
            {
                h.AddLabel($"Spans: {block.Locations.Count}");
                h.AddButtonCompact("+ Add Span", () =>
                {
                    var newSpan = new TrackSpanDTO();
                    block.Locations.Add(newSpan);
                    SignalsEditorManager.ActiveSelectedSpan = newSpan;
                    SignalsEditorManager.SaveData();
                    context.Rebuild();
                });
            });

            for (int i = 0; i < block.Locations.Count; i++)
            {
                int index = i;
                var span = block.Locations[index];

                sec.VStack(spanBox =>
                {
                    spanBox.HStack(headerRow =>
                    {
                        bool isCurrentActive = SignalsEditorManager.ActiveSelectedSpan == span;
                        string prefix = isCurrentActive ? "<b><color=#f1c40f>> Span " + (index + 1) + "</color></b>" : $"<b>Span {index + 1}</b>";
                        headerRow.AddLabel(prefix);
                        if (!isCurrentActive)
                        {
                            headerRow.AddButtonCompact("Highlight", () =>
                            {
                                SignalsEditorManager.ActiveSelectedSpan = span;
                                context.Rebuild();
                            });
                        }
                        headerRow.Spacer();
                        headerRow.AddButtonCompact("Remove", () =>
                        {
                            block.Locations.RemoveAt(index);
                            if (SignalsEditorManager.ActiveSelectedSpan == span)
                            {
                                SignalsEditorManager.ActiveSelectedSpan = block.Locations.FirstOrDefault();
                            }
                            SignalsEditorManager.SaveData();
                            context.Rebuild();
                        });
                    });

                    // Lower Endpoint
                    spanBox.HStack(row =>
                    {
                        row.AddLabel("Lower:").MinWidth(50f);
                        row.AddInputField(span.lower ?? "", val =>
                        {
                            span.lower = val;
                            SignalsEditorManager.NormalizeSpan(span);
                            SignalsEditorManager.SaveData();
                        }).MinWidth(180f);

                        bool isArmedLower = SignalsEditorManager.IsSpanEndpointArmed(span, SignalSpanEndpoint.Lower);
                        row.AddButtonCompact(isArmedLower ? "Clicking... (Esc)" : "Set Lower", () =>
                        {
                            if (isArmedLower)
                            {
                                SignalsEditorManager.Disarm();
                            }
                            else
                            {
                                SignalsEditorManager.ActiveSelectedSpan = span;
                                SignalsEditorManager.ArmSpanEndpoint(span, SignalSpanEndpoint.Lower);
                                Toast.Present("Click on track to set lower endpoint. Right-click or Esc cancels.");
                            }
                            context.Rebuild();
                        });
                    });

                    // Upper Endpoint
                    spanBox.HStack(row =>
                    {
                        row.AddLabel("Upper:").MinWidth(50f);
                        row.AddInputField(span.upper ?? "", val =>
                        {
                            span.upper = val;
                            SignalsEditorManager.NormalizeSpan(span);
                            SignalsEditorManager.SaveData();
                        }).MinWidth(180f);

                        bool isArmedUpper = SignalsEditorManager.IsSpanEndpointArmed(span, SignalSpanEndpoint.Upper);
                        row.AddButtonCompact(isArmedUpper ? "Clicking... (Esc)" : "Set Upper", () =>
                        {
                            if (isArmedUpper)
                            {
                                SignalsEditorManager.Disarm();
                            }
                            else
                            {
                                SignalsEditorManager.ActiveSelectedSpan = span;
                                SignalsEditorManager.ArmSpanEndpoint(span, SignalSpanEndpoint.Upper);
                                Toast.Present("Click on track to set upper endpoint. Right-click or Esc cancels.");
                            }
                            context.Rebuild();
                        });
                    });

                    // Length display
                    ;
                    spanBox.AddField("Length",
                        TrackSpanReferences.TryResolveSpanLength(Graph.Shared, span, out var length) ? $"{length:F1} m" : "(unresolved)");
                });
            }
        });

        builder.AddSection("Actions", sec =>
        {
            sec.AddButton("Delete Block", () =>
            {
                module.Blocks.Remove(blockId);
                SignalsEditorManager.ActiveSelectedSpan = null;
                SignalsEditorManager.SaveData();
                context.RefreshOutline();
                SignalsEditorManager.Select(window, $"signals/module/{sectionName}/{moduleName}");
            });
        });
    }
}
