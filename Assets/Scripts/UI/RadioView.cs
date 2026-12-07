using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // Dr. Voss on the radio (GDD 15.9, 16): speaker and line near the bottom, no box. Text only; the sound is played by game code.
    public class RadioView : MonoBehaviour
    {
        public TMP_Text text;
        public CanvasGroup group;
        float until;
        RawImage portrait;      // Dr. Voss, bottom right, only while Voss is the speaker
        bool voss;

        public bool Playing => text.gameObject.activeSelf;

        // An empty speaker shows a plain caption. Without a duration, longer lines stay longer.
        public void Say(string speaker, string line, float seconds = 0)
        {
            text.text = speaker.Length > 0 ? $"<color=#E0A82E>{speaker}:</color> \"{line}\"" : line;
            text.gameObject.SetActive(true);
            until = Time.time + (seconds > 0 ? seconds : Mathf.Max(7, line.Length * 0.12f));     // slow readers
            voss = speaker == UIStrings.Voss;
            if (voss && !portrait)
            {
                portrait = new GameObject("VossPortrait", typeof(RectTransform)).AddComponent<RawImage>();
                portrait.texture = Resources.Load<Texture2D>("voss");
                portrait.raycastTarget = false;
                var r = portrait.rectTransform;
                r.SetParent(transform.parent, false);
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, 0);
                r.sizeDelta = new Vector2(240, 320);
                r.anchoredPosition = new Vector2(-20, 0);
            }
            Portrait();
        }

        public void Hide() { text.gameObject.SetActive(false); Portrait(); }

        void Portrait()
        {
            if (!portrait) return;
            portrait.gameObject.SetActive(voss && Playing);
            portrait.color = new Color(1, 1, 1, group.alpha);
        }

        // Above the slots on the HUD, at the very bottom elsewhere; invisible while a window covers the screen.
        public void Place(bool onHud, bool clear)
        {
            ((RectTransform)transform).anchoredPosition = new Vector2(0, onHud ? 222 : 80);
            group.alpha = clear ? 1 : 0;
            Portrait();
        }

        void Update()
        {
            if (Playing && Time.time > until) Hide();     // scaled: pausing keeps the line
        }
    }
}
