using UnityEngine;

namespace DeepSeaDive.Game
{
    // Root component of the BaseIsland and DiveSite prefabs. Each prefab sits at the origin; only one is active.
    public class WorldRoot : MonoBehaviour
    {
        public Atmosphere air, water;       // water is used while the camera is below waterY
        public float waterY;
        public float seabedY;               // lowest walkable/swimmable floor
        public Vector2 halfExtent;          // playable half size on x and z around the origin
        public bool preferOpenSeaDeparture; // pivot before leaving this site, where scenery breaks the surface
        public Light sun;                   // the one directional light of this world
        public Transform ferry;             // the ferry inside this world (children: its points and colliders)
    }
}
