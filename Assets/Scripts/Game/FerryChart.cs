using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.Game
{
    // The sea chart on the ferry's chart table (GDD 18.1): the map seen from above, the ferry, the diver and the containers.
    // Shown beside the ferry board while it is open on a dive.
    public class FerryChart : MonoBehaviour
    {
        const float Size = 820;
        Canvas canvas;
        RawImage chart;
        TMP_Text title;
        RectTransform ferry, diver;
        readonly List<Image> boxes = new List<Image>();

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
            var frame = Box(go.transform, "Frame", new Vector2(-470, 0), new Vector2(Size + 24, Size + 24), new Color(0.78f, 0.62f, 0.3f));
            Box(frame, "Back", Vector2.zero, new Vector2(Size + 8, Size + 8), new Color(0.02f, 0.06f, 0.08f));
            view.chart = new GameObject("Chart", typeof(RectTransform)).AddComponent<RawImage>();
            view.chart.transform.SetParent(frame, false);
            view.chart.rectTransform.sizeDelta = new Vector2(Size, Size);
            view.chart.raycastTarget = false;
            view.title = new GameObject("Title", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            view.title.transform.SetParent(frame, false);
            view.title.font = font;
            view.title.fontSize = 34;
            view.title.fontStyle = FontStyles.Bold;
            view.title.alignment = TextAlignmentOptions.TopLeft;
            view.title.rectTransform.sizeDelta = new Vector2(Size - 40, 60);
            view.title.rectTransform.anchoredPosition = new Vector2(0, Size / 2 - 40);
            view.title.raycastTarget = false;
            view.ferry = Box(view.chart.transform, "Ferry", Vector2.zero, new Vector2(14, 30), Color.white);
            Box(view.ferry, "Bow", new Vector2(0, 17), new Vector2(8, 8), new Color(1, 0.75f, 0.2f));
            view.diver = Box(view.chart.transform, "Diver", Vector2.zero, new Vector2(16, 16), new Color(1, 0.85f, 0.15f));
            view.canvas.enabled = false;
            return view;
        }

        static RectTransform Box(Transform parent, string name, Vector2 at, Vector2 size, Color colour)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = colour;
            image.raycastTarget = false;
            image.rectTransform.anchoredPosition = at;
            image.rectTransform.sizeDelta = size;
            return image.rectTransform;
        }

        public void Hide()
        {
            if (canvas.enabled) canvas.enabled = false;
        }

        // Positions are world metres; the chart covers the map's square around 'centre'.
        public void Show(MapMood mood, Vector3 centre, Transform ship, Vector3 you, IReadOnlyList<LootBox> containers)
        {
            canvas.enabled = mood && mood.chart;
            if (!canvas.enabled) return;
            chart.texture = mood.chart;
            title.text = mood.title;
            Vector2 On(Vector3 p) => new Vector2(p.x - centre.x, p.z - centre.z) / (2 * mood.chartHalf) * Size;
            ferry.anchoredPosition = On(ship.position);
            ferry.localRotation = Quaternion.Euler(0, 0, -ship.eulerAngles.y);
            diver.anchoredPosition = On(you);
            diver.localRotation = Quaternion.Euler(0, 0, 45);
            while (boxes.Count < containers.Count)
                boxes.Add(Box(chart.transform, "Container", Vector2.zero, new Vector2(18, 18), Color.white).GetComponent<Image>());
            BoxesShown = 0;
            for (int i = 0; i < boxes.Count; i++)
            {
                bool used = i < containers.Count && containers[i];
                boxes[i].gameObject.SetActive(used);
                if (!used) continue;
                boxes[i].rectTransform.anchoredPosition = On(containers[i].transform.position);
                boxes[i].color = containers[i].Opened ? new Color(0.45f, 0.5f, 0.52f, 0.8f) : new Color(1, 0.55f, 0.15f);
                BoxesShown++;
            }
            diver.SetAsLastSibling();
            ferry.SetAsLastSibling();
        }
    }
}
