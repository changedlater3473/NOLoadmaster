using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using NuclearOption.MissionEditorScripts;
using NuclearOption.SavedMission;
using TMPro;
using UnityEngine;

namespace Loadmaster
{
    /// <summary>
    /// What the station panel does with the game's loadout screen. Everything goes through the game's own menus, so only
    /// what the game offers here can be chosen, and its price, supply and rules stay as they are.
    /// </summary>
    internal static class Stations
    {
        internal static readonly AccessTools.FieldRef<LoadoutSelector, Aircraft> Plane = AccessTools.FieldRefAccess<LoadoutSelector, Aircraft>("aircraft");
        internal static readonly AccessTools.FieldRef<LoadoutSelector, Transform> GameRow = AccessTools.FieldRefAccess<LoadoutSelector, Transform>("backgroundTransform");
        internal static readonly AccessTools.FieldRef<LoadoutSelector, List<WeaponSelector>> Selectors = AccessTools.FieldRefAccess<LoadoutSelector, List<WeaponSelector>>("weaponSelectors");
        internal static readonly AccessTools.FieldRef<WeaponSelector, HardpointSet> Set = AccessTools.FieldRefAccess<WeaponSelector, HardpointSet>("hardpointSet");
        internal static readonly AccessTools.FieldRef<WeaponSelector, TMP_Dropdown> Menu = AccessTools.FieldRefAccess<WeaponSelector, TMP_Dropdown>("dropdown");
        private static readonly AccessTools.FieldRef<WeaponSelector, TMP_Text> Label = AccessTools.FieldRefAccess<WeaponSelector, TMP_Text>("hardpointName");
        private static readonly System.Reflection.FieldInfo Options = AccessTools.Field(typeof(WeaponSelector), "dropdownOptions") ?? throw new MissingFieldException("dropdownOptions");

        internal static ConfigFile Config = null!;
        internal static ConfigEntry<float> Left = null!, Bottom = null!;
        internal static ConfigEntry<bool> Open = null!, HideRow = null!;
        internal static LoadoutFile File = null!;
        private static StationPanel? _panel;

        /// <summary>False once a silhouette has failed: then other mods' loadout views are left alone.</summary>
        internal static bool Works { get; private set; }

        internal static void Start(ConfigFile config, Harmony h)
        {
            Config = config;
            Left = config.Bind("Silhouette", "Left", -1f, "Left edge, as a part of the screen. Drag the panel to change it; -1: in the middle.");
            Bottom = config.Bind("Silhouette", "Bottom", -1f, "Bottom edge, as a part of the screen; -1: in the middle.");
            Open = config.Bind("Silhouette", "Open", true, "Whether the panel is unfolded.");
            HideRow = config.Bind("Silhouette", "Hide game lists", true, "While the panel is unfolded, the game's own row of weapon lists at the bottom is hidden; the description stays. false: always show it.");
            File = new LoadoutFile(Path.Combine(Paths.ConfigPath, "Loadmaster.loadouts.txt"));
            if (File.Unread > 0) Plugin.Log?.LogWarning($"[Loadmaster] {File.Unread} lines of the loadout file not understood, kept as they are");
            UiPlus.Start(config, h);
            ApplyPatches(h);
            Works = true;
        }

        internal static void ApplyPatches(Harmony h)
        {
            void Hook(Type type, string method, string? before, string? after) => h.Patch(AccessTools.Method(type, method) ?? throw new MissingMethodException(type.Name, method),
                before == null ? null : new HarmonyMethod(typeof(Stations), before), after == null ? null : new HarmonyMethod(typeof(Stations), after));
            Hook(typeof(LoadoutSelector), nameof(LoadoutSelector.AssignAircraft), nameof(UiPlusFirst), nameof(AfterAssign));
            Hook(typeof(CameraSelectionState), "CheckChangeState", nameof(BeforeMoveKeys), null);
            Hook(typeof(WeaponSelector), nameof(WeaponSelector.ManageCargo), nameof(BeforeCargo), null);
        }

        private static void UiPlusFirst() => UiPlus.Look();

        private static void AfterAssign(LoadoutSelector __instance)
        {
            if (_panel != null)
            {
                _panel.gameObject.SetActive(false); // puts the game's screen back now, before the new one measures it
                UnityEngine.Object.Destroy(_panel.gameObject);
            }
            _panel = null;
            try
            {
                _panel = StationPanel.Build(__instance);
            }
            catch (Exception e)
            {
                Failed(null, e); // the game's own row of menus is still there
            }
        }

        internal static void Failed(StationPanel? panel, Exception e)
        {
            Works = false;
            Plugin.Log?.LogError($"[Loadmaster] no silhouette for this aircraft: {e}");
            if (panel != null) UnityEngine.Object.Destroy(panel.gameObject);
        }

        /// <summary>The cargo menu, whoever draws it, finds its place on the screen as the game has it.</summary>
        private static void BeforeCargo()
        {
            if (_panel != null) _panel.GameScreen();
        }

        /// <summary>While a name is typed, W A S D must not close the selection.</summary>
        private static bool BeforeMoveKeys() => !InputFieldChecker.InsideInputField;

        private static List<WeaponMount?> Offered(WeaponSelector s)
        {
            var list = new List<WeaponMount?>();
            foreach (object? o in (IList)Options.GetValue(s)!) list.Add(((ITuple)o!)[1] as WeaponMount);
            return list;
        }

        /// <summary>The selector in use for station i: a mirrored pair is chosen at its first half.</summary>
        internal static int InUse(List<WeaponSelector> all, int i)
        {
            while (i > 0 && !all[i].gameObject.activeSelf) i--;
            return i;
        }

        internal static string NameOf(WeaponSelector s)
        {
            string name = Label(s).text;
            return name == "-" || string.IsNullOrEmpty(name) ? Set(s).name : name;
        }

        internal static SavedLoad Snapshot(LoadoutSelector screen, string name)
        {
            Aircraft plane = Plane(screen);
            Loadout now = screen.GenerateLoadoutFromDropdowns();
            screen.SaveDefaults(); // brings the fuel up to date too
            var load = new SavedLoad { Aircraft = plane.definition.jsonKey, Name = name };
            if (GameManager.aircraftCustomization.TryGetValue(plane.definition, out AircraftCustomization c)) load.Fuel = c.fuelLevel;
            List<WeaponSelector> all = Selectors(screen);
            for (int i = 0; i < now.mounts.Count; i++)
            {
                Loadout.Mount m = now.mounts[i];
                var s = new SavedStation { Mount = m.WeaponMount == null ? "" : m.WeaponMount.jsonKey };
                if (m.MountType == MountType.Cargo)
                {
                    s.Units.AddRange(m.CargoLoad.CarriedUnits);
                    if (all[i].TryGetUnitCargo(out UnitCargo cargo) && Layout.ByHand(cargo)) s.Boxes = Layout.Boxes(cargo);
                }
                load.Stations.Add(s);
            }
            return load;
        }

        /// <summary>The ready-made loadouts for this aircraft, from what its menus offer at this airbase.</summary>
        internal static List<SavedLoad> Ready(LoadoutSelector screen)
        {
            var loads = new List<SavedLoad>();
            Aircraft plane = Plane(screen);
            var posts = new List<Post>();
            foreach (WeaponSelector s in Selectors(screen))
            {
                HardpointSet set = Set(s);
                posts.Add(new Post { Points = set.hardpoints.Count, Not = set.precludingHardpointSets.ConvertAll(b => (int)b), Offers = Offered(s).Where(m => m != null && m.info != null).Select(m => AsOffer(m!)).ToList() });
            }
            foreach ((string name, Offer?[] picks) in Packages.All(posts))
                loads.Add(new SavedLoad { Aircraft = plane.definition.jsonKey, Name = name, Fuel = float.NaN, Stations = picks.Select(p => new SavedStation { Mount = p?.Key ?? "" }).ToList() });
            return loads;
        }

        private static Offer AsOffer(WeaponMount m)
        {
            WeaponInfo w = m.info;
            bool never = w.nuclear || w.cargo || w.troops || w.mountedUnit || w.sling || w.jato || m.Cargo || m.Troops || m.radar || m.slingloadHook;
            bool jammer = w.jammer || m.countermeasure;
            return new Offer
            {
                Key = m.jsonKey, Type = w.name, VsAir = w.effectiveness.antiAir, VsGround = w.effectiveness.antiSurface, VsRadar = w.effectiveness.antiRadar, Damage = w.pK, Cost = w.costPerRound,
                RangeKm = w.targetRequirements.maxRange / 1000f, Count = Math.Max(m.ammo, 1), Far = w.overHorizon,
                Kind = Packages.KindOf(w.name, w.missile, w.gun, jammer, w.energy && !jammer, m.tailHook, w.overHorizon, never, w.effectiveness.antiAir, w.effectiveness.antiSurface, w.effectiveness.antiRadar, w.costPerRound, m.emptyCost),
            };
        }

        /// <summary>Hangs a loadout on the aircraft and says how it went. Without a fuel level the tank stays as it is.</summary>
        internal static string Load(LoadoutSelector screen, SavedLoad load)
        {
            Aircraft plane = Plane(screen);
            List<WeaponSelector> all = Selectors(screen);
            var missing = new List<string>();
            var next = new Loadout();
            for (int i = 0; i < all.Count; i++)
            {
                SavedStation s = i < load.Stations.Count ? load.Stations[i] : new SavedStation();
                WeaponMount? mount = s.Mount == "" ? null : Offered(all[i]).Find(m => m != null && m.jsonKey == s.Mount);
                if (mount == null && s.Mount != "") missing.Add(Set(all[i]).name);
                next.mounts.Add(mount == null ? Loadout.Mount.Empty : mount.Cargo ? new Loadout.Mount(mount, new CargoLoad(s.Units.ToList())) : new Loadout.Mount(mount));
            }
            screen.SaveDefaults();
            GameManager.aircraftCustomization.TryGetValue(plane.definition, out AircraftCustomization now);
            GameManager.aircraftCustomization[plane.definition] = new AircraftCustomization(next, float.IsNaN(load.Fuel) ? now?.fuelLevel ?? 1f : load.Fuel, now?.livery ?? 0);
            plane.weaponManager.RemoveWeapons(); // else the cargo aboard would be taken for the one wanted
            screen.LoadDefaults();
            for (int i = 0; i < all.Count; i++)
            {
                if (i >= load.Stations.Count || load.Stations[i].Units.Count == 0) continue;
                if (!all[i].TryGetUnitCargo(out UnitCargo cargo) || cargo.GetCargoDefinitions().Count < load.Stations[i].Units.Count) missing.Add("cargo");
                else Layout.Restore(cargo, load.Stations[i].Units, load.Stations[i].Boxes);
            }
            screen.SaveDefaults();
            return missing.Count == 0 ? $"{load.Name} loaded" : $"{load.Name} loaded. Not available here: {string.Join(", ", missing.Distinct())}";
        }
    }
}
