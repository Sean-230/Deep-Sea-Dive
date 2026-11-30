using System;
using UnityEngine;

namespace DeepSeaDive.UI
{
    // Shop terminal. Prices and unlock levels are filled by UIBuild from GDD 6.3 to 6.5 and editable in the Inspector.
    public class ShopView : MonoBehaviour
    {
        [Serializable]
        public class Entry
        {
            public string name;
            public int price;
            public int shopLevel = 1;
            public int requires = -1;   // index of an entry that must be owned first
            public bool once;           // passive gear is bought only once (GDD 17.2)
            public bool owned;
            public UICard card;
        }

        public Entry[] entries;
        public int shopLevel = 1;
        public GameObject[] pages;
        public GameObject[] tabMarks;

        public void SetTab(int tab)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].SetActive(i == tab);
                tabMarks[i].SetActive(i == tab);
            }
        }

        public void Refresh(int money)
        {
            foreach (var e in entries)
            {
                bool missing = e.requires >= 0 && !entries[e.requires].owned;
                var state = e.owned ? CardState.Owned
                    : shopLevel < e.shopLevel || missing ? CardState.Locked
                    : money < e.price ? CardState.NotEnough : CardState.Buy;
                string need = shopLevel < e.shopLevel ? UIStrings.Shop + " " + e.shopLevel : missing ? entries[e.requires].name : "";
                e.card.price.text = e.price + " " + UIStrings.Credits;
                e.card.SetState(state, need);
            }
        }
    }
}
