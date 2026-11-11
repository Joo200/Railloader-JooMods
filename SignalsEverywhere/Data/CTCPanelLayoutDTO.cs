using System.Collections.Generic;
using UnityEngine;

namespace SignalsEverywhere.Data;

public class CTCPanelLayoutDTO
{
    public Dictionary<string, PanelBranchDTO> Panel { get; set; } = new();
}

public class PanelBranchDTO
{
    public List<PanelSectionDTO> Sections { get; set; } = new();
}

public class PanelSectionDTO
{
    public string Name { get; set; } = "";
    public List<PanelItemDTO> Items { get; set; } = new();
}

public class PanelItemDTO
{
    public string Type { get; set; } = "";
    public string? Id { get; set; }
    public string? Label { get; set; }
    public Vector2 Position { get; set; }
    public Vector2 Size { get; set; }
    public float Rotation { get; set; }
    public string? Color { get; set; }
    public string? SignalType { get; set; }
    public List<string>? Blocks { get; set; }
    public List<string>? Signals { get; set; }
    public string? Switch { get; set; }
    public string? Interlocking { get; set; }
    public string? Action { get; set; }

    public InterlockControlDTO? Interlock { get; set; }
    public CrossoverControlDTO? Crossover { get; set; }

    // Helpers to match legacy logic
    public float X => Position.x;
    public int Y => (int)Position.y;
}

public class InterlockControlDTO
{
    public string Interlock { get; set; } = "";
    public List<string>? VanillaSwitchKnobIds { get; set; }
    public string? VanillaDirKnobId { get; set; }
    public List<int> KnobOrder { get; set; } = new();
    public List<string> SwitchLabels { get; set; } = new();
    public string? SignalLabel { get; set; } = "";

    public string SwitchKnobId(int num) => VanillaSwitchKnobIds?.Count > num ? VanillaSwitchKnobIds[num] : $"{Interlock}-{num}";
    public string DirKnobId() => VanillaDirKnobId ?? $"{Interlock}-D";
}

public class CrossoverControlDTO
{
    public string Crossover { get; set; } = "";
    public List<int> SwitchKnobOrder { get; set; } = new();
    public List<int> SignalKnobOrder { get; set; } = new();
    public List<string> SwitchLabels { get; set; } = new();
    public List<string> SignalLabels { get; set; } = new();

    public string SwitchKnobId(int num) => $"{Crossover}-{num}";
    public string SignalKnobId(string groupId) => $"{Crossover}-{groupId}";
}
