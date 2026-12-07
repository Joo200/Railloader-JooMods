using System.Collections.Generic;

#nullable disable

namespace NotEnoughRosters;

public class FilterLabelRowData
{
    public string Title { get; }
    public LocomotiveFilter Filter { get; }
    public bool IsOther { get; }

    public bool IsHidden => Filter != null ? Filter.Hide : (IsOther && NotEnoughRosters.HideOther);
    public bool CanHide => Filter != null || IsOther;

    public FilterLabelRowData(string title, LocomotiveFilter filter = null, bool isOther = false)
    {
        Title = title;
        Filter = filter;
        IsOther = isOther;
    }

    public void ToggleHide()
    {
        if (Filter != null)
        {
            Filter.Hide = !Filter.Hide;
        }
        else if (IsOther)
        {
            NotEnoughRosters.HideOther = !NotEnoughRosters.HideOther;
        }
    }

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = Title != null ? Title.GetHashCode() : 0;
            hash = hash * 31 + IsHidden.GetHashCode();
            if (Filter != null)
            {
                hash = hash * 31 + Filter.ShowMu.GetHashCode();
                hash = hash * 31 + Filter.SkipMu.GetHashCode();
                hash = hash * 31 + Filter.IsPassenger.GetHashCode();
                hash = hash * 31 + Filter.AllowDuplicates.GetHashCode();
                if (Filter.Names != null)
                {
                    foreach (var name in Filter.Names)
                        hash = hash * 31 + (name != null ? name.GetHashCode() : 0);
                }
                if (Filter.Crews != null)
                {
                    foreach (var crew in Filter.Crews)
                        hash = hash * 31 + (crew != null ? crew.GetHashCode() : 0);
                }
            }
            return hash;
        }
    }

    public override bool Equals(object obj)
    {
        return obj is FilterLabelRowData other && Title == other.Title && IsHidden == other.IsHidden;
    }
}
