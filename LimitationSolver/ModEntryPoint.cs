using System.Reflection;
using HarmonyLib;
using Railroader.Modding;

namespace LimitationSolver;

public sealed class ModEntryPoint : IModEntryPoint
{
    private const string HarmonyId = "joo/limitation-solver";
    private Harmony? _harmony;

    public void OnModLoad(IModContext context)
    {
        context.Log.Info("Loading LimitationSolver");
        _harmony = new Harmony(HarmonyId);
        _harmony.PatchCategory("LimiationSolver");
    }

    public void OnModUnload()
    {
        _harmony?.UnpatchCategory("LimiationSolver");
        _harmony = null;
    }
}
