using System;
using System.IO;
using System.Linq;
using Model.Ops;
using Network;
using Newtonsoft.Json;
using Serilog;
using SignalsEverywhere.Signals;
using UI.Console;
using Object = UnityEngine.Object;

namespace SignalsEverywhere;

public class DebugCommand(SignalCreator signalCreator)
{
    public string Execute(string[] components)
    {
        if (!Multiplayer.IsHost)
        {
            return "Only host can do this";
        }

        if (components.Length < 3)
        {
            return "Usage: /signaldebug <dump> <signals|panel>";
        }

        if (components[1] == "dump" && components[2] == "signals")
        {
            return signalCreator.DumpData();
        }

        if (components[1] == "dump" && components[2] == "panel")
        {
            return DumpPanel(signalCreator);
        }

        return "Unknown command used. Usage: /signaldebug <dump> <signals|panel>";
    }

    public static string DumpPanel(SignalCreator signalCreator)
    {
        
        var dumped = SignalsEverywhere.Shared.PanelLayout;
        if (dumped == null)
            return "CTC Panel Layout is invalid. Unable to dump.";
            
        var path = Path.Combine(SignalsEverywhere.Shared.ModDirectory, "panel-dump.json");
        using (StreamWriter streamWriter = new StreamWriter(path))
        using (var jsonWriter = new JsonTextWriter(streamWriter) { Formatting = Formatting.Indented })
            signalCreator.Serializer.Serialize(jsonWriter, dumped);
        return "Successfully dumped panel to mod directory";
    }
}