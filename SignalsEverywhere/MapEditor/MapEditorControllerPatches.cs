using System;
using System.Reflection;
using Game.MapEditor;
using HarmonyLib;
using Track;
using UI.Common;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace SignalsEverywhere.MapEditor;

[HarmonyPatch(typeof(MapEditorController))]
public static class MapEditorControllerPatches
{
    private static readonly MethodInfo? _rebuildWindowMethod = AccessTools.Method(typeof(MapEditorController), "RebuildWindow");

    private static void Rebuild(MapEditorController controller)
    {
        _rebuildWindowMethod?.Invoke(controller, null);
    }

    [HarmonyPatch("HandleEscapeCancel")]
    [HarmonyPrefix]
    public static bool HandleEscapeCancelPrefix(MapEditorController __instance, ref bool __result)
    {
        if (SignalsEditorManager.IsArmed)
        {
            SignalsEditorManager.Disarm();
            Rebuild(__instance);
            __result = true;
            return false;
        }
        return true;
    }

    [HarmonyPatch("HandleMouseInput")]
    [HarmonyPrefix]
    public static bool HandleMouseInputPrefix(MapEditorController __instance)
    {
        if (!SignalsEditorManager.IsArmed)
        {
            return true;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            return false;
        }

        if (mouse.rightButton.wasPressedThisFrame)
        {
            SignalsEditorManager.Disarm();
            Rebuild(__instance);
            return false;
        }

        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return false;
            }

            if (TryPickTrack(mouse.position.ReadValue(), out Location location))
            {
                SignalsEditorManager.HandleLocationPicked(location);
                Rebuild(__instance);
                return false;
            }
            else
            {
                Toast.Present("No track at click point");
                return false;
            }
        }

        return false;
    }

    public static bool TryPickTrack(Vector2 screenPosition, out Location location, Graph? graph = null)
    {
        location = default;
        Camera? main = Camera.main;
        if (main == null)
        {
            return false;
        }

        int layerMask = 1 << LayerMask.NameToLayer("Track");
        if (layerMask == 0 || layerMask == 1)
        {
            layerMask = 1 << 8;
        }

        if (!Physics.Raycast(main.ScreenPointToRay(screenPosition), out var hitInfo, 10000f, layerMask))
        {
            return false;
        }

        graph ??= Graph.Shared;
        return graph?.TryGetLocationFromWorldPoint(hitInfo.point, 2f, out location) ?? false;
    }
}
