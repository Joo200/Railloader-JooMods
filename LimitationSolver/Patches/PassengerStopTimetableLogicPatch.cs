using System.Collections.Generic;
using Game;
using HarmonyLib;
using Model.Ops;
using Model.Ops.Timetable;

namespace LimitationSolver.Patches;

[HarmonyPatch(typeof(PassengerStopTimetableLogic), nameof(PassengerStopTimetableLogic.GetDestinationsForTimetableTrain),
    new[] { typeof(Timetable), typeof(Timetable.Train), typeof(string), typeof(GameDateTime) })]
[HarmonyPatchCategory("LimiationSolver")]
internal static class PassengerStopTimetableLogicPatch
{
    [HarmonyPrefix]
    private static bool Prefix(
        Timetable timetable,
        Timetable.Train train,
        string? currentStationCode,
        GameDateTime now,
        ref HashSet<string>? __result)
    {
        if (train.TrainType != Timetable.TrainType.Passenger)
        {
            __result = null;
            return false;
        }

        var startIndex = -1;
        for (var i = 0; i < train.Entries.Count; i++)
        {
            if (train.Entries[i].Station == currentStationCode ||
                now < train.GetGameDateTime(TimetableTimeType.Departure, i, now))
            {
                startIndex = i;
                break;
            }
        }

        __result = new HashSet<string>();
        if (startIndex < 0) return false;

        var pending = new Queue<(Timetable.Train train, int index)>();
        var visited = new HashSet<(Timetable.Train train, int index)>();
        pending.Enqueue((train, startIndex));
        visited.Add((train, startIndex));

        while (pending.Count > 0)
        {
            var (currentTrain, index) = pending.Dequeue();
            for (var i = index; i < currentTrain.Entries.Count; i++)
            {
                var station = currentTrain.Entries[i].Station;
                __result.Add(station);
                if (station == currentStationCode) continue;

                var arrival = currentTrain.GetGameDateTime(TimetableTimeType.Arrival, i, now);
                foreach (var otherTrain in timetable.Trains.Values)
                {
                    if (ReferenceEquals(otherTrain, currentTrain) || otherTrain.TrainType != Timetable.TrainType.Passenger)
                        continue;

                    for (var j = 0; j < otherTrain.Entries.Count - 1; j++)
                    {
                        if (otherTrain.Entries[j].Station != station ||
                            otherTrain.GetGameDateTimeDeparture(j, now) <= arrival ||
                            !visited.Add((otherTrain, j + 1)))
                            continue;

                        pending.Enqueue((otherTrain, j + 1));
                    }
                }
            }
        }

        if (currentStationCode != null) __result.Remove(currentStationCode);
        return false;
    }
}