using UI.EngineRoster;

#nullable disable

namespace NotEnoughRosters;

public class SelectFiltersRowData
{
    public EngineRosterPanel Parent { get; }

    public SelectFiltersRowData(EngineRosterPanel parent = null)
    {
        Parent = parent;
    }

    public override int GetHashCode()
    {
        return 142857;
    }

    public override bool Equals(object obj)
    {
        return obj is SelectFiltersRowData;
    }
}
