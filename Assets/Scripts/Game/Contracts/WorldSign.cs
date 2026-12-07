using UnityEngine;

namespace DeepSeaDive.Game
{
    // A landmark or mini-game the player should be able to find: its name tag floats here.
    public class WorldSign : MonoBehaviour
    {
        public string title;
        public Color color = Color.white;       // the roof or accent colour
        public float maxDistance;               // 0 = always visible (buildings); > 0 = proximity only (mini-games)
        public bool compact;                    // smaller, subtle tag for close-range spots
    }
}
