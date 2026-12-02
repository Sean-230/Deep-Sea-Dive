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

        // A refill at the ferry rack costs 25 Credits, 10 once the compressor is owned (GDD 6.4, 6.5).
        public int RefillPrice => Owns("Oxygen Compressor") ? 10 : 25;

        public bool Owns(string name) => Array.Exists(entries, e => e.owned && e.name == name);

        // The Tutorial sells only the Oxygen Compressor (GDD 15.6); the other cards show as locked.
        public void Refresh(int money, bool tutorial = false)
        {
            foreach (var e in entries)
            {
                bool missing = e.requires >= 0 && !entries[e.requires].owned;
                bool locked = tutorial && e.name != "Oxygen Compressor";
                var state = e.owned ? CardState.Owned : missing || locked ? CardState.Locked
                    : money < e.price ? CardState.NotEnough : CardState.Buy;
                e.card.price.text = e.price + " " + UIStrings.Credits;
                e.card.SetState(state, missing ? entries[e.requires].name : "");
            }
        }
    }
}
