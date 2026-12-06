using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // Map & Progress terminal (GDD 15.3, 15.4, 15.8).
    public class MapView : MonoBehaviour
    {
        public MapCard[] cards;
        public Button submit, mission;
        public GameObject submitLock, missionCard, missionLock;

        // The tutorial's map step: the first card (Plastic Cove) gets the pulsing border until a map is chosen.
        public void Highlight(bool on) => cards[0].Highlight(on);

        public void Refresh(UIManager ui)
        {
            bool afterDayThree = ui.quotaDue;
            foreach (var card in cards) card.Refresh(ui.money, afterDayThree);
            submit.interactable = afterDayThree;
            submitLock.SetActive(!afterDayThree);
            // The special mission card appears only with all four fragments, and closes like the maps.
            missionCard.SetActive(ui.fragments >= UIManager.AllFragments);
            mission.interactable = !afterDayThree;
            missionLock.SetActive(afterDayThree);
        }
    }
}
