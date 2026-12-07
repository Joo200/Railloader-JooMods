using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UI.EngineRoster;
using UI.LazyScrollList;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

#nullable disable

namespace NotEnoughRosters;

public class RosterScrollListManager
{
    private static readonly Dictionary<LazyScrollList, RosterScrollListManager> _managers = new();

    private readonly LazyScrollList _list;
    private readonly Queue<EngineRosterRow> _engineRowPool = new();
    private readonly Queue<FilterLabelCell> _filterLabelPool = new();
    private readonly Queue<SelectFiltersCell> _selectFiltersPool = new();

    public RosterScrollListManager(LazyScrollList list)
    {
        _list = list;
    }

    public static RosterScrollListManager GetManager(LazyScrollList list)
    {
        if (list == null) return null;
        if (!_managers.TryGetValue(list, out var manager))
        {
            manager = new RosterScrollListManager(list);
            _managers[list] = manager;
        }
        return manager;
    }

    public void SetData(List<object> data)
    {
        if (_list == null) return;

        var traverse = Traverse.Create(_list);
        var dataList = data != null ? data.ToList() : new List<object>();
        traverse.Field<List<object>>("_data").Value = dataList;

        var scrollRect = traverse.Field<ScrollRect>("_scrollRect").Value;
        float cellHeight = traverse.Field<float>("_cellHeight").Value;
        if (cellHeight <= 0f) cellHeight = 30f;

        if (scrollRect != null && scrollRect.content != null)
        {
            scrollRect.content.sizeDelta = new Vector2(scrollRect.content.sizeDelta.x, dataList.Count * cellHeight);
        }

        RefreshList();
    }

    public void RefreshList()
    {
        if (_list == null) return;

        var traverse = Traverse.Create(_list);
        var data = traverse.Field<List<object>>("_data").Value;
        var visibleCells = traverse.Field<List<ILazyScrollListCell>>("_visibleCells").Value;
        var scrollRect = traverse.Field<ScrollRect>("_scrollRect").Value;
        float cellHeight = traverse.Field<float>("_cellHeight").Value;
        if (cellHeight <= 0f) cellHeight = 30f;

        if (visibleCells == null || scrollRect == null || scrollRect.content == null) return;

        if (data == null || data.Count == 0)
        {
            foreach (var cell in visibleCells.ToList())
            {
                ReturnCell(cell);
            }
            visibleCells.Clear();
            return;
        }

        float contentY = Mathf.Max(0f, scrollRect.content.anchoredPosition.y);
        float viewportHeight = scrollRect.viewport != null ? scrollRect.viewport.rect.height : ((RectTransform)scrollRect.transform).rect.height;
        float width = scrollRect.content.rect.width > 0f ? scrollRect.content.rect.width : ((RectTransform)scrollRect.transform).rect.width;

        int minIndex = Mathf.Clamp(Mathf.FloorToInt(contentY / cellHeight) - 1, 0, data.Count - 1);
        int maxIndex = Mathf.Clamp(Mathf.CeilToInt((contentY + viewportHeight) / cellHeight) + 1, 0, data.Count - 1);

        for (int i = visibleCells.Count - 1; i >= 0; i--)
        {
            var cell = visibleCells[i];
            if (cell.ListIndex < minIndex || cell.ListIndex > maxIndex || cell.ListIndex >= data.Count || !IsCellMatchingType(cell, data[cell.ListIndex]))
            {
                ReturnCell(cell);
                visibleCells.RemoveAt(i);
            }
        }

        for (int i = minIndex; i <= maxIndex; i++)
        {
            var item = data[i];
            var existingCell = visibleCells.FirstOrDefault(c => c.ListIndex == i);

            if (existingCell != null)
            {
                existingCell.RectTransform.anchoredPosition = new Vector2(0f, -(i * cellHeight));
                if (width > 0f) existingCell.RectTransform.sizeDelta = new Vector2(width, cellHeight);
                existingCell.Configure(i, item);
            }
            else
            {
                var cell = GetCell(item, scrollRect.content);
                cell.RectTransform.gameObject.SetActive(true);
                cell.RectTransform.anchoredPosition = new Vector2(0f, -(i * cellHeight));
                if (width > 0f) cell.RectTransform.sizeDelta = new Vector2(width, cellHeight);
                cell.Configure(i, item);
                visibleCells.Add(cell);
            }
        }
    }

    private static bool IsCellMatchingType(ILazyScrollListCell cell, object item)
    {
        if (cell is EngineRosterRow && item is RosterRowData) return true;
        if (cell is FilterLabelCell && item is FilterLabelRowData) return true;
        if (cell is SelectFiltersCell && item is SelectFiltersRowData) return true;
        return false;
    }

    private ILazyScrollListCell GetCell(object item, RectTransform content)
    {
        if (item is RosterRowData)
        {
            if (_engineRowPool.Count > 0)
            {
                return _engineRowPool.Dequeue();
            }
            var go = Object.Instantiate(_list.cellPrefab, content);
            return go.GetComponent<EngineRosterRow>();
        }

        if (item is FilterLabelRowData)
        {
            if (_filterLabelPool.Count > 0)
            {
                return _filterLabelPool.Dequeue();
            }
            return FilterLabelCell.Create(content, _list.cellPrefab);
        }

        if (item is SelectFiltersRowData)
        {
            if (_selectFiltersPool.Count > 0)
            {
                return _selectFiltersPool.Dequeue();
            }
            return SelectFiltersCell.Create(content, _list.cellPrefab);
        }

        if (_engineRowPool.Count > 0)
        {
            return _engineRowPool.Dequeue();
        }
        var fallbackGo = Object.Instantiate(_list.cellPrefab, content);
        return fallbackGo.GetComponent<EngineRosterRow>();
    }

    private void ReturnCell(ILazyScrollListCell cell)
    {
        if (cell == null || cell.RectTransform == null || cell.RectTransform.gameObject == null) return;
        cell.RectTransform.gameObject.SetActive(false);

        if (cell is EngineRosterRow engineRow)
        {
            _engineRowPool.Enqueue(engineRow);
        }
        else if (cell is FilterLabelCell filterCell)
        {
            _filterLabelPool.Enqueue(filterCell);
        }
        else if (cell is SelectFiltersCell selectCell)
        {
            _selectFiltersPool.Enqueue(selectCell);
        }
    }
}
