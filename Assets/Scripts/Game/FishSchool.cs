using UnityEngine;

namespace DeepSeaDive.Game
{
    // A school of small fish circling a place. Where each fish swims is a formula of time, so hundreds cost little;
    // fish near the diver are pushed aside. Only to look at: no colliders, no game rules.
    public class FishSchool : MonoBehaviour
    {
        public Mesh mesh;
        public Material material;
        public int count = 60;
        public float radius = 6, height = 1.5f, speed = 1.6f, size = 0.35f;

        Matrix4x4[] drawn;
        Vector3[] push;

        void Awake()
        {
            count = Mathf.Min(count, 500);      // one instanced draw
            drawn = new Matrix4x4[count];
            push = new Vector3[count];
        }

        static float Noise(int i, int k) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + k * 78.233f) * 43758.547f, 1);

        Vector3 Spot(int i, float t)
        {
            float r = radius * (0.7f + 0.55f * Noise(i, 1));
            float a = t * speed / radius + Noise(i, 2) * 2.4f + (i % 2) * Mathf.PI * 0.12f;
            float y = height * (Noise(i, 3) * 2 - 1) + 0.5f * Mathf.Sin(t * 0.6f + a * 2 + i);
            return transform.position + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r * 0.75f);
        }

        void LateUpdate()
        {
            var view = Camera.main;
            if (!view || view.transform.position.y > 0.5f) return;      // nothing to see from above the water
            var eye = view.transform.position;
            if ((eye - transform.position).magnitude > radius + 60) return;
            float t = Time.time, ease = 1 - Mathf.Exp(-4 * Time.deltaTime);
            for (int i = 0; i < count; i++)
            {
                var at = Spot(i, t);
                var ahead = Spot(i, t + 0.15f) - at;
                var off = at - eye;
                float near = 1 - Mathf.Clamp01(off.magnitude / 3.5f);
                push[i] = Vector3.Lerp(push[i], off.normalized * near * 3, ease);
                var face = ahead + push[i] * 0.2f;
                if (face.sqrMagnitude < 1e-6f) face = Vector3.forward;
                drawn[i] = Matrix4x4.TRS(at + push[i], Quaternion.LookRotation(face), Vector3.one * size * (0.75f + 0.5f * Noise(i, 4)));
            }
            var p = new RenderParams(material) { worldBounds = new Bounds(transform.position, Vector3.one * (radius * 4 + 20)) };
            Graphics.RenderMeshInstanced(p, mesh, 0, drawn, count);
        }
    }
}
