using System;
using System.Collections.Generic;
using System.Linq;
using Game.MapEditor;
using SignalsEverywhere.Data;
using Track;
using Track.Data;
using UI.Builder;
using UI.Common;
using UnityEngine;

namespace SignalsEverywhere.MapEditor.Inspectors;

public static class SignalsCommonInspector
{
    public static void BuildCommonSignalFields(
        MapEditorWindow window,
        UIPanelBuilder builder,
        MapEditorInspectorContext context,
        SignalDTO signal,
        string currentId,
        Action<string> onRename)
    {
        builder.AddSection("Signal Settings", sec =>
        {
            DtoSignalsPanel.AddStackedField(sec, "Signal ID", null, row =>
            {
                row.AddInputField(currentId, onRename);
            });

            DtoSignalsPanel.AddStackedField(sec, "Model Type", null, row =>
            {
                row.AddInputField(signal.ModelType ?? "Vanilla", val =>
                {
                    signal.ModelType = val;
                    SignalsEditorManager.SaveData();
                });
            });

            string[] headConfigs = { "Single", "Double", "Triple" };
            int currentHeadIdx = Array.IndexOf(headConfigs, signal.HeadConfiguration ?? "Single");
            if (currentHeadIdx < 0) currentHeadIdx = 0;
            sec.AddDropdown(headConfigs.ToList(), currentHeadIdx, idx =>
            {
                signal.HeadConfiguration = headConfigs[idx];
                SignalsEditorManager.SaveData();
            });

            string[] directions = { "Left", "Right" };
            int currentDirIdx = Array.IndexOf(directions, signal.Direction ?? "Left");
            if (currentDirIdx < 0) currentDirIdx = 0;
            sec.AddDropdown(directions.ToList(), currentDirIdx, idx =>
            {
                signal.Direction = directions[idx];
                SignalsEditorManager.SaveData();
            });

            sec.AddToggle(() => signal.LeftSide, val =>
            {
                signal.LeftSide = val;
                SignalsEditorManager.SaveData();
            });

            DtoSignalsPanel.AddStackedField(sec, "Offset", null, row =>
            {
                row.AddInputField(signal.Offset.ToString(), val =>
                {
                    if (int.TryParse(val, out int o))
                    {
                        signal.Offset = o;
                        SignalsEditorManager.SaveData();
                    }
                });
            });

            sec.HStack(h =>
            {
                h.AddLabel("Location: " + (signal.Location != null ? signal.Location.locationString : "(none)"));
                bool isPicking = SignalsEditorManager.IsLocationPickerArmed;
                h.AddButtonCompact(isPicking ? "Picking... (Esc)" : "Pick Track", () =>
                {
                    if (isPicking)
                    {
                        SignalsEditorManager.Disarm();
                    }
                    else
                    {
                        SignalsEditorManager.ArmLocation(loc =>
                        {
                            signal.Location = new LocationDTO(loc);
                            SignalsEditorManager.SaveData();
                        });
                        Toast.Present("Click on track to set signal location. Right-click or Esc cancels.");
                    }
                    context.Rebuild();
                });
            });
        });
    }

    public static void BuildSignalDropdown(UIPanelBuilder row, string label, string? currentSignalId, Action<string?> onSelected)
    {
        var allSignals = SignalsEditorManager.GetAllSignalIds();
        var options = new List<string> { "(None)" };
        options.AddRange(allSignals);

        int currentIdx = 0;
        if (!string.IsNullOrEmpty(currentSignalId))
        {
            int found = allSignals.IndexOf(currentSignalId);
            if (found >= 0) currentIdx = found + 1;
            else
            {
                options.Add(currentSignalId);
                currentIdx = options.Count - 1;
            }
        }

        row.AddLabel(label).MinWidth(100f);
        row.AddDropdown(options, currentIdx, idx =>
        {
            if (idx == 0) onSelected(null);
            else onSelected(options[idx]);
        }).FlexibleWidth(1f);
    }

    public static void BuildBlockDropdown(UIPanelBuilder row, string label, string? currentBlockId, Action<string?> onSelected)
    {
        var allBlocks = SignalsEditorManager.GetAllBlockIds();
        var options = new List<string> { "(None)" };
        options.AddRange(allBlocks);

        int currentIdx = 0;
        if (!string.IsNullOrEmpty(currentBlockId))
        {
            int found = allBlocks.IndexOf(currentBlockId);
            if (found >= 0) currentIdx = found + 1;
            else
            {
                options.Add(currentBlockId);
                currentIdx = options.Count - 1;
            }
        }

        row.AddLabel(label).MinWidth(100f);
        row.AddDropdown(options, currentIdx, idx =>
        {
            if (idx == 0) onSelected(null);
            else onSelected(options[idx]);
        }).FlexibleWidth(1f);
    }

    public static void BuildSwitchDropdown(UIPanelBuilder row, string label, string? currentSwitchId, Action<string?> onSelected)
    {
        var allSwitches = SignalsEditorManager.GetAllSwitchIds();
        var options = new List<string> { "(None)" };
        options.AddRange(allSwitches);

        int currentIdx = 0;
        if (!string.IsNullOrEmpty(currentSwitchId))
        {
            int found = allSwitches.IndexOf(currentSwitchId);
            if (found >= 0) currentIdx = found + 1;
            else
            {
                options.Add(currentSwitchId);
                currentIdx = options.Count - 1;
            }
        }

        row.AddLabel(label).MinWidth(100f);
        row.AddDropdown(options, currentIdx, idx =>
        {
            if (idx == 0) onSelected(null);
            else onSelected(options[idx]);
        }).FlexibleWidth(1f);
    }

    public static void BuildInterlockingDropdown(UIPanelBuilder row, string label, string? currentItlName, Action<string?> onSelected)
    {
        var allItls = SignalsEditorManager.GetAllInterlockingNames();
        var options = new List<string> { "(None)" };
        options.AddRange(allItls);

        int currentIdx = 0;
        if (!string.IsNullOrEmpty(currentItlName))
        {
            int found = allItls.IndexOf(currentItlName);
            if (found >= 0) currentIdx = found + 1;
            else
            {
                options.Add(currentItlName);
                currentIdx = options.Count - 1;
            }
        }

        row.AddLabel(label).MinWidth(100f);
        row.AddDropdown(options, currentIdx, idx =>
        {
            if (idx == 0) onSelected(null);
            else onSelected(options[idx]);
        }).FlexibleWidth(1f);
    }

    public static void BuildChecklistField(
        UIPanelBuilder sec,
        string label,
        List<string> selectedItems,
        List<string> availableItems,
        Action onChanged,
        Action? onRebuild = null)
    {
        sec.HStack(h =>
        {
            h.AddLabel($"<b>{label}</b> ({selectedItems.Count} selected):");
            if (selectedItems.Count > 0)
            {
                h.AddButtonCompact("Clear", () =>
                {
                    selectedItems.Clear();
                    onChanged();
                    onRebuild?.Invoke();
                });
            }
        });

        // Add dropdown for available unselected items
        var unselected = availableItems.Where(it => !selectedItems.Contains(it)).ToList();
        if (unselected.Count > 0)
        {
            var dropdownOptions = new List<string> { $"+ Add {label}..." };
            dropdownOptions.AddRange(unselected);

            sec.HStack(row =>
            {
                row.AddDropdown(dropdownOptions, 0, idx =>
                {
                    if (idx > 0)
                    {
                        string chosen = unselected[idx - 1];
                        if (!selectedItems.Contains(chosen))
                        {
                            selectedItems.Add(chosen);
                            onChanged();
                            onRebuild?.Invoke();
                        }
                    }
                }).FlexibleWidth(1f);
            });
        }

        // Checklist of selected items with removal buttons
        for (int i = 0; i < selectedItems.Count; i++)
        {
            int idx = i;
            string item = selectedItems[idx];
            sec.HStack(row =>
            {
                row.AddLabel($"- {item}").MinWidth(160f);
                row.AddButtonCompact("Delete", () =>
                {
                    selectedItems.RemoveAt(idx);
                    onChanged();
                    onRebuild?.Invoke();
                });
            });
        }

        if (selectedItems.Count == 0 && unselected.Count == 0)
        {
            sec.AddLabel("<color=#888888><i>(No items available in map)</i></color>");
        }
    }

    public static List<string> ParseCommaSeparated(string input)
    {
        return input.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => !string.IsNullOrEmpty(s))
            .ToList();
    }

    public static List<int> ParseIntList(string input)
    {
        var list = new List<int>();
        var parts = input.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var p in parts)
        {
            if (int.TryParse(p.Trim(), out int val))
            {
                list.Add(val);
            }
        }
        return list;
    }
}
