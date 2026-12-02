using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.Game
{
    // The always-visible goal line in the top right corner (GDD 15.6 v2). Its width follows the text.
    public class GoalLine : MonoBehaviour
    {
        const float Pad = 40, Height = 52;
        Canvas canvas;
        RectTransform panel;
        TMP_Text label;

        public string Text => canvas.enabled ? label.text : "";

        public static GoalLine Create(TMP_FontAsset font)
        {
            var go = new GameObject("GoalLine", typeof(Canvas), typeof(CanvasScaler));
            var goal = go.AddComponent<GoalLine>();
            goal.canvas = go.GetComponent<Canvas>();
            goal.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            goal.canvas.sortingOrder = -3;      // under the arrival card and the HUD
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var image = new GameObject("Panel", typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(go.transform, false);
            image.color = new Color(0.03f, 0.08f, 0.11f, 0.8f);
            image.raycastTarget = false;
            goal.panel = image.rectTransform;
            goal.panel.anchorMin = goal.panel.anchorMax = goal.panel.pivot = new Vector2(1, 1);
            goal.panel.anchoredPosition = new Vector2(-28, -28);
            goal.panel.sizeDelta = new Vector2(0, Height);

            // The thin yellow stripe on the left edge of the panel.
            var stripe = new GameObject("Stripe", typeof(RectTransform)).AddComponent<Image>();
            stripe.transform.SetParent(goal.panel, false);
            stripe.color = new Color(1, 0.75f, 0.2f);
            stripe.raycastTarget = false;
            stripe.rectTransform.anchorMin = Vector2.zero;
            stripe.rectTransform.anchorMax = new Vector2(0, 1);
            stripe.rectTransform.pivot = new Vector2(0, 0.5f);
            stripe.rectTransform.anchoredPosition = Vector2.zero;
            stripe.rectTransform.sizeDelta = new Vector2(6, 0);

            var text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(goal.panel, false);
            text.font = font;
            text.fontSize = 26;
            text.fontStyle = FontStyles.Bold;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(18, 0);
            text.rectTransform.offsetMax = new Vector2(-22, 0);
            goal.label = text;

            goal.canvas.enabled = false;
            return goal;
        }

        public void Show(string text)
        {
            canvas.enabled = true;
            if (label.text == text) return;
            label.text = text;
            panel.sizeDelta = new Vector2(label.GetPreferredValues(text).x + Pad, Height);
        }

        public void Hide() => canvas.enabled = false;
    }
}
