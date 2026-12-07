using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.Game
{
    // The short cinematic title when the ferry arrives: black bars slide in and the location name types on.
    public class ArrivalCard : MonoBehaviour
    {
        const float Seconds = 4.5f, Bar = 92, TypeDelay = 0.32f, CharactersPerSecond = 19;
        Canvas canvas;
        TMP_Text label;
        RectTransform top, bottom;
        float age = Seconds;
        int characters;

        public string Title => age < Seconds ? label.text : "";

        public static ArrivalCard Create(TMP_FontAsset font)
        {
            var go = new GameObject("ArrivalCard", typeof(Canvas), typeof(CanvasScaler));
            var card = go.AddComponent<ArrivalCard>();
            card.canvas = go.GetComponent<Canvas>();
            card.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            card.canvas.sortingOrder = -2;      // over the world and the fade, under the HUD
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            card.top = Strip(go.transform, 1);
            card.bottom = Strip(go.transform, 0);
            var text = new GameObject("Title", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(go.transform, false);
            text.font = font;
            text.fontSize = 92;
            text.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            text.characterSpacing = 14;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.rectTransform.sizeDelta = new Vector2(1700, 160);
            text.rectTransform.anchoredPosition = new Vector2(0, 150);
            card.label = text;
            card.Draw();
            return card;
        }

        static RectTransform Strip(Transform parent, float edge)
        {
            var image = new GameObject("Bar", typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = Color.black;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(0, edge);
            rect.anchorMax = new Vector2(1, edge);
            rect.pivot = new Vector2(0.5f, edge);
            rect.sizeDelta = Vector2.zero;
            return rect;
        }

        public void Show(string title)
        {
            label.text = title;
            label.ForceMeshUpdate(true);
            characters = label.textInfo.characterCount;
            age = 0;
            Draw();
        }

        public void Hide()
        {
            age = Seconds;
            Draw();
        }

        public void Tick(float dt)
        {
            if (age >= Seconds) return;
            age += dt;
            Draw();
        }

        void Draw()
        {
            canvas.enabled = age < Seconds;
            float bars = Mathf.SmoothStep(0, 1, Mathf.Min(age / 0.6f, (Seconds - age) / 0.9f));
            top.sizeDelta = bottom.sizeDelta = new Vector2(0, Bar * bars);
            label.maxVisibleCharacters = Mathf.Clamp(Mathf.FloorToInt((age - TypeDelay) * CharactersPerSecond), 0, characters);
            label.alpha = Mathf.Clamp01((Seconds - age) / 0.9f);
        }
    }
}
