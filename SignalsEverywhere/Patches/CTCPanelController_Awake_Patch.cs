using System.Collections.Generic;
using Audio;
using HarmonyLib;
using Track.Signals;
using UnityEngine;

namespace SignalsEverywhere.Patches;

[HarmonyPatch(typeof(CTCPanelController), "Awake")]
[HarmonyPatchCategory("SignalsEverywhere")]
public static class CTCPanelController_Awake_Patch
{
    internal static void Prefix(CTCPanelController __instance)
    {
        var relayPlayerField = AccessTools.Field(typeof(CTCPanelController), "relayPlayer");
        if (relayPlayerField != null && relayPlayerField.GetValue(__instance) == null)
        {
            var player = __instance.GetComponent<IntegerLoopingPlayer>() 
                         ?? __instance.gameObject.AddComponent<IntegerLoopingPlayer>();
            relayPlayerField.SetValue(__instance, player);
        }

        var ctcGoField = AccessTools.Field(typeof(CTCPanelController), "ctcGameObject");
        if (ctcGoField != null && ctcGoField.GetValue(__instance) == null)
        {
            var parent = __instance.transform.parent != null ? __instance.transform.parent.gameObject : __instance.gameObject;
            ctcGoField.SetValue(__instance, parent);
        }

        var audioClipsField = AccessTools.Field(typeof(CTCPanelController), "codeButtonAudioClips");
        if (audioClipsField != null && audioClipsField.GetValue(__instance) == null)
        {
            audioClipsField.SetValue(__instance, new List<AudioClip>());
        }
    }
}
