using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Loadmaster
{
    /// <summary>A list to choose from, right beside the thing that was clicked. A click anywhere else closes it.</summary>
    internal sealed class Choice : MonoBehaviour
    {
        internal const float Wide = 280f, Row = 24f, Bar = 26f, Edge = 5f;
        private const int Most = 11;

        internal struct Line
        {
            internal string Text;
            internal Color Color;
            internal bool Closes;
            internal Action Act;
            internal Action<TMP_Text>? Hover;
        }

        /// <summary>at: the middle of the clicked thing in the panel, y down; clear: how far to stay away from it.</summary>
        internal static Choice Open(RectTransform panel, TMP_Text font, string title, List<Line> lines, int current, Vector2 at, float clear)
        {
            RectTransform root = Native.New("Choice", panel);
            Native.Put(root, 0f, 0f, 0f, 0f);
            var c = root.gameObject.AddComponent<Choice>();

            RectTransform rest = Native.New("Rest of the screen", root);
            Native.Put(rest, -9999f, -9999f, 19999f, 19999f);
            rest.gameObject.AddComponent<Image>().color = Color.clear;
            rest.gameObject.AddComponent<Catch>().Click = c.Close;

            bool scrolls = lines.Count > Most;
            float list = Mathf.Min(lines.Count, Most) * Row, high = Bar + list + Edge, inner = Wide - 2f * Edge - (scrolls ? 10f : 0f);
            Rect screen = ((RectTransform)panel.parent).rect;
            Vector2 low = panel.InverseTransformPoint(panel.parent.TransformPoint(screen.min)), top = panel.InverseTransformPoint(panel.parent.TransformPoint(screen.max));
            float left = panel.rect.xMin, up = panel.rect.yMax; // the panel's own upper left corner
            float x = at.x + clear, y = at.y - Bar - Row / 2f;
            if (x + Wide > top.x - left) x = at.x - clear - Wide;
            y = Mathf.Clamp(y, up - top.y + 4f, Mathf.Max(up - low.y - high - 4f, up - top.y + 4f));

            RectTransform rim = Native.New("Rim", root);
            Native.Put(rim, x - 1f, y - 1f, Wide + 2f, high + 2f);
            rim.gameObject.AddComponent<Image>().color = new Color(0.55f, 0.62f, 0.68f, 1f);
            RectTransform box = Native.New("Box", root);
            Native.Put(box, x, y, Wide, high);
            box.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.05f, 0.08f, 1f);
            box.gameObject.AddComponent<Catch>();
            Native.Write(font, box, title, 13f, new Color(0.75f, 0.8f, 0.85f), Edge + 4f, 0f, Wide - 2f * Edge - 8f, Bar, TextAlignmentOptions.Left);

            RectTransform view = Native.New("View", box);
            Native.Put(view, Edge, Bar, inner, list);
            view.gameObject.AddComponent<RectMask2D>();
            RectTransform all = Native.New("Lines", view);
            Native.Put(all, 0f, 0f, inner, lines.Count * Row);
            for (int i = 0; i < lines.Count; i++) c.Add(all, font, lines[i], i, inner, i == current);
            if (scrolls)
            {
                var s = box.gameObject.AddComponent<ScrollRect>();
                s.viewport = view;
                s.content = all;
                s.horizontal = false;
                s.movementType = ScrollRect.MovementType.Clamped;
                s.scrollSensitivity = Row;
                s.verticalScrollbar = Slide(box, list);
                s.verticalNormalizedPosition = 1f - Mathf.Clamp01((current - Most / 2) / (float)(lines.Count - Most));
            }
            return c;
        }

        private void Add(RectTransform all, TMP_Text font, Line line, int i, float wide, bool current)
        {
            RectTransform r = Native.New("Line", all);
            Native.Put(r, 0f, i * Row, wide, Row);
            var face = r.gameObject.AddComponent<Image>();
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = face;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.normalColor = colors.selectedColor = new Color(1f, 1f, 1f, current ? 0.12f : 0f);
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.25f);
            colors.pressedColor = new Color(1f, 1f, 1f, 0.4f);
            colors.fadeDuration = 0.05f;
            b.colors = colors;
            TMP_Text label = Native.Write(font, r, line.Text, 13f, line.Color, 4f, 0f, wide - 8f, Row, TextAlignmentOptions.Left);
            b.onClick.AddListener(() =>
            {
                if (line.Closes) Close();
                line.Act();
            });
            if (line.Hover != null) r.gameObject.AddComponent<Pointer>().Over = over => { if (over) line.Hover(label); };
        }

        private static Scrollbar Slide(RectTransform box, float high)
        {
            RectTransform r = Native.New("Slide", box);
            Native.Put(r, Wide - Edge - 6f, Bar, 6f, high);
            r.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.1f);
            RectTransform h = Native.New("Handle", r);
            h.offsetMin = h.offsetMax = Vector2.zero;
            var face = h.gameObject.AddComponent<Image>();
            face.color = new Color(0.7f, 0.75f, 0.8f);
            var s = r.gameObject.AddComponent<Scrollbar>();
            s.targetGraphic = face;
            s.handleRect = h;
            s.direction = Scrollbar.Direction.BottomToTop;
            return s;
        }

        internal void Close() => Destroy(gameObject);

        /// <summary>Keeps clicks and drags from reaching what lies below.</summary>
        private sealed class Catch : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            internal Action? Click;
            public void OnPointerClick(PointerEventData e) => Click?.Invoke();
            public void OnBeginDrag(PointerEventData e) { }
            public void OnDrag(PointerEventData e) { }
            public void OnEndDrag(PointerEventData e) { }
        }
    }
}
