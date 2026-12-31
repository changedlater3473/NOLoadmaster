using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace Loadmaster
{
    /// <summary>In the game's cargo screen: drag each unit to its place (single player only). In the aircraft selection: a silhouette with stations to click, and named loadouts.</summary>
    [BepInPlugin("local.loadmaster", "Loadmaster", "1.8.0")]
    [BepInProcess("NuclearOption.exe")]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource? Log;

        private void Awake()
        {
            Log = Logger;
            // each half on its own, and each all or nothing: without it the game's own screen stays as it is
            Half("cargo", h =>
            {
                Layout.ApplyPatches(h);
                CargoPanel.ApplyPatches(h);
            });
            Half("stations", h => Stations.Start(Config, h));
            Half("updates", _ => Updater.Start(Config, Info.Metadata.Version, Info.Location));
        }

        private static void Half(string name, Action<Harmony> start)
        {
            var h = new Harmony("local.loadmaster." + name);
            try
            {
                start(h);
                Log?.LogInfo($"[Loadmaster] {name} ready");
            }
            catch (Exception e)
            {
                h.UnpatchSelf();
                Log?.LogError($"[Loadmaster] {name} off, the game has changed: {e}");
            }
        }
    }
}
