using System.Collections.Generic;
using HarmonyLib;
using UI.EngineRoster;
using UI.LazyScrollList;

namespace NotEnoughRosters.Patches;

[HarmonyPatchCategory("NotEnoughRosters")]
public static class LazyScrollList_Patches
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(LazyScrollList), nameof(LazyScrollList.SetData), typeof(List<object>))]
    public static bool SetData_Prefix(LazyScrollList __instance, List<object> data)
    {
        if (__instance.GetComponentInParent<EngineRosterPanel>() == null)
        {
            return true;
        }

        var manager = RosterScrollListManager.GetManager(__instance);
        manager?.SetData(data);
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(LazyScrollList), "RefreshList")]
    public static bool RefreshList_Prefix(LazyScrollList __instance)
    {
        if (__instance.GetComponentInParent<EngineRosterPanel>() == null)
        {
            return true;
        }

        var manager = RosterScrollListManager.GetManager(__instance);
        manager?.RefreshList();
        return false;
    }
}
