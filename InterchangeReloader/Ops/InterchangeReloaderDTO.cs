using System.Collections.Generic;
using Model.Ops.Data;

namespace InterchangeReloader.Ops;

public class InterchangeReloaderDTO : IndustryComponentDTO
{
    public override string kind => "InterchangeReloader";
    public List<string> loads { get; set; } = new();
    public int maxCars { get; set; } = 12;
    public float minCarTime { get; set; } = 2.0f;
    public float maxCarTime { get; set; } = 6.0f;
}
