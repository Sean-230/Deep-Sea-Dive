using System;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // Tunable numbers (GDD 4, 7, 15.6, 17) and the prefabs GameBuild fills in.
    public class GameData : ScriptableObject
    {
        [Header("Movement (GDD 17.1)")]
        public float walkSpeed = 3;
        public float runFactor = 1.7f;      // Shift on the island
        public float jumpHeight = 0.8f, climbSpeed = 1.5f, clinicHp = 20;
        [Header("Bag (GDD 4.3)")]
        public int bagCapacity = 20;
        public int netBagBonus = 10;
        public float fullBagFactor = 0.75f;     // speed with a full bag
        public float swimSpeed = 3, fastFactor = 1.5f, fastOxygenFactor = 1.5f, twoHandFactor = 0.75f, finFactor = 1.2f;
        [Header("Swimming feel (GDD 17.1)")]
        public float swimUpK = 5, swimGlideK = 2.5f, swimTurnK = 6;     // how fast the swim follows the keys: speeding up, gliding, turning
        public float swimHeldStop = 30;     // m/s slowed per second in a net
        public float strokeSeconds = 1.1f, strokeSwing = 0.08f;     // the arm stroke: top speed swings by this fraction
        public float bobHeight = 0.06f, bobSeconds = 2.5f;     // at rest the diver keeps its depth and bobs near the surface
        public float interactRange = 2, cargoRadius = 2.2f;
        [Header("Oxygen and HP (GDD 4.2, 6.4, 7.1)")]
        public float tankSeconds = 300;
        public float basicTankSeconds = 345, hp = 100, basicHp = 125, noOxygenSeconds = 10, tankSwapSeconds = 2;
        public float safeZone = 10, hitImmunity = 1.5f;
        [Header("Mutant fish swarm (GDD 7.7)")]
        public float swarmDamage = 10;
        public float swarmInterval = 1.5f, swarmSpeedFactor = 1.2f, swarmGrowth = 0.6f;
        public int swarmStart = 5, swarmMax = 30;
        [Header("Tutorial (GDD 15.6)")]
        public int tutorialCredits = 500;
        public int startCredits = 100, quota = 450;
        public float travelSeconds = 7, fragmentSeconds = 4;

        [Header("Island mini games (GDD 18.2)")]
        public float rangeSeconds = 60;
        public float rangeReload = 1.2f, boltSpeed = 25, plantGrowSeconds = 30, biteWindow = 1.6f;
        public int sortRounds = 8;

        public EnemyData puffer;
        public EnemyData[] enemies;         // every creature of the four maps, the puffer included
        public ItemData[] items;
        public GameObject baseIsland, diveSite, hands, mutantFish, heart, diver;     // diver: the body on deck in the sail-off shot
        public GameObject[] mapSites;       // the four dive maps in the order of the Map screen
        public GameObject[] lootModels;     // Trash Bin, Wooden Crate, Old Fridge, Small Container

        public ItemData Item(string id) => Array.Find(items, i => i.id == id);
        public EnemyData Enemy(string id) => Array.Find(enemies, e => e.id == id);
    }
}
