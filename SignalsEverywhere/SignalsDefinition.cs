using System;
using System.Collections.Generic;
using Model.Definition;
using Model.Definition.Data;
using Model.Definition.Validation;
using Newtonsoft.Json;

namespace SignalsEverywhere;

public class SignalsDefinition : ObjectDefinition
{
    public override string Kind => "Signals";
    
    public AssetReference SignalsData { get; set; }
    
    public List<string> MapSets { get; set; } = new();

    [JsonConstructor]
    public SignalsDefinition()
    {
        this.SignalsData = new AssetReference(".", "Signals.json");
    }

    public override void Validate(IValidationReporter reporter)
    {
        base.Validate(reporter);
        
        if (this.SignalsData == null || this.SignalsData.IsEmpty)
            reporter.Error("signalsData", "Signals definition requires a signalsData reference (e.g. \"./Signals.json\").");
    }
}
