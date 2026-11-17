using System;
using System.Reflection;
using Game.MapEditor;
using HarmonyLib;
using GameMapEditor = Game.MapEditor.MapEditor;

namespace SignalsEverywhere.MapEditor;

public static class OutlineSelectionSyncPatches
{
    private static readonly Type? _syncType = typeof(MapEditorWindow).Assembly.GetType("Game.MapEditor.OutlineSelectionSync");

    [HarmonyPatch]
    public static class ReconcilePatch
    {
        [HarmonyTargetMethod]
        public static MethodBase? TargetMethod()
        {
            return AccessTools.Method(_syncType, "Reconcile");
        }

        [HarmonyPrefix]
        public static bool Prefix(GameMapEditor mapEditor, string currentIdentifier, bool trackModeUserSelected, bool unfiledModeUserSelected, ref string __result)
        {
            if (currentIdentifier != null && (currentIdentifier == "signals" || currentIdentifier.StartsWith("signals/")))
            {
                if (!mapEditor.Selection.HasSelection)
                {
                    __result = currentIdentifier;
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch]
    public static class ApplyOutlineRowSelectionPatch
    {
        [HarmonyTargetMethod]
        public static MethodBase? TargetMethod()
        {
            return AccessTools.Method(_syncType, "ApplyOutlineRowSelection");
        }

        [HarmonyPrefix]
        public static void Prefix(GameMapEditor mapEditor, string identifier)
        {
            if (identifier != null && (identifier == "signals" || identifier.StartsWith("signals/")))
            {
                mapEditor.Selection.Clear();
            }
        }
    }
}
