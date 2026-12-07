using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // The opening of the game: bubbles rise through the deep blue and the title surfaces among them, then the screen clears to the main menu.
    // Any key or click skips it. Built in code on its own canvas, over everything, and gone after about 4.5 s.
    public class BootSplash : MonoBehaviour
    {
        const float LogoIn = 0.9f, LogoDone = 2.1f, FadeAt = 3.8f, Total = 4.6f, Width = 1920, Height = 1080;

        class Bubble { public RectTransform rect; public Image image; public float speed, wobble, phase, x, alpha; }

        readonly List<Bubble> bubbles = new List<Bubble>();
        CanvasGroup cover;
        TMP_Text title;
        RectTransform titleRect;
        Image bar;
        Sprite circle;
        float age, spawn, skipAt = -1;

        public static void Create(TMP_FontAsset font, string name)
        {
            var go = new GameObject("BootSplash");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Width, Height);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            go.AddComponent<BootSplash>().Build(font, name);
        }

        void Build(TMP_FontAsset font, string name)
        {
            cover = gameObject.AddComponent<CanvasGroup>();
            circle = Circle();
            Stretch(Fill("Water", transform, new Color(0.02f, 0.09f, 0.16f)));
            var deep = Fill("Deep", transform, new Color(0, 0.02f, 0.06f, 0.55f));     // darker towards the bottom
            var ramp = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++) ramp.SetPixel(0, y, new Color(1, 1, 1, Mathf.SmoothStep(1, 0, y / 63f)));
            ramp.Apply();
            deep.sprite = Sprite.Create(ramp, new Rect(0, 0, 1, 64), new Vector2(0.5f, 0.5f));
            deep.raycastTarget = false;
            deep.rectTransform.anchorMin = Vector2.zero;
            deep.rectTransform.anchorMax = new Vector2(1, 0.8f);
            deep.rectTransform.offsetMin = deep.rectTransform.offsetMax = Vector2.zero;

            var text = new GameObject("Title", typeof(RectTransform));
            titleRect = (RectTransform)text.transform;
            titleRect.SetParent(transform, false);
            titleRect.anchorMin = titleRect.anchorMax = titleRect.pivot = new Vector2(0.5f, 0.55f);
            titleRect.sizeDelta = new Vector2(1500, 260);
            title = text.AddComponent<TextMeshProUGUI>();
            title.font = font;
            title.text = name.ToUpperInvariant();
            title.alignment = TextAlignmentOptions.Center;
            title.fontSize = 150;
            title.characterSpacing = 18;
            title.color = new Color(0.82f, 0.96f, 1, 0);
            title.raycastTarget = false;

            bar = Fill("Line", transform, new Color(0.45f, 0.85f, 1, 0));
            bar.rectTransform.anchorMin = bar.rectTransform.anchorMax = bar.rectTransform.pivot = new Vector2(0.5f, 0.4f);
            bar.rectTransform.sizeDelta = new Vector2(0, 4);
            bar.raycastTarget = false;
            for (int i = 0; i < 30; i++) Add(Random.value * (Height + 200) - 200);     // the bubbles are already rising when the game opens
        }

        static Image Fill(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            return image;
        }

        static void Stretch(Image image)
        {
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
        }

        // A bubble: a bright rim, a faint body and a spot of light.
        static Sprite Circle()
        {
            const int Size = 64;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float r = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f;
                    float body = r < 1 ? 0.12f : 0, rim = Mathf.Clamp01(1 - Mathf.Abs(r - 0.9f) / 0.1f) * 0.85f;
                    float spot = Mathf.Clamp01(1 - new Vector2(x - 40, y - 42).magnitude / 6) * 0.8f;
                    texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(Mathf.Max(body, rim, spot)) * Mathf.Clamp01((1 - r) * 12 + 0.5f)));
                }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f));
        }

        void Add(float y)
        {
            var go = new GameObject("Bubble", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var image = go.AddComponent<Image>();
            image.sprite = circle;
            image.raycastTarget = false;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = Vector2.one * Mathf.Lerp(10, 80, Mathf.Pow(Random.value, 2));
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            float size = rect.sizeDelta.x;
            var b = new Bubble { rect = rect, image = image, x = Random.value * Width, speed = Mathf.Lerp(90, 260, size / 80) * Random.Range(0.8f, 1.2f),
                wobble = Random.Range(10, 40), phase = Random.value * 6.3f, alpha = Mathf.Lerp(0.3f, 0.6f, size / 80) };
            b.rect.anchoredPosition = new Vector2(b.x, y);
            bubbles.Add(b);
            go.transform.SetSiblingIndex(2);       // behind the title
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            age += dt;
            bool skip = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame
                || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            if (skip && skipAt < 0 && age < FadeAt) skipAt = age;
            float fadeStart = skipAt >= 0 ? Mathf.Min(FadeAt, skipAt) : FadeAt;
            float end = fadeStart + (Total - FadeAt);
            if (age >= end) { Destroy(gameObject); return; }

            // The screen of the splash clears over the last 0.8 s, so the menu shows through.
            cover.alpha = 1 - Mathf.SmoothStep(0, 1, (age - fadeStart) / (end - fadeStart));
            cover.blocksRaycasts = age < fadeStart;

            if ((spawn -= dt) <= 0) { spawn = Random.Range(0.03f, 0.1f); Add(-60); }
            for (int i = bubbles.Count - 1; i >= 0; i--)
            {
                var b = bubbles[i];
                var p = b.rect.anchoredPosition;
                p.y += b.speed * dt;
                p.x = b.x + Mathf.Sin(age * 1.5f + b.phase) * b.wobble;
                b.rect.anchoredPosition = p;
                // They thin out as they reach the top.
                b.image.color = new Color(0.75f, 0.95f, 1, b.alpha * Mathf.Clamp01((Height - p.y) / 250));
                if (p.y > Height + 100) { Destroy(b.rect.gameObject); bubbles.RemoveAt(i); }
            }

            // The title surfaces: it fades in, settles from a little bigger, and a light line draws out beneath it.
            float k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(LogoIn, LogoDone, age));
            title.color = new Color(0.82f, 0.96f, 1, k);
            titleRect.localScale = Vector3.one * Mathf.Lerp(1.08f, 1, k);
            titleRect.anchoredPosition = new Vector2(0, Mathf.Lerp(-30, 0, k));
            bar.color = new Color(0.45f, 0.85f, 1, k * 0.8f);
            bar.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(0, 900, k), 4);
        }
    }
}
