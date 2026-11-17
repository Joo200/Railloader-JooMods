using System;
using System.Collections.Generic;
using System.Linq;
using Game.MapEditor;
using SignalsEverywhere.Data;
using UI.Builder;

namespace SignalsEverywhere.MapEditor.Inspectors;

public static class AutoSignalInspector
{
    public static void Build(MapEditorWindow window, UIPanelBuilder builder, MapEditorInspectorContext context, SignalsDataDTO data, string sectionName, string moduleName, string sigId)
    {
        if (!data.Signals.TryGetValue(sectionName, out var modules) ||
            !modules.TryGetValue(moduleName, out var module) ||
            module.AutoSignals == null ||
            !module.AutoSignals.TryGetValue(sigId, out var autoSignal))
        {
            builder.AddLabel($"Auto Signal no longer exists: {sigId}");
            return;
        }

        builder.AddTitle($"Auto Signal: {sigId}", $"Module {moduleName} ({sectionName})");

        var issues = SignalsValidator.ValidateAll(data)
            .Where(i => i.SectionName == sectionName && i.ModuleName == moduleName && i.ComponentType == "Auto Signal" && i.ComponentId == sigId)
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

        SignalsCommonInspector.BuildCommonSignalFields(window, builder, context, autoSignal, sigId, newId =>
        {
            if (string.IsNullOrWhiteSpace(newId) || newId == sigId) return;
            if (module.AutoSignals.ContainsKey(newId)) return;

            module.AutoSignals.Remove(sigId);
            module.AutoSignals[newId] = autoSignal;
            SignalsEditorManager.SaveData();
            context.RefreshOutline();
            SignalsEditorManager.Select(window, $"signals/auto_signal/{sectionName}/{moduleName}/{newId}");
        });

        builder.AddSection("Blocks", sec =>
        {
            autoSignal.Blocks ??= new List<string>();
            var allBlocks = SignalsEditorManager.GetAllBlockIds();

            SignalsCommonInspector.BuildChecklistField(
                sec,
                "Block",
                autoSignal.Blocks,
                allBlocks,
                () => SignalsEditorManager.SaveData(),
                () => context.Rebuild()
            );
        });

        builder.AddSection("Route Mapping", sec =>
        {
            autoSignal.InterlockingRouteMapping ??= new List<int>();
            DtoSignalsPanel.AddStackedField(sec, "Interlocking Route Mapping (e.g. 0, 1)", null, row =>
            {
                row.AddInputField(string.Join(", ", autoSignal.InterlockingRouteMapping), val =>
                {
                    autoSignal.InterlockingRouteMapping = SignalsCommonInspector.ParseIntList(val);
                    SignalsEditorManager.SaveData();
                });
            });
        });

        builder.AddSection("Actions", sec =>
        {
            sec.AddButton("Delete Auto Signal", () =>
            {
                module.AutoSignals.Remove(sigId);
                SignalsEditorManager.SaveData();
                context.RefreshOutline();
                SignalsEditorManager.Select(window, $"signals/module/{sectionName}/{moduleName}");
            });
        });
    }
}
