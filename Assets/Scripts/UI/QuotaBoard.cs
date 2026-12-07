using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // The cargo display and HUD receipt both show projected quota progress, split between sold junk and cargo.
    public class QuotaBoard : MonoBehaviour
    {
        const float Visible = 7, GainVisible = 1.6f, TrackWidth = 496, TrackHeight = 11, HudTop = -100;
        static readonly Vector2 PanelSize = new Vector2(540, 154);
        static readonly Color Panel = new Color(0.03f, 0.07f, 0.1f, 0.96f), Sold = new Color(0.35f, 0.85f, 0.95f), Cargo = new Color(1f, 0.78f, 0.25f), Met = new Color(0.4f, 0.95f, 0.5f);
        TMP_FontAsset font;
        Material signMaterial;
        CanvasGroup group;
        KeycapText hudMessage;
        RectTransform soldBar, cargoBar;
        Image cargoFill;
        TMP_Text title, numbers, extra, detail;
        int quota, soldNow, cargoNow;
        int renderedSold = -1, renderedCargo = -1, renderedQuota = -1;
        float shownCargo, shownSold, left, gainLeft;

        public static QuotaBoard Create(HudView hud, TMP_FontAsset font)
        {
            var board = CreatePanel("QuotaBoard", hud.transform, font);
            var rect = (RectTransform)board.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1);
            rect.pivot = new Vector2(0.5f, 1);
            rect.anchoredPosition = new Vector2(0, HudTop);
            board.hudMessage = hud.message;
            board.group = board.gameObject.AddComponent<CanvasGroup>();
            board.group.alpha = 0;
            board.group.blocksRaycasts = false;
            return board;
        }

        public static QuotaBoard CreateCargo(Transform area, TMP_FontAsset font)
        {
            var sign = new GameObject("CargoQuotaDisplay").transform;
            sign.SetParent(area, false);
            // Beside the pen, facing the path from the cabin.
            sign.localPosition = new Vector3(1.94f, 0.99f, 0.31f);
            sign.localRotation = Quaternion.Euler(0, 36f, 0);

            var metal = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            metal.SetFloat("_Smoothness", 0.25f);
            MakeSignPart(sign, "Housing", Vector3.zero, new Vector3(1.66f, 0.55f, 0.12f), metal, new Color(0.12f, 0.2f, 0.24f));
            MakeSignPart(sign, "Post", new Vector3(0, -0.59f, 0.04f), new Vector3(0.14f, 0.79f, 0.15f), metal, new Color(0.16f, 0.24f, 0.27f));
            MakeSignPart(sign, "Foot", new Vector3(0, -0.96f, 0.04f), new Vector3(0.30f, 0.06f, 0.25f), metal, Cargo);

            var face = new GameObject("Screen", typeof(RectTransform), typeof(Canvas));
            face.transform.SetParent(sign, false);
            face.transform.localPosition = Vector3.back * 0.064f;
            face.transform.localScale = Vector3.one * 0.00285f;
            ((RectTransform)face.transform).sizeDelta = PanelSize;
            face.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var board = CreatePanel("QuotaPanel", face.transform, font);
            board.signMaterial = metal;
            board.GetComponent<Image>().color = new Color(0.03f, 0.07f, 0.1f);
            return board;
        }

        static void MakeSignPart(Transform sign, string name, Vector3 position, Vector3 size, Material metal, Color color)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(sign, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = metal;
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(tint);
        }

        void OnDestroy()
        {
            if (signMaterial) Destroy(signMaterial);
        }

        static QuotaBoard CreatePanel(string name, Transform parent, TMP_FontAsset font)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(QuotaBoard));
            root.transform.SetParent(parent, false);
            ((RectTransform)root.transform).sizeDelta = PanelSize;
            root.GetComponent<Image>().color = Panel;
            root.GetComponent<Image>().raycastTarget = false;
            root.GetComponent<Outline>().effectColor = new Color(0.35f, 0.85f, 0.95f, 0.5f);
            var board = root.GetComponent<QuotaBoard>();
            board.font = font;
            board.Build((RectTransform)root.transform);
            return board;
        }

        void Build(RectTransform root)
        {
            title = Text(root, "Status", new Vector2(-126, 52), new Vector2(244, 30), 24, Cargo, TextAlignmentOptions.MidlineLeft);
            extra = Text(root, "CargoValue", new Vector2(126, 52), new Vector2(244, 30), 24, Cargo, TextAlignmentOptions.MidlineRight);
            numbers = Text(root, "Progress", new Vector2(0, 8), new Vector2(TrackWidth, 57), 48, Color.white, TextAlignmentOptions.Center);
            detail = Text(root, "Detail", new Vector2(0, -53), new Vector2(TrackWidth, 31), 23, Sold, TextAlignmentOptions.Center);
            var back = Bar(root, "Back", new Color(0, 0, 0, 0.6f));
            cargoBar = Bar(back, "Cargo", Cargo);
            soldBar = Bar(back, "Sold", Sold);
            cargoFill = cargoBar.GetComponent<Image>();
            back.anchoredPosition = new Vector2(0, -27);
            back.sizeDelta = new Vector2(TrackWidth, TrackHeight);
        }

        TMP_Text Text(RectTransform parent, string name, Vector2 pos, Vector2 size, float fontSize, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            var label = go.GetComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = fontSize;
            label.enableAutoSizing = true;
            label.fontSizeMin = fontSize * 0.58f;
            label.fontSizeMax = fontSize;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Truncate;
            label.color = color;
            label.alignment = align;
            label.fontStyle = FontStyles.Bold;
            label.raycastTarget = false;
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

        public void Show(int sold, int cargo, int target, int added, string what = "")
        {
            quota = Mathf.Max(1, target);
            if (left <= 0) { shownSold = sold; shownCargo = Mathf.Max(0, cargo - added); }     // starts from what was there before the drop
            soldNow = sold;
            cargoNow = cargo;
            left = Visible;
            if (added <= 0) return;
            detail.text = "+" + added.ToString("N0") + (what.Length > 0 ? "  " + what : " credits added");
            gainLeft = GainVisible;
        }

        public void SetProgress(int sold, int cargo, int target)
        {
            quota = Mathf.Max(1, target);
            if (RenderProgress(sold, cargo)) detail.text = $"{sold:N0} credits sold";
        }

        public void HideReceipt()
        {
            left = gainLeft = 0;
            group.alpha = 0;
        }

        void Update()
        {
            if (!group || (left <= 0 && group.alpha <= 0)) return;
            float dt = Time.unscaledDeltaTime;
            var message = (RectTransform)hudMessage.transform;
            float top = hudMessage.isActiveAndEnabled && !string.IsNullOrEmpty(hudMessage.Value)
                ? Mathf.Min(HudTop, message.anchoredPosition.y - message.rect.height * message.pivot.y - 12)
                : HudTop;
            ((RectTransform)transform).anchoredPosition = new Vector2(0, top);
            left -= dt;
            group.alpha = Mathf.MoveTowards(group.alpha, left > 0 ? 1 : 0, dt * 4);
            shownCargo = Mathf.MoveTowards(shownCargo, cargoNow, Mathf.Max(30, Mathf.Abs(cargoNow - shownCargo) * 2) * dt);
            shownSold = Mathf.MoveTowards(shownSold, soldNow, 200 * dt);
            RenderProgress(Mathf.RoundToInt(shownSold), Mathf.RoundToInt(shownCargo));
            gainLeft -= dt;
            detail.alpha = Mathf.Clamp01(gainLeft / 0.35f);
        }

        bool RenderProgress(int sold, int cargo)
        {
            if (sold == renderedSold && cargo == renderedCargo && quota == renderedQuota) return false;
            renderedSold = sold;
            renderedCargo = cargo;
            renderedQuota = quota;
            long have = (long)sold + cargo;
            bool done = have >= quota;
            numbers.text = $"{have:N0}<size=65%><color=#9ab> / {quota:N0}</color></size>";
            numbers.color = done ? Met : Color.white;
            title.text = sold >= quota ? "QUOTA REACHED" : done ? "QUOTA COVERED" : signMaterial ? "CARGO QUOTA" : "QUOTA";
            title.color = done ? Met : Cargo;
            extra.text = $"+{cargo:N0} in cargo";
            Fill(soldBar, TrackWidth * Mathf.Clamp01((float)sold / quota));
            Fill(cargoBar, TrackWidth * Mathf.Clamp01((float)have / quota));
            cargoFill.color = done ? Met : Cargo;
            return true;
        }

        static void Fill(RectTransform bar, float width)
        {
            bar.pivot = new Vector2(0, 0.5f);
            bar.anchorMin = bar.anchorMax = new Vector2(0, 0.5f);
            bar.anchoredPosition = Vector2.zero;
            bar.sizeDelta = new Vector2(width, TrackHeight);
        }
    }
}
