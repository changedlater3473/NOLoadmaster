using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Loadmaster
{
    /// <summary>
    /// The hand made layout of one bay. The game keeps units and places in two lists; a hand made layout is written into
    /// the game's own places, and only its automatic centring is left out. List, price and supply stay the game's.
    /// </summary>
    internal sealed class Layout : MonoBehaviour
    {
        internal static readonly AccessTools.FieldRef<UnitCargo, List<UnitDefinition>> Units = AccessTools.FieldRefAccess<UnitCargo, List<UnitDefinition>>("cargoUnits");
        internal static readonly AccessTools.FieldRef<UnitCargo, List<Rect>> Places = AccessTools.FieldRefAccess<UnitCargo, List<Rect>>("placedCargo");
        private static readonly AccessTools.FieldRef<UnitCargo, List<CarriedUnit>> Carried = AccessTools.FieldRefAccess<UnitCargo, List<CarriedUnit>>("carriedUnits");
        private static readonly AccessTools.FieldRef<UnitCargo, UnitPart> Part = AccessTools.FieldRefAccess<UnitCargo, UnitPart>("part");
        private static readonly Action<UnitCargo> UpdateAmmo = AccessTools.MethodDelegate<Action<UnitCargo>>(AccessTools.Method(typeof(UnitCargo), "UpdateAmmo"));
        private static readonly Action<UnitCargo> Recalc = AccessTools.MethodDelegate<Action<UnitCargo>>(AccessTools.Method(typeof(UnitCargo), "RecalcCentering"));

        /// <summary>Layouts of this game session, for the same aircraft type with the same units: the bay is loaded anew at take off and at every rearming.</summary>
        private static readonly Dictionary<string, Box[]> Saved = new Dictionary<string, Box[]>();
        private static bool _loading;

        internal static string Message = "";
        private const string PackedNow = "The other players' games can not drop it in that order, so the game packs it now";

        private readonly List<bool> _turned = new List<bool>();
        private bool _byHand;
        private Box _next;

        /// <summary>False with Cargo Manager Plus, or if the game has changed: then the game packs, and places in the loadout file are left alone.</summary>
        internal static bool Works;

        internal static bool On => Works && (GameManager.gameState == GameState.SinglePlayer || Shared);

        /// <summary>Other computers drop this cargo too, by the list alone: see <see cref="Packing"/>.</summary>
        internal static bool Shared => GameManager.gameState == GameState.Multiplayer;

        internal static Layout Of(UnitCargo cargo) => cargo.TryGetComponent(out Layout l) ? l : cargo.gameObject.AddComponent<Layout>();

        internal static bool ByHand(UnitCargo cargo) => cargo.TryGetComponent(out Layout l) && l._byHand;

        /// <summary>The units as they stand now, whoever placed them.</summary>
        internal static List<Box> Boxes(UnitCargo cargo)
        {
            Layout l = Of(cargo);
            var boxes = new List<Box>();
            List<Rect> places = Places(cargo);
            for (int i = 0; i < places.Count; i++)
                boxes.Add(new Box { X = places[i].x + cargo.centeringOffset.x, Z = places[i].y + cargo.centeringOffset.y, W = places[i].width, L = places[i].height, Turned = l._byHand && i < l._turned.Count && l._turned[i] });
            return boxes;
        }

        /// <summary>Places the units by hand. In multiplayer the list is loaded anew if the others need another one for the same drop order; false, and nothing has changed, when there is none.</summary>
        internal static bool Arrange(UnitCargo cargo, List<Box> boxes)
        {
            if (!Shared || boxes.Count != Units(cargo).Count)
            {
                Set(cargo, boxes);
                return true;
            }
            Vector3 size = cargo.CargoLimits.dimensions;
            List<UnitDefinition> units = Units(cargo).ToList(), kinds = units.Distinct().ToList();
            List<Box> after = boxes.ToList();
            int[]? from = Packing.Find(units.Select(u => kinds.IndexOf(u)).ToList(), Sizes(units), after, size.x, size.z);
            if (from == null) return false;
            List<UnitDefinition> next = from.Select(i => units[i]).ToList();
            if (!next.SequenceEqual(units) && !Load(cargo, next))
            {
                Load(cargo, units); // the game's own places again
                return false;
            }
            Set(cargo, after);
            return true;
        }

        private static List<Vector2> Sizes(IEnumerable<UnitDefinition> units) => units.Select(u => new Vector2(u.width, u.length)).ToList();

        private static void Set(UnitCargo cargo, IReadOnlyList<Box> boxes, bool save = true)
        {
            if (boxes.Count != Units(cargo).Count || Carried(cargo).Count != boxes.Count) return;
            Layout l = Of(cargo);
            l._byHand = true;
            l._turned.Clear();
            List<Rect> places = Places(cargo);
            places.Clear();
            foreach (Box b in boxes)
            {
                places.Add(new Rect(b.X, b.Z, b.W, b.L));
                l._turned.Add(b.Turned);
            }
            Recalc(cargo);
            if (save) Saved[Key(cargo)] = boxes.ToArray();
        }

        /// <summary>A layout out of the loadout file, if units and sizes are still the same.</summary>
        internal static void Restore(UnitCargo cargo, List<string> units, List<Box> boxes)
        {
            List<UnitDefinition> aboard = Units(cargo);
            Vector3 size = cargo.CargoLimits.dimensions;
            if (!On || boxes.Count == 0 || boxes.Count != aboard.Count || !aboard.Select(u => u.jsonKey).SequenceEqual(units)) return;
            for (int i = 0; i < boxes.Count; i++)
            {
                Box b = boxes[i];
                if (Mathf.Abs((b.Turned ? b.L : b.W) - aboard[i].width) > 0.01f || Mathf.Abs((b.Turned ? b.W : b.L) - aboard[i].length) > 0.01f || !Bay.Free(b, boxes, i, size.x, size.z)) return;
            }
            Arrange(cargo, boxes); // else the game's own places stay
        }

        /// <summary>Loads the same units again, without one of them if asked, in the game's own places or in the ones given.</summary>
        internal static void Reload(UnitCargo cargo, int without, List<Box>? boxes)
        {
            List<UnitDefinition> before = Units(cargo).ToList();
            List<Box>? old = ByHand(cargo) ? Boxes(cargo) : null;
            var units = before.ToList();
            if (without >= 0) units.RemoveAt(without);
            if (!Load(cargo, units))
            {
                if (Load(cargo, before) && old != null) Set(cargo, old);
                Message = "The game can not pack it without that unit";
                return;
            }
            Saved.Remove(Key(cargo));
            if (boxes != null && units.Count > 0 && !Arrange(cargo, boxes)) Message = PackedNow;
        }

        private static bool Load(UnitCargo cargo, List<UnitDefinition> units)
        {
            cargo.Clear(notify: units.Count == 0);
            bool all = true;
            foreach (UnitDefinition u in units) all &= cargo.TryAddUnit(u);
            return all;
        }

        private static string Key(UnitCargo cargo)
        {
            Vector3 d = cargo.CargoLimits.dimensions;
            return $"{cargo.GetAircraft()?.definition?.jsonKey}|{d.x}|{d.z}|{string.Join(",", Units(cargo).Select(u => u.jsonKey))}";
        }

        // ---- hooks ----

        internal static void ApplyPatches(Harmony h)
        {
            void Hook(Type type, string method, string? before, string? after) => h.Patch(AccessTools.Method(type, method) ?? throw new MissingMethodException(type.Name, method),
                before == null ? null : new HarmonyMethod(typeof(Layout), before), after == null ? null : new HarmonyMethod(typeof(Layout), after));
            Hook(typeof(UnitCargo), "RecalcCentering", nameof(BeforeCentering), null);
            Hook(typeof(UnitCargo), nameof(UnitCargo.TryAddUnit), nameof(BeforeAdd), nameof(AfterAdd));
            Hook(typeof(UnitCargo), nameof(UnitCargo.Clear), nameof(BeforeClear), null);
            Hook(typeof(UnitCargo), nameof(UnitCargo.SpawnFromLoadout), nameof(BeforeSpawn), nameof(AfterSpawn));
            h.Patch(AccessTools.Method(typeof(UnitCargo), nameof(UnitCargo.SpawnFromLoadout)), finalizer: new HarmonyMethod(typeof(Layout), nameof(SpawnEnded)));
            Hook(typeof(CarriedUnit), nameof(CarriedUnit.Deploy), nameof(BeforeDeploy), null);
        }

        private static bool BeforeCentering(UnitCargo __instance)
        {
            if (!__instance.TryGetComponent(out Layout l) || !l._byHand) return true;
            List<Rect> places = Places(__instance);
            List<CarriedUnit> carried = Carried(__instance);
            if (l._turned.Count == places.Count - 1) // the unit just added
            {
                places[places.Count - 1] = new Rect(l._next.X, l._next.Z, l._next.W, l._next.L);
                l._turned.Add(l._next.Turned);
            }
            __instance.centeringOffset = Vector2.zero;
            if (carried.Count != places.Count) return false; // some are out already, the others stay where they are
            Vector3 size = __instance.CargoLimits.dimensions;
            for (int i = 0; i < places.Count; i++)
            {
                Transform t = carried[i].transform;
                t.localPosition = new Vector3(places[i].center.x - size.x * 0.5f, t.localPosition.y, places[i].center.y - size.z * 0.5f);
                t.localRotation = l._turned[i] ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            }
            return false;
        }

        private static bool BeforeAdd(UnitCargo __instance, UnitDefinition unit, ref bool __result)
        {
            if (_loading) return true;
            Message = "";
            if (!ByHand(__instance)) return true;
            Vector3 size = __instance.CargoLimits.dimensions;
            if (Bay.Spot(unit.width, unit.length, Boxes(__instance), size.x, size.z) is { } spot)
            {
                Of(__instance)._next = spot;
                return true;
            }
            Message = $"No room for {unit.code}. Move units together, or let the game pack.";
            __result = false;
            return false;
        }

        private static void AfterAdd(UnitCargo __instance, bool __result)
        {
            if (_loading) return;
            if (!__result)
            {
                if (Message == "") Message = "The game can not pack one more";
                return;
            }
            if (ByHand(__instance))
            {
                if (!Shared)
                {
                    Saved[Key(__instance)] = Boxes(__instance).ToArray();
                    return;
                }
                if (!Arrange(__instance, Boxes(__instance)))
                {
                    Load(__instance, Units(__instance).ToList());
                    Message = PackedNow;
                }
                CargoPanel.Redraw(); // the units may stand in another order in the list
            }
            else Saved.Remove(Key(__instance));
        }

        private static void BeforeClear(UnitCargo __instance)
        {
            if (!__instance.TryGetComponent(out Layout l)) return;
            l._byHand = false;
            l._turned.Clear();
            Message = "";
        }

        private static void BeforeSpawn() => _loading = true;

        private static void AfterSpawn(UnitCargo __instance)
        {
            if (!On || Units(__instance).Count == 0) return;
            Aircraft? ac = Part(__instance).parentUnit as Aircraft;
            if (ac == null || (ac.networked && (ac.Player == null || (Shared && !GameManager.IsLocalPlayer(ac.Player)))) || !Saved.TryGetValue(Key(__instance), out Box[] boxes)) return; // other aircraft keep the game's places
            Vector3 size = __instance.CargoLimits.dimensions;
            if (Shared && !Packing.Same(Sizes(Units(__instance)), boxes, size.x, size.z)) return; // placed in single player, for another drop order
            Set(__instance, boxes, save: false);
            UpdateAmmo(__instance); // another unit goes out first now
            Plugin.Log?.LogInfo($"[Loadmaster] {boxes.Length} units placed by hand in {ac.definition.unitName}");
        }

        private static void SpawnEnded() => _loading = false;

        /// <summary>The game slides every unit out straight over the ramp.</summary>
        private static void BeforeDeploy(CarriedUnit __instance) => __instance.transform.localRotation = Quaternion.identity;
    }
}
