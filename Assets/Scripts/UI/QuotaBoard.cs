using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // The quota counter at the top of the view, like the haul bar of REPO and the profit quota of Lethal Company: what is sold,
    // what lies in the cargo (counting up as it is dropped in) and the quota, with +credits popups for every piece.
    public class QuotaBoard : MonoBehaviour
    {
        const float Visible = 7;
        static readonly Color Panel = new Color(0.03f, 0.07f, 0.1f, 0.88f), Sold = new Color(0.35f, 0.85f, 0.95f), Cargo = new Color(1f, 0.78f, 0.25f), Met = new Color(0.4f, 0.95f, 0.5f);
        TMP_FontAsset font;
        CanvasGroup group;
        RectTransform soldBar, cargoBar;
        Image soldFill, cargoFill;
        TMP_Text title, numbers, extra;
        int quota, soldNow, cargoNow;
        float shownCargo, shownSold, left;
        readonly List<(TMP_Text text, float age)> popups = new List<(TMP_Text, float)>();

        public static QuotaBoard Create(Transform hud, TMP_FontAsset font)
        {
            var root = new GameObject("QuotaBoard", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Outline), typeof(QuotaBoard));
            root.transform.SetParent(hud, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1);
            rect.pivot = new Vector2(0.5f, 1);
            rect.anchoredPosition = new Vector2(0, -34);
            rect.sizeDelta = new Vector2(700, 150);
            root.GetComponent<Image>().color = Panel;
            root.GetComponent<Image>().raycastTarget = false;
            root.GetComponent<Outline>().effectColor = new Color(0.35f, 0.85f, 0.95f, 0.5f);
            var board = root.GetComponent<QuotaBoard>();
            board.font = font;
            board.group = root.GetComponent<CanvasGroup>();
            board.group.alpha = 0;
            board.group.blocksRaycasts = false;
            board.Build(rect);
            return board;
        }

        void Build(RectTransform root)
        {
            title = Text(root, new Vector2(-300, 48), new Vector2(240, 36), 28, Cargo, TextAlignmentOptions.Left, "QUOTA");
            numbers = Text(root, new Vector2(0, 20), new Vector2(700, 80), 64, Color.white, TextAlignmentOptions.Center, "");
            extra = Text(root, new Vector2(300, 48), new Vector2(260, 36), 26, Met, TextAlignmentOptions.Right, "");
            var back = Bar(root, "Back", new Color(0, 0, 0, 0.6f));
            cargoBar = Bar(back, "Cargo", Cargo);
            soldBar = Bar(back, "Sold", Sold);
            cargoFill = cargoBar.GetComponent<Image>();
            soldFill = soldBar.GetComponent<Image>();
            ((RectTransform)back).anchoredPosition = new Vector2(0, -52);
            ((RectTransform)back).sizeDelta = new Vector2(620, 26);
        }

        TMP_Text Text(RectTransform parent, Vector2 pos, Vector2 size, float fontSize, Color color, TextAlignmentOptions align, string text)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            var label = go.GetComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = align;
            label.fontStyle = FontStyles.Bold;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        static RectTransform Bar(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            go.GetComponent<Image>().color = color;
            go.GetComponent<Image>().raycastTarget = false;
            return rect;
        }

        // sold: credits already sold; cargo: what the cargo would bring; added: what was just put in (popups).
        public void Show(int sold, int cargo, int target, int added, string what = "")
        {
            quota = Mathf.Max(1, target);
            if (left <= 0) { shownSold = sold; shownCargo = Mathf.Max(0, cargo - added); }     // starts from what was there before the drop
            soldNow = sold;
            cargoNow = cargo;
            left = Visible;
            if (added <= 0) return;
            var pop = Text((RectTransform)transform, new Vector2(Random.Range(-60f, 60f), -10), new Vector2(420, 48), 40, Met, TextAlignmentOptions.Center, "+" + added + (what != "" ? "  " + what : ""));
            popups.Add((pop, 0));
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            left -= dt;
            group.alpha = Mathf.MoveTowards(group.alpha, left > 0 ? 1 : 0, dt * 4);
            shownCargo = Mathf.MoveTowards(shownCargo, cargoNow, Mathf.Max(30, Mathf.Abs(cargoNow - shownCargo) * 2) * dt);
            shownSold = Mathf.MoveTowards(shownSold, soldNow, 200 * dt);
            int have = Mathf.RoundToInt(shownSold + shownCargo);
            bool done = soldNow + cargoNow >= quota;
            numbers.text = have.ToString("N0") + "<size=60%><color=#9ab> / " + quota.ToString("N0") + "</color></size>";
            numbers.color = done ? Met : Color.white;
            title.text = done ? "QUOTA REACHED" : "QUOTA";
            title.color = done ? Met : Cargo;
            extra.text = cargoNow > 0 ? "+" + Mathf.RoundToInt(shownCargo).ToString("N0") + " in cargo" : "";
            float w = 620;
            Fill(soldBar, w * Mathf.Clamp01(shownSold / quota), 0);
            Fill(cargoBar, w * Mathf.Clamp01((shownSold + shownCargo) / quota), 0);
            cargoFill.color = done ? Met : Cargo;
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                var (text, age) = popups[i];
                age += dt;
                if (age > 1.6f) { Destroy(text.gameObject); popups.RemoveAt(i); continue; }
                popups[i] = (text, age);
                text.rectTransform.anchoredPosition += Vector2.down * (60 * dt);
                var c = text.color;
                c.a = 1 - Mathf.InverseLerp(0.9f, 1.6f, age);
                text.color = c;
            }
        }

        // A bar from the left end of the track, width in pixels.
        static void Fill(RectTransform bar, float width, float x)
        {
            bar.pivot = new Vector2(0, 0.5f);
            bar.anchorMin = bar.anchorMax = new Vector2(0, 0.5f);
            bar.anchoredPosition = new Vector2(x, 0);
            bar.sizeDelta = new Vector2(width, 26);
        }
    }
}
