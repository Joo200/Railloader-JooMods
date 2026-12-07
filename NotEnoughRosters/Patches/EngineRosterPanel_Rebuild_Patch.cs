using System;
using System.Collections.Generic;
using System.Linq;
using Game.State;
using HarmonyLib;
using Model;
using Serilog;
using UI.EngineRoster;
using UI.LazyScrollList;
using UI.Windows;
using UnityEngine;

#nullable disable

namespace NotEnoughRosters.Patches;

[HarmonyPatch(typeof(EngineRosterPanel))]
[HarmonyPatch("Rebuild")]
[HarmonyPatchCategory("NotEnoughRosters")]
public class EngineRosterPanel_Rebuild_Patch
{
    private static bool Prefix(EngineRosterPanel __instance)
    {
        RebuildCustom(__instance);
        return false;
    }

    public static void RebuildCustom(EngineRosterPanel panel)
    {
        TrainController shared = TrainController.Shared;
        if (shared == null) return;

        var traverse = Traverse.Create(panel);
        var cachedFavoritesField = traverse.Field<HashSet<string>>("_cachedFavorites");
        var cachedFavorites = cachedFavoritesField.Value;

        if (cachedFavorites == null)
        {
            cachedFavorites = PlayerPropertiesManager.Shared.LocalProperties.FavoriteEngineIds;
            bool flag = false;
            foreach (string cachedFavorite in cachedFavorites.ToList())
            {
                if (!shared.TryGetCarForId(cachedFavorite, out Car _))
                {
                    flag = true;
                    cachedFavorites.Remove(cachedFavorite);
                }
            }
            cachedFavoritesField.Value = cachedFavorites;
            if (flag)
            {
                PlayerPropertiesManager.Shared.SetFavoriteEngineIds(cachedFavorites);
            }
        }

        Car selectedCar = shared.SelectedCar;
        var allLocomotives = shared.Cars
            .Where(c => c is BaseLocomotive && !c.IsInBardo)
            .Cast<BaseLocomotive>()
            .ToList();

        var rows = new List<object>();

        if (NotEnoughRosters.OverrideRoster)
        {
            var claimedLocos = new HashSet<BaseLocomotive>();
            var matchedLocos = new HashSet<BaseLocomotive>();
            var hiddenFilters = new List<KeyValuePair<string, LocomotiveFilter>>();
            var filters = NotEnoughRosters.Shared?.RosterFilters ?? new Dictionary<string, LocomotiveFilter>();

            foreach (var kvp in filters)
            {
                var filterName = kvp.Key;
                var filter = kvp.Value;

                if (filter.Hide)
                {
                    hiddenFilters.Add(kvp);
                    var matching = allLocomotives
                        .Where(loco => !claimedLocos.Contains(loco) && (filter.AllowDuplicates || !matchedLocos.Contains(loco)) && filter.Matches(loco))
                        .ToList();
                    foreach (var loco in matching)
                    {
                        matchedLocos.Add(loco);
                        if (!filter.AllowDuplicates)
                        {
                            claimedLocos.Add(loco);
                        }
                    }
                    continue;
                }

                var matchingVisible = allLocomotives
                    .Where(loco => !claimedLocos.Contains(loco) && (filter.AllowDuplicates || !matchedLocos.Contains(loco)) && filter.Matches(loco))
                    .OrderBy(e => !cachedFavorites.Contains(e.id) ? 1 : 0)
                    .ThenBy(e => e.SortName)
                    .ToList();

                if (matchingVisible.Count > 0)
                {
                    rows.Add(new FilterLabelRowData(filterName, filter));
                    foreach (var loco in matchingVisible)
                    {
                        matchedLocos.Add(loco);
                        if (!filter.AllowDuplicates)
                        {
                            claimedLocos.Add(loco);
                        }
                        rows.Add(new RosterRowData(loco, cachedFavorites.Contains(loco.id), (UnityEngine.Object)selectedCar == (UnityEngine.Object)loco, panel));
                    }
                }
            }

            var unmatched = allLocomotives
                .Where(loco => !matchedLocos.Contains(loco))
                .OrderBy(e => !cachedFavorites.Contains(e.id) ? 1 : 0)
                .ThenBy(e => e.SortName)
                .ToList();

            if (unmatched.Count > 0)
            {
                if (NotEnoughRosters.HideOther)
                {
                    hiddenFilters.Add(new KeyValuePair<string, LocomotiveFilter>("Other", null));
                }
                else
                {
                    rows.Add(new FilterLabelRowData("Other", isOther: true));
                    foreach (var loco in unmatched)
                    {
                        rows.Add(new RosterRowData(loco, cachedFavorites.Contains(loco.id), (UnityEngine.Object)selectedCar == (UnityEngine.Object)loco, panel));
                    }
                }
            }

            foreach (var kvp in hiddenFilters)
            {
                rows.Add(new FilterLabelRowData(kvp.Key, kvp.Value, isOther: kvp.Key == "Other" && kvp.Value == null));
            }
        }
        else
        {
            var defaultSorted = allLocomotives
                .OrderBy(e => !cachedFavorites.Contains(e.id) ? 1 : 0)
                .ThenBy(e => e.SortName)
                .ToList();

            foreach (var loco in defaultSorted)
            {
                rows.Add(new RosterRowData(loco, cachedFavorites.Contains(loco.id), (UnityEngine.Object)selectedCar == (UnityEngine.Object)loco, panel));
            }
        }

        rows.Add(new SelectFiltersRowData(panel));

        var lazyScrollList = traverse.Field<LazyScrollList>("lazyScrollList").Value;
        int rowDataHash = GetRowDataHash(rows);
        var lastHashField = traverse.Field<int>("_lastHash");
        var window = traverse.Field<Window>("_window").Value;
        var emptyStateRect = traverse.Field<RectTransform>("emptyStateRect").Value;

        if (rowDataHash != lastHashField.Value)
        {
            if (lazyScrollList != null)
            {
                lazyScrollList.SetData(rows);
            }

            if (window != null && !window.HasUserResized)
            {
                int favCount = rows.OfType<RosterRowData>().Count(r => r.IsFavorite);
                window.SetContentHeight(30 * Mathf.Clamp(Mathf.Max(favCount, Mathf.Min(rows.Count, 5)), 3, 10) + 4);
            }

            if (emptyStateRect != null)
            {
                emptyStateRect.gameObject.SetActive(allLocomotives.Count == 0);
            }

            lastHashField.Value = rowDataHash;
        }
        else
        {
            if (lazyScrollList != null)
            {
                foreach (ILazyScrollListCell visibleCell in lazyScrollList.VisibleCells)
                {
                    if (visibleCell is EngineRosterRow engineRosterRow)
                        engineRosterRow.Refresh();
                }
            }
        }
    }

    public static int GetRowDataHash(IEnumerable<object> data)
    {
        int rowDataHash = 19;
        foreach (object item in data)
        {
            if (item is RosterRowData rosterRowData)
                rowDataHash = rowDataHash * 31 + rosterRowData.GetHashCode();
            else if (item is FilterLabelRowData filterLabelRowData)
                rowDataHash = rowDataHash * 31 + filterLabelRowData.GetHashCode();
            else if (item != null)
                rowDataHash = rowDataHash * 31 + item.GetHashCode();
        }
        return rowDataHash;
    }
}
