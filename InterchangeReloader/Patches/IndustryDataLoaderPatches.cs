using HarmonyLib;
using Model.Ops;
using Model.Ops.Data;
using InterchangeReloader.Ops;

namespace InterchangeReloader.Patches;

[HarmonyPatch(typeof(IndustryDataLoader), "CreateComponentByKind")]
public static class IndustryDataLoader_CreateComponentByKind_Patch
{
    public static bool Prefix(IndustryComponentDTO dto, ref IndustryComponent __result)
    {
        if (dto is InterchangeReloaderDTO)
        {
            __result = new Ops.InterchangeReloader();
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(IndustryDataLoader), "PopulateComponentFields")]
public static class IndustryDataLoader_PopulateComponentFields_Patch
{
    public static void Postfix(IndustryComponent component, IndustryComponentDTO dto)
    {
        if (component is Ops.InterchangeReloader reloader && dto is InterchangeReloaderDTO reloaderDto)
        {
            reloader.Populate(reloaderDto);
        }
    }
}
