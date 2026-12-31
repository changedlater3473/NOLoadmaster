using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Loadmaster
{
    /// <summary>The game's description box at the bottom, as high as its text instead of always the same.</summary>
    internal sealed class Description
    {
        private static readonly AccessTools.FieldRef<AircraftSelectionMenu, TMP_Text> Info = AccessTools.FieldRefAccess<AircraftSelectionMenu, TMP_Text>("info");
        private static readonly AccessTools.FieldRef<AircraftSelectionMenu, GameObject> Picture = AccessTools.FieldRefAccess<AircraftSelectionMenu, GameObject>("weaponImageArea");
        private const float Around = 24f, Least = 48f;

        private readonly TMP_Text _text;
        private readonly GameObject _picture;
        private readonly RectTransform _box;
        private readonly RectTransform? _frame;
        private readonly Vector2 _boxSize, _textSize, _frameSize, _framePlace;
        private string? _said;
        private float _width;
        private bool _fits, _pictured, _lists;

        private Description(TMP_Text text, GameObject picture, RectTransform box)
        {
            _text = text;
            _picture = picture;
            _box = box;
            _frame = box.Find("Lining") as RectTransform;
            _boxSize = box.sizeDelta;
            _textSize = text.rectTransform.sizeDelta;
            if (_frame == null) return;
            _frameSize = _frame.sizeDelta;
            _framePlace = _frame.anchoredPosition;
        }

        /// <summary>Null if the game's screen is built differently: then the box stays as it is.</summary>
        internal static Description? Find(AircraftSelectionMenu menu, Transform lists)
        {
            TMP_Text text = Info(menu);
            GameObject picture = Picture(menu);
            return text != null && picture != null && lists.parent is RectTransform box && box.name == "BottomPanel" && text.transform.IsChildOf(box) ? new Description(text, picture, box) : null;
        }

        /// <summary>lists: the game's row of weapon lists stands on top of the box, and the frame goes around both.</summary>
        internal void Fit(bool lists)
        {
            if (_box == null || _text == null) return;
            float width = _text.rectTransform.rect.width;
            bool pictured = _picture.activeSelf;
            if (_fits && _said == _text.text && _pictured == pictured && _lists == lists && Mathf.Abs(_width - width) < 0.5f) return;
            if (width < 50f) return; // not laid out yet
            _said = _text.text;
            _width = width;
            _pictured = pictured;
            _lists = lists;
            _fits = true;
            float text = string.IsNullOrWhiteSpace(_said) ? 0f : _text.GetPreferredValues(_said, width, 10000f).y;
            float high = Mathf.Max(text + Around, Least);
            if (pictured) high = Mathf.Max(high, ((RectTransform)_picture.transform).rect.height + Around);
            _text.rectTransform.sizeDelta = new Vector2(_text.rectTransform.sizeDelta.x, high - 10f);
            _box.sizeDelta = new Vector2(_box.sizeDelta.x, high);
            if (_frame != null)
            {
                _frame.sizeDelta = lists ? _frameSize : new Vector2(_frameSize.x, 0f);
                _frame.anchoredPosition = lists ? _framePlace : new Vector2(_framePlace.x, 0f);
            }
            LayoutRebuilder.MarkLayoutForRebuild(_box);
        }

        /// <summary>As the game has it. The widths belong to the game's layout.</summary>
        internal void Restore()
        {
            if (!_fits) return;
            _fits = false;
            if (_box == null || _text == null) return;
            _text.rectTransform.sizeDelta = new Vector2(_text.rectTransform.sizeDelta.x, _textSize.y);
            _box.sizeDelta = new Vector2(_box.sizeDelta.x, _boxSize.y);
            if (_frame != null)
            {
                _frame.sizeDelta = _frameSize;
                _frame.anchoredPosition = _framePlace;
            }
            LayoutRebuilder.MarkLayoutForRebuild(_box);
        }
    }
}
