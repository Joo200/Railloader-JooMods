using System;
using System.Collections.Generic;
using System.Linq;
using Game.MapEditor;
using SignalsEverywhere.Data;
using UI.Builder;

namespace SignalsEverywhere.MapEditor.Inspectors;

public static class PredicateSignalInspector
{
    private static readonly string[] _predicateTypes = { "Switch", "Block", "InterlockingTrafficDirection", "InterlockingTrafficDirectionIsNot", "AlwaysFalse" };
    private static readonly string[] _switchSettings = { "Normal", "Reverse", "None" };
    private static readonly string[] _trafficDirections = { "Left", "Right" };

    public static void Build(MapEditorWindow window, UIPanelBuilder builder, MapEditorInspectorContext context, SignalsDataDTO data, string sectionName, string moduleName, string sigId)
    {
        if (!data.Signals.TryGetValue(sectionName, out var modules) ||
            !modules.TryGetValue(moduleName, out var module) ||
            module.PredicateSignals == null ||
            !module.PredicateSignals.TryGetValue(sigId, out var signal))
        {
            builder.AddLabel($"Predicate Signal no longer exists: {sigId}");
            return;
        }

        builder.AddTitle($"Predicate Signal: {sigId}", $"Module {moduleName} ({sectionName})");

        var issues = SignalsValidator.ValidateAll(data)
            .Where(i => i.SectionName == sectionName && i.ModuleName == moduleName && i.ComponentType == "Predicate Signal" && i.ComponentId == sigId)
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

        SignalsCommonInspector.BuildCommonSignalFields(window, builder, context, signal, sigId, newId =>
        {
            if (string.IsNullOrWhiteSpace(newId) || newId == sigId) return;
            if (module.PredicateSignals.ContainsKey(newId)) return;

            module.PredicateSignals.Remove(sigId);
            module.PredicateSignals[newId] = signal;
            SignalsEditorManager.SaveData();
            context.RefreshOutline();
            SignalsEditorManager.Select(window, $"signals/predicate_signal/{sectionName}/{moduleName}/{newId}");
        });

        var allBlocks = SignalsEditorManager.GetAllBlockIds();

        builder.AddSection("Signal Heads", sec =>
        {
            signal.Heads ??= new List<HeadPredicatesDTO>();

            sec.HStack(h =>
            {
                h.AddLabel($"Heads: {signal.Heads.Count}");
                h.AddButtonCompact("+ Add Head", () =>
                {
                    signal.Heads.Add(new HeadPredicatesDTO
                    {
                        Predicates = new List<PredicateDTO>()
                    });
                    SignalsEditorManager.SaveData();
                    context.Rebuild();
                });
            });

            for (int hIdx = 0; hIdx < signal.Heads.Count; hIdx++)
            {
                int headIndex = hIdx;
                var head = signal.Heads[headIndex];

                sec.VStack(headBox =>
                {
                    headBox.HStack(headHeader =>
                    {
                        headHeader.AddLabel($"<b>Head {headIndex + 1}</b>");
                        headHeader.Spacer();
                        headHeader.AddButtonCompact("Remove Head", () =>
                        {
                            signal.Heads.RemoveAt(headIndex);
                            SignalsEditorManager.SaveData();
                            context.Rebuild();
                        });
                    });

                    headBox.HStack(row =>
                    {
                        SignalsCommonInspector.BuildSignalDropdown(row, "Next CTC Signal", head.NextCtcSignal, val =>
                        {
                            head.NextCtcSignal = val;
                            SignalsEditorManager.SaveData();
                        });
                    });

                    head.Predicates ??= new List<PredicateDTO>();

                    headBox.HStack(predHeader =>
                    {
                        predHeader.AddLabel($"Predicates ({head.Predicates.Count}):");
                        predHeader.Spacer();
                        predHeader.AddButtonCompact("+ Add Predicate", () =>
                        {
                            head.Predicates.Add(new PredicateDTO
                            {
                                Type = "Block",
                                Blocks = new List<string>()
                            });
                            SignalsEditorManager.SaveData();
                            context.Rebuild();
                        });
                    });

                    for (int pIdx = 0; pIdx < head.Predicates.Count; pIdx++)
                    {
                        int predIndex = pIdx;
                        var pred = head.Predicates[predIndex];

                        headBox.VStack(predBox =>
                        {
                            predBox.HStack(pRow =>
                            {
                                pRow.AddLabel($"<b>P{predIndex + 1} Type:</b>");

                                int typeIdx = Array.IndexOf(_predicateTypes, pred.Type ?? "Block");
                                if (typeIdx < 0) typeIdx = 0;
                                pRow.AddDropdown(_predicateTypes.ToList(), typeIdx, selectedIdx =>
                                {
                                    pred.Type = _predicateTypes[selectedIdx];
                                    SignalsEditorManager.SaveData();
                                    context.Rebuild();
                                });

                                pRow.Spacer();
                                pRow.AddButtonCompact("Remove", () =>
                                {
                                    head.Predicates.RemoveAt(predIndex);
                                    SignalsEditorManager.SaveData();
                                    context.Rebuild();
                                });
                            });

                            switch (pred.Type)
                            {
                                case "Switch":
                                    predBox.HStack(row =>
                                    {
                                        SignalsCommonInspector.BuildSwitchDropdown(row, "Switch Node", pred.SwitchNode, val =>
                                        {
                                            pred.SwitchNode = val;
                                            SignalsEditorManager.SaveData();
                                        });
                                    });

                                    int swIdx = Array.IndexOf(_switchSettings, pred.SwitchSetting ?? "Normal");
                                    if (swIdx < 0) swIdx = 0;
                                    DtoSignalsPanel.AddStackedField(predBox, "Switch Setting", null, row =>
                                    {
                                        row.AddDropdown(_switchSettings.ToList(), swIdx, sIdx =>
                                        {
                                            pred.SwitchSetting = _switchSettings[sIdx];
                                            SignalsEditorManager.SaveData();
                                        });
                                    });
                                    break;

                                case "Block":
                                    pred.Blocks ??= new List<string>();
                                    SignalsCommonInspector.BuildChecklistField(
                                        predBox,
                                        "Block",
                                        pred.Blocks,
                                        allBlocks,
                                        () => SignalsEditorManager.SaveData(),
                                        () => context.Rebuild()
                                    );
                                    break;

                                case "InterlockingTrafficDirection":
                                case "InterlockingTrafficDirectionIsNot":
                                    predBox.HStack(row =>
                                    {
                                        SignalsCommonInspector.BuildInterlockingDropdown(row, "Interlocking", pred.Interlocking, val =>
                                        {
                                            pred.Interlocking = val;
                                            SignalsEditorManager.SaveData();
                                        });
                                    });

                                    int dirIdx = Array.IndexOf(_trafficDirections, pred.Direction ?? "Left");
                                    if (dirIdx < 0) dirIdx = 0;
                                    DtoSignalsPanel.AddStackedField(predBox, "Traffic Direction", null, row =>
                                    {
                                        row.AddDropdown(_trafficDirections.ToList(), dirIdx, dIdx =>
                                        {
                                            pred.Direction = _trafficDirections[dIdx];
                                            SignalsEditorManager.SaveData();
                                        });
                                    });

                                    DtoSignalsPanel.AddStackedField(predBox, "Crossover Group (optional)", null, row =>
                                    {
                                        row.AddInputField(pred.CrossoverGroup ?? "", val =>
                                        {
                                            pred.CrossoverGroup = string.IsNullOrWhiteSpace(val) ? null : val.Trim();
                                            SignalsEditorManager.SaveData();
                                        });
                                    });
                                    break;

                                case "AlwaysFalse":
                                    predBox.AddLabel("<i>Always evaluates to false (displays Stop / Red).</i>");
                                    break;
                            }
                        });
                    }
                });
            }
        });

        builder.AddSection("Actions", sec =>
        {
            sec.AddButton("Delete Predicate Signal", () =>
            {
                module.PredicateSignals.Remove(sigId);
                SignalsEditorManager.SaveData();
                context.RefreshOutline();
                SignalsEditorManager.Select(window, $"signals/module/{sectionName}/{moduleName}");
            });
        });
    }
}
