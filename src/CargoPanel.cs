using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.UIStyleSystem;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Loadmaster
{
    /// <summary>
    /// Makes the bay in the game's own cargo screen larger and its units movable: drag one to its place, right click turns
    /// it. A small panel beside it has the rest.
    /// </summary>
    internal sealed class CargoPanel : MonoBehaviour
    {
        private const float Larger = 1.6f, Wide = 214f, Pad = 10f, Row = 28f, High = 246f;

        private static readonly AccessTools.FieldRef<CargoManagerUI, Image> Bounds = AccessTools.FieldRefAccess<CargoManagerUI, Image>("cargoSpaceBounds");
        private static readonly AccessTools.FieldRef<CargoManagerUI, List<GameObject>> Drawn = AccessTools.FieldRefAccess<CargoManagerUI, List<GameObject>>("cargoVisObjects");
        private static readonly AccessTools.FieldRef<CargoManagerUI, float> PerM = AccessTools.FieldRefAccess<CargoManagerUI, float>("scaleFactor");
        private static readonly AccessTools.FieldRef<CargoManagerUI, Button> Add = AccessTools.FieldRefAccess<CargoManagerUI, Button>("addButton");
        private static readonly AccessTools.FieldRef<CargoManagerUI, TMP_Text> AddText = AccessTools.FieldRefAccess<CargoManagerUI, TMP_Text>("addText");

        private static CargoPanel? _latest;

        /// <summary>The game's cargo screen is open.</summary>
        internal static bool Open => _latest != null && _latest.isActiveAndEnabled;

        private CargoManagerUI _ui = null!;
        private RectTransform _bay = null!, _frame = null!, _side = null!, _ghost = null!;
        private TMP_Text _state = null!, _unit = null!, _note = null!;
        private Button _turn = null!, _remove = null!, _auto = null!;
        private UnitCargo? _cargo;
        private Color _marked, _good, _bad;
        private int _picked = -1, _held = -1;
        private Vector2 _grip;
        private List<Box> _start = new List<Box>();
        private Box _want;
        private bool _off;

        internal static void ApplyPatches(Harmony h)
        {
            foreach ((string game, string after) in new[] { (nameof(CargoManagerUI.Initialize), nameof(AfterOpen)), (nameof(CargoManagerUI.DisplayCargo), nameof(AfterDrawn)) })
                h.Patch(AccessTools.Method(typeof(CargoManagerUI), game) ?? throw new MissingMethodException(game), postfix: new HarmonyMethod(typeof(CargoPanel), after));
        }

        private static void AfterOpen(CargoManagerUI __instance)
        {
            if (!__instance.TryGetComponent(out CargoPanel p)) (p = __instance.gameObject.AddComponent<CargoPanel>())._ui = __instance;
            _latest = p;
            if (!Layout.On || p._off) return;
            p.Safely(() =>
            {
                if (p._side == null) p.Make();
                p._picked = p._held = -1;
                Layout.Message = "";
                p.Decorate();
            });
        }

        private static void AfterDrawn(CargoManagerUI __instance)
        {
            if (Layout.On && __instance.TryGetComponent(out CargoPanel p) && p._side != null && !p._off) p.Safely(p.Decorate);
        }

        private void Safely(Action act)
        {
            try
            {
                act();
            }
            catch (Exception e)
            {
                _off = true; // the game's own screen works on without it
                if (_side != null) _side.gameObject.SetActive(false);
                if (_ghost != null) _ghost.gameObject.SetActive(false);
                Plugin.Log?.LogError($"[Loadmaster] cargo panel off: {e}");
            }
        }

        private void Make()
        {
            _bay = Bounds(_ui).rectTransform;
            _frame = _bay.parent is RectTransform p && p != _ui.transform && !Add(_ui).transform.IsChildOf(p) ? p : _bay;
            Canvas.ForceUpdateCanvases(); // the screen has only just opened: sizes first
            LayoutRebuilder.ForceRebuildLayoutImmediate(_frame);
            // larger, its foot stays where it is
            Vector2 foot = new Vector2(_frame.pivot.x, 0f);
            _frame.anchoredPosition += Vector2.Scale(foot - _frame.pivot, _frame.rect.size);
            _frame.pivot = foot;
            _frame.localScale = new Vector3(Larger, Larger, 1f);

            ColorTheme? theme = ThemeManager.Active != null ? ThemeManager.Active.ColorTheme : null;
            _marked = theme != null ? Native.Solid(theme.Warning) : new Color(1f, 0.69f, 0f);
            _good = theme != null ? Native.Solid(theme.AllClear) : Color.green;
            _bad = theme != null ? Native.Solid(theme.Alert) : Color.red;

            TMP_Text font = AddText(_ui);
            Button green = Add(_ui), red = _ui.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b != green && b.GetComponent<TMP_Dropdown>() == null) ?? green;
            _side = Native.New("Loadmaster cargo", transform);
            _side.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            _side.anchorMin = _side.anchorMax = new Vector2(0.5f, 0.5f);
            _side.pivot = Vector2.zero;
            _side.sizeDelta = new Vector2(Wide, High);
            _side.localScale = Vector3.one * Mathf.Clamp(font.fontSize / 14f, 0.8f, 1.5f);
            var ground = _side.gameObject.AddComponent<Image>();
            Image? like = _bay.GetComponentsInParent<Image>(true).FirstOrDefault(i => i.rectTransform != _bay && i.color.a > 0.2f);
            if (like != null) Native.Same(ground, like);
            else ground.color = new Color(0.03f, 0.06f, 0.09f, 0.85f);

            float w = Wide - 2f * Pad, half = (w - Pad) / 2f;
            _state = Native.Write(font, _side, "", 13f, Color.white, Pad, 6f, w, 20f, TextAlignmentOptions.Left);
            _unit = Native.Write(font, _side, "", 13f, Color.white, Pad, 32f, w, 54f, TextAlignmentOptions.TopLeft);
            _turn = Native.Press(font, _side, "Turn", Pad, 90f, half, Row, () => Safely(Turn), green).GetComponentInParent<Button>(true);
            _remove = Native.Press(font, _side, "Remove", 2f * Pad + half, 90f, half, Row, () => Safely(Remove), red).GetComponentInParent<Button>(true);
            _auto = Native.Press(font, _side, "Let the game pack", Pad, 90f + Row + 6f, w, Row, () => Safely(Auto), green).GetComponentInParent<Button>(true);
            _note = Native.Write(font, _side, "", 12f, Color.white, Pad, 164f, w, High - 170f, TextAlignmentOptions.TopLeft);
            _unit.textWrappingMode = _note.textWrappingMode = TextWrappingModes.Normal;

            _ghost = Native.New("Place", _bay);
            _ghost.anchorMin = _ghost.anchorMax = _ghost.pivot = new Vector2(0.5f, 0.5f);
            _ghost.gameObject.AddComponent<Image>().raycastTarget = false;
            _ghost.gameObject.SetActive(false);
            Plugin.Log?.LogInfo($"[Loadmaster] cargo bay {_bay.rect.size} in {_frame.name}, {PerM(_ui):0.0} units a metre");
        }

        /// <summary>The game has drawn its units anew: make them movable and write the number in the drop on each.</summary>
        private void Decorate()
        {
            _cargo = _ui.GetUnitCargo();
            _held = -1;
            _ghost.gameObject.SetActive(false);
            List<GameObject> drawn = Drawn(_ui);
            if (_cargo == null || drawn.Count != Layout.Units(_cargo).Count) return;
            if (_picked >= drawn.Count) _picked = -1;
            List<Box> boxes = Layout.Boxes(_cargo);
            int[] order = Bay.DropOrder(boxes);
            for (int i = 0; i < drawn.Count; i++)
            {
                var h = drawn[i].AddComponent<Handle>();
                h.Panel = this;
                h.Index = i;
                if (drawn[i].TryGetComponent(out Graphic face))
                {
                    face.raycastTarget = true;
                    if (i == _picked) face.color = _marked;
                }
                TMP_Text label = drawn[i].GetComponentInChildren<TMP_Text>(true);
                if (label == null) continue;
                RectTransform r = label.rectTransform;
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = r.offsetMax = Vector2.zero;
                label.margin = Vector4.zero;
                label.enabled = true;
                label.raycastTarget = false;
                label.alignment = TextAlignmentOptions.Center;
                label.fontSizeMax = Mathf.Min(label.fontSize, 12f);
                label.fontSizeMin = 3f;
                label.enableAutoSizing = true;
                UnitDefinition unit = Layout.Units(_cargo)[i];
                label.text = boxes[i].W > 1.5f && boxes[i].L > 2f ? $"{order[i]}\n{unit.code}" : order[i].ToString();
            }
        }

        private void LateUpdate()
        {
            if (_side == null || _off) return;
            bool on = Layout.On && _cargo != null;
            if (_side.gameObject.activeSelf != on) _side.gameObject.SetActive(on);
            if (on) Safely(Tell);
        }

        private void Tell()
        {
            var corners = new Vector3[4];
            _frame.GetWorldCorners(corners);
            _side.position = corners[3] + _side.TransformVector(new Vector3(8f, 0f));
            List<UnitDefinition> units = Layout.Units(_cargo!);
            bool byHand = Layout.ByHand(_cargo!), one = _picked >= 0 && _picked < units.Count;
            _state.text = units.Count == 0 ? "Bay empty" : $"{units.Count} units, {(byHand ? "by hand" : "by the game")}";
            _unit.text = !one ? "" : $"{units[_picked].unitName}\n{UnitConverter.WeightReading(units[_picked].mass)}, goes out no. {Bay.DropOrder(Layout.Boxes(_cargo!))[_picked]}";
            _turn.interactable = _remove.interactable = one && _held < 0;
            _auto.interactable = byHand && _held < 0;
            _note.text = Layout.Message != "" ? Layout.Message : units.Count == 0 ? "Add units, then drag them to their places." : "Nose on top, ramp below. No. 1 goes out first.\nDrag to move, right click to turn.";
            _note.color = Layout.Message != "" ? _marked : Color.white;
        }

        // ---- moving ----

        private Vector2 Size => new Vector2(_cargo!.CargoLimits.dimensions.x, _cargo.CargoLimits.dimensions.z);

        /// <summary>Where the pointer is on the floor, in metres from the left wall and from the ramp.</summary>
        private Vector2 Floor(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_bay, e.position, e.pressEventCamera, out Vector2 at);
            return (at - _bay.rect.min) / PerM(_ui);
        }

        private void Lay(RectTransform r, Box b)
        {
            float k = PerM(_ui);
            r.anchoredPosition = new Vector2(b.MidX, b.MidZ) * k - _bay.rect.size * 0.5f;
            r.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, b.W * k);
            r.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, b.L * k);
        }

        private void Pick(int i)
        {
            Layout.Message = "";
            _picked = i;
            _ui.DisplayCargo();
        }

        private void Grab(int i, PointerEventData e)
        {
            if (_cargo == null) return;
            Layout.Message = "";
            _start = Layout.Boxes(_cargo);
            if (i >= _start.Count) return;
            _held = _picked = i;
            _want = _start[i];
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_bay, e.pressPosition, e.pressEventCamera, out Vector2 at);
            _grip = (at - _bay.rect.min) / PerM(_ui) - new Vector2(_want.X, _want.Z);
        }

        /// <summary>The unit follows the pointer, the frame shows where it will stand, and the others already make room.</summary>
        private void Drag(PointerEventData e)
        {
            if (_held < 0 || _cargo == null) return;
            Vector2 at = Floor(e) - _grip;
            _want = _want.At(at.x, at.y);
            var after = new List<Box>(_start);
            bool ok = Bay.Place(after, _held, _want, Size.x, Size.y);
            if (!ok) after = _start;
            List<GameObject> drawn = Drawn(_ui);
            int[] order = Bay.DropOrder(after);
            for (int i = 0; i < drawn.Count && i < after.Count; i++) Lay((RectTransform)drawn[i].transform, i == _held ? _want : after[i]);
            _ghost.gameObject.SetActive(true);
            Lay(_ghost, after[_held]);
            Color c = ok ? _good : _bad;
            _ghost.GetComponent<Image>().color = new Color(c.r, c.g, c.b, 0.5f);
            _ghost.SetAsLastSibling();
            drawn[_held].transform.SetAsLastSibling();
            if (drawn[_held].TryGetComponent(out Graphic face)) face.color = new Color(_marked.r, _marked.g, _marked.b, 0.6f);
            Layout.Message = ok ? $"Goes out no. {order[_held]}" : "No room there";
        }

        private void Release()
        {
            if (_held < 0 || _cargo == null) return;
            int i = _held;
            _held = -1;
            if (Bay.Place(_start, i, _want, Size.x, Size.y)) Arrange(_start);
            _ui.DisplayCargo();
        }

        /// <summary>The marked unit stays marked, though it may have another number in the list afterwards.</summary>
        private void Arrange(List<Box> boxes)
        {
            bool any = _picked >= 0 && _picked < boxes.Count;
            Box marked = any ? boxes[_picked] : default; // the mark is lost while the units are loaded anew
            bool done = Layout.Arrange(_cargo!, boxes);
            Layout.Message = done ? "" : "The other players' games can not drop the units in that order. Try another place.";
            if (done && any) _picked = Layout.Boxes(_cargo!).FindIndex(b => Mathf.Abs(b.MidX - marked.MidX) < 0.02f && Mathf.Abs(b.MidZ - marked.MidZ) < 0.02f);
        }

        internal static void Redraw()
        {
            if (!Open || _latest!._cargo == null || _latest._off) return;
            _latest._picked = -1;
            _latest._ui.DisplayCargo();
        }

        private void Turn()
        {
            if (_picked < 0 || _cargo == null) return;
            List<Box> boxes = Layout.Boxes(_cargo);
            Layout.Message = "";
            if (Bay.Nearest(boxes[_picked].Turn(), boxes, _picked, Size.x, Size.y) is { } b)
            {
                boxes[_picked] = b;
                Arrange(boxes);
            }
            else Layout.Message = "No room to turn it";
            _ui.DisplayCargo();
        }

        private void Remove()
        {
            if (_picked < 0 || _cargo == null) return;
            int i = _picked;
            List<Box> boxes = Layout.Boxes(_cargo);
            boxes.RemoveAt(i);
            _picked = -1;
            Layout.Reload(_cargo, i, Layout.ByHand(_cargo) ? boxes : null);
            _ui.DisplayCargo();
        }

        private void Auto()
        {
            if (_cargo == null) return;
            Layout.Reload(_cargo, -1, null);
            _ui.DisplayCargo();
        }

        private sealed class Handle : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            internal CargoPanel Panel = null!;
            internal int Index;

            private bool Left(PointerEventData e) => e.button == PointerEventData.InputButton.Left && !Panel._off;

            public void OnPointerClick(PointerEventData e)
            {
                if (e.dragging || Panel._off) return;
                Panel.Safely(() =>
                {
                    Panel.Pick(Index);
                    if (e.button == PointerEventData.InputButton.Right) Panel.Turn();
                });
            }

            public void OnBeginDrag(PointerEventData e) { if (Left(e)) Panel.Safely(() => Panel.Grab(Index, e)); }

            public void OnDrag(PointerEventData e) { if (Left(e)) Panel.Safely(() => Panel.Drag(e)); }

            public void OnEndDrag(PointerEventData e) { if (Left(e)) Panel.Safely(Panel.Release); }
        }
    }
}
