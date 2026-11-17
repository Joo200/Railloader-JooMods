using HarmonyLib;
using Model.Ops;

namespace InterchangeReloader.Patches;

[HarmonyPatch(typeof(IndustryContext), nameof(IndustryContext.PortionOfDayUntilNextRegularService), MethodType.Getter)]
public static class IndustryContext_PortionOfDayUntilNextRegularService_Patch
{
    public static bool Prefix(ref float __result)
    {
        if (OpsController_WaybillCarToInterchange_Patch.IsCatchingOrders)
        {
            __result = 2.5f;
            return false;
        }
        return true;
    }
}
