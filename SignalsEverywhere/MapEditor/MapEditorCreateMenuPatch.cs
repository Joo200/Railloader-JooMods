using System.Collections.Generic;
using Game.MapEditor;
using HarmonyLib;

namespace SignalsEverywhere.MapEditor;

[HarmonyPatch(typeof(MapEditorCreateMenu), nameof(MapEditorCreateMenu.Build))]
public static class MapEditorCreateMenuPatch
{
    public const string SignalModuleGroupLabel = "Signal Module Group";
    public const string SignalModuleGroupId = "signal_module_group";

    [HarmonyPostfix]
    public static void Postfix(ref List<MapEditorCreateMenu.Entry> __result)
    {
        var item = new MapEditorCreateMenu.Item(MapEditorCreateMenu.ItemKind.None, SignalModuleGroupLabel, SignalModuleGroupId);
        __result.Add(new MapEditorCreateMenu.Entry(item));
    }
}
