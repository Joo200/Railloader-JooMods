using System;
using System.Collections.Generic;
using Audio;
using Game.AccessControl;
using HarmonyLib;
using KeyValue.Runtime;
using RollingStock.Controls;
using Serilog;
using Track.Signals;
using UnityEngine;

namespace SignalsEverywhere.Signals;

public static class CTCPanelControllerFactory
{
    private static readonly Serilog.ILogger Logger = Log.ForContext(typeof(CTCPanelControllerFactory));

    public static CTCPanelController? GetOrCreate()
    {
        CTCPanelController? instance = CTCPanelController.Shared 
                                      ?? UnityEngine.Object.FindAnyObjectByType<CTCPanelController>(FindObjectsInactive.Include);
        if (instance != null)
        {
            EnsureEnabledWithProperties(instance);
            return instance;
        }

        Logger.Information("No CTCPanelController found in scene. Creating CTC hierarchy and controller.");

        // 1. Root CTC GameObject
        GameObject? ctcRoot = null;
        var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (activeScene.isLoaded)
        {
            foreach (var root in activeScene.GetRootGameObjects())
            {
                if (root.name == "CTC")
                {
                    ctcRoot = root;
                    break;
                }
            }
        }
        if (ctcRoot == null)
        {
            ctcRoot = GameObject.Find("CTC");
        }
        if (ctcRoot == null)
        {
            ctcRoot = new GameObject("CTC");
        }
        ctcRoot.SetActive(false);

        // 2. KeyValueObject
        var kvo = ctcRoot.GetComponent<KeyValueObject>();
        if (kvo == null)
        {
            kvo = ctcRoot.AddComponent<KeyValueObject>();
        }

        // 3. GlobalKeyValueObject
        var gkvo = ctcRoot.GetComponent<GlobalKeyValueObject>();
        if (gkvo == null)
        {
            gkvo = ctcRoot.AddComponent<GlobalKeyValueObject>();
        }
        gkvo.globalObjectId = "ctc";
        AccessTools.Field(typeof(GlobalKeyValueObject), "authorizationRequirement")
            ?.SetValue(gkvo, AuthorizationRequirement.MinimumLevelCrew);

        // 4. SignalStorage
        var storage = ctcRoot.GetComponent<SignalStorage>();
        if (storage == null)
        {
            storage = ctcRoot.AddComponent<SignalStorage>();
        }

        // 5. CTCSwitchMonitor
        var switchMonitor = ctcRoot.GetComponent<CTCSwitchMonitor>();
        if (switchMonitor == null)
        {
            switchMonitor = ctcRoot.AddComponent<CTCSwitchMonitor>();
        }

        // 6. Child CTC Panel Controller GameObject
        Transform? controllerTrans = ctcRoot.transform.Find("CTC Panel Controller");
        GameObject controllerGo;
        if (controllerTrans != null)
        {
            controllerGo = controllerTrans.gameObject;
        }
        else
        {
            controllerGo = new GameObject("CTC Panel Controller");
            controllerGo.transform.SetParent(ctcRoot.transform, false);
        }
        controllerGo.SetActive(false);

        // 7. IntegerLoopingPlayer
        var relayPlayer = controllerGo.GetComponent<IntegerLoopingPlayer>();
        if (relayPlayer == null)
        {
            relayPlayer = controllerGo.AddComponent<IntegerLoopingPlayer>();
        }

        // 8. CTCPanelController
        instance = controllerGo.GetComponent<CTCPanelController>();
        if (instance == null)
        {
            instance = controllerGo.AddComponent<CTCPanelController>();
        }

        // Ensure fields are wired up
        var ctcGoField = AccessTools.Field(typeof(CTCPanelController), "ctcGameObject");
        ctcGoField?.SetValue(instance, ctcRoot);

        var relayPlayerField = AccessTools.Field(typeof(CTCPanelController), "relayPlayer");
        relayPlayerField?.SetValue(instance, relayPlayer);

        var audioClipsField = AccessTools.Field(typeof(CTCPanelController), "codeButtonAudioClips");
        if (audioClipsField?.GetValue(instance) == null)
        {
            audioClipsField?.SetValue(instance, new List<AudioClip>());
        }

        // Activate GameObjects
        if (!ctcRoot.activeSelf)
            ctcRoot.SetActive(true);
        if (!controllerGo.activeSelf)
            controllerGo.SetActive(true);

        // Ensure OnEnableWithProperties is executed
        EnsureEnabledWithProperties(instance);

        if (switchMonitor != null)
        {
            try
            {
                var smOnEnableWithProperties = AccessTools.Method(typeof(CTCSwitchMonitor), "OnEnableWithProperties");
                smOnEnableWithProperties?.Invoke(switchMonitor, null);
            }
            catch (Exception ex)
            {
                Logger.Warning(ex, "Error invoking CTCSwitchMonitor.OnEnableWithProperties");
            }
        }

        Logger.Information("Successfully created and initialized CTCPanelController.");
        return instance;
    }

    private static void EnsureEnabledWithProperties(CTCPanelController instance)
    {
        try
        {
            var observersField = AccessTools.Field(typeof(CTCPanelController), "_observers");
            if (observersField != null)
            {
                var observers = observersField.GetValue(instance) as System.Collections.ICollection;
                if (observers != null && observers.Count > 0)
                {
                    // Already initialized with properties
                    return;
                }
            }

            var method = AccessTools.Method(typeof(CTCPanelController), "OnEnableWithProperties");
            if (method != null)
            {
                method.Invoke(instance, null);
                Logger.Information("Invoked CTCPanelController.OnEnableWithProperties");
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to invoke CTCPanelController.OnEnableWithProperties");
        }
    }
}
