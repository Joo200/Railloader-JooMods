using System.Reflection;
using HarmonyLib;
using Railroader.Modding;

namespace NotEnoughMadness;

public class NotEnoughMadnessMod : IModEntryPoint
{
    private Harmony? _harmony;

    public void OnModLoad(IModContext context)
    {
        _harmony = new Harmony("joo/notenoughmadness");
        _harmony.PatchAll(Assembly.GetExecutingAssembly());
    }

    public void OnModUnload()
    {
        _harmony?.UnpatchAll("joo/notenoughmadness");
        _harmony = null;
    }
}
