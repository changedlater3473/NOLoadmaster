using System;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Loadmaster
{
    /// <summary>The camera of the aircraft selection: it stands still instead of circling, at a chosen side of the aircraft.</summary>
    internal static class Views
    {
        internal enum View { Quarter, Front, Left, Right, Rear, Above }

        private static readonly AccessTools.FieldRef<CameraSelectionState, bool> Manual = AccessTools.FieldRefAccess<CameraSelectionState, bool>("manualViewMode");
        private static readonly AccessTools.FieldRef<CameraSelectionState, float> Angle = AccessTools.FieldRefAccess<CameraSelectionState, float>("orbitalAngle");
        private static readonly AccessTools.FieldRef<CameraSelectionState, float> Height = AccessTools.FieldRefAccess<CameraSelectionState, float>("cameraHeight");
        private static readonly AccessTools.FieldRef<CameraSelectionState, Transform> Target = AccessTools.FieldRefAccess<CameraSelectionState, Transform>("target");
        private static readonly AccessTools.FieldRef<CameraSelectionState, Transform> Proxy = AccessTools.FieldRefAccess<CameraSelectionState, Transform>("followProxy");

        private static ConfigEntry<bool> _circles = null!;
        private static ConfigEntry<View> _view = null!;
        private static bool _held; // on a chosen view, until the player looks around
        private static float _turning, _rising;

        /// <summary>False if the game's camera has changed: then there are no buttons either.</summary>
        internal static bool Works { get; private set; }

        internal static void Start(ConfigFile config, Harmony h)
        {
            _circles = config.Bind("Camera", "Circles", false, "true: the camera circles the aircraft in the selection, as the game has it, until you pick a view.");
            _view = config.Bind("Camera", "View", View.Quarter, "The side the aircraft is seen from when the selection opens; the last one picked in the panel.");
            void Hook(string method, string? before, string? after) => h.Patch(AccessTools.Method(typeof(CameraSelectionState), method) ?? throw new MissingMethodException(method),
                before == null ? null : new HarmonyMethod(typeof(Views), before), after == null ? null : new HarmonyMethod(typeof(Views), after));
            Hook("MoveCamera", nameof(BeforeMove), null);
            Hook(nameof(CameraSelectionState.FocusAirbase), null, nameof(AfterOpen));
            Works = true;
        }

        internal static void Pick(View v)
        {
            _view.Value = v;
            _held = true;
            _turning = _rising = 0f;
        }

        /// <summary>The other side, if the aircraft is seen from one already.</summary>
        internal static void PickSide() => Pick(_held && _view.Value == View.Left ? View.Right : View.Left);

        private static void AfterOpen(CameraSelectionState __instance)
        {
            _turning = _rising = 0f;
            _held = !_circles.Value;
            if (_circles.Value) Manual(__instance) = false;
        }

        /// <summary>The game then does the rest: it puts the camera at this angle and height, and turns it to the aircraft.</summary>
        private static void BeforeMove(CameraSelectionState __instance, float deltaTime)
        {
            if (!_held || deltaTime <= 0f) return;
            Manual(__instance) = true; // the game's own word for "do not circle"
            if (GameManager.playerInput.GetButton("Free Look"))
            {
                _held = false;
                return;
            }
            Transform target = Target(__instance), proxy = Proxy(__instance);
            (float side, float high) = Place(_view.Value);
            float goal = target.eulerAngles.y - (proxy != null ? proxy.eulerAngles.y : 0f) + side;
            Angle(__instance) = Mathf.SmoothDampAngle(Angle(__instance), goal, ref _turning, 0.35f, float.MaxValue, deltaTime);
            Height(__instance) = Mathf.SmoothDamp(Height(__instance), high, ref _rising, 0.35f, float.MaxValue, deltaTime);
        }

        /// <summary>Degrees from the nose, clockwise from above; height from 0 to 1, the game's own limits.</summary>
        internal static (float Side, float High) Place(View v) => v switch
        {
            View.Front => (0f, 0.1f),
            View.Left => (-90f, 0.1f),
            View.Right => (90f, 0.1f),
            View.Rear => (180f, 0.1f),
            View.Above => (-145f, 1f),
            _ => (-35f, 0.2f),
        };
    }
}
