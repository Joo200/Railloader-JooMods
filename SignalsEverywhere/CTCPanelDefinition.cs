using System.Collections.Generic;
using Model.Definition;
using Model.Definition.Data;
using Model.Definition.Validation;
using Newtonsoft.Json;

namespace SignalsEverywhere;

public class CTCPanelDefinition : ObjectDefinition
{
    public override string Kind => "CTCPanel";
    
    public AssetReference PanelData { get; set; }
    
    public List<string> MapSets { get; set; } = new();

    [JsonConstructor]
    public CTCPanelDefinition()
    {
        this.PanelData = new AssetReference(".", "CTCPanel.json");
    }

    public override void Validate(IValidationReporter reporter)
    {
        base.Validate(reporter);
        
        if (this.PanelData == null || this.PanelData.IsEmpty)
            reporter.Error("panelData", "CTC Panel definition requires a panelData reference (e.g. \"./CTCPanel.json\").");
    }
}
