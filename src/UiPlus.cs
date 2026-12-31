using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Loadmaster
{
    /// <summary>
    /// The mod UI Plus shows its own loadout view (markers on the pylons, a weapon list, presets) in the same place.
    /// While the setting is on, those three stay away; the rest of UI Plus is not touched, nor are its files.
    /// </summary>
    internal static class UiPlus
    {
        private const string Side = "UI Plus compact aircraft grid";
        private static ConfigEntry<bool> _hide = null!;
        private static Harmony _harmony = null!;
        private static bool _looked;

        internal static bool Here { get; private set; }

        internal static void Start(ConfigFile config, Harmony h)
        {
            _harmony = h;
            _hide = config.Bind("UI Plus", "Hide its loadout view", true, "With the mod UI Plus installed: true shows only Loadmaster's panel; false also shows UI Plus's pylon markers, weapon list and presets. Counts from the next aircraft you select.");
        }

        /// <summary>Called when an aircraft is selected: by then every mod is loaded, and UI Plus has not yet drawn anything.</summary>
        internal static void Look()
        {
            if (_looked) return;
            _looked = true;
            Assembly? mod = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "UIPlus");
            if (mod == null) return;
            Here = true;
            var not = new List<string>();
            foreach ((string type, string method, string before) in new[]
            {
                ("PylonMarkers", "Install", nameof(BeforeInstall)),
                ("LoadoutPresetPanel", "Install", nameof(BeforeInstall)),
                ("WeaponPicker", "TryOpen", nameof(BeforeOpen)),
            })
            {
                try
                {
                    Type owner = mod.GetType("UIPlus.Hangar." + type) ?? throw new TypeLoadException(type);
                    _harmony.Patch(AccessTools.Method(owner, method) ?? throw new MissingMethodException(type, method), new HarmonyMethod(typeof(UiPlus), before));
                }
                catch (Exception e)
                {
                    not.Add($"{type} ({e.Message})");
                }
            }
            if (not.Count == 0) Plugin.Log?.LogInfo($"[Loadmaster] UI Plus {mod.GetName().Version} found, its loadout view is {(_hide.Value ? "hidden" : "shown")}");
            else Plugin.Log?.LogWarning($"[Loadmaster] UI Plus {mod.GetName().Version} has changed, can't hide: {string.Join(", ", not)}");
        }

        private static bool Hides => _hide.Value && Stations.Works;

        /// <summary>Its loadout view is on the screen as well, and may hide the game's row of lists by itself.</summary>
        internal static bool Shown => Here && !Hides;

        private static bool BeforeInstall(LoadoutSelector __0, MethodBase __originalMethod)
        {
            if (!Hides) return true;
            // there from before the setting was changed; both clean up after themselves
            Component old = __0.GetComponent(__originalMethod.DeclaringType);
            if (old != null) UnityEngine.Object.Destroy(old);
            return false;
        }

        /// <summary>Skipped, it answers "not mine", and the game's own list opens.</summary>
        private static bool BeforeOpen() => !Hides;

        /// <summary>How far UI Plus's list of aircraft reaches in from the left edge of the screen; 0 without one (yet).</summary>
        internal static float ListWidth(AircraftSelectionMenu menu, RectTransform screen)
        {
            foreach (RectTransform r in menu.GetComponentsInChildren<RectTransform>())
            {
                if (r.name != Side) continue;
                var corners = new Vector3[4];
                r.GetWorldCorners(corners);
                Vector2 low = screen.InverseTransformPoint(corners[0]), high = screen.InverseTransformPoint(corners[2]);
                Vector2 size = high - low;
                // it slides in from the left, so only its size counts; its other form is a grid that is not at the edge
                bool side = low.x < screen.rect.xMin + 2f && size.y > screen.rect.height / 2f && size.x < screen.rect.width / 2f;
                return side ? size.x : 0f;
            }
            return 0f;
        }
    }
}
