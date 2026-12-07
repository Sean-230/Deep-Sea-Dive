using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.Game
{
    // Name tags over the station's buildings (GDD 18.1): a dark label with a stripe in the roof colour.
    public class PlaceSigns : MonoBehaviour
    {
        const float Hidden = 4, Far = 55;       // metres: too close to need a tag, and where tags stop shrinking
        class Tag { public RectTransform rect; public CanvasGroup group; public TMP_Text text; public Image stripe; }

        readonly List<Tag> tags = new List<Tag>();
        Canvas canvas;
        TMP_FontAsset font;

        // The titles on screen right now.
        public IEnumerable<string> Shown => canvas.enabled
            ? tags.Where(t => t.rect.gameObject.activeSelf).Select(t => t.text.text) : Enumerable.Empty<string>();

        public static PlaceSigns Create(TMP_FontAsset font)
        {
            var go = new GameObject("PlaceSigns", typeof(Canvas), typeof(CanvasScaler));
            var signs = go.AddComponent<PlaceSigns>();
            signs.font = font;
            signs.canvas = go.GetComponent<Canvas>();
            signs.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            signs.canvas.sortingOrder = -8;     // over the world, under the arrows, the fade and the HUD
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            signs.canvas.enabled = false;
            return signs;
        }

        public void Show(IReadOnlyList<WorldSign> places, Camera view, bool on)
        {
            canvas.enabled = on && places.Count > 0;
            if (!canvas.enabled) return;
            while (tags.Count < places.Count) tags.Add(Make());
            // Far ones first, so a near tag covers a far one.
            var order = places.OrderByDescending(p => (p.transform.position - view.transform.position).sqrMagnitude).ToList();
            for (int i = 0; i < tags.Count; i++)
            {
                var tag = tags[i];
                if (i >= order.Count) { tag.rect.gameObject.SetActive(false); continue; }
                var place = order[i];
                var at = view.WorldToViewportPoint(place.transform.position);
                var d = place.transform.position - view.transform.position;
                float flat = new Vector2(d.x, d.z).magnitude;
                float minDist = place.compact ? 2.2f : Hidden;
                bool inRange = flat > minDist && (place.maxDistance <= 0 || flat < place.maxDistance);
                bool visible = at.z > 0 && at.x > 0 && at.x < 1 && at.y > 0 && at.y < 1.15f && inRange;
                tag.rect.gameObject.SetActive(visible);
                if (!visible) continue;
                float fontSize = place.compact ? 20 : 28;
                float padX = place.compact ? 26 : 40;
                float height = place.compact ? 38 : 54;
                tag.text.fontSize = fontSize;
                tag.stripe.rectTransform.sizeDelta = new Vector2(0, place.compact ? 4 : 7);
                tag.rect.GetComponent<Image>().color = place.compact ? new Color(0.03f, 0.08f, 0.11f, 0.72f) : new Color(0.03f, 0.08f, 0.11f, 0.84f);
                if (tag.text.text != place.title || Mathf.Abs(tag.rect.sizeDelta.y - height) > 0.5f)
                {
                    tag.text.text = place.title;
                    tag.rect.sizeDelta = new Vector2(tag.text.GetPreferredValues(place.title).x + padX, height);
                }
                tag.stripe.color = place.color;
                tag.rect.anchorMin = tag.rect.anchorMax = new Vector2(at.x, Mathf.Min(at.y, 0.9f));     // stays below the top edge
                tag.rect.localScale = Vector3.one * (place.compact
                    ? Mathf.Lerp(0.92f, 0.78f, Mathf.InverseLerp(4, Mathf.Max(8, place.maxDistance), flat))
                    : Mathf.Lerp(1, 0.62f, Mathf.InverseLerp(10, Far, flat)));
                float nearAlpha = Mathf.Clamp01((flat - minDist) / (place.compact ? 2.2f : 3f));
                float farAlpha = place.maxDistance > 0 ? Mathf.Clamp01((place.maxDistance - flat) / 3.5f) : 1f;
                tag.group.alpha = nearAlpha * farAlpha;
            }
        }

        Tag Make()
        {
            var back = new GameObject("Tag", typeof(RectTransform), typeof(CanvasGroup)).AddComponent<Image>();
            back.transform.SetParent(transform, false);
            back.color = new Color(0.03f, 0.08f, 0.11f, 0.84f);
            back.raycastTarget = false;
            var stripe = new GameObject("Stripe", typeof(RectTransform)).AddComponent<Image>();
            stripe.transform.SetParent(back.transform, false);
            stripe.raycastTarget = false;
            var s = stripe.rectTransform;
            s.anchorMin = Vector2.zero;
            s.anchorMax = new Vector2(1, 0);
            s.pivot = new Vector2(0.5f, 0);
            s.sizeDelta = new Vector2(0, 7);
            var text = new GameObject("Name", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(back.transform, false);
            text.font = font;
            text.fontSize = 28;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            var r = text.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.sizeDelta = Vector2.zero;
            r.anchoredPosition = new Vector2(0, 3);
            return new Tag { rect = back.rectTransform, group = back.GetComponent<CanvasGroup>(), text = text, stripe = stripe };
        }
    }
}
