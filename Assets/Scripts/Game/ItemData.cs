using UnityEngine;

namespace DeepSeaDive.Game
{
    // One item (GDD 5, 6.3). GameBuild fills the references and keeps numbers already edited in the Inspector.
    public class ItemData : ScriptableObject
    {
        public string id, displayName;
        public Sprite icon;
        public GameObject prefab;           // null for items without a world model (Flare)
        public bool junk, twoHanded;
        public int maxStack = 1;
        public int price, rarity, weight;   // junk: base price, 0 Common .. 3 Legendary, weight 1..5 in the bag (GDD 5)
        [Header("Weapon (damage 0 = not a weapon)")]
        public float damage;
        public float range, cooldown, stagger, push;
        public string handClip, swingSound;
    }
}
