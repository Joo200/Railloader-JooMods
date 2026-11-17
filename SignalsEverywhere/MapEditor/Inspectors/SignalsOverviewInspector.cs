using System.Linq;
using Game.MapEditor;
using SignalsEverywhere.Data;
using UI.Builder;

namespace SignalsEverywhere.MapEditor.Inspectors;

public static class SignalsOverviewInspector
{
    public static void Build(MapEditorWindow window, UIPanelBuilder builder, MapEditorInspectorContext context, SignalsDataDTO data)
    {
        builder.AddTitle("Signals Overview", "Map Signal System");

        builder.AddSection("Signal Module Groups", sec =>
        {
            sec.AddLabel($"Groups: {data.Signals.Count}");
            foreach (var groupKey in data.Signals.Keys.ToList())
            {
                string key = groupKey;
                sec.HStack(h =>
                {
                    h.AddLabel(key);
                    h.AddButtonCompact("Open", () =>
                    {
                        SignalsEditorManager.Select(window, $"signals/section/{key}");
                    });
                });
            }

            sec.AddButton("+ Add Signal Module Group", () =>
            {
                string newGroup = SignalsEditorManager.CreateSignalGroup(out _);
                SignalsEditorManager.Select(window, $"signals/section/{newGroup}");
            });
        });

        // Validation & Consistency Section
        builder.AddSection("Validation & Health", sec =>
        {
            var issues = SignalsValidator.ValidateAll(data);
            int errors = issues.Count(i => i.Severity == ValidationSeverity.Error);
            int warnings = issues.Count(i => i.Severity == ValidationSeverity.Warning);

            if (issues.Count == 0)
            {
                sec.AddLabel("<color=#2ecc71>[OK] All signal modules are consistent. 0 issues found.</color>");
            }
            else
            {
                string summaryColor = errors > 0 ? "#e74c3c" : "#f39c12";
                sec.AddLabel($"<color={summaryColor}><b>Found {issues.Count} issue(s): {errors} error(s), {warnings} warning(s)</b></color>");

                foreach (var issue in issues)
                {
                    var isErr = issue.Severity == ValidationSeverity.Error;
                    string icon = isErr ? "<color=#e74c3c>[Error]</color>" : "<color=#f39c12>[Warning]</color>";
                    sec.HStack(row =>
                    {
                        row.AddLabel($"{icon} <b>{issue.ComponentType} {issue.ComponentId}</b>: {issue.Message}").FlexibleWidth(1f);
                        if (!string.IsNullOrEmpty(issue.SelectionIdentifier))
                        {
                            row.AddButtonCompact("Go to", () =>
                            {
                                SignalsEditorManager.Select(window, issue.SelectionIdentifier);
                            });
                        }
                    });
                }
            }

            sec.AddButtonCompact("Re-validate", () =>
            {
                context.Rebuild();
            });
        });
    }
}
