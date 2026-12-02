using TMPro;
using UnityEngine;

namespace DeepSeaDive.UI
{
    // Dr. Voss on the radio (GDD 15.9, 16): speaker and line near the bottom, no box. Text only; the sound is played by game code.
    public class RadioView : MonoBehaviour
    {
        public TMP_Text text;
        public CanvasGroup group;
        float until;

        public bool Playing => text.gameObject.activeSelf;

        // An empty speaker shows a plain caption. Without a duration, longer lines stay longer.
        public void Say(string speaker, string line, float seconds = 0)
        {
            text.text = speaker.Length > 0 ? $"<color=#E0A82E>{speaker}:</color> \"{line}\"" : line;
            text.gameObject.SetActive(true);
            until = Time.time + (seconds > 0 ? seconds : Mathf.Max(4, line.Length * 0.07f));
        }

        public void Hide() => text.gameObject.SetActive(false);

        // Above the slots on the HUD, at the very bottom elsewhere; invisible while a window covers the screen.
        public void Place(bool onHud, bool clear)
        {
            ((RectTransform)transform).anchoredPosition = new Vector2(0, onHud ? 222 : 80);
            group.alpha = clear ? 1 : 0;
        }

        void Update()
        {
            if (Playing && Time.time > until) Hide();     // scaled: pausing keeps the line
        }
    }
}
