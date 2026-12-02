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

        public void SetDiveHud(bool dive, bool aim)
        {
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
            float now = Time.unscaledTime;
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
