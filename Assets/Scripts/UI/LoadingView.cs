using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // Ferry trip screen: map name, one random trash fact (GDD 15.2) and an animated underwater scene.
    // The game shows the HUD when loading ends; the scene and the progress bar are built in code in Awake.
    public class LoadingView : MonoBehaviour
    {
        public TMP_Text heading, fact;
        public KeycapText tip;
        public RectTransform spinner;
        RectTransform scene, ferry;
        RectTransform[] bubbles, rays;
        float[] bubbleX, bubbleSpeed, bubblePhase;
        Image bar;
        Color factColor;
        float shownAt, duration = 4;

        // Share of the load time that has passed (the bar's fill), for the UI test.
        public float Progress => bar.fillAmount;
        public RectTransform[] Bubbles => bubbles;

        static readonly Color[] Accents = { new Color(0.35f, 0.9f, 0.85f), new Color(0.55f, 0.85f, 1f), new Color(0.6f, 1f, 0.7f), new Color(1f, 0.85f, 0.45f) };

        // Built on the first Begin: the screen is inactive until UIManager first shows it, so Awake has not run yet.
        void Build()
        {
            factColor = fact.color;
            scene = new GameObject("Scene", typeof(RectTransform)).GetComponent<RectTransform>();
            scene.SetParent(transform, false);
            scene.SetSiblingIndex(1);   // above the water picture, below the heading and the tip box
            Stretch(scene);
            Stretch(Add(scene, "Depth", Gradient(), Vector2.zero, Vector2.zero, Color.white));
            rays = new RectTransform[5];
            for (int i = 0; i < rays.Length; i++)
                rays[i] = Add(scene, "Ray", Beam(), new Vector2(-560 + i * 280, 0), new Vector2(120, 1600), Color.white);
            bubbles = new RectTransform[24];
            bubbleX = new float[bubbles.Length];
            bubbleSpeed = new float[bubbles.Length];
            bubblePhase = new float[bubbles.Length];
            for (int i = 0; i < bubbles.Length; i++)
            {
                int size = UnityEngine.Random.Range(8, 22);
                bubbles[i] = Add(scene, "Bubble", Dot(), Vector2.zero, new Vector2(size, size), new Color(0.75f, 0.95f, 1, 0.35f));
                bubbleX[i] = UnityEngine.Random.Range(-900f, 900f);
                bubbleSpeed[i] = UnityEngine.Random.Range(40f, 110f);
                bubblePhase[i] = UnityEngine.Random.Range(0f, 6.28f);
            }
            ferry = Add(scene, "Ferry", Ferry(), new Vector2(0, 170), new Vector2(280, 140), new Color(0.04f, 0.08f, 0.12f, 0.85f));
            // The progress bar sits under the heading.
            var track = Add(scene, "BarTrack", Solid(), new Vector2(0, -262), new Vector2(900, 10), new Color(0, 0, 0, 0.45f));
            track.anchorMin = track.anchorMax = new Vector2(0.5f, 1);
            var fill = Add(track, "BarFill", Solid(), Vector2.zero, new Vector2(900, 10), Color.white);
            Stretch(fill);
            bar = fill.GetComponent<Image>();
            bar.type = Image.Type.Filled;
            bar.fillMethod = Image.FillMethod.Horizontal;
            bar.fillAmount = 0;
        }

        public void Begin(string map, float seconds = 4)
        {
            if (!scene) Build();
            heading.text = UIStrings.Heading.Replace("{map}", map);
            // GDD 15.2 / S2: one trash fact per trip; key hints belong to the Tutorial (15.6).
            tip.Set("");
            fact.text = UIStrings.Facts[UnityEngine.Random.Range(0, UIStrings.Facts.Length)];
            duration = Mathf.Max(0.1f, seconds);
            shownAt = Time.unscaledTime;
            // A different accent colour each trip: the bar and the light rays.
            var accent = Accents[UnityEngine.Random.Range(0, Accents.Length)];
            bar.color = accent;
            foreach (var ray in rays) ray.GetComponent<Image>().color = new Color(accent.r, accent.g, accent.b, 0.08f);
        }

        void Update()
        {
            if (!scene) return;
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime - shownAt;
            var size = scene.rect.size;
            spinner.Rotate(0, 0, -180 * dt);
            bar.fillAmount = Mathf.Clamp01(t / duration);
            // The fact slides up and fades in after the heading.
            float shown = Mathf.Clamp01((t - 0.3f) / 0.6f);
            fact.rectTransform.anchoredPosition = new Vector2(0, Mathf.Lerp(-24, 0, shown));
            fact.color = new Color(factColor.r, factColor.g, factColor.b, factColor.a * shown);
            // The ferry bobs and rolls on the swell and drifts a little.
            ferry.anchoredPosition = new Vector2(Mathf.Sin(t * 0.35f) * 60, 170 + Mathf.Sin(t * 1.6f) * 10);
            ferry.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 1.1f) * 2.5f);
            for (int i = 0; i < rays.Length; i++)
                rays[i].localRotation = Quaternion.Euler(0, 0, 14 + Mathf.Sin(t * 0.5f + i) * 5);
            // Bubbles rise, wobble sideways and start again at the bottom.
            for (int i = 0; i < bubbles.Length; i++)
            {
                var p = bubbles[i].anchoredPosition;
                p.y += bubbleSpeed[i] * dt;
                if (p.y > size.y / 2 + 20) { p.y = -size.y / 2 - 20; bubbleX[i] = UnityEngine.Random.Range(-900f, 900f); }
                p.x = bubbleX[i] + Mathf.Sin(t * 1.3f + bubblePhase[i]) * 14;
                bubbles[i].anchoredPosition = p;
            }
        }

        // An image centred on its parent.
        static RectTransform Add(RectTransform parent, string name, Sprite sprite, Vector2 pos, Vector2 size, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            var rt = image.rectTransform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        // Sprites are drawn in code so the loading screen needs no new art.
        static Sprite cachedDot, cachedSolid, cachedGradient, cachedBeam, cachedFerry;

        // With Domain Reload off, Play keeps these statics but Unity destroys the sprites on exit: a stale one draws plain white.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetSprites() => cachedDot = cachedSolid = cachedGradient = cachedBeam = cachedFerry = null;

        static Sprite Dot() => cachedDot ??= Paint(32, 32, (u, v) =>
        {
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2;
            return new Color(1, 1, 1, Mathf.Clamp01((1 - d) * 4));
        });

        static Sprite Solid() => cachedSolid ??= Paint(2, 2, (u, v) => Color.white);

        static Sprite Gradient() => cachedGradient ??= Paint(4, 128, (u, v) =>
            Color.Lerp(new Color(0.02f, 0.2f, 0.27f, 0.25f), new Color(0f, 0.02f, 0.05f, 0.9f), v));

        static Sprite Beam() => cachedBeam ??= Paint(32, 4, (u, v) => new Color(1, 1, 1, Mathf.Clamp01(1 - Mathf.Abs(u - 0.5f) * 2) * 0.09f));

        // A small ferry seen from the side: hull, cabin, wheelhouse and funnel.
        static Sprite Ferry() => cachedFerry ??= Paint(128, 64, (u, v) =>
        {
            bool hull = v < 0.28f && v > 0.03f && u > 0.02f + v * 0.2f && u < 0.98f - v * 0.2f;
            bool cabin = v >= 0.28f && v < 0.55f && u > 0.22f && u < 0.66f;
            bool wheel = v >= 0.55f && v < 0.72f && u > 0.4f && u < 0.52f;
            bool funnel = v >= 0.55f && v < 0.85f && u > 0.56f && u < 0.64f;
            return hull || cabin || wheel || funnel ? Color.white : Color.clear;
        });

        internal static Sprite Paint(int w, int h, Func<float, float, Color> pixel)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var colors = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    colors[y * w + x] = pixel((x + 0.5f) / w, (y + 0.5f) / h);
            tex.SetPixels(colors);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100);
        }
    }
}
