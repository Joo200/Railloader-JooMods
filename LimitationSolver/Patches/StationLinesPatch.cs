using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Model.Ops;
using Model.Ops.Data;
using Model.Ops.Timetable;

namespace LimitationSolver.Patches;

[HarmonyPatch(typeof(StationLines), nameof(StationLines.TimetableBranches))]
[HarmonyPatchCategory("LimiationSolver")]
internal static class StationLinesPatch
{
    [HarmonyPrefix]
    private static bool Prefix(
        IReadOnlyDictionary<string, StationDTO> stations,
        IReadOnlyDictionary<string, LineDTO> lines,
        Func<string, bool> isStop,
        ref List<TimetableBranch> __result)
    {
        var orderedLines = StationLines.InOrder(lines);
        var built = new List<(LineDTO line, List<(string stationKey, TimetableStation row)> rows)>();

        foreach (var pair in orderedLines)
        {
            var rows = new List<(string stationKey, TimetableStation row)>();
            foreach (var entry in StationLines.Entries(pair.line))
            {
                if (entry.station != null && stations.TryGetValue(entry.station, out var stationDto) && stationDto != null && StationCodes.IsValid(stationDto.code))
                {
                    rows.Add((entry.station, new TimetableStation
                    {
                        code = stationDto.code,
                        name = stationDto.name,
                        passengerStopId = isStop(entry.station) ? entry.station : null,
                        traverseTimeToNext = entry.traverseTimeToNext,
                        junctionType = TimetableStation.JunctionType.None
                    }));
                }
            }
            built.Add((pair.line, rows));
        }

        ResolveJunctions(stations, built);

        __result = built.Select(b => new TimetableBranch
        {
            name = b.line.name,
            stations = b.rows.Select(r => r.row).ToList()
        }).ToList();

        return false;
    }

    private static void ResolveJunctions(
        IReadOnlyDictionary<string, StationDTO> stations,
        List<(LineDTO line, List<(string stationKey, TimetableStation row)> rows)> built)
    {
        if (built.Count == 0) return;

        for (int i = 1; i < built.Count; i++)
        {
            var current = built[i];
            if (current.rows.Count == 0) continue;

            for (int j = 0; j < built.Count; j++)
            {
                if (i == j) continue;
                var parent = built[j];
                if (parent.rows.Count == 0) continue;

                if (StationLines.TryFindJunction(stations, parent.line, current.line, out var junctionKey, out var atStart))
                {
                    int currentIndex = atStart ? 0 : current.rows.Count - 1;
                    if (current.rows[currentIndex].stationKey == junctionKey)
                    {
                        current.rows[currentIndex].row.junctionType = TimetableStation.JunctionType.JunctionDuplicate;

                        var parentMatch = parent.rows.FirstOrDefault(r => r.stationKey == junctionKey);
                        if (parentMatch.row != null)
                        {
                            parentMatch.row.junctionType = TimetableStation.JunctionType.JunctionStation;
                        }
                        break;
                    }
                }
            }
        }
    }
}
