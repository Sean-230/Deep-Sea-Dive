using System.Collections.Generic;
using DeepSeaDive.UI;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // The Shutdown (GDD 15.9 S10), filmed: the alarm and a short shake, then the camera lifts off the island like a rocket and
    // climbs until all of it is in view; the island goes up in a chain of fireballs, a white flash, black, then Game Over.
    public partial class GameDirector
    {
        const float DoomShake = 2, DoomBlast = 6.2f, DoomEnd = 10.5f, BlastSpread = 1.5f, FlashSeconds = 0.8f, BlackSeconds = 1.5f;
        const int Fireballs = 14;

        public bool DoomShot => doom >= DoomShake;
        // Alpha of the screen cover: the white flash of the blast, then black at the end (colour in BlastColor).
        float BlastFade => doom < 0 ? 0 : Mathf.Max(doom >= DoomBlast ? Mathf.Clamp01(1 - (doom - DoomBlast) / FlashSeconds) : 0,
            Mathf.InverseLerp(DoomEnd - BlackSeconds, DoomEnd, doom));
        Color BlastColor => doom < DoomEnd - BlackSeconds ? Color.white : Color.black;

        Vector3 doomEye, doomForward, blastCenter;
        float blastRadius, blastTop;
        int blastsDone;
        bool blastStarted, blastHidden;
        readonly List<Renderer> islandParts = new List<Renderer>();
        Light blastLight;
        static Material[] chunkMaterials;

        void Shutdown(float dt)
        {
            float before = doom;
            doom += dt;
            if (before < DoomShake && doom >= DoomShake) BeginLift();
            if (doom >= DoomBlast) BlastTick();
            if (doom < DoomEnd) return;
            doom = -1;
            Unload();
            sound.StopAll();
            ui.Show(UIScreenId.GameOver);
        }

        // Where the camera takes off from, and how big the island is (its parts above the sea; the sea and the seabed stay).
        void BeginLift()
        {
            doomEye = view.transform.position;
            doomForward = view.transform.forward;
            blastStarted = blastHidden = false;
            blastsDone = 0;
            islandParts.Clear();
            Bounds island = default;
            foreach (var r in World.GetComponentsInChildren<Renderer>())
            {
                var b = r.bounds;
                if (r is ParticleSystemRenderer || b.size.x > 250 || b.size.z > 250 || b.max.y < World.waterY - 0.2f) continue;
                if (islandParts.Count == 0) island = b; else island.Encapsulate(b);
                islandParts.Add(r);
            }
            blastCenter = islandParts.Count > 0 ? island.center : doomEye;
            blastRadius = islandParts.Count > 0 ? Mathf.Max(island.extents.x, island.extents.z, 10) : 20;
            blastTop = islandParts.Count > 0 ? island.max.y : doomEye.y + 5;
        }

        // From just above the ground the camera climbs away from the island, slowly at first and then faster, and turns to look at it.
        void BlastCamera()
        {
            float t = Mathf.Clamp01((doom - DoomShake) / (DoomBlast - DoomShake));
            var away = Vector3.ProjectOnPlane(doomEye - blastCenter, Vector3.up);
            if (away.sqrMagnitude < 1) away = -Vector3.ProjectOnPlane(doomForward, Vector3.up);
            away.Normalize();
            var goal = blastCenter + away * (blastRadius * 1.15f) + Vector3.up * (blastRadius * 0.85f + 8);
            float flat = Mathf.SmoothStep(0, 1, t), lift = t * t;
            var eye = new Vector3(Mathf.Lerp(doomEye.x, goal.x, flat), Mathf.Lerp(doomEye.y, goal.y, lift), Mathf.Lerp(doomEye.z, goal.z, flat));
            float after = Mathf.Max(0, doom - DoomBlast);
            eye += (eye - blastCenter).normalized * (after * 1.5f);                                   // it keeps drifting back
            eye += Random.insideUnitSphere * (Mathf.Clamp01(1 - after / 0.9f) * (doom >= DoomBlast ? 0.012f * blastRadius : 0));     // a short quake
            var look = Vector3.Lerp(doomEye + doomForward * 20, blastCenter + Vector3.up * (blastRadius * 0.1f), flat);
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
        }

        void BlastTick()
        {
            float t = doom - DoomBlast;
            if (!blastStarted)
            {
                blastStarted = true;
                sound.Play("sfx_ledakan");
                blastLight = new GameObject("BlastLight").AddComponent<Light>();
                blastLight.transform.SetParent(World.transform, false);
                blastLight.transform.position = blastCenter + Vector3.up * Mathf.Max(2, (blastTop - blastCenter.y) * 0.5f);
                blastLight.type = LightType.Point;
                blastLight.color = new Color(1, 0.6f, 0.25f);
                blastLight.range = blastRadius * 3;
            }
            while (blastsDone < Fireballs && t >= blastsDone * BlastSpread / Fireballs) Explode(blastsDone++);
            if (blastLight) blastLight.intensity = 60 * Mathf.Clamp01(1 - t / 3);
            if (!blastHidden && t > 0.35f)      // behind the first fireball and the flash the island is gone
            {
                blastHidden = true;
                foreach (var r in islandParts) if (r) r.enabled = false;
            }
        }

        void Explode(int index)
        {
            float height = Mathf.Max(2, blastTop - blastCenter.y);
            var at = blastCenter + Vector3.up * (height * 0.3f);
            float size = blastRadius * 0.9f;
            if (index > 0)
            {
                var ring = Random.insideUnitCircle * (blastRadius * 0.8f);
                at = blastCenter + new Vector3(ring.x, Random.Range(-0.2f, 0.6f) * height, ring.y);
                size = blastRadius * Random.Range(0.3f, 0.5f);
                if (index % 4 == 0) sound.Play("sfx_ledakan", 0.7f);
            }
            Fireball(at, size);
            if (chunkMaterials == null || !chunkMaterials[0])
            {
                var unlit = Shader.Find("Universal Render Pipeline/Unlit");
                chunkMaterials = new[] { new Material(unlit) { color = new Color(0.12f, 0.09f, 0.07f) }, new Material(unlit) { color = new Color(0.35f, 0.2f, 0.1f) },
                    new Material(unlit) { color = new Color(1, 0.5f, 0.12f) } };
            }
            for (int i = 0; i < 10; i++)
            {
                var chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(chunk.GetComponent<Collider>());
                chunk.transform.SetParent(World.transform, true);
                chunk.transform.position = at + Random.insideUnitSphere * (size * 0.3f);
                chunk.transform.rotation = Random.rotation;
                chunk.transform.localScale = Vector3.one * Mathf.Max(0.5f, Random.Range(0.03f, 0.1f) * blastRadius);
                chunk.GetComponent<Renderer>().sharedMaterial = chunkMaterials[Random.Range(0, chunkMaterials.Length)];
                var flying = chunk.AddComponent<BlastDebris>();
                flying.velocity = (Random.onUnitSphere + Vector3.up * 0.9f).normalized * Random.Range(0.5f, 1.2f) * blastRadius * 0.6f;
                flying.spin = Random.insideUnitSphere * 360;
                flying.life = Random.Range(2.5f, 4);
            }
        }

        // A ball of fire that turns to smoke: white-hot, orange, then dark and fading, growing all the while.
        void Fireball(Vector3 at, float size)
        {
            var go = new GameObject("Fireball");
            go.transform.SetParent(World.transform, true);
            go.transform.position = at;
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(size * 0.2f, size * 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = size * 0.3f;
            system.GetComponent<ParticleSystemRenderer>().sharedMaterial = Enemy.PuffMaterial;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(1, 0.95f, 0.6f), 0), new GradientColorKey(new Color(1, 0.45f, 0.1f), 0.3f), new GradientColorKey(new Color(0.15f, 0.12f, 0.1f), 0.7f) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.9f, 0.3f), new GradientAlphaKey(0.7f, 0.7f), new GradientAlphaKey(0, 1) });
            var colors = system.colorOverLifetime;
            colors.enabled = true;
            colors.color = gradient;
            var grow = system.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.4f, 1, 1));
            system.Play();
            system.Emit(40);
            Destroy(go, 4);
        }
    }
}
