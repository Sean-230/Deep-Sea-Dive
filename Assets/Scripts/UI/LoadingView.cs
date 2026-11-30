using TMPro;
using UnityEngine;

namespace DeepSeaDive.UI
{
    // Ferry trip screen: map name and one tip (GDD 15.2). The game shows the HUD when loading ends.
    public class LoadingView : MonoBehaviour
    {
        public TMP_Text heading, fact;
        public KeycapText tip;
        public RectTransform spinner;
        int next;

        public void Begin(string map)
        {
            heading.text = UIStrings.Heading.Replace("{map}", map);
            // GDD 15.2 / S2: one trash fact per trip; key hints belong to the Tutorial (15.6).
            tip.Set("");
            fact.text = UIStrings.Facts[next++ % UIStrings.Facts.Length];
        }

        void Update() => spinner.Rotate(0, 0, -180 * Time.unscaledDeltaTime);
    }
}
