using System;
using System.Collections.Generic;
using System.Linq;
using Game.MapEditor;
using SignalsEverywhere.Data;
using UI.Builder;

namespace SignalsEverywhere.MapEditor.Inspectors;

public static class SignalGroupInspector
{
    public static void Build(MapEditorWindow window, UIPanelBuilder builder, MapEditorInspectorContext context, SignalsDataDTO data, string sectionName)
    {
        if (!data.Signals.TryGetValue(sectionName, out var modules))
        {
            builder.AddLabel("Section no longer exists: " + sectionName);
            return;
        }

        builder.AddTitle($"Signal Group: {sectionName}", "Progression Section Layer");

        builder.AddSection("Section Settings", sec =>
        {
            DtoSignalsPanel.AddStackedField(sec, "Section Name", null, row =>
            {
                row.AddInputField(sectionName, newName =>
                {
                    if (string.IsNullOrWhiteSpace(newName) || newName == sectionName) return;
                    if (data.Signals.ContainsKey(newName)) return;

                    data.Signals.Remove(sectionName);
                    data.Signals[newName] = modules;
                    SignalsEditorManager.SaveData();
                    context.RefreshOutline();
                    SignalsEditorManager.Select(window, $"signals/section/{newName}");
                });
            });
        });

        builder.AddSection("Modules (SerializedCTCModule)", sec =>
        {
            sec.AddButton("+ Create SerializedCTCModule", () =>
            {
                string newModule = SignalsEditorManager.CreateModule(sectionName, out _);
                SignalsEditorManager.Select(window, $"signals/module/{sectionName}/{newModule}");
            });

            foreach (var modKey in modules.Keys.ToList())
            {
                string key = modKey;
                sec.HStack(h =>
                {
                    h.AddLabel(key);
                    h.AddButtonCompact("Open", () =>
                    {
                        SignalsEditorManager.Select(window, $"signals/module/{sectionName}/{key}");
                    });
                });
            }
        });

        builder.AddSection("Actions", sec =>
        {
            sec.AddButton("Delete Signal Group", () =>
            {
                data.Signals.Remove(sectionName);
                SignalsEditorManager.SaveData();
                context.RefreshOutline();
                SignalsEditorManager.Select(window, "signals");
            });
        });
    }
}
