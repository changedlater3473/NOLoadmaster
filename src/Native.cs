using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Loadmaster
{
    /// <summary>Parts for the panels, made after parts of the game's own screen.</summary>
    internal static class Native
    {
        internal static RectTransform New(string name, Transform parent)
        {
            var t = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            t.SetParent(parent, false);
            return t;
        }

        /// <summary>From the top left corner, y down.</summary>
        internal static void Put(RectTransform t, float x, float y, float w, float h)
        {
            t.anchorMin = t.anchorMax = t.pivot = new Vector2(0f, 1f);
            t.anchoredPosition = new Vector2(x, -y);
            t.sizeDelta = new Vector2(w, h);
        }

        internal static TMP_Text Write(TMP_Text like, Transform parent, string text, float size, Color color, float x, float y, float w, float h, TextAlignmentOptions how)
        {
            RectTransform r = New("Text", parent);
            Put(r, x, y, w, h);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = like.font;
            t.fontSharedMaterial = like.fontSharedMaterial;
            t.fontSize = size;
            t.color = color;
            t.alignment = how;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.richText = false;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        internal static void Same(Image image, Image like)
        {
            image.sprite = like.sprite;
            image.type = like.type;
            image.color = like.color;
            image.material = like.material;
            image.pixelsPerUnitMultiplier = like.pixelsPerUnitMultiplier;
        }

        internal static TMP_Text Press(TMP_Text font, Transform parent, string text, float x, float y, float w, float h, Action act, Button? like)
        {
            RectTransform r = New("Button", parent);
            Put(r, x, y, w, h);
            var face = r.gameObject.AddComponent<Image>();
            if (like != null && like.targetGraphic is Image game) Same(face, game);
            else face.color = new Color(0.3f, 0.3f, 0.3f);
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = face;
            if (like != null) b.colors = like.colors;
            b.onClick.AddListener(() => act());
            return Write(font, r, text, 14f, Color.white, 0f, 0f, w, h, TextAlignmentOptions.Center);
        }

        internal static Color Solid(Color c) => new Color(c.r, c.g, c.b, 1f);
    }

    internal sealed class Pointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal Action<bool>? Over;
        public void OnPointerEnter(PointerEventData e) => Over?.Invoke(true);
        public void OnPointerExit(PointerEventData e) => Over?.Invoke(false);
    }
}
