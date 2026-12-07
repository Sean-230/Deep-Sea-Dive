using System;
using System.Collections;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // Short-lived objects belong to the loaded world so they disappear when the dive ends.
    public sealed class WeaponEffects : MonoBehaviour
    {
        static readonly Color Ice = new Color(0.43f, 0.88f, 1);
        static Material streak, steel, brass;

        static WeaponEffects Create(Transform world, string name, Vector3 position)
        {
            var effect = new GameObject(name).AddComponent<WeaponEffects>();
            effect.transform.SetParent(world, true);
            effect.transform.position = position;
            return effect;
        }

        public static void Spear(Transform world, Vector3 muzzle, Vector3 end, bool contact, Action<Vector3> impact)
        {
            var effect = Create(world, "Harpoon Spear", muzzle);
            effect.StartCoroutine(effect.Fly(end, contact, impact));
        }

        IEnumerator Fly(Vector3 end, bool contact, Action<Vector3> impact)
        {
            var direction = end - transform.position;
            if (direction.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(direction);
            steel ??= new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.65f, 0.79f, 0.85f) };
            brass ??= new Material(steel) { color = new Color(0.92f, 0.55f, 0.14f) };
            var shaft = Part("Shaft", PrimitiveType.Cylinder, new Vector3(0, 0, -0.37f),
                new Vector3(0.036f, 0.32f, 0.036f), Quaternion.Euler(90, 0, 0), steel);
            var head = Part("Tip", PrimitiveType.Sphere, new Vector3(0, 0, -0.075f),
                new Vector3(0.09f, 0.065f, 0.21f), Quaternion.identity, steel);
            var collar = Part("Collar", PrimitiveType.Cylinder, new Vector3(0, 0, -0.59f),
                new Vector3(0.065f, 0.038f, 0.065f), Quaternion.Euler(90, 0, 0), brass);
            var leftBarb = Part("Left Barb", PrimitiveType.Cube, new Vector3(-0.039f, 0, -0.13f),
                new Vector3(0.023f, 0.026f, 0.15f), Quaternion.Euler(0, 32, 0), steel);
            var rightBarb = Part("Right Barb", PrimitiveType.Cube, new Vector3(0.039f, 0, -0.13f),
                new Vector3(0.023f, 0.026f, 0.15f), Quaternion.Euler(0, -32, 0), steel);
            var tail = new GameObject("Wake").transform;
            tail.SetParent(transform, false);
            tail.localPosition = Vector3.back * 0.63f;
            var trail = Trail(tail.gameObject, 0.16f, 0.055f, Ice);

            const float speed = 28;
            while (transform.position != end)
            {
                transform.position = Vector3.MoveTowards(transform.position, end, speed * Time.deltaTime);
                yield return null;
            }
            trail.emitting = false;
            impact(end);
            if (!contact)
            {
                shaft.enabled = head.enabled = collar.enabled = leftBarb.enabled = rightBarb.enabled = false;
                Destroy(gameObject, trail.time);
                yield break;
            }
            Destroy(gameObject, 0.65f);
        }

        Renderer Part(string label, PrimitiveType shape, Vector3 at, Vector3 size, Quaternion rotation, Material material)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = label;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            part.transform.SetParent(transform, false);
            part.transform.SetLocalPositionAndRotation(at, rotation);
            part.transform.localScale = size;
            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        public static void Slash(Transform world, WorldItem knife)
        {
            var effect = Create(world, "Knife Trail", knife.WeaponTip);
            effect.StartCoroutine(effect.FollowBlade(knife));
        }

        IEnumerator FollowBlade(WorldItem knife)
        {
            var trail = Trail(gameObject, 0.14f, 0.08f, new Color(0.82f, 0.95f, 1, 0.8f));
            for (float left = 0.38f; left > 0 && knife && knife.gameObject.activeInHierarchy; left -= Time.deltaTime)
            {
                transform.position = knife.WeaponTip;
                yield return null;
            }
            trail.emitting = false;
            Destroy(gameObject, trail.time);
        }

        static Material Streak => streak ? streak : streak = new Material(Shader.Find("Sprites/Default"));

        static TrailRenderer Trail(GameObject root, float lifetime, float width, Color color)
        {
            var trail = root.AddComponent<TrailRenderer>();
            trail.sharedMaterial = Streak;
            trail.time = lifetime;
            trail.startWidth = width;
            trail.endWidth = 0;
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0);
            trail.minVertexDistance = 0.015f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return trail;
        }

        public static void Discharge(Transform world, WorldItem baton, Enemy target)
        {
            var effect = Create(world, "Baton Discharge", baton.WeaponTip);
            effect.StartCoroutine(effect.Arc(baton, target));
        }

        IEnumerator Arc(WorldItem baton, Enemy target)
        {
            var arcs = new LineRenderer[3];
            for (int i = 0; i < arcs.Length; i++)
            {
                var branch = new GameObject("Arc");
                branch.transform.SetParent(transform, false);
                var line = arcs[i] = branch.AddComponent<LineRenderer>();
                line.sharedMaterial = Streak;
                line.positionCount = 7;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var flash = gameObject.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.range = 2.4f;
            flash.color = Ice;

            const float duration = 0.5f;
            for (float elapsed = 0; elapsed < duration && baton && baton.gameObject.activeInHierarchy; elapsed += Time.deltaTime)
            {
                var tip = baton.WeaponTip;
                transform.position = tip;
                float strength = 1 - Mathf.Pow(elapsed / duration, 2);
                int pulse = Mathf.FloorToInt(elapsed * 30);
                flash.intensity = 5 * strength;
                for (int i = 0; i < arcs.Length; i++)
                {
                    var line = arcs[i];
                    // Keep small branches on the shaft during the wind-up, when the tip can leave the view.
                    var origin = i == 0 ? tip : Vector3.Lerp(baton.transform.position, tip, i == 1 ? 0.55f : 0.76f);
                    var spark = baton.transform.TransformDirection(new Vector3((i - 1) * 0.24f, i == 1 ? 0.23f : -0.15f, 0.34f));
                    var end = i == 0 && target ? target.Center : origin + spark;
                    var color = i == 0 ? Color.white : Ice;
                    line.startColor = new Color(color.r, color.g, color.b, strength);
                    line.endColor = Ice * new Color(1, 1, 1, strength * 0.75f);
                    line.startWidth = (i == 0 ? 0.023f : 0.011f) * strength;
                    line.endWidth = 0.003f * strength;
                    for (int j = 0; j < line.positionCount; j++)
                    {
                        float t = j / (float)(line.positionCount - 1);
                        float jitter = Mathf.Sin(t * Mathf.PI) * (i == 0 ? 0.14f : 0.075f);
                        var offset = new Vector3(Mathf.Sin(j * 12.5f + pulse * 4.1f), Mathf.Cos(j * 7.3f + pulse * 9.7f), Mathf.Sin(i * 5.8f + j * 14.9f));
                        line.SetPosition(j, Vector3.Lerp(origin, end, t) + offset * jitter);
                    }
                }
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
