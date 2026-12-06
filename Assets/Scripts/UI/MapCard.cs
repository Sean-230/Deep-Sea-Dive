using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // One of the four map cards on the Map & Progress terminal.
    public class MapCard : MonoBehaviour
    {
        public int unlockCost;
        public bool unlocked;
        public Button go, buy;
        public TMP_Text buyLabel, price;
        public GameObject lockedGroup, closedMark;
        public Image picture;
        Outline ring;

        public bool Highlighted => ring && ring.enabled;

        // A gold border that pulses (unscaled time: the terminal stops the game clock) and the card grows a little.
        public void Highlight(bool on)
        {
            if (!ring && !on) return;
            if (!ring)
            {
                ring = picture.gameObject.AddComponent<Outline>();
                ring.effectColor = new Color(1f, 0.8f, 0.2f);
            }
            ring.enabled = on;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5);
            ring.effectDistance = new Vector2(4 + 6 * pulse, -(4 + 6 * pulse));
            ring.effectColor = new Color(1f, 0.8f, 0.2f, 0.4f + 0.6f * pulse);
            transform.localScale = Vector3.one * (on ? 1 + 0.03f * pulse : 1);
        }

        public void Refresh(int money, bool selectionClosed)
        {
            // Locked maps show their picture dimmed; owned maps in full colour.
            picture.color = unlocked ? Color.white : new Color(0.35f, 0.38f, 0.4f);
            go.gameObject.SetActive(unlocked);
            go.interactable = !selectionClosed;
            closedMark.SetActive(unlocked && selectionClosed);
            lockedGroup.SetActive(!unlocked);
            price.text = unlockCost + " " + UIStrings.Credits;
            buy.interactable = !selectionClosed && money >= unlockCost;
            buyLabel.text = selectionClosed ? UIStrings.Locked : money >= unlockCost ? UIStrings.Buy : UIStrings.NotEnough;
            // An owned map on a closed day says why it cannot be chosen (the closed mark is shown only for owned maps).
            var words = closedMark.GetComponentInChildren<TMP_Text>();
            words.text = UIStrings.SubmitFirst;
            words.textWrappingMode = TextWrappingModes.NoWrap;
            words.fontSize = 24;
            words.rectTransform.sizeDelta = new Vector2(300, 40);
            words.rectTransform.anchoredPosition = new Vector2(40, 0);
        }
    }
}
