using System;
using System.Collections.Generic;
using Game.MapEditor;
using HarmonyLib;
using UI.Builder;

namespace SignalsEverywhere.MapEditor;

[HarmonyPatch(typeof(MapEditorOutline), nameof(MapEditorOutline.Build))]
public static class MapEditorOutlinePatch
{
    [HarmonyPostfix]
    public static void Postfix(ref List<UIOutlineItem> __result, string search)
    {
        try
        {
            var signalsRoot = BuildSignalsTree(search);
            if (signalsRoot != null)
            {
                __result.Add(signalsRoot);
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Error adding Signals to MapEditor outline");
        }
    }

    private static UIOutlineItem? BuildSignalsTree(string? search)
    {
        var data = SignalsEditorManager.Data;
        if (data?.Signals == null)
            return null;

        var root = new UIOutlineItem("signals", "Signals");

        foreach (var sectionKvp in data.Signals)
        {
            var sectionName = sectionKvp.Key;
            var modules = sectionKvp.Value;
            if (sectionName == null) continue;
            var sectionItem = new UIOutlineItem($"signals/section/{sectionName}", sectionName);

            if (modules != null)
            {
                foreach (var moduleKvp in modules)
                {
                    var moduleName = moduleKvp.Key;
                    var moduleDto = moduleKvp.Value;
                    if (moduleName == null || moduleDto == null) continue;
                    var moduleItem = new UIOutlineItem($"signals/module/{sectionName}/{moduleName}", moduleName);

                    if (moduleDto.Blocks != null)
                    {
                        foreach (var blockKvp in moduleDto.Blocks)
                        {
                            moduleItem.AddChild(new UIOutlineItem($"signals/block/{sectionName}/{moduleName}/{blockKvp.Key}", $"Block {blockKvp.Key}"));
                        }
                    }

                    if (moduleDto.AutoSignals != null)
                    {
                        foreach (var sigKvp in moduleDto.AutoSignals)
                        {
                            moduleItem.AddChild(new UIOutlineItem($"signals/auto_signal/{sectionName}/{moduleName}/{sigKvp.Key}", $"Auto Signal {sigKvp.Key}"));
                        }
                    }

                    if (moduleDto.PredicateSignals != null)
                    {
                        foreach (var sigKvp in moduleDto.PredicateSignals)
                        {
                            moduleItem.AddChild(new UIOutlineItem($"signals/predicate_signal/{sectionName}/{moduleName}/{sigKvp.Key}", $"Predicate Signal {sigKvp.Key}"));
                        }
                    }

                    if (moduleDto.Interlocking != null)
                    {
                        string name = string.IsNullOrEmpty(moduleDto.Interlocking.DisplayName) ? "Interlocking" : $"Interlocking ({moduleDto.Interlocking.DisplayName})";
                        moduleItem.AddChild(new UIOutlineItem($"signals/interlocking/{sectionName}/{moduleName}", name));
                    }

                    if (moduleDto.Intermediate != null)
                    {
                        moduleItem.AddChild(new UIOutlineItem($"signals/intermediate/{sectionName}/{moduleName}", "Intermediate"));
                    }

                    if (moduleDto.Crossover != null)
                    {
                        string name = string.IsNullOrEmpty(moduleDto.Crossover.DisplayName) ? "Crossover" : $"Crossover ({moduleDto.Crossover.DisplayName})";
                        moduleItem.AddChild(new UIOutlineItem($"signals/crossover/{sectionName}/{moduleName}", name));
                    }

                    sectionItem.AddChild(moduleItem);
                }
            }

            root.AddChild(sectionItem);
        }

        if (string.IsNullOrWhiteSpace(search))
        {
            return root;
        }

        return FilterItem(root, search.Trim());
    }

    private static UIOutlineItem? FilterItem(UIOutlineItem item, string search)
    {
        bool selfMatches = item.Text.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        List<UIOutlineItem> filteredChildren = new();

        foreach (var child in item.Children)
        {
            var filteredChild = FilterItem(child, search);
            if (filteredChild != null)
            {
                filteredChildren.Add(filteredChild);
            }
        }

        if (selfMatches || filteredChildren.Count > 0)
        {
            var newItem = new UIOutlineItem(item.Identifier, item.Text, item.Value);
            foreach (var child in filteredChildren)
            {
                newItem.AddChild(child);
            }
            return newItem;
        }

        return null;
    }
}
