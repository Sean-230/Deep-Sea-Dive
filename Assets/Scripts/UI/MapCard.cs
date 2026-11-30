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

        public void Refresh(int money, bool selectionClosed)
        {
            go.gameObject.SetActive(unlocked);
            go.interactable = !selectionClosed;
            closedMark.SetActive(unlocked && selectionClosed);
            lockedGroup.SetActive(!unlocked);
            price.text = unlockCost + " " + UIStrings.Credits;
            buy.interactable = !selectionClosed && money >= unlockCost;
            buyLabel.text = selectionClosed ? UIStrings.Locked : money >= unlockCost ? UIStrings.Buy : UIStrings.NotEnough;
        }
    }
}
