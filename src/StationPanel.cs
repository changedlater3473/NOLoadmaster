using System;
using System.Collections.Generic;
using System.IO;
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
    /// Part of the game's own aircraft selection: the silhouette of the aircraft with a dot on every station. A click on a dot
    /// lists what fits there, right beside it; the choice goes through the game's own menu for that station. Font, frames and colours are taken from the game's screen.
    /// </summary>
    internal sealed class StationPanel : MonoBehaviour, IDragHandler, IEndDragHandler
    {
        // in units of 1/14 of the size of the game's letters
        private const float UpdateWide = 128f, Wide = 440f, Pad = 10f, Bar = 28f, Row = 28f, High = 340f, Dot = 19f, ArmWide = 18f, ArmLong = 46f, Side = 84f, FlagHigh = 17f;

        private static readonly AccessTools.FieldRef<StatusDisplay, Image> Background = AccessTools.FieldRefAccess<StatusDisplay, Image>("aircraftBackground");
        private static readonly AccessTools.FieldRef<StatusDisplay, List<PartStatusDisplay>> Parts = AccessTools.FieldRefAccess<StatusDisplay, List<PartStatusDisplay>>("statusDisplays");
        private static readonly AccessTools.FieldRef<AircraftSelectionMenu, GameObject> NoHangars = AccessTools.FieldRefAccess<AircraftSelectionMenu, GameObject>("noHangarsPanel");
        private static readonly AccessTools.FieldRef<AircraftSelectionMenu, Button> Fly = AccessTools.FieldRefAccess<AircraftSelectionMenu, Button>("flyButton");
        private static readonly AccessTools.FieldRef<AircraftSelectionMenu, Button> Donate = AccessTools.FieldRefAccess<AircraftSelectionMenu, Button>("contributeButton");
        private static Sprite? _disc;

        private sealed class Station
        {
            internal int Index;
            internal WeaponSelector Game = null!;
            internal readonly List<Image> Dots = new List<Image>();
        }

        /// <summary>A dot, and what hangs under it.</summary>
        private sealed class Place
        {
            internal Station Of = null!;
            internal float X, Y;
            internal int Points;
            internal Image Arm = null!;
            internal TMP_Text Count = null!;
        }

        private LoadoutSelector _screen = null!;
        private AircraftSelectionMenu _menu = null!;
        private Aircraft _plane = null!;
        private RectTransform _me = null!, _body = null!;
        private RectTransform? _views;
        private CanvasGroup _group = null!;
        private CanvasGroup? _row;
        private Description? _text;
        private TMP_Dropdown _model = null!, _saved = null!;
        private TMP_InputField _name = null!;
        private TMP_Text _message = null!, _title = null!, _fold = null!, _delete = null!, _save = null!, _update = null!;
        private readonly List<Station> _stations = new List<Station>();
        private Rect _drawing, _plan; // the black field, and the part of it for the aircraft: the flags stand beside it
        private readonly List<(int Of, TMP_Text Text, Image Pole, Image Line)> _flags = new List<(int, TMP_Text, Image, Image)>();
        private RectTransform _flagRoot = null!;
        private float _high, _next, _sure = -1f;
        private int _hover = -1, _frames, _looks;
        private Choice? _choice;
        private readonly List<Place> _places = new List<Place>();
        private string _hung = "-";
        private bool _allHere; // every station has a dot; else the game's row is still needed
        private Color _full, _empty, _marked;

        // ---- building ----

        internal static StationPanel? Build(LoadoutSelector screen)
        {
            var menu = screen.GetComponentInParent<AircraftSelectionMenu>();
            List<WeaponSelector> all = Stations.Selectors(screen);
            if (menu == null || all.Count == 0) return null;
            var go = new GameObject("Loadmaster stations", typeof(RectTransform), typeof(CanvasGroup), typeof(LayoutElement), typeof(Image));
            try
            {
                go.SetActive(false);
                go.transform.SetParent(menu.transform, false);
                go.GetComponent<LayoutElement>().ignoreLayout = true;
                var p = go.AddComponent<StationPanel>();
                p._screen = screen;
                p._menu = menu;
                p._plane = Stations.Plane(screen);
                p._model = Stations.Menu(all[0]);
                p.Make(all);
                p._text = Description.Find(menu, Stations.GameRow(screen));
                go.SetActive(true);
                return p;
            }
            catch
            {
                Destroy(go);
                throw;
            }
        }

        private void Make(List<WeaponSelector> all)
        {
            ColorTheme? theme = ThemeManager.Active != null ? ThemeManager.Active.ColorTheme : null;
            _full = theme != null ? Solid(theme.AllClear) : Color.green;
            _marked = theme != null ? Solid(theme.Warning) : new Color(1f, 0.69f, 0f);
            _empty = new Color(0.6f, 0.6f, 0.6f);
            _me = (RectTransform)transform;
            _me.anchorMin = _me.anchorMax = _me.pivot = Vector2.zero;
            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f; // until the game has laid out its screen and the place is known
            _me.localScale = Vector3.one * Mathf.Clamp(_model.captionText.fontSize / 14f, 0.8f, 1.5f);
            GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.08f, 0.88f);

            _body = New("Body", _me);
            _high = Bar + High + 4f * Pad + 2f * Row + 34f;
            Put(_body, 0f, 0f, Wide, _high);
            _drawing = new Rect(Pad, Bar + 6f, Wide - 2f * Pad, High);
            _plan = new Rect(_drawing.x + Side, _drawing.y, _drawing.width - 2f * Side, High);

            _title = Write(_me, "", 14f, Color.white, Pad, 0f, Wide - 50f, Bar, TextAlignmentOptions.Left);
            _fold = Press(_me, "", Wide - 34f, 4f, 28f, Bar - 8f, Fold, Fly(_menu));
            _update = Press(_me, "", Wide - 40f - UpdateWide, 4f, UpdateWide, Bar - 8f, Updater.Install, Donate(_menu));
            _update.fontSize = 12f;
            Updates();

            Drawing.Fit fit = Silhouette();
            for (int i = 0; i < all.Count; i++)
            {
                var s = new Station { Index = i, Game = all[i] };
                Watch(all[i].gameObject, i); // the game's menu lights up its dots too
                _stations.Add(s);
            }
            var spots = new List<(int, float, float)>();
            foreach (Station s in _stations)
                foreach (Hardpoint h in Stations.Set(s.Game).hardpoints)
                {
                    if (h.transform == null) continue;
                    Vector3 at = _plane.transform.InverseTransformPoint(h.transform.position);
                    spots.Add((s.Index, fit.Cx + fit.S * at.x, fit.Cy - fit.S * at.z));
                }
            float r = Dot / 2f;
            _flagRoot = New("Flags", _body);
            Put(_flagRoot, 0f, 0f, Wide, _high);
            RectTransform arms = New("Weapons", _body); // below all dots
            Put(arms, 0f, 0f, Wide, _high);
            foreach ((int index, float x, float down, int points) in Drawing.Spread(spots, Dot + 1f, _plan.x + r, _plan.y + r, _plan.xMax - r, _plan.yMax - r))
            {
                RectTransform dot = New("Station", _body);
                Put(dot, x - r, down - r, Dot, Dot);
                var face = dot.gameObject.AddComponent<Image>();
                face.sprite = Disc();
                var b = dot.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => Show(index, new Vector2(x, down)));
                Watch(dot.gameObject, index);
                _stations[index].Dots.Add(face);

                var arm = New("Weapon", arms).gameObject.AddComponent<Image>();
                arm.gameObject.SetActive(false);
                var press = arm.gameObject.AddComponent<Button>();
                press.transition = Selectable.Transition.None;
                press.onClick.AddListener(() => Show(index, new Vector2(x, down)));
                Watch(arm.gameObject, index);
                TMP_Text count = Write(dot, "", 15f, Color.black, 0f, 0f, Dot, Dot, TextAlignmentOptions.Center);
                count.fontStyle = FontStyles.Bold;
                count.overflowMode = TextOverflowModes.Overflow;
                _places.Add(new Place { Of = _stations[index], X = x, Y = down, Points = points, Arm = arm, Count = count });
            }
            string without = string.Join(", ", _stations.Where(s => s.Dots.Count == 0).Select(s => Stations.NameOf(s.Game)));
            _allHere = without == "";
            if (!_allHere) Plugin.Log?.LogInfo($"[Loadmaster] only in the game's row: {without}");

            float y = Bar + High + 2f * Pad, wide = Wide - 2f * Pad;
            _saved = Copy(_model, _body, Pad, y, wide, Row);
            _saved.onValueChanged.AddListener(Loading);
            y += Row + Pad;
            _name = Field(_body, Pad, y, wide - 176f, Row);
            _save = Press(_body, "Save", Wide - Pad - 168f, y, 80f, Row, Saving, Donate(_menu));
            _delete = Press(_body, "Delete", Wide - Pad - 80f, y, 80f, Row, Deleting, Fly(_menu));
            _message = Write(_body, "", 13f, _marked, Pad, y + Row + 2f, wide, 34f, TextAlignmentOptions.Left);
            _message.textWrappingMode = TextWrappingModes.Normal;
            List();
            if (Views.Works) Cameras(wide);
            Folded();
        }

        /// <summary>A row of views of the aircraft, there on a folded panel too.</summary>
        private void Cameras(float wide)
        {
            _views = New("Views", _me);
            var all = new (string, Action)[]
            {
                ("Quarter", () => Views.Pick(Views.View.Quarter)),
                ("Front", () => Views.Pick(Views.View.Front)),
                ("Side", Views.PickSide),
                ("Rear", () => Views.Pick(Views.View.Rear)),
                ("Above", () => Views.Pick(Views.View.Above)),
            };
            float each = (wide - 4f * (all.Length - 1)) / all.Length;
            for (int i = 0; i < all.Length; i++) Press(_views, all[i].Item1, i * (each + 4f), 0f, each, Row - 4f, all[i].Item2, Donate(_menu)).fontSize = 12f;
        }

        private static Color Solid(Color c) => Native.Solid(c);

        private static RectTransform New(string name, Transform parent) => Native.New(name, parent);

        private static void Put(RectTransform t, float x, float y, float w, float h) => Native.Put(t, x, y, w, h);

        private TMP_Text Write(Transform parent, string text, float size, Color color, float x, float y, float w, float h, TextAlignmentOptions how) => Native.Write(_model.captionText, parent, text, size, color, x, y, w, h, how);

        private TMP_Text Press(Transform parent, string text, float x, float y, float w, float h, Action act, Button like) => Native.Press(_model.captionText, parent, text, x, y, w, h, act, like);

        private TMP_InputField Field(Transform parent, float x, float y, float w, float h)
        {
            RectTransform r = New("Name", parent);
            r.gameObject.SetActive(false); // it wants its parts before it wakes up
            Put(r, x, y, w, h);
            var face = r.gameObject.AddComponent<Image>();
            face.color = new Color(0f, 0f, 0f, 0.6f);
            RectTransform area = New("Area", r);
            Put(area, 8f, 0f, w - 16f, h);
            area.gameObject.AddComponent<RectMask2D>();
            TMP_Text text = Write(area, "", 14f, _model.captionText.color, 0f, 0f, w - 16f, h, TextAlignmentOptions.Left);
            text.overflowMode = TextOverflowModes.Overflow;
            TMP_Text hint = Write(area, "Name for this loadout", 14f, _empty, 0f, 0f, w - 16f, h, TextAlignmentOptions.Left);
            var f = r.gameObject.AddComponent<TMP_InputField>();
            f.targetGraphic = face;
            f.colors = _model.colors;
            f.textViewport = area;
            f.textComponent = text;
            f.placeholder = hint;
            f.fontAsset = text.font;
            f.pointSize = 14f;
            f.richText = false;
            f.lineType = TMP_InputField.LineType.SingleLine;
            f.characterLimit = LoadoutFile.LongestName;
            f.customCaretColor = true;
            f.caretColor = Color.white;
            f.onValueChanged.AddListener(_ => Names());
            f.onSubmit.AddListener(_ => Saving());
            r.gameObject.SetActive(true);
            return f;
        }

        /// <summary>A copy of a game menu, list, scroll bar and all. The rest of what may hang on it stays behind.</summary>
        private static TMP_Dropdown Copy(TMP_Dropdown like, Transform parent, float x, float y, float w, float h)
        {
            var cage = new GameObject("Cage");
            try
            {
                cage.SetActive(false); // nothing in the copy may wake up before it is cleaned
                TMP_Dropdown d = Instantiate(like, cage.transform);
                foreach (WeaponSelector s in d.GetComponentsInChildren<WeaponSelector>(true)) DestroyImmediate(s);
                foreach (LayoutElement l in d.GetComponents<LayoutElement>()) DestroyImmediate(l);
                foreach (LayoutGroup l in d.GetComponents<LayoutGroup>()) DestroyImmediate(l);
                foreach (ContentSizeFitter l in d.GetComponents<ContentSizeFitter>()) DestroyImmediate(l);
                foreach (Transform t in d.transform)
                    if (t != d.template && t.GetComponentInChildren<Button>(true) != null) t.gameObject.SetActive(false);
                d.onValueChanged = new TMP_Dropdown.DropdownEvent();
                d.transform.SetParent(parent, false);
                d.transform.localScale = Vector3.one;
                d.transform.localRotation = Quaternion.identity;
                Put((RectTransform)d.transform, x, y, w, h);
                d.gameObject.SetActive(true);
                return d;
            }
            finally
            {
                Destroy(cage);
            }
        }

        private static Sprite Disc()
        {
            if (_disc != null) return _disc;
            const int n = 48;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - 23.5f) * (x - 23.5f) + (y - 23.5f) * (y - 23.5f));
                    float shade = Mathf.Clamp01(19.5f - d); // dark rim, so it shows on a bright silhouette
                    t.SetPixel(x, y, new Color(shade, shade, shade, Mathf.Clamp01(23.5f - d)));
                }
            t.Apply(false, true);
            _disc = Sprite.Create(t, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f);
            _disc.hideFlags = HideFlags.HideAndDontSave;
            return _disc;
        }

        // ---- the silhouette ----

        /// <summary>Draws it and says how aircraft metres come to the panel (y down is taken care of by the caller).</summary>
        private Drawing.Fit Silhouette()
        {
            Rect outline = Outline(_plane);
            Sprite? sprite = null;
            Color color = Color.white;
            Vector2 size = default;
            Drawing.Fit? parts = null;
            GameObject prefab = _plane.definition.aircraftParameters.StatusDisplay;
            if (prefab != null)
            {
                var cage = new GameObject("Cage", typeof(RectTransform));
                cage.SetActive(false); // it never wakes up, only its picture is wanted
                try
                {
                    var hud = Instantiate(prefab, cage.transform).GetComponentInChildren<StatusDisplay>(true);
                    Image? back = hud != null ? Background(hud) : null;
                    if (back != null && back.sprite != null)
                    {
                        sprite = back.sprite;
                        size = back.rectTransform.rect.size;
                        if (size.x < 1f || size.y < 1f) size = sprite.rect.size;
                        if (back.preserveAspect)
                        {
                            Vector2 raw = sprite.rect.size;
                            size = raw * Mathf.Min(size.x / raw.x, size.y / raw.y);
                        }
                        parts = Drawing.Match(Pairs(hud!, back.rectTransform));
                    }
                }
                finally
                {
                    Destroy(cage);
                }
            }
            string how = "parts";
            if (sprite == null || (parts == null && Mathf.Abs(Mathf.Log(size.x / size.y / (outline.width / outline.height))) > 0.3f)) // none, or not seen from above
            {
                how = "map icon";
                parts = null;
                sprite = _plane.definition.mapIcon;
                color = new Color(0.75f, 0.75f, 0.75f);
                size = sprite != null ? sprite.rect.size : outline.size;
            }
            else if (parts == null) how = "outline";

            float k = Mathf.Min(_plan.width / size.x, _plan.height / size.y);
            Vector2 mid = _drawing.center;
            RectTransform ground = New("Ground", _body); // the game draws its silhouettes on black
            Put(ground, _drawing.x, _drawing.y, _drawing.width, _drawing.height);
            var black = ground.gameObject.AddComponent<Image>();
            black.color = Color.black;
            black.raycastTarget = false;
            if (sprite != null)
            {
                RectTransform r = New("Silhouette", _body);
                Put(r, mid.x - size.x * k / 2f, mid.y - size.y * k / 2f, size.x * k, size.y * k);
                var image = r.gameObject.AddComponent<Image>();
                image.sprite = sprite;
                image.color = color;
                image.raycastTarget = false;
            }
            Plugin.Log?.LogInfo($"[Loadmaster] {_plane.definition.unitName}: silhouette by {how}");
            if (parts is { } f) return new Drawing.Fit { S = f.S * k, Cx = mid.x + f.Cx * k, Cy = mid.y - f.Cy * k };
            float s = Mathf.Min(size.x * k / outline.width, size.y * k / outline.height);
            return new Drawing.Fit { S = s, Cx = mid.x - outline.center.x * s, Cy = mid.y + outline.center.y * s };
        }

        /// <summary>The middle of each part of the aircraft and of the same part in the picture; the game gives them the same names.</summary>
        private List<(float, float, float, float)> Pairs(StatusDisplay hud, RectTransform back)
        {
            var real = new Dictionary<string, UnitPart>();
            foreach (UnitPart p in _plane.GetComponentsInChildren<UnitPart>(true)) real[p.gameObject.name] = p;
            var pairs = new List<(float, float, float, float)>();
            foreach (PartStatusDisplay d in Parts(hud))
            {
                if (d.partImage == null || !real.TryGetValue(d.partImage.gameObject.name, out UnitPart part) || !part.TryGetComponent(out MeshRenderer mesh)) continue;
                Vector3 at = _plane.transform.InverseTransformPoint(mesh.transform.TransformPoint(mesh.localBounds.center));
                RectTransform r = d.partImage.rectTransform;
                Vector3 drawn = back.InverseTransformPoint(r.TransformPoint(r.rect.center)) - (Vector3)back.rect.center;
                pairs.Add((at.x, at.z, drawn.x, drawn.y));
            }
            return pairs;
        }

        private static Rect Outline(Aircraft ac)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (MeshRenderer r in ac.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || r.GetComponentInParent<Weapon>() != null) continue;
                Bounds b = r.localBounds;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 p = b.center + Vector3.Scale(b.extents, new Vector3((k & 1) * 2 - 1, (k & 2) - 1, (k & 4) / 2 - 1));
                    p = ac.transform.InverseTransformPoint(r.transform.TransformPoint(p));
                    x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z);
                }
            }
            float w = Mathf.Max(ac.definition.width, 1f), l = Mathf.Max(ac.definition.length, 1f);
            return x1 - x0 < 0.5f * w || x1 - x0 > 1.6f * w || z1 - z0 < 0.5f * l || z1 - z0 > 1.6f * l
                ? new Rect(-w / 2f, -l / 2f, w, l) // something odd is in there: the size the game states
                : new Rect(x0, z0, x1 - x0, z1 - z0);
        }

        // ---- running ----

        private void Update()
        {
            try
            {
                if (_screen == null || _plane == null || Stations.Plane(_screen) != _plane) { Destroy(gameObject); return; }
                if (++_frames == 3) Settle();
                bool cargo = CargoOpen, closed = cargo || NoHangars(_menu).activeInHierarchy, aside = _frames < 3 || closed; // the game's own windows go first
                if (aside && _choice != null) _choice.Close();
                _group.alpha = aside ? 0f : 1f;
                _group.blocksRaycasts = _group.interactable = !aside;
                // the cargo menu hangs in the game's row, so the row is back while that is open
                bool lists = closed || !_allHere || !Stations.HideRow.Value || !Stations.Open.Value || UiPlus.Shown;
                Lists(lists);
                if (cargo || UiPlus.Shown) _text?.Restore();
                else _text?.Fit(lists);
                if (_sure > 0f && Time.unscaledTime > _sure) Unsure();
                if (Time.unscaledTime < _next) return;
                _next = Time.unscaledTime + 0.1f;
                Updates();
                Follow();
                Beside();
            }
            catch (Exception e)
            {
                enabled = false;
                Stations.Failed(this, e);
            }
        }

        private bool CargoOpen => Stations.GameRow(_screen).GetComponentInChildren<CargoManagerUI>() != null;

        private void OnDisable() => GameScreen();

        /// <summary>The game's lists and description as the game has them.</summary>
        internal void GameScreen()
        {
            Lists(true);
            _text?.Restore();
        }

        /// <summary>Shows or hides the game's own row of weapon lists. It stays in use: every choice still goes through it. The description under it stays.</summary>
        private void Lists(bool show)
        {
            if (show && _row == null) return;
            if (_row == null)
            {
                GameObject row = Stations.GameRow(_screen).gameObject;
                _row = row.TryGetComponent(out CanvasGroup there) ? there : row.AddComponent<CanvasGroup>();
            }
            _row.alpha = show ? 1f : 0f;
            _row.blocksRaycasts = show;
            if (show) _row = null;
        }

        /// <summary>The button for a new version stands in the title bar, so it is there on a folded panel too.</summary>
        private void Updates()
        {
            Updater.Step now = Updater.Now;
            var button = _update.GetComponentInParent<Button>(true);
            button.gameObject.SetActive(now != Updater.Step.Nothing);
            button.interactable = now == Updater.Step.Found || now == Updater.Step.Failed;
            _update.text = now switch
            {
                Updater.Step.Found => $"Update to {Updater.Found!.Version}",
                Updater.Step.Loading => "Updating...",
                Updater.Step.Ready => "Restart the game",
                Updater.Step.Failed => "Failed. Try again",
                _ => "",
            };
            _title.rectTransform.sizeDelta = new Vector2(Wide - 50f - (now == Updater.Step.Nothing ? 0f : UpdateWide + 6f), Bar);
        }

        /// <summary>The panel shows what the game's own row of menus says, whoever changed it.</summary>
        private void Follow()
        {
            List<WeaponSelector> all = Stations.Selectors(_screen);
            foreach (Station s in _stations)
            {
                int use = Stations.InUse(all, s.Index);
                bool marked = use == _hover, blocked = !Stations.Menu(all[use]).interactable;
                Color color = marked ? _marked : s.Game.GetValue() != null ? _full : _empty;
                if (blocked) color.a = 0.35f;
                foreach (Image dot in s.Dots) dot.color = color;
            }
            Weapons();
            foreach (Place p in _places) p.Arm.color = p.Of.Dots[0].color;
            foreach (var f in _flags)
            {
                Color c = f.Of == _hover ? _marked : _full;
                f.Text.color = f.Pole.color = c;
                f.Line.color = new Color(c.r, c.g, c.b, f.Of == _hover ? 1f : 0.45f);
            }
            if (_hover < 0) _title.text = _plane.definition.unitName;
            else
            {
                WeaponMount mount = all[_hover].GetValue();
                _title.text = $"{Stations.NameOf(all[_hover])}: {(!Stations.Menu(all[_hover]).interactable ? "blocked by another station" : mount == null ? "empty" : mount.mountName)}";
            }
        }

        /// <summary>The shape of what is loaded, nose forward, under each dot, and how many in the dot.</summary>
        private void Weapons()
        {
            List<WeaponMount> loaded = _places.ConvertAll(p => p.Of.Game.GetValue());
            List<WeaponSelector> all = Stations.Selectors(_screen);
            string now = string.Join("|", loaded.Select((m, i) => Stations.InUse(all, _places[i].Of.Index) + (m == null ? "" : m.jsonKey)));
            if (now == _hung) return;
            _hung = now;
            List<Sprite?> drawn = loaded.ConvertAll(m => m != null && m.info != null && m.info.weaponIcon != null ? Shapes.Of(m.info.weaponIcon, ArmWide, ArmLong) : null);
            List<(float X, float Y)> at = Drawing.Hang(_places.Select((p, i) => (p.X, p.Y, drawn[i] != null)).ToList(), Dot, ArmWide, ArmLong, _plan.x, _plan.y, _plan.xMax, _plan.yMax);
            for (int i = 0; i < _places.Count; i++)
            {
                Place p = _places[i];
                Sprite? s = drawn[i];
                p.Arm.gameObject.SetActive(s != null);
                if (s != null)
                {
                    Vector2 size = Shapes.Size(s);
                    p.Arm.sprite = s;
                    // next to its dot, also when it is shorter than others
                    Put(p.Arm.rectTransform, at[i].X + (ArmWide - size.x) / 2f, at[i].Y < p.Y ? at[i].Y + ArmLong - size.y : at[i].Y, size.x, size.y);
                }
                WeaponMount m = loaded[i];
                int n = m == null ? 0 : m.ammo * p.Points;
                p.Count.text = n < 2 || n > 99 || m!.info == null || m.info.gun || m.info.energy || m.info.cargo || m.info.troops ? "" : n.ToString();
            }
            Flags(all, loaded);
        }

        /// <summary>The name of what is loaded, beside the aircraft, with a line to its station. A mirrored pair has one.</summary>
        private void Flags(List<WeaponSelector> all, List<WeaponMount> loaded)
        {
            foreach (Transform t in _flagRoot) Destroy(t.gameObject);
            _flags.Clear();
            _hover = -1; // the flag pointed at is gone
            var of = new List<int>();
            var names = new List<string>();
            var dots = new List<List<(float, float)>>();
            for (int i = 0; i < _places.Count; i++)
            {
                WeaponMount m = loaded[i];
                if (m == null) continue;
                int use = Stations.InUse(all, _places[i].Of.Index), at = of.IndexOf(use);
                if (at < 0)
                {
                    at = of.Count;
                    of.Add(use);
                    names.Add(Drawing.Designation(m.mountName, m.info != null ? m.info.shortName : null, m.info != null && m.info.gun));
                    dots.Add(new List<(float, float)>());
                }
                dots[at].Add((_places[i].X, _places[i].Y));
            }
            List<(bool Left, float Y, float ToX, float ToY)> stand = Drawing.Flags(dots, _plan.x, _plan.xMax, _drawing.y + 4f + FlagHigh / 2f, _drawing.yMax - 4f - FlagHigh / 2f, FlagHigh + 3f);
            for (int i = 0; i < of.Count; i++)
            {
                (bool left, float y, float toX, float toY) = stand[i];
                int index = of[i];
                var to = new Vector2(toX, toY);
                TMP_Text text = Write(_flagRoot, names[i], 11f, _full, 0f, 0f, Side, FlagHigh, TextAlignmentOptions.Center);
                float w = Mathf.Min(text.GetPreferredValues(names[i]).x + 9f, Side - 4f), x = left ? _plan.x - w - 2f : _plan.xMax + 2f;

                var line = New("Line", _flagRoot).gameObject.AddComponent<Image>();
                line.raycastTarget = false;
                Vector2 from = new Vector2(left ? x + w : x, y), way = to - from;
                RectTransform r = line.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
                r.pivot = new Vector2(0f, 0.5f);
                r.anchoredPosition = new Vector2(from.x, -from.y);
                r.sizeDelta = new Vector2(way.magnitude, 1.2f);
                r.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-way.y, way.x) * Mathf.Rad2Deg);

                RectTransform flag = New("Flag", _flagRoot);
                Put(flag, x, y - FlagHigh / 2f, w, FlagHigh);
                var ground = flag.gameObject.AddComponent<Image>();
                ground.color = new Color(0.1f, 0.2f, 0.13f, 1f);
                var b = flag.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => Show(index, to));
                Watch(flag.gameObject, index);
                RectTransform pole = New("Pole", flag);
                Put(pole, left ? w - 2f : 0f, 0f, 2f, FlagHigh);
                var edge = pole.gameObject.AddComponent<Image>();
                edge.raycastTarget = false;
                text.transform.SetParent(flag, false);
                Put(text.rectTransform, left ? 2f : 4f, 0f, w - 6f, FlagHigh);
                _flags.Add((index, text, edge, line));
            }
        }

        private void Watch(GameObject on, int index)
        {
            var w = on.AddComponent<Pointer>();
            w.Over = over =>
            {
                int use = Stations.InUse(Stations.Selectors(_screen), index);
                if (over) _hover = use;
                else if (_hover == use) _hover = -1;
                _next = 0f;
            };
        }

        /// <summary>What fits on the station, beside its dot. Pointing at a line shows the weapon in the game's own info box.</summary>
        private void Show(int index, Vector2 at)
        {
            if (_choice != null) _choice.Close();
            List<WeaponSelector> all = Stations.Selectors(_screen);
            int use = Stations.InUse(all, index);
            WeaponSelector game = all[use];
            TMP_Dropdown menu = Stations.Menu(game);
            _message.text = "";
            if (!menu.interactable)
            {
                _message.text = $"{Stations.Set(game).name}: blocked by another station";
                return;
            }
            var lines = new List<Choice.Line>();
            for (int i = 0; i < menu.options.Count; i++)
            {
                int value = i;
                lines.Add(new Choice.Line
                {
                    Text = menu.options[i].text,
                    Color = i == menu.value ? _full : Color.white,
                    Closes = true,
                    Act = () => menu.value = value, // as if chosen in the game's own menu
                    Hover = game.HoverWeapon,
                });
            }
            int current = menu.value;
            if (game.TryGetUnitCargo(out _)) lines.Insert(0, new Choice.Line { Text = "> Manage cargo", Color = _marked, Closes = true, Act = game.ManageCargo });
            if (use + 1 < all.Count && !all[use + 1].gameObject.activeSelf)
                lines.Insert(0, new Choice.Line
                {
                    Text = "> Left and right apart",
                    Color = _marked,
                    Closes = true,
                    Act = () =>
                    {
                        game.SplitSymmetry();
                        Show(index, at); // now only the side that was clicked
                    },
                });
            current += lines.Count - menu.options.Count;
            _choice = Choice.Open(_me, _model.captionText, Stations.NameOf(game), lines, current, at, Dot / 2f + 6f);
        }

        // ---- place and fold ----

        private static bool Dragged => Stations.Left.Value >= 0f && Stations.Bottom.Value >= 0f;

        /// <summary>Where it was dragged to, else the middle of the screen.</summary>
        private void Settle()
        {
            Rect all = ((RectTransform)_me.parent).rect;
            Vector2 size = _me.sizeDelta * _me.localScale.x;
            Move(Dragged ? new Vector2(Stations.Left.Value * all.width, Stations.Bottom.Value * all.height) : (all.size - size) / 2f);
            Plugin.Log?.LogInfo($"[Loadmaster] panel at {_me.anchoredPosition}, {size} of {all.size}, hidden by cargo {CargoOpen}, by the hangar note {NoHangars(_menu).activeInHierarchy}");
        }

        /// <summary>UI Plus docks its list of aircraft to the left edge, some frames later than this panel is there. The place saved from dragging is kept for when the list is not.</summary>
        private void Beside()
        {
            if (!UiPlus.Here || _looks > 50) return; // five seconds
            _looks++;
            float list = UiPlus.ListWidth(_menu, (RectTransform)_me.parent);
            if (list <= 0f) return;
            _looks = 99;
            if (_me.anchoredPosition.x < list + 10f) Move(new Vector2(list + 10f, _me.anchoredPosition.y));
        }

        private void Move(Vector2 at)
        {
            Rect all = ((RectTransform)_me.parent).rect;
            Vector2 size = _me.sizeDelta * _me.localScale.x;
            _me.anchoredPosition = new Vector2(Mathf.Clamp(at.x, 0f, Mathf.Max(all.width - size.x, 0f)), Mathf.Clamp(at.y, 0f, Mathf.Max(all.height - size.y, 0f)));
        }

        public void OnDrag(PointerEventData e)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            Move(_me.anchoredPosition + e.delta / Mathf.Max(canvas.rootCanvas.scaleFactor, 0.01f));
        }

        public void OnEndDrag(PointerEventData e)
        {
            Rect all = ((RectTransform)_me.parent).rect;
            Stations.Left.Value = _me.anchoredPosition.x / all.width;
            Stations.Bottom.Value = _me.anchoredPosition.y / all.height;
            Stations.Config.Save();
        }

        private void Fold()
        {
            Stations.Open.Value = !Stations.Open.Value;
            Stations.Config.Save();
            Folded();
            if (Dragged) Move(_me.anchoredPosition);
            else Settle();
        }

        private void Folded()
        {
            bool open = Stations.Open.Value;
            _body.gameObject.SetActive(open);
            float high = open ? _high : Bar;
            if (_views != null) Put(_views, Pad, open ? high : high + 2f, Wide - 2f * Pad, Row - 4f);
            _me.sizeDelta = new Vector2(Wide, high + (_views != null ? Row + 2f : 0f));
            _fold.text = open ? "-" : "+";
        }

        // ---- named loadouts ----

        private string Aircraft => _plane.definition.jsonKey;

        private string Typed => LoadoutFile.CleanName(_name.text).Trim();

        private List<SavedLoad> _ready = new List<SavedLoad>();

        private void List()
        {
            try
            {
                _ready = Stations.Ready(_screen);
            }
            catch (Exception e)
            {
                _ready = new List<SavedLoad>();
                Plugin.Log?.LogError($"[Loadmaster] no ready-made loadouts: {e}");
            }
            List<SavedLoad> mine = Stations.File.For(Aircraft);
            _saved.ClearOptions();
            _saved.AddOptions(new[] { mine.Count == 0 ? "Load a loadout" : $"Load a loadout ({mine.Count} saved)" }.Concat(_ready.Select(l => "Ready-made: " + l.Name)).Concat(mine.Select(l => l.Name)).ToList());
            _saved.SetValueWithoutNotify(0);
            _saved.interactable = _ready.Count + mine.Count > 0;
            Names();
        }

        private void Names()
        {
            bool there = Typed != "" && Stations.File.Find(Aircraft, Typed) != null;
            _save.text = there ? "Replace" : "Save";
            _save.GetComponentInParent<Button>(true).interactable = Typed != "";
            _delete.GetComponentInParent<Button>(true).interactable = there;
            Unsure();
        }

        private void Unsure()
        {
            _sure = -1f;
            _delete.text = "Delete";
        }

        private void Loading(int value)
        {
            if (value <= 0) return;
            bool ready = value <= _ready.Count;
            SavedLoad load = ready ? _ready[value - 1] : Stations.File.For(Aircraft)[value - 1 - _ready.Count];
            _saved.SetValueWithoutNotify(0); // so the same one can be chosen again
            _message.text = Stations.Load(_screen, load);
            if (ready) Plugin.Log?.LogInfo($"[Loadmaster] ready-made {load.Name} for {load.Aircraft}: {string.Join(", ", load.Stations.Select(s => s.Mount == "" ? "-" : s.Mount))}");
            _name.SetTextWithoutNotify(ready ? "" : load.Name);
            Names();
            _next = 0f;
        }

        private void Saving()
        {
            string name = Typed;
            if (name == "") return;
            Write(() => Stations.File.Put(Stations.Snapshot(_screen, name)), $"{name} saved");
        }

        private void Deleting()
        {
            if (!(Stations.File.Find(Aircraft, Typed) is { } load)) return;
            if (_sure < 0f)
            {
                _sure = Time.unscaledTime + 4f;
                _delete.text = "Sure?";
                return;
            }
            Write(() => Stations.File.Delete(load), $"{load.Name} deleted");
        }

        private void Write(Action act, string done)
        {
            try
            {
                act();
                _message.text = done;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _message.text = "The loadout file can not be written";
                Plugin.Log?.LogError($"[Loadmaster] {e.Message}");
            }
            List();
        }
    }
}
