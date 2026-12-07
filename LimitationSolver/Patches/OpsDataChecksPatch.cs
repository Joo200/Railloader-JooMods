using System.Collections.Generic;
using HarmonyLib;
using Model.Ops;
using Model.Ops.Data;

namespace LimitationSolver.Patches;

[HarmonyPatch(typeof(OpsDataChecks), "CheckLines")]
[HarmonyPatchCategory("LimiationSolver")]
internal static class OpsDataChecksPatch
{
    [HarmonyPostfix]
    private static void Postfix(OpsDTO ops, List<OpsDataIssue> issues)
    {
        if (issues == null)
            return;

        issues.RemoveAll(issue => issue.DeduplicationKey.StartsWith("ops-check-branch-join") || issue.DeduplicationKey.StartsWith("ops-check-shared-junction"));
    }
}
