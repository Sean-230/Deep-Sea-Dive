using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // Shared by shop cards, upgrade cards, sell rows and summary chips. Unused fields stay empty.
    public class UICard : MonoBehaviour
    {
        public Image icon;
        public TMP_Text title, detail, buttonLabel, price;   // price: shop and upgrade cards
        public Button button;
        public string buyLabel = UIStrings.Buy;             // empty on shop cards: the card itself is pressed
        public GameObject lockMark, checkMark;

        // Every state differs by words or by an icon, never by colour alone (GDD 16).
        public void SetState(CardState state, string requirement = "")
        {
            button.gameObject.SetActive(state != CardState.Owned);
            button.interactable = state == CardState.Buy;
            buttonLabel.text = state == CardState.NotEnough ? UIStrings.NotEnough
                : state == CardState.Locked ? UIStrings.Locked + (detail || requirement == "" ? "" : ": " + requirement) : buyLabel;
            lockMark.SetActive(state == CardState.Locked);
            checkMark.SetActive(state == CardState.Owned);
            if (detail) detail.text = state == CardState.Locked ? requirement : "";
        }
    }
}
