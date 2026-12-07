using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // Expedition HUD, laid out per UI Asset/hud_layout.md; behaviour per GDD 16.
    public class HudView : MonoBehaviour
    {
        [Serializable]
        public struct Slot
        {
            public Sprite icon;
            public int count;       // flares, 0 = no badge
            public float charge;    // spare tank or scooter battery 0..1, used only when metered
            public bool metered;
        }

        static readonly Color Cyan = new Color32(0x7F, 0xD0, 0xE0, 255);
        static readonly Color Yellow = new Color32(0xE0, 0xA8, 0x2E, 255);
        static readonly Color Red = new Color32(0xD6, 0x4A, 0x3C, 255);
        public const float SlotSpacing = 104;

        public Image oxygenFill, hpFill, grappleFill, oil, hurtFlash;
        public GameObject warning, crack1, crack2, itemStatus, tangled, grapple, guarded, money;
        public TMP_Text itemStatusText, guardedText;
        public KeycapText prompt, message;
        public HudSlot[] slots;     // 7; the first 3 are used without the Net Bag
        public RadarView radar;
        public GameObject[] diveOnly;   // HP and oxygen, hidden on the island
        public GameObject crosshair;

        float oxygen = 1, hpRatio = 1, messageUntil, oilUntil, hurtUntil;

        // A hit reddens the screen to 45% and it fades over 0.4 s (set in Update).
        public void Hurt() => hurtUntil = Time.unscaledTime + 0.4f;

        public void SetOxygen(float fraction)
        {
            oxygen = Mathf.Clamp01(fraction);
            oxygenFill.fillAmount = oxygen;
            oxygenFill.color = oxygen < 0.15f ? Red : oxygen < 0.3f ? Yellow : Cyan;
            Warn();
        }

        // The day clock, credits and the return warning sit under the oxygen tank (built here, no prefab change).
        TMP_Text clockText, creditText, alertText;
        GameObject clockPanel;

        TMP_Text Label(string name, float y, float size, Color color, TextAlignmentOptions align, Vector2 anchor, float x)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(clockPanel.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.sizeDelta = new Vector2(520, 60);
            rect.anchoredPosition = new Vector2(x, y);
            var text = go.AddComponent<TextMeshProUGUI>();
            text.font = itemStatusText.font;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            return text;
        }

        void EnsureClock()
        {
            if (clockPanel) return;
            clockPanel = new GameObject("DayClock", typeof(RectTransform));
            var root = (RectTransform)clockPanel.transform;
            root.SetParent(transform, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            clockPanel.transform.SetAsFirstSibling();
            var topLeft = new Vector2(0, 1);
            clockText = Label("Clock", -50, 38, Color.white, TextAlignmentOptions.Left, topLeft, 330);
            creditText = Label("Credits", -95, 30, Yellow, TextAlignmentOptions.Left, topLeft, 330);
            alertText = Label("ReturnAlert", -170, 54, Red, TextAlignmentOptions.Center, new Vector2(0.5f, 1), 0);
            alertText.rectTransform.sizeDelta = new Vector2(900, 80);
            BuildCombat();
            BuildKeys();
            clockPanel.SetActive(false);
        }

        // The controls, bottom left, on the island and at sea (outside clockPanel, which is dive only).
        TMP_Text keys;
        void BuildKeys()
        {
            keys = Label("Keys", 130, 22, new Color(1, 1, 1, 0.85f), TextAlignmentOptions.BottomLeft, Vector2.zero, 24);
            keys.transform.SetParent(transform, false);
            keys.rectTransform.sizeDelta = new Vector2(420, 330);
            keys.text = UIStrings.Keys;
        }

        // One real second is one in-game minute: 12:00 PM at the start of an expedition, 7:00 PM when the ship leaves.
        public static string ClockText(float secondsLeft)
        {
            int minutes = Mathf.Clamp(Mathf.RoundToInt(UIManager.DaySeconds - secondsLeft), 0, (int)UIManager.DaySeconds);
            int hour = 12 + minutes / 60;
            return (hour > 12 ? hour - 12 : hour) + ":" + (minutes % 60).ToString("00") + " PM";
        }

        public void SetClock(float secondsLeft)
        {
            EnsureClock();
            clockText.text = ClockText(secondsLeft);
        }

        public void SetCredits(int credits)
        {
            EnsureClock();
            creditText.text = UIStrings.Credits + " " + credits;
        }

        // Empty hides it.
        public void SetAlert(string text)
        {
            EnsureClock();
            alertText.text = text;
            alertText.alpha = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 8);
        }

        // Combat feedback, built in code like the clock: red arrows for where a hit came from, a hit marker and the weapon's charge ring.
        sealed class Arrow { public RectTransform pivot; public Image image; public float until; }
        readonly Arrow[] arrows = new Arrow[4];
        RectTransform marker;
        Image[] markerBars, ring;
        float markUntil;
        bool markKill, markSneak;
        const float ArrowSeconds = 1.3f, MarkSeconds = 0.2f;

        RectTransform Piece(string name, Sprite sprite, Vector2 size, Vector2 at, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = at;
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return rect;
        }

        void BuildCombat()
        {
            var wedge = LoadingView.Paint(64, 64, (u, v) => new Color(1, 1, 1, Mathf.Clamp01((0.5f * (1 - v) - Mathf.Abs(u - 0.5f)) * 14) * Mathf.Clamp01(v * 8)));
            var bar = LoadingView.Paint(8, 8, (u, v) => Color.white);
            var circle = LoadingView.Paint(128, 128, (u, v) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2;
                return new Color(1, 1, 1, Mathf.Clamp01((d - 0.78f) * 30) * Mathf.Clamp01((1 - d) * 30));
            });
            for (int i = 0; i < arrows.Length; i++)
            {
                var pivot = Piece("HurtArrow", null, Vector2.zero, Vector2.zero, clockPanel.transform);
                Destroy(pivot.GetComponent<Image>());
                var tip = Piece("Tip", wedge, new Vector2(120, 90), new Vector2(0, 250), pivot);
                arrows[i] = new Arrow { pivot = pivot, image = tip.GetComponent<Image>() };
                arrows[i].image.enabled = false;
            }
            marker = Piece("HitMarker", null, Vector2.zero, Vector2.zero, clockPanel.transform);
            Destroy(marker.GetComponent<Image>());
            markerBars = new Image[2];
            for (int i = 0; i < 2; i++)
            {
                var b = Piece("Bar", bar, new Vector2(34, 4), Vector2.zero, marker);
                b.localRotation = Quaternion.Euler(0, 0, i == 0 ? 45 : -45);
                markerBars[i] = b.GetComponent<Image>();
            }
            marker.gameObject.SetActive(false);
            var ringRect = Piece("ChargeRing", circle, new Vector2(64, 64), Vector2.zero, clockPanel.transform);
            var ringImage = ringRect.GetComponent<Image>();
            ringImage.type = Image.Type.Filled;
            ringImage.fillMethod = Image.FillMethod.Radial360;
            ringImage.color = new Color(1, 1, 1, 0.8f);
            ring = new[] { ringImage };
            ringRect.gameObject.SetActive(false);
        }

        // From the direction the diver faces, degrees clockwise. The oldest arrow is reused.
        public void HurtFrom(float angle)
        {
            EnsureClock();
            var arrow = System.Array.Find(arrows, a => a.until <= Time.unscaledTime) ?? arrows[0];
            arrow.pivot.localRotation = Quaternion.Euler(0, 0, -angle);
            arrow.until = Time.unscaledTime + ArrowSeconds;
            arrow.image.enabled = true;
        }

        // A white cross at the crosshair for a landed hit: red when it knocked the creature out, gold for a sneak attack.
        public void HitMarker(bool kill, bool sneak)
        {
            EnsureClock();
            markUntil = Time.unscaledTime + MarkSeconds;
            markKill = kill;
            markSneak = sneak;
            marker.gameObject.SetActive(true);
        }

        // 1 hides the ring; below that it fills as the weapon recovers.
        public void SetCharge(float charge)
        {
            EnsureClock();
            ring[0].gameObject.SetActive(charge < 1);
            ring[0].fillAmount = charge;
        }

        void CombatTick(float now)
        {
            if (arrows[0] == null) return;
            foreach (var a in arrows)
            {
                float k = Mathf.Clamp01((a.until - now) / ArrowSeconds);
                if (k <= 0) { a.image.enabled = false; continue; }
                a.image.color = new Color(0.9f, 0.1f, 0.08f, Mathf.Min(1, k * 1.6f));
            }
            if (!marker.gameObject.activeSelf) return;
            float m = Mathf.Clamp01((markUntil - now) / MarkSeconds);
            if (m <= 0) { marker.gameObject.SetActive(false); return; }
            var color = markKill ? new Color(1, 0.2f, 0.15f) : markSneak ? new Color(1, 0.85f, 0.25f) : Color.white;
            color.a = m;
            foreach (var b in markerBars) b.color = color;
            marker.localScale = Vector3.one * (1 + 0.5f * (1 - m));
        }

        public void SetDiveHud(bool dive, bool aim)
        {
            EnsureClock();
            clockPanel.SetActive(dive);
            foreach (var go in diveOnly) go.SetActive(dive);
            if (!dive) { warning.SetActive(false); crack1.SetActive(false); crack2.SetActive(false); }
            crosshair.SetActive(aim);
        }

        public void SetHp(float hp, float max)
        {
            hpRatio = max > 0 ? Mathf.Clamp01(hp / max) : 0;
            hpFill.fillAmount = hpRatio;
            crack1.SetActive(hp < 60 && hp >= 30);
            crack2.SetActive(hp < 30);
            Warn();
        }

        void Warn() => warning.SetActive(oxygen < 0.15f);

        public void SetSlots(IList<Slot> items, int selected)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                bool used = i < items.Count;
                slots[i].gameObject.SetActive(used);
                if (!used) continue;
                var rect = (RectTransform)slots[i].transform;
                rect.anchoredPosition = new Vector2((i - (items.Count - 1) / 2f) * SlotSpacing, rect.anchoredPosition.y);
                var s = items[i];
                slots[i].Set(s.icon, i == selected, s.count, s.metered ? s.charge : -1);
            }
        }

        // Null or empty hides the panel above the slots.
        public void SetItemStatus(string text)
        {
            itemStatus.SetActive(!string.IsNullOrEmpty(text));
            itemStatusText.text = text;
        }

        // One line at the interaction position; "[E]" style tokens become keycaps. showMoney is for the refill prompt.
        public void SetPrompt(string text, bool showMoney = false)
        {
            guarded.SetActive(false);
            prompt.Set(text);
            money.SetActive(showMoney);
        }

        public void SetGuarded(string item)
        {
            SetPrompt("");
            guarded.SetActive(true);
            guardedText.text = UIStrings.Guarded.Replace("{item}", item);
        }

        public void SetTangled(bool on) => tangled.SetActive(on);

        public void ShowMessage(string text, float seconds)
        {
            message.Set(text);
            message.gameObject.SetActive(true);
            messageUntil = Time.time + seconds;     // scaled: a message waits while the game is paused
        }

        public bool RadarOpen => radar.gameObject.activeSelf;
        public void SetRadarOpen(bool open) => radar.gameObject.SetActive(open);

        public void SetGrapple(bool owned, float ready)
        {
            grapple.SetActive(owned);
            grappleFill.fillAmount = ready;
        }

        // Oil Ray ink: 4 seconds, fading in the last one (GDD 17.5).
        public void ShowOil(float seconds = 4)
        {
            oilUntil = Time.unscaledTime + seconds;
            oil.gameObject.SetActive(true);
            oil.color = Color.white;
        }

        public void ClearEffects()
        {
            oil.gameObject.SetActive(false);
            message.gameObject.SetActive(false);
            SetRadarOpen(false);
        }

        // Leaving the expedition lowers the arm.
        void OnDisable() => SetRadarOpen(false);

        void Update()
        {
            if (keys) keys.enabled = SettingsView.ShowKeys;
            float now = Time.unscaledTime;
            CombatTick(now);
            var c = oxygenFill.color;
            c.a = oxygen < 0.15f && now % 0.6f > 0.3f ? 0.25f : 1;
            oxygenFill.color = c;
            if (hurtFlash)
            {
                var red = hurtFlash.color;
                red.a = Mathf.Clamp01((hurtUntil - now) / 0.4f) * 0.45f;
                hurtFlash.color = red;
            }
            if (message.gameObject.activeSelf && Time.time > messageUntil) message.gameObject.SetActive(false);
            if (oil.gameObject.activeSelf)
            {
                oil.color = new Color(1, 1, 1, Mathf.Clamp01(oilUntil - now));
                if (now > oilUntil) oil.gameObject.SetActive(false);
            }
        }
    }
}
