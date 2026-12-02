using UnityEngine;

namespace DeepSeaDive.Game
{
    // A place on the island where a mini game is played. +Z is the direction faced there.
    public class MiniGameSpot : MonoBehaviour
    {
        public MiniGameKind kind;
        public GameObject[] models;     // Range: targets. Fishing, Sorting: one per id. Garden, Nursery: growth stages.
        public string[] ids;            // Fishing, Sorting: the junk id of each model
        public GameObject tool, extra;  // Range: harpoon and spear. Fishing: magnet and rope.
        public GameObject[] cove;       // Nursery: the mangroves that appear in the cove, shared by every tub
    }
}
