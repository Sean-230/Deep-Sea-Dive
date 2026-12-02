using UnityEngine;

namespace DeepSeaDive.Game
{
    // A sphere in a dive map where the water acts on the diver (GDD 8, 18): "plastik", "jaring", "racun" or "lorong".
    public class Hazard : MonoBehaviour
    {
        public string type;
        public float radius;

        public bool Holds(Vector3 p) => (p - transform.position).sqrMagnitude < radius * radius;
    }
}
