using System.Reflection;
using HarmonyLib;
using Railroader.Modding;

namespace InterchangeReloader;

public class InterchangeReloaderMod : IModEntryPoint
{
    private Harmony? _harmony;

    public void OnModLoad(IModContext context)
    {
        context.Log.Info("Loading InterchangeReloader");
        _harmony = new Harmony("joo/interchange-reloader");
        _harmony.PatchAll(Assembly.GetExecutingAssembly());
    }

    public void OnModUnload()
    {
        _harmony?.UnpatchAll("joo/interchange-reloader");
        _harmony = null;
    }
}
