using System;
using UnityEngine;

namespace DeepSeaDive.UI
{
    // Upgrade terminal (GDD 6.5). Levels are bought in order.
    public class UpgradeView : MonoBehaviour
    {
        [Serializable]
        public class Entry
        {
            public string name;
            public int price;
            public int requires = -1;
            public bool owned;
            public UICard card;
        }

        public Entry[] entries;

        // A refill at the ferry rack costs 25 Credits, 15 once the compressor is owned (GDD 6.4, 6.5).
        public int RefillPrice => Owns("Oxygen Compressor") ? 15 : 25;

        public bool Owns(string name) => Array.Exists(entries, e => e.owned && e.name == name);

        public void Refresh(int money)
        {
            foreach (var e in entries)
            {
                bool missing = e.requires >= 0 && !entries[e.requires].owned;
                var state = e.owned ? CardState.Owned : missing ? CardState.Locked
                    : money < e.price ? CardState.NotEnough : CardState.Buy;
                e.card.price.text = e.price + " " + UIStrings.Credits;
                e.card.SetState(state, missing ? entries[e.requires].name : "");
            }
        }
    }
}
