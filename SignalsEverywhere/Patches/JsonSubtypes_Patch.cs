using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using JsonSubTypes;
using Model.Definition.Data;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SignalsEverywhere;

[HarmonyPatch(typeof(JsonSubtypes), "GetTypeFromDiscriminatorValue")]
internal static class JsonSubtypes_GetTypeFromDiscriminatorValue_Patch
{
    private static bool Prefix(JObject jObject, Type parentType, JsonSerializer serializer, ref Type __result)
    {
        if (parentType == typeof(ObjectDefinition))
        {
            if (!TryGetValueInJson(jObject, "Kind", out var kind))
                return true;
            if (kind.Value<string>() == "Signals")
            {
                __result = typeof(SignalsDefinition);
                return false;
            }
            if (kind.Value<string>() == "CTCPanel")
            {
                __result = typeof(CTCPanelDefinition);
                return false;
            }
        }

        return true;
    }

    private static bool TryGetValueInJson(
        IDictionary<string, JToken> jObject,
        string propertyName,
        out JToken value)
    {
        if (jObject.TryGetValue(propertyName, out value))
            return true;
        string? key = jObject.Keys.FirstOrDefault(jsonProperty => string.Equals(jsonProperty, propertyName, StringComparison.OrdinalIgnoreCase));
        if (key == null)
            return false;
        value = jObject[key];
        return true;
    }
}
