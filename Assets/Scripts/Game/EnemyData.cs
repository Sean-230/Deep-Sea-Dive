using UnityEngine;

namespace DeepSeaDive.Game
{
    // Plastic Puffer numbers (GDD 7.3, 7.5).
    public class EnemyData : ScriptableObject
    {
        public GameObject prefab;
        public float hp = 50, damage = 15, detectRange = 5, giveUpRange = 8, chaseSpeed = 1.8f, patrolSpeed = 0.6f;
        public float alertSeconds = 1, attackRange = 1.3f, attackInterval = 2, healAfter = 10, radius = 0.4f;
        public float stunSeconds = 30;      // knocked out when HP runs out (GDD 7.3)
        public string alertSound = "sfx_buntal_kembang";     // "" for no sound
        public string id = "enemy_ikan_buntal";
        public string swimClip = "renang", alertClip = "mengembang", attackClip = "serang", stunClip = "pingsan";
        public string chaseClip = "";    // "" plays swimClip while chasing (kejar, jalan)
        public bool chases = true;       // false: drifts or sits, and only hurts on touch (jellyfish, ray, urchin)
        public bool floor;               // walks on the seabed instead of hovering 1.2 m above it (crabs, urchin, drum worm)
        public bool immune;              // weapons do nothing (urchin, GDD 7.3)
        public float patrolRadius = 1.5f;// how far it wanders from home while patrolling
        public float leash = 999;        // gives up when this far from home (eel back to its hole, GDD 7.5)
        public float lungeSpeed;         // 0 = none; a burst speed inside lungeRange (shark, eel ambush, GDD 7.5)
        public float lungeRange = 4;
        public float strikeRange;        // non-chasers: distance that triggers the strike; 0 = attackRange
    }
}
