using System.Collections.Generic;
using System.Linq;
using Game.MapEditor;
using SignalsEverywhere.Data;
using SignalsEverywhere.Signals;
using UI.Builder;

namespace SignalsEverywhere.MapEditor.Inspectors;

public static class IntermediateInspector
{
    public static void Build(MapEditorWindow window, UIPanelBuilder builder, MapEditorInspectorContext context, SignalsDataDTO data, string sectionName, string moduleName)
    {
        if (!data.Signals.TryGetValue(sectionName, out var modules) ||
            !modules.TryGetValue(moduleName, out var module) ||
            module.Intermediate == null)
        {
            builder.AddLabel($"Intermediate no longer exists in {sectionName}/{moduleName}");
            return;
        }

        var intermediate = module.Intermediate;
        builder.AddTitle($"Intermediate: {moduleName}", $"Module {moduleName} ({sectionName})");

        var issues = SignalsValidator.ValidateAll(data)
            .Where(i => i.SectionName == sectionName && i.ModuleName == moduleName && i.ComponentType == "Intermediate")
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

        builder.AddSection("Signals", sec =>
        {
            sec.HStack(row =>
            {
                SignalsCommonInspector.BuildSignalDropdown(row, "Signal Left", intermediate.SignalLeft, val =>
                {
                    intermediate.SignalLeft = val;
                    SignalsEditorManager.SaveData();
                });
            });

            sec.HStack(row =>
            {
                SignalsCommonInspector.BuildSignalDropdown(row, "Signal Right", intermediate.SignalRight, val =>
                {
                    intermediate.SignalRight = val;
                    SignalsEditorManager.SaveData();
                });
            });
        });

        builder.AddSection("Watched Blocks", sec =>
        {
            intermediate.Blocks ??= new List<string>();
            var allBlocks = SignalsEditorManager.GetAllBlockIds();

            SignalsCommonInspector.BuildChecklistField(
                sec,
                "Block",
                intermediate.Blocks,
                allBlocks,
                () => SignalsEditorManager.SaveData(),
                () => context.Rebuild()
            );
        });

        builder.AddSection("Watched Signals", sec =>
        {
            intermediate.Signals ??= new List<string>();
            var allSignals = SignalsEditorManager.GetAllSignalIds();

            SignalsCommonInspector.BuildChecklistField(
                sec,
                "Signal",
                intermediate.Signals,
                allSignals,
                () => SignalsEditorManager.SaveData(),
                () => context.Rebuild()
            );
        });

        builder.AddSection("Actions", sec =>
        {
            sec.AddButton("Delete Intermediate", () =>
            {
                module.Intermediate = null;
                SignalsEditorManager.SaveData();
                context.RefreshOutline();
                SignalsEditorManager.Select(window, $"signals/module/{sectionName}/{moduleName}");
            });
        });
    }
}
