using Railroader.Modding;

namespace SignalsEverywhere.Rr2026;

// Railroader 2026.1 loads SignalsEverywhere here (Info.json "assemblies"), in place of Railloader's plugin.
//
// The game reloads every mod when the mod set changes mid-session (the Mods menu, a save with another mod set, the map
// and car editors loading a pack): OnModUnload, then OnModLoad on a new entry point, in the same process, statics
// intact. SignalsEverywhere starts once and keeps its patches until the game restarts: taking patches off and putting
// them back mid-session can crash the game, above all in the map editor. A later load only reads the signal mods again
// (the mod set may have changed). One instance for the session: before, each load added another, and every one of them
// answered graph changes, so the signals were built once per load since the game started.
public sealed class ModEntryPoint : IModEntryPoint
{
    private static SignalsEverywhere? _mod;

    public void OnModLoad(IModContext context)
    {
        if (_mod == null)
        {
            _mod = new SignalsEverywhere(context.ModDirectory, context.CheckDependency);
            _mod.OnEnable();
            var updater = new UnityEngine.GameObject("SignalsEverywhere Map Feature Gates");
            UnityEngine.Object.DontDestroyOnLoad(updater);
            updater.AddComponent<MapFeatureGatesUpdater>();
        }
        else
        {
            _mod.ModSetChanged(context.CheckDependency);
        }
        string modsDirectory = System.IO.Path.GetFullPath(System.IO.Path.Combine(context.ModDirectory, ".."));
        MapFeatureGates.Load(modsDirectory, context.CheckDependency);
        Milestones.Load(modsDirectory, context.CheckDependency);
    }

    public void OnModUnload()
    {
    }
}
