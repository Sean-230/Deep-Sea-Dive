using UnityEngine;

namespace DeepSeaDive.Game
{
    // A jellyfish, turtle, manta or the giant of the trench: swims an oval round its place, or only bobs when the oval is zero.
    // Turning only (spin) makes a searchlight. Only to look at: no colliders, no game rules.
    public class Drifter : MonoBehaviour
    {
        public Vector2 oval;
        public float speed = 1, bob = 0.5f, phase, spin;

        Vector3 home;

        void Awake() => home = transform.position;

        Vector3 Spot(float t)
        {
            float a = oval.x > 0 ? t * speed / Mathf.Max(oval.x, oval.y) + phase : 0;
            return home + new Vector3(Mathf.Cos(a) * oval.x, Mathf.Sin(t * 0.5f + phase * 3) * bob, Mathf.Sin(a) * oval.y);
        }

        void Update()
        {
            float t = Time.time;
            transform.position = Spot(t);
            if (spin != 0) transform.Rotate(0, spin * Time.deltaTime, 0, Space.World);
            if (oval.x <= 0) return;
            transform.rotation = Quaternion.LookRotation(Spot(t + 0.2f) - transform.position);
        }
    }
}
