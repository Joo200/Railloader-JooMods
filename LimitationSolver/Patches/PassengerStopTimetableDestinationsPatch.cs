using System.Collections.Generic;
using Game;
using HarmonyLib;
using Model.Ops;
using Model.Ops.Timetable;
using UnityEngine;

namespace LimitationSolver.Patches;

[HarmonyPatch(typeof(PassengerStopTimetableLogic), nameof(PassengerStopTimetableLogic.GetTimetableDestinations))]
[HarmonyPatchCategory("LimiationSolver")]
internal static class PassengerStopTimetableDestinationsPatch
{
    [HarmonyPrefix]
    private static bool Prefix(
        Timetable timetable,
        GameDateTime now,
        string timetableCode,
        PassengerStopTimetableLogic.GetTimetableDestinationsConfig config,
        ref float maxWaitingCoefficient,
        ref float growthChance,
        ref List<string> __result)
    {
        __result = new List<string>();
        maxWaitingCoefficient = 0f;
        growthChance = 0f;

        foreach (var train in timetable.Trains.Values)
        {
            if (train.TrainType != Timetable.TrainType.Passenger ||
                !train.TryGetTimetableEntry(timetableCode, out _, out var index) ||
                index == train.Entries.Count - 1)
                continue;

            var arrival = train.GetGameDateTime(TimetableTimeType.Arrival, index, now);
            var departure = train.GetGameDateTimeDeparture(index, now);
            if (now > departure.AddingHours(12f))
            {
                arrival = arrival.AddingHours(24f);
                departure = departure.AddingHours(24f);
            }
            if (arrival == departure) arrival = arrival.AddingSeconds(-config.MinimumStopDuration);

            if (arrival.AddingHours(-1f) < now && now < departure)
            {
                var time = Mathf.InverseLerp(3600f, 0f, (float)(departure - now));
                maxWaitingCoefficient = Mathf.Max(maxWaitingCoefficient, config.DepartureImmediacyToCoefficient.Evaluate(time));
                growthChance = Mathf.Max(growthChance, config.DepartureImmediacyGrowthChance.Evaluate(time));
                var multiplier = Mathf.RoundToInt(config.DepartureImmediacyToMultiplier.Evaluate(time));
                var deadline = departure.AddingHours(4f);
                var pending = new Queue<(Timetable.Train train, int index)>();
                var visited = new HashSet<(Timetable.Train train, int index)>();
                var destinations = new HashSet<string>();
                pending.Enqueue((train, index + 1));
                visited.Add((train, index + 1));

                while (pending.Count > 0)
                {
                    var (currentTrain, startIndex) = pending.Dequeue();
                    for (var i = startIndex; i < currentTrain.Entries.Count; i++)
                    {
                        var station = currentTrain.Entries[i].Station;
                        var stationArrival = currentTrain.GetGameDateTime(TimetableTimeType.Arrival, i, now);
                        if (stationArrival > deadline) break;

                        if (station != timetableCode && destinations.Add(station))
                        {
                            for (var n = 0; n < multiplier; n++) __result.Add(station);
                        }
                        if (station == timetableCode) continue;

                        foreach (var otherTrain in timetable.Trains.Values)
                        {
                            if (ReferenceEquals(otherTrain, currentTrain) || otherTrain.TrainType != Timetable.TrainType.Passenger)
                                continue;

                            for (var j = 0; j < otherTrain.Entries.Count - 1; j++)
                            {
                                if (otherTrain.Entries[j].Station != station ||
                                    otherTrain.GetGameDateTimeDeparture(j, now) <= stationArrival ||
                                    !visited.Add((otherTrain, j + 1)))
                                    continue;

                                pending.Enqueue((otherTrain, j + 1));
                            }
                        }
                    }
                }
            }
            else if (departure <= now && now < departure.AddingHours(2f))
            {
                var time = Mathf.InverseLerp(0f, 7200f, (float)(now - departure));
                maxWaitingCoefficient = Mathf.Max(maxWaitingCoefficient, config.DeparturePastToCoefficient.Evaluate(time));
            }
        }

        return false;
    }
}