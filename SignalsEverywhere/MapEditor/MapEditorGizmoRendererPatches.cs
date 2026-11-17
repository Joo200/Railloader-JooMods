using System;
using System.Linq;
using System.Reflection;
using Game.MapEditor;
using HarmonyLib;
using Model.Ops.Data;
using Track;
using Track.Data;
using UnityEngine;

namespace SignalsEverywhere.MapEditor;

[HarmonyPatch(typeof(MapEditorGizmoRenderer), "DrawTrackSpans")]
public static class MapEditorGizmoRendererPatches
{
    private static readonly MethodInfo? _drawTrackSpanMethod = typeof(MapEditorGizmoRenderer)
        .GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
        .FirstOrDefault(m => m.Name == "DrawTrackSpan" && m.GetParameters().Length >= 5);

    private static readonly Color SelectedSpanColor = new Color(0.96f, 0.65f, 0.15f, 0.95f);
    private static readonly Color OtherBlockSpanColor = new Color(0.35f, 0.65f, 0.95f, 0.6f);

    [HarmonyPostfix]
    public static void Postfix(MapEditorGizmoRenderer __instance, Graph graph, Vector3 cameraPos)
    {
        if (_drawTrackSpanMethod == null || graph == null) return;

        var activeSpan = SignalsEditorManager.ActiveSelectedSpan;
        var data = SignalsEditorManager.Data;

        var parameters = _drawTrackSpanMethod.GetParameters();
        object noneEndpoint = parameters.Length > 5 ? Activator.CreateInstance(parameters[5].ParameterType)! : 0;

        // Draw other block spans faintly
        if (data?.Signals != null)
        {
            foreach (var section in data.Signals.Values)
            {
                if (section == null) continue;
                foreach (var module in section.Values)
                {
                    if (module?.Blocks == null) continue;
                    foreach (var block in module.Blocks.Values)
                    {
                        if (block?.Locations == null) continue;
                        foreach (var span in block.Locations)
                        {
                            if (span != null && span != activeSpan && (!string.IsNullOrEmpty(span.lower) || !string.IsNullOrEmpty(span.upper)))
                            {
                                InvokeDraw(__instance, graph, cameraPos, span, OtherBlockSpanColor, false, noneEndpoint);
                            }
                        }
                    }
                }
            }
        }

        // Draw active selected block span prominently with endpoints
        if (activeSpan != null && (!string.IsNullOrEmpty(activeSpan.lower) || !string.IsNullOrEmpty(activeSpan.upper)))
        {
            InvokeDraw(__instance, graph, cameraPos, activeSpan, SelectedSpanColor, true, noneEndpoint);
        }
    }

    private static void InvokeDraw(MapEditorGizmoRenderer instance, Graph graph, Vector3 cameraPos, TrackSpanDTO span, Color color, bool drawEndpointMarkers, object noneEndpoint)
    {
        var paramCount = _drawTrackSpanMethod!.GetParameters().Length;
        if (paramCount == 7)
        {
            _drawTrackSpanMethod.Invoke(instance, new object[] {
                graph,
                cameraPos,
                span,
                color,
                drawEndpointMarkers,
                noneEndpoint,
                noneEndpoint
            });
        }
        else if (paramCount == 5)
        {
            _drawTrackSpanMethod.Invoke(instance, new object[] {
                graph,
                cameraPos,
                span,
                color,
                drawEndpointMarkers
            });
        }
    }
}
