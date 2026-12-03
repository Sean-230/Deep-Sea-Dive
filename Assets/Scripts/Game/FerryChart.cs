using System;
using System.Collections.Generic;
using DeepSeaDive.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.Game
{
    // The sea chart (GDD 18.1): the map from above with the ferry, the diver, the containers, the signal and the Heart.
    // Beside the ferry board, or centred while Rowan steers. Every marker has its own shape, so none needs its colour to be read.
    public class FerryChart : MonoBehaviour
    {
        // Trash sits between the containers and the signal, so its key row comes after the two container rows.
        public enum Kind { Ferry, You, Closed, Opened, Trash, Signal, Heart }

        const float Picture = 720, Pad = 24, Header = 74, RowGap = 12, MarkSize = 30, TextX = 48, DotSize = 12, DotKeySize = 14;
        const float BoardWidth = 978, BoardHeight = 842, BoardX = -455, HelmWidth = 1100, HelmHeight = 918;
        static readonly Color Ink = new Color32(0x06, 0x0C, 0x0F, 255), Deep = new Color32(0x0B, 0x14, 0x18, 255);
        static readonly Color Brass = new Color32(0xE2, 0xA9, 0x3B, 255), Muted = new Color32(0x8F, 0xA3, 0xAA, 255);
        static readonly Color Bright = new Color32(0xE8, 0xEE, 0xF0, 255);
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        class Key
        {
            public RectTransform row, icon;
            public TMP_Text words;
        }

        class Pin
        {
            public RectTransform root, first, second;     // first: closed, signal or heart; second: opened
            public TMP_Text metres;                       // null for the Heart
        }

        Canvas canvas;
        TMP_FontAsset font;
        Image dim;
        RectTransform frame, scaleBar, ferry, youMark, heart;
        TMP_Text title, subtitle, north, scaleLabel, footer;
        RawImage chart;
        RectTransform dotRoot;      // the loose-trash dots: a node of its own, first among the markers, so they draw under them
        Pin signal;
        Key[] keys;
        readonly List<Pin> pins = new List<Pin>();
        readonly List<RectTransform> rings = new List<RectTransform>(), dots = new List<RectTransform>();

        public bool Shown => canvas.enabled;
        public int BoxesShown { get; private set; }

        public static FerryChart Create(TMP_FontAsset font)
        {
            var go = new GameObject("FerryChart", typeof(Canvas), typeof(CanvasScaler));
            var view = go.AddComponent<FerryChart>();
            view.canvas = go.GetComponent<Canvas>();
            view.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            view.canvas.sortingOrder = 10;      // over the ferry board's backdrop, beside its panel
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            view.font = font;

            view.dim = Img(go.transform, "Dim", null, new Color(0, 0, 0, 0.45f));
            Stretch(view.dim.rectTransform, 0);
            view.frame = Node("Frame", go.transform);
            Stretch(Img(view.frame, "Brass", null, Brass).rectTransform, 0);
            var back = Img(view.frame, "Back", null, Deep).rectTransform;     // the opaque panel, 2 px of brass around it
            Stretch(back, 2);
            view.title = view.Text(back, "Title", 36, Color.white, TextAlignmentOptions.TopLeft, true);
            view.subtitle = view.Text(back, "Subtitle", 24, Muted, TextAlignmentOptions.TopLeft);
            var picture = Node("Chart", back);
            view.chart = picture.gameObject.AddComponent<RawImage>();
            view.chart.raycastTarget = false;
            picture.gameObject.AddComponent<RectMask2D>();     // markers at the edge stay inside the picture
            view.north = view.Text(back, "North", 36, Color.white, TextAlignmentOptions.TopRight, true);
            view.scaleBar = Img(picture, "ScaleBar", null, Color.white).rectTransform;
            view.scaleBar.pivot = new Vector2(0, 0.5f);
            view.scaleLabel = view.Text(picture, "ScaleLabel", 20, Color.white, TextAlignmentOptions.BottomLeft, true);
            view.scaleLabel.rectTransform.pivot = new Vector2(0, 0);
            view.dotRoot = Node("Dots", picture);
            view.dotRoot.sizeDelta = Vector2.one * Picture;     // the same middle and size as the picture, so positions match the markers

            view.keys = new Key[7];
            for (int i = 0; i < view.keys.Length; i++)
            {
                var kind = (Kind)i;
                var row = Node("Key" + kind, back);
                float size = kind == Kind.Trash ? DotKeySize : MarkSize;
                view.keys[i] = new Key { row = row, icon = view.Mark(row, kind, size, "Icon"), words = view.Text(row, "Words", 26, Bright, TextAlignmentOptions.MidlineLeft) };
            }
            view.footer = view.Text(back, "Footer", 26, Bright, TextAlignmentOptions.MidlineLeft);
            view.footer.text = UIStrings.MapClose;

            view.ferry = view.Mark(picture, Kind.Ferry, 40, "Ferry");
            Node("Bow", view.ferry).anchoredPosition = new Vector2(0, 20);     // where the bow points: the arrow's tip
            view.youMark = view.Mark(picture, Kind.You, 36, "You");
            view.signal = view.MakePin("Signal", picture, Kind.Signal, null, 34, true);
            view.heart = view.Mark(picture, Kind.Heart, 36, "Heart");

            view.canvas.enabled = false;
            return view;
        }

        // ---------------------------------------------------------------- markers

        // Each marker: a dark halo, then the shape in its colour. Signal and Heart also get a ring that pulses.
        RectTransform Mark(Transform parent, Kind kind, float size, string name)
        {
            var node = Node(name, parent);
            node.sizeDelta = Vector2.one * size;
            if (kind == Kind.Signal || kind == Kind.Heart) rings.Add(Stretched(node, "Ring", ShapeSprite("ring", RingForm, 0), Colour(kind)));
            Stretched(node, "Halo", ShapeSprite(kind + "halo", Form(kind), 3), Ink);
            Stretched(node, "Glyph", ShapeSprite(kind.ToString(), Form(kind), 0), Colour(kind));
            return node;
        }

        RectTransform Stretched(RectTransform parent, string name, Sprite sprite, Color colour)
        {
            var r = Img(parent, name, sprite, colour).rectTransform;
            Stretch(r, 0);
            return r;
        }

        // A marker with its distance in metres: containers and the signal. A second shape (opened) is switched with the first.
        Pin MakePin(string name, Transform parent, Kind first, Kind? second, float size, bool labelled)
        {
            var pin = new Pin { root = Node(name, parent) };
            pin.first = Mark(pin.root, first, size, first.ToString());
            if (second.HasValue) pin.second = Mark(pin.root, second.Value, size, second.Value.ToString());
            if (labelled)
            {
                pin.metres = Text(pin.root, "Metres", 20, Color.white, TextAlignmentOptions.MidlineLeft, true);
                pin.metres.rectTransform.pivot = new Vector2(0, 0.5f);
                pin.metres.rectTransform.anchoredPosition = new Vector2(size / 2 + 6, 0);
                pin.metres.rectTransform.sizeDelta = new Vector2(120, 30);
            }
            return pin;
        }

        static Color Colour(Kind kind) => kind switch
        {
            Kind.Ferry => Bright,
            Kind.You => new Color32(0xFF, 0xD9, 0x4D, 255),
            Kind.Closed => new Color32(0xFF, 0x8C, 0x26, 255),
            Kind.Opened => new Color32(0x73, 0x80, 0x85, 255),
            Kind.Trash => new Color32(0xC8, 0xE6, 0xA0, 255),
            Kind.Signal => new Color32(0x7F, 0xD0, 0xE0, 255),
            _ => new Color32(0x5F, 0xBF, 0x8F, 255),
        };

        // Shapes are made once from formulas (x and y from -1 to 1, y up) and cached. 'grow' widens them for the halo.
        static Func<float, float, bool> Form(Kind kind) => kind switch
        {
            Kind.Ferry => (x, y) => InPolygon(x, y, 0, 0.95f, 0.62f, -0.75f, 0, -0.3f, -0.62f, -0.75f),
            Kind.You => (x, y) => InPolygon(x, y, 0, 1f, 0.22f, 0.72f, -0.22f, 0.72f) || Ring(x, y, 0, 0.5f) || Ring(x, y, 0.66f, 0.8f),
            Kind.Closed => (x, y) => Math.Abs(x) <= 0.78f && Math.Abs(y) <= 0.78f && Math.Abs(x) > 0.12f && Math.Abs(y) > 0.12f,
            Kind.Opened => (x, y) => Math.Abs(x) <= 0.78f && Math.Abs(y) <= 0.78f && (Math.Abs(x) >= 0.5f || Math.Abs(y) >= 0.5f),
            Kind.Trash => (x, y) => Ring(x, y, 0, 1f),     // the only solid round mark on the chart
            Kind.Signal => (x, y) => Math.Abs(x) + Math.Abs(y) <= 0.95f,
            _ => (x, y) => InPolygon(x, y, 0.9f, 0, 0.45f, 0.78f, -0.45f, 0.78f, -0.9f, 0, -0.45f, -0.78f, 0.45f, -0.78f),
        };

        static readonly Func<float, float, bool> RingForm = (x, y) => Ring(x, y, 0.72f, 0.95f);

        static Sprite ShapeSprite(string key, Func<float, float, bool> inside, int grow)
        {
            key += grow;
            if (sprites.TryGetValue(key, out var made) && made) return made;     // Unity destroys them between plays
            const int N = 64;
            var pixels = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    bool on = false;
                    for (int dy = -grow; dy <= grow && !on; dy++)
                        for (int dx = -grow; dx <= grow && !on; dx++)
                            on = inside((x + dx + 0.5f) / N * 2 - 1, (y + dy + 0.5f) / N * 2 - 1);
                    pixels[y * N + x] = on ? Color.white : Color.clear;
                }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(pixels);
            tex.Apply();
            return sprites[key] = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        }

        // The ring between two radii (as fractions of the marker's half size).
        static bool Ring(float x, float y, float inner, float outer)
        {
            float r2 = x * x + y * y;
            return r2 >= inner * inner && r2 <= outer * outer;
        }

        // Even-odd test: the point inside the polygon given as x, y pairs.
        static bool InPolygon(float x, float y, params float[] p)
        {
            bool inside = false;
            for (int i = 0, j = p.Length / 2 - 1; i < p.Length / 2; j = i++)
            {
                float xi = p[2 * i], yi = p[2 * i + 1], xj = p[2 * j], yj = p[2 * j + 1];
                if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
            }
            return inside;
        }

        // ---------------------------------------------------------------- layout and words

        // Positions are world metres; the chart covers the map's square around 'centre'. helm: the wheel is taken, so the
        // chart is centred and the sea is dimmed behind it. aboard: Rowan stands on the deck, so the ferry marker alone shows.
        // trash: the loose pieces in the sea, one dot each (null when none is passed; the old callers pass no trash).
        public void Show(MapMood mood, Vector3 centre, Transform ship, Vector3 you, IReadOnlyList<LootBox> boxes,
            float youYaw = 0, bool helm = false, bool aboard = false, Vector3? signalAt = null, Vector3? heartAt = null,
            IEnumerable<WorldItem> trash = null)
        {
            canvas.enabled = mood && mood.chart;
            if (!canvas.enabled) return;
            float width = helm ? HelmWidth : BoardWidth;
            dim.gameObject.SetActive(helm);
            footer.gameObject.SetActive(helm);
            frame.sizeDelta = new Vector2(width + 4, (helm ? HelmHeight : BoardHeight) + 4);
            frame.anchoredPosition = helm ? Vector2.zero : new Vector2(BoardX, 0);

            title.text = mood.title;
            subtitle.text = aboard ? UIStrings.MapAboard : "";
            north.text = UIStrings.MapNorth;
            scaleLabel.text = UIStrings.MapScale;
            chart.texture = mood.chart;
            TopLeft(title.rectTransform, new Vector2(Pad, -Pad), new Vector2(width - 2 * Pad, 44));
            TopLeft(subtitle.rectTransform, new Vector2(Pad, -Pad - 44), new Vector2(width - 2 * Pad, 30));
            TopLeft(chart.rectTransform, new Vector2(Pad, -(Pad + Header)), Vector2.one * Picture);
            TopLeft(north.rectTransform, new Vector2(Pad + Picture - 80, -Pad), new Vector2(80, 44));
            TopLeft(footer.rectTransform, new Vector2(Pad, -(Pad + Header + Picture + 18)), new Vector2(width - 2 * Pad, 40));

            // The scale bar is one grid square of the chart: 10 m.
            scaleBar.sizeDelta = new Vector2(10 * Picture / (2 * mood.chartHalf), 5);
            scaleBar.anchoredPosition = new Vector2(-Picture / 2 + 20, -Picture / 2 + 22);
            scaleLabel.rectTransform.anchoredPosition = new Vector2(-Picture / 2 + 20, -Picture / 2 + 30);
            scaleLabel.rectTransform.sizeDelta = new Vector2(120, 30);

            // Map positions are offsets from the picture's middle, in pixels (y up).
            Vector2 On(Vector3 p) => new Vector2(p.x - centre.x, p.z - centre.z) / (2 * mood.chartHalf) * Picture;
            Vector3 me = aboard ? ship.position : you;
            void PinAt(Pin pin, Vector3 at)
            {
                pin.root.anchoredPosition = On(at);
                if (!pin.metres) return;
                // Near the right edge the distance goes to the left of its marker, so it is never cut off.
                bool flip = On(at).x > Picture / 2 - 100;
                var label = pin.metres.rectTransform;
                label.pivot = new Vector2(flip ? 1 : 0, 0.5f);
                label.anchoredPosition = new Vector2(Mathf.Abs(label.anchoredPosition.x) * (flip ? -1 : 1), 0);
                pin.metres.alignment = flip ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
                pin.metres.text = UIStrings.Metres.Replace("{m}", Mathf.RoundToInt(new Vector2(at.x - me.x, at.z - me.z).magnitude).ToString());
            }

            Place(ferry, On(ship.position), Quaternion.Euler(0, 0, -ship.eulerAngles.y));
            youMark.gameObject.SetActive(!aboard);
            if (!aboard) Place(youMark, On(you), Quaternion.Euler(0, 0, -youYaw));
            signal.root.gameObject.SetActive(signalAt.HasValue);
            if (signalAt.HasValue) PinAt(signal, signalAt.Value);
            heart.gameObject.SetActive(heartAt.HasValue);
            if (heartAt.HasValue) Place(heart, On(heartAt.Value), Quaternion.identity);

            // Dots are pooled: a new one only when there are more pieces than before, the rest are hidden.
            int dotsShown = 0;
            if (trash != null)
                foreach (var item in trash)
                {
                    if (dotsShown == dots.Count) dots.Add(Mark(dotRoot, Kind.Trash, DotSize, "Trash"));
                    dots[dotsShown].gameObject.SetActive(true);
                    dots[dotsShown].anchoredPosition = On(item.transform.position);
                    dotsShown++;
                }
            for (int i = dotsShown; i < dots.Count; i++) dots[i].gameObject.SetActive(false);

            int closed = 0, opened = 0;
            for (int i = 0; i < boxes.Count; i++)
                if (boxes[i]) { if (boxes[i].Opened) opened++; else closed++; }
            while (pins.Count < boxes.Count) pins.Add(MakePin("Container", chart.transform, Kind.Closed, Kind.Opened, MarkSize, true));
            BoxesShown = 0;
            for (int i = 0; i < pins.Count; i++)
            {
                bool used = i < boxes.Count && boxes[i];
                pins[i].root.gameObject.SetActive(used);
                if (!used) continue;
                bool open = boxes[i].Opened;
                pins[i].first.gameObject.SetActive(!open);
                pins[i].second.gameObject.SetActive(open);
                // An opened container goes under the dots, so the trash it spilled stays in sight.
                bool under = pins[i].root.GetSiblingIndex() < dotRoot.GetSiblingIndex();
                if (open && !under) pins[i].root.SetAsFirstSibling();
                else if (!open && under) pins[i].root.SetAsLastSibling();
                PinAt(pins[i], boxes[i].transform.position);
                BoxesShown++;
            }

            // The key: one row for each thing on the map now, containers with their count.
            bool[] on = { true, !aboard, closed > 0, opened > 0, dotsShown > 0, signalAt.HasValue, heartAt.HasValue };
            string[] words =
            {
                UIStrings.LegendFerry, UIStrings.LegendYou, UIStrings.LegendClosed + " (" + closed + ")",
                UIStrings.LegendOpened + " (" + opened + ")", UIStrings.LegendTrash + " (" + dotsShown + ")",
                UIStrings.LegendSignal, UIStrings.LegendHeart,
            };
            float x = Pad + Picture + 24, keyWidth = width - x - Pad, y = Pad + Header;
            for (int i = 0; i < keys.Length; i++)
            {
                var key = keys[i];
                key.row.gameObject.SetActive(on[i]);
                if (!on[i]) continue;
                key.words.text = words[i];
                float h = Mathf.Max(MarkSize, key.words.GetPreferredValues(words[i], keyWidth - TextX, 0).y) + 4;
                TopLeft(key.row, new Vector2(x, -y), new Vector2(keyWidth, h));
                // The icon keeps its size from Create (a dot is smaller) and is centred in the marker's column and row.
                float size = key.icon.sizeDelta.x;
                TopLeft(key.icon, new Vector2((MarkSize - size) / 2, -(h - size) / 2), Vector2.one * size);
                TopLeft(key.words.rectTransform, new Vector2(TextX, 0), new Vector2(keyWidth - TextX, h));
                y += h + RowGap;
            }
        }

        void Place(RectTransform r, Vector2 at, Quaternion turn)
        {
            r.anchoredPosition = at;
            r.localRotation = turn;
        }

        void Update()
        {
            if (!canvas.enabled) return;
            // The ring grows and fades, once every 1.6 s.
            float t = Time.unscaledTime % 1.6f / 1.6f;
            foreach (var ring in rings)
            {
                ring.localScale = Vector3.one * (1 + 0.6f * t);
                var image = ring.GetComponent<Image>();
                var c = image.color;
                image.color = new Color(c.r, c.g, c.b, 0.9f * (1 - t));
            }
        }

        public void Hide()
        {
            if (canvas.enabled) canvas.enabled = false;
        }

        // ---------------------------------------------------------------- UI helpers

        static RectTransform Node(string name, Transform parent)
        {
            var r = new GameObject(name, typeof(RectTransform)).transform as RectTransform;
            r.SetParent(parent, false);
            return r;
        }

        static Image Img(Transform parent, string name, Sprite sprite, Color colour)
        {
            var image = Node(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        TMP_Text Text(Transform parent, string name, float size, Color colour, TextAlignmentOptions align, bool bold = false)
        {
            var t = Node(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.fontSize = size;
            t.color = colour;
            t.alignment = align;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            return t;
        }

        static void Stretch(RectTransform r, float inset)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = new Vector2(inset, inset);
        }

        static void TopLeft(RectTransform r, Vector2 at, Vector2 size)
        {
            r.anchorMin = r.anchorMax = new Vector2(0, 1);
            r.pivot = new Vector2(0, 1);
            r.anchoredPosition = at;
            r.sizeDelta = size;
        }
    }
}
