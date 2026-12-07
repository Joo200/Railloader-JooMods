using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Model.Ops.Timetable;

namespace LimitationSolver.Patches;

[HarmonyPatch(typeof(TimetableExtensions), nameof(TimetableExtensions.GetIllogicalStations))]
[HarmonyPatchCategory("LimiationSolver")]
internal static class TimetableExtensionsPatch
{
    [HarmonyPrefix]
    private static bool Prefix(
        Timetable.Train train,
        List<TimetableBranch> branches,
        ref HashSet<string> __result)
    {
        __result = GetIllogicalStations(train, branches);
        return false;
    }

    public static HashSet<string> GetIllogicalStations(
        Timetable.Train train,
        List<TimetableBranch> branches)
    {
        var illogicalStations = new HashSet<string>();
        if (branches == null || branches.Count == 0 || train == null || train.Entries == null)
        {
            return illogicalStations;
        }

        var allStationCodes = new HashSet<string>();
        foreach (var branch in branches)
        {
            if (branch?.stations == null) continue;
            foreach (var station in branch.stations)
            {
                if (station != null && !string.IsNullOrEmpty(station.code))
                {
                    allStationCodes.Add(station.code);
                }
            }
        }

        var selectedStations = train.Entries
            .Select(e => e.Station)
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();

        if (selectedStations.Count == 0)
        {
            return illogicalStations;
        }

        // Build directed graph for train.Direction
        var adj = new Dictionary<string, HashSet<string>>();
        var inDegree = new Dictionary<string, int>();

        foreach (var code in allStationCodes)
        {
            adj[code] = new HashSet<string>();
            inDegree[code] = 0;
        }

        foreach (var branch in branches)
        {
            if (branch?.stations == null || branch.stations.Count < 2) continue;

            if (train.Direction == Timetable.Direction.West)
            {
                for (int i = 0; i < branch.stations.Count - 1; i++)
                {
                    var u = branch.stations[i]?.code;
                    var v = branch.stations[i + 1]?.code;
                    if (!string.IsNullOrEmpty(u) && !string.IsNullOrEmpty(v) && u != v)
                    {
                        if (adj.TryGetValue(u!, out var neighbors) && neighbors.Add(v!))
                        {
                            inDegree[v!] = inDegree.TryGetValue(v!, out var deg) ? deg + 1 : 1;
                        }
                    }
                }
            }
            else
            {
                for (int i = branch.stations.Count - 1; i > 0; i--)
                {
                    var u = branch.stations[i]?.code;
                    var v = branch.stations[i - 1]?.code;
                    if (!string.IsNullOrEmpty(u) && !string.IsNullOrEmpty(v) && u != v)
                    {
                        if (adj.TryGetValue(u!, out var neighbors) && neighbors.Add(v!))
                        {
                            inDegree[v!] = inDegree.TryGetValue(v!, out var deg) ? deg + 1 : 1;
                        }
                    }
                }
            }
        }

        // Find all maximal directed paths in the graph
        var allMaximalPaths = new List<List<string>>();
        var startNodes = allStationCodes.Where(c => (inDegree.TryGetValue(c, out var deg) ? deg : 0) == 0).ToList();
        if (startNodes.Count == 0)
        {
            startNodes = allStationCodes.ToList();
        }

        var visitedGlobally = new HashSet<string>();
        foreach (var start in startNodes)
        {
            var currentPath = new List<string> { start };
            var visitedInCurrentPath = new HashSet<string> { start };
            visitedGlobally.Add(start);
            DfsPaths(start, adj, currentPath, visitedInCurrentPath, allMaximalPaths, visitedGlobally);
        }

        foreach (var code in allStationCodes)
        {
            if (!visitedGlobally.Contains(code))
            {
                var currentPath = new List<string> { code };
                var visitedInCurrentPath = new HashSet<string> { code };
                visitedGlobally.Add(code);
                DfsPaths(code, adj, currentPath, visitedInCurrentPath, allMaximalPaths, visitedGlobally);
            }
        }

        // Filter paths that contain all selectedStations in order
        var activePaths = new List<List<string>>();
        foreach (var path in allMaximalPaths)
        {
            int lastIndex = -1;
            bool matches = true;
            foreach (var sel in selectedStations)
            {
                int idx = path.IndexOf(sel);
                if (idx == -1 || idx <= lastIndex)
                {
                    matches = false;
                    break;
                }
                lastIndex = idx;
            }

            if (matches)
            {
                activePaths.Add(path);
            }
        }

        if (activePaths.Count == 0)
        {
            // No valid path contains the selected stations in order
            foreach (var code in allStationCodes)
            {
                if (!selectedStations.Contains(code))
                {
                    illogicalStations.Add(code);
                }
            }
            return illogicalStations;
        }

        var logicalStations = new HashSet<string>();
        foreach (var path in activePaths)
        {
            foreach (var code in path)
            {
                logicalStations.Add(code);
            }
        }

        foreach (var code in allStationCodes)
        {
            if (!logicalStations.Contains(code))
            {
                illogicalStations.Add(code);
            }
        }

        return illogicalStations;
    }

    private static void DfsPaths(
        string current,
        Dictionary<string, HashSet<string>> adj,
        List<string> currentPath,
        HashSet<string> visitedInCurrentPath,
        List<List<string>> allPaths,
        HashSet<string> visitedGlobally)
    {
        bool hasNext = false;
        if (adj.TryGetValue(current, out var neighbors))
        {
            foreach (var neighbor in neighbors)
            {
                if (!visitedInCurrentPath.Contains(neighbor))
                {
                    hasNext = true;
                    visitedInCurrentPath.Add(neighbor);
                    visitedGlobally.Add(neighbor);
                    currentPath.Add(neighbor);

                    DfsPaths(neighbor, adj, currentPath, visitedInCurrentPath, allPaths, visitedGlobally);

                    currentPath.RemoveAt(currentPath.Count - 1);
                    visitedInCurrentPath.Remove(neighbor);
                }
            }
        }

        if (!hasNext)
        {
            allPaths.Add(new List<string>(currentPath));
        }
    }
}
