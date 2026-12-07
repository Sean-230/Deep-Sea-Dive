using UnityEngine;

namespace DeepSeaDive.Game
{
    // A chunk thrown out of the exploding island: it flies, tumbles, falls and shrinks away.
    public class BlastDebris : MonoBehaviour
    {
        public Vector3 velocity, spin;
        public float life = 3;
        float age;
        Vector3 size;

        void Start() => size = transform.localScale;

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            velocity += Vector3.down * 9 * dt;
            transform.position += velocity * dt;
            transform.Rotate(spin * dt);
            transform.localScale = size * (1 - Mathf.SmoothStep(0.6f, 1, age / life));
            if (age >= life) Destroy(gameObject);
        }
    }
}
