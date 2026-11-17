using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Game.MapEditor;
using HarmonyLib;
using Track;
using UI.Builder;
using UnityEngine;
using GameMapEditor = Game.MapEditor.MapEditor;

namespace SignalsEverywhere.MapEditor;

[HarmonyPatch(typeof(MapEditorWindow))]
public static class MapEditorWindowPatches
{
    private static readonly FieldInfo? _outlineSelectionField = AccessTools.Field(typeof(MapEditorWindow), "_outlineSelection");
    private static readonly MethodInfo? _buildInspectorContextMethod = AccessTools.Method(typeof(MapEditorWindow), "BuildInspectorContext", new[] { typeof(GameMapEditor) });

    [HarmonyPatch("Create", new[] { typeof(GameMapEditor), typeof(MapEditorCreateMenu.Item) })]
    [HarmonyPrefix]
    public static bool CreatePrefix(MapEditorWindow __instance, GameMapEditor mapEditor, MapEditorCreateMenu.Item item)
    {
        if (item.Label == MapEditorCreateMenuPatch.SignalModuleGroupLabel || item.Id == MapEditorCreateMenuPatch.SignalModuleGroupId)
        {
            string newSection = SignalsEditorManager.CreateSignalGroup(out _);
            SignalsEditorManager.Select(__instance, $"signals/section/{newSection}");
            return false;
        }
        return true;
    }

    [HarmonyPatch("BuildInspectorColumn")]
    [HarmonyPrefix]
    public static bool BuildInspectorColumnPrefix(MapEditorWindow __instance, UIPanelBuilder builder, GameMapEditor mapEditor)
    {
        var selectionState = _outlineSelectionField?.GetValue(__instance) as UIState<string>;
        string? selection = selectionState?.Value;

        if (selection != null && (selection == "signals" || selection.StartsWith("signals/")))
        {
            if (!selection.StartsWith("signals/block/"))
            {
                SignalsEditorManager.ActiveSelectedSpan = null;
            }

            builder.ConfigureLayout(4f);
            var boxedContext = _buildInspectorContextMethod?.Invoke(__instance, new object[] { mapEditor });
            if (boxedContext is MapEditorInspectorContext context)
            {
                SignalsInspector.Build(__instance, builder, context, selection);
            }
            builder.AddExpandingVerticalSpacer();
            return false;
        }
        else
        {
            SignalsEditorManager.ActiveSelectedSpan = null;
        }

        return true;
    }
}

[HarmonyPatch(typeof(GameMapEditor), "Save")]
public static class MapEditorSavePatch
{
    [HarmonyPostfix]
    public static void Postfix(GameMapEditor __instance)
    {
        var mapDataPath = AccessTools.Field(typeof(GameMapEditor), "_mapDataPath")?.GetValue(__instance) as string;
        if (!string.IsNullOrEmpty(mapDataPath))
        {
            string mapDir = Path.GetDirectoryName(mapDataPath);
            if (Directory.Exists(mapDir))
            {
                SignalsEditorManager.SaveToFile(mapDir);
            }
        }
    }
}

[HarmonyPatch(typeof(GameMapEditor), "get_IsDirty")]
public static class MapEditorIsDirtyPatch
{
    [HarmonyPostfix]
    public static void Postfix(ref bool __result)
    {
        if (SignalsEditorManager.IsDirty)
        {
            __result = true;
        }
    }
}

[HarmonyPatch(typeof(GameMapEditor))]
public static class MapEditorLifecyclePatch
{
    [HarmonyPatch(MethodType.Constructor, new[] { typeof(Graph), typeof(string), typeof(Func<string, GameObject>), typeof(Func<GameObject>), typeof(IReadOnlyList<string>) })]
    [HarmonyPostfix]
    public static void ConstructorPostfix(string mapDataPath)
    {
        if (!string.IsNullOrEmpty(mapDataPath))
        {
            string mapDir = Path.GetDirectoryName(mapDataPath);
            if (Directory.Exists(mapDir))
            {
                SignalsEditorManager.TryLoadFromDirectory(mapDir);
            }
        }
    }

    [HarmonyPatch("Dispose")]
    [HarmonyPostfix]
    public static void DisposePostfix()
    {
        SignalsEditorManager.Reset();
    }
}
