using System;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;

namespace Loadmaster
{
    /// <summary>In the aircraft selection: a silhouette with stations to click, named loadouts and views of the aircraft. In the game's cargo screen: drag each unit to its place, unless the mod Cargo Manager Plus is there for that.</summary>
    [BepInPlugin("local.loadmaster", "Loadmaster", "1.9.0")]
    [BepInProcess("NuclearOption.exe")]
    [BepInDependency(CargoManagerPlus, BepInDependency.DependencyFlags.SoftDependency)] // not needed; if it is there it starts first, so it can be seen here
    public class Plugin : BaseUnityPlugin
    {
        private const string CargoManagerPlus = "ragessler.cargomanagerplus";

        internal static ManualLogSource? Log;

        private void Awake()
        {
            Log = Logger;
            // each part on its own, and each all or nothing: without it the game's own screen stays as it is
            Half("camera", h => Views.Start(Config, h)); // before the stations: their panel has its buttons
            if (Chainloader.PluginInfos.TryGetValue(CargoManagerPlus, out PluginInfo other) && other.Instance != null)
                Log.LogInfo($"[Loadmaster] Cargo Manager Plus {other.Metadata.Version} found, cargo is left to it");
            else
                Half("cargo", h =>
                {
                    Layout.ApplyPatches(h);
                    CargoPanel.ApplyPatches(h);
                    Layout.Works = true;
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
