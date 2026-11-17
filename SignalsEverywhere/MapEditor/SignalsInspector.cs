using System;
using Game.MapEditor;
using SignalsEverywhere.MapEditor.Inspectors;
using UI.Builder;

namespace SignalsEverywhere.MapEditor;

public static class SignalsInspector
{
    public static void Build(MapEditorWindow window, UIPanelBuilder builder, MapEditorInspectorContext context, string identifier)
    {
        var data = SignalsEditorManager.Data;
        if (data == null)
        {
            builder.AddLabel("No signal data loaded.");
            return;
        }

        string[] parts = identifier.Split('/');

        if (parts.Length == 1)
        {
            SignalsOverviewInspector.Build(window, builder, context, data);
            return;
        }

        string type = parts[1];

        if (type == "section" && parts.Length >= 3)
        {
            string sectionName = parts[2];
            SignalGroupInspector.Build(window, builder, context, data, sectionName);
        }
        else if (type == "module" && parts.Length >= 4)
        {
            string sectionName = parts[2];
            string moduleName = parts[3];
            SignalModuleInspector.Build(window, builder, context, data, sectionName, moduleName);
        }
        else if (type == "block" && parts.Length >= 5)
        {
            string sectionName = parts[2];
            string moduleName = parts[3];
            string blockId = parts[4];
            BlockInspector.Build(window, builder, context, data, sectionName, moduleName, blockId);
        }
        else if (type == "auto_signal" && parts.Length >= 5)
        {
            string sectionName = parts[2];
            string moduleName = parts[3];
            string sigId = parts[4];
            AutoSignalInspector.Build(window, builder, context, data, sectionName, moduleName, sigId);
        }
        else if (type == "predicate_signal" && parts.Length >= 5)
        {
            string sectionName = parts[2];
            string moduleName = parts[3];
            string sigId = parts[4];
            PredicateSignalInspector.Build(window, builder, context, data, sectionName, moduleName, sigId);
        }
        else if (type == "interlocking" && parts.Length >= 4)
        {
            string sectionName = parts[2];
            string moduleName = parts[3];
            InterlockingInspector.Build(window, builder, context, data, sectionName, moduleName);
        }
        else if (type == "intermediate" && parts.Length >= 4)
        {
            string sectionName = parts[2];
            string moduleName = parts[3];
            IntermediateInspector.Build(window, builder, context, data, sectionName, moduleName);
        }
        else if (type == "crossover" && parts.Length >= 4)
        {
            string sectionName = parts[2];
            string moduleName = parts[3];
            CrossoverInspector.Build(window, builder, context, data, sectionName, moduleName);
        }
        else
        {
            builder.AddLabel("Unknown signal item: " + identifier);
        }
    }
}
