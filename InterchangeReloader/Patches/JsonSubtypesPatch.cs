using System;
using HarmonyLib;
using JsonSubTypes;
using Model.Ops.Data;
using Newtonsoft.Json.Linq;
using InterchangeReloader.Ops;

namespace InterchangeReloader.Patches;

[HarmonyPatch(typeof(JsonSubtypes), "GetTypeFromDiscriminatorValue")]
public static class JsonSubtypesPatch
{
    public static bool Prefix(JsonSubtypes __instance, JObject jObject, Type parentType, ref Type __result)
    {
        if (typeof(IIndustryChildDTO).IsAssignableFrom(parentType) || typeof(IndustryComponentDTO).IsAssignableFrom(parentType))
        {
            if (jObject.TryGetValue("kind", StringComparison.OrdinalIgnoreCase, out var token) ||
                jObject.TryGetValue("type", StringComparison.OrdinalIgnoreCase, out token))
            {
                var val = token?.ToString();
                if (val == "InterchangeReloader" || val == "InterchangeReloader.Ops.InterchangeReloader" || val == typeof(InterchangeReloaderDTO).FullName)
                {
                    __result = typeof(InterchangeReloaderDTO);
                    return false;
                }
            }
        }
        return true;
    }
}
