using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Model.Ops.Timetable;

namespace LimitationSolver.Patches;

[HarmonyPatch(typeof(TimetableController), nameof(TimetableController.GetAllStations))]
[HarmonyPatchCategory("LimiationSolver")]
internal static class TimetableControllerPatch
{
    [HarmonyPrefix]
    internal static bool Prefix(
        TimetableController __instance,
        ref IReadOnlyList<TimetableStation> __result,
        TimetableBranch branch,
        bool includeDisabled,
        bool includeDuplicates)
    {
        if (branch != null)
        {
            __result = branch.stations
                .Where(st => includeDisabled || st.IsEnabled)
                .Where(ts => includeDuplicates || !ts.IsBranchJunctionDuplicate)
                .Distinct()
                .ToList();
            return false;
        }

        var branches = __instance.branches;
        if (branches == null || branches.Count == 0)
        {
            __result = new List<TimetableStation>();
            return false;
        }

        var mainBranch = branches.FirstOrDefault(b => b.name == "Main") ?? branches.FirstOrDefault();
        if (mainBranch == null)
        {
            var list = branches.SelectMany(br => br.stations)
                .Where(st => includeDisabled || st.IsEnabled)
                .Where(ts => includeDuplicates || !ts.IsBranchJunctionDuplicate)
                .Distinct()
                .ToList();
            __result = list;
            return false;
        }

        var resultList = new List<TimetableStation>();
        var visitedBranches = new HashSet<string>();

        void ProcessBranch(TimetableBranch currentBranch, int depth = 0)
        {
            if (currentBranch == null || visitedBranches.Contains(currentBranch.name) || depth > 10) return;
            visitedBranches.Add(currentBranch.name);

            ProcessStations(currentBranch.stations, depth);
        }

        void ProcessStations(List<TimetableStation> stationsToProcess, int depth)
        {
            if (depth > 10) return;

            foreach (var station in stationsToProcess)
            {
                if (station.junctionType == TimetableStation.JunctionType.JunctionStation)
                {
                    // Find branches that have a JunctionDuplicate of this station
                    var subBranches = branches
                        .Where(b => !visitedBranches.Contains(b.name) &&
                                    b.stations.Any(s => s.code == station.code && s.junctionType == TimetableStation.JunctionType.JunctionDuplicate))
                        .ToList();

                    foreach (var subBranch in subBranches)
                    {
                        var duplicateIndex = subBranch.stations.FindIndex(s => s.code == station.code && s.junctionType == TimetableStation.JunctionType.JunctionDuplicate);
                        var beforeStations = subBranch.stations.Take(duplicateIndex).ToList();
                        if (beforeStations.Count > 0)
                        {
                            visitedBranches.Add(subBranch.name);
                            ProcessStations(beforeStations, depth + 1);
                        }
                    }

                    // The JunctionStation itself
                    AddStation(station);

                    foreach (var subBranch in subBranches)
                    {
                        visitedBranches.Add(subBranch.name);
                        var duplicateIndex = subBranch.stations.FindIndex(s => s.code == station.code && s.junctionType == TimetableStation.JunctionType.JunctionDuplicate);
                        var afterStations = subBranch.stations.Skip(duplicateIndex + 1).ToList();
                        ProcessStations(afterStations, depth + 1);
                    }
                }
                else
                {
                    AddStation(station);
                }
            }
        }

        void AddStation(TimetableStation station)
        {
            if (!includeDisabled && !station.IsEnabled) return;
            if (!includeDuplicates && station.IsBranchJunctionDuplicate) return;
            if (resultList.Any(s => s.code == station.code)) return;

            resultList.Add(station);
        }

        ProcessBranch(mainBranch);

        // Process any remaining branches that were not connected to main branch
        foreach (var branchItem in branches)
        {
            if (!visitedBranches.Contains(branchItem.name))
            {
                ProcessBranch(branchItem, 0);
            }
        }

        __result = resultList.Distinct().ToList();
        return false;
    }
}
