using System.Collections.Generic;
using DeepSeaDive.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeepSeaDive.Game
{
    // The cleansing: a ring of light sweeps out, the toxic clouds and trash break up where it passes and the water turns clear.
    // First around the Heart (GameDirectorHeart), then across each of the four maps before the Restoration ending.
    public partial class GameDirector
    {
        const float CleanSeconds = 6, WaveReach = 45;
        static readonly string[] CleanJunk = { "junk_botol_plastik", "junk_kantong_plastik", "junk_ban", "junk_drum_minyak", "junk_kaleng" };
        static readonly Color Glow = new Color(0.45f, 1, 0.95f), Toxic = new Color(0.18f, 0.3f, 0.04f, 0.9f);
        GameObject cleanRoot;
        readonly List<(Transform piece, float size, bool cloud)> dirt = new List<(Transform, float, bool)>();
        readonly List<LineRenderer> rings = new List<LineRenderer>();
        WorldRoot cleanWorld;
        Vector3 cleanCenter;
        float cleanTime, cleanFogEnd;
        Color cleanFog;
        int cleanMap = -1;
        Light cleanSun;     // the two dark maps would otherwise stay black
        public bool Montage => cleanMap >= 0;

        void BeginMontage()
        {
            sound.Music("mus_menang");
            ui.Show(UIScreenId.Hud);
            ui.Hud.gameObject.SetActive(false);
            CleanMap(0);
        }

        void CleanMap(int map)
        {
            if (cleanRoot) Destroy(cleanRoot);
            dirt.Clear();
            cleanMap = map;
            cleanTime = 0;
            cleanRoot = new GameObject("CleanMontage");
            var world = Instantiate(data.mapSites[map], cleanRoot.transform);
            cleanWorld = world.GetComponent<WorldRoot>();
            Murk(cleanWorld, world.GetComponent<MapMood>());
            cleanFog = Color.Lerp(cleanWorld.water.fogColor, new Color(0.16f, 0.24f, 0.05f), 0.6f);
            cleanFogEnd = 28;
            cleanSun = new GameObject("CleanSun").AddComponent<Light>();
            cleanSun.transform.SetParent(cleanRoot.transform, false);
            cleanSun.transform.rotation = Quaternion.Euler(60, 20, 0);
            cleanSun.type = LightType.Directional;
            cleanSun.color = new Color(0.75f, 0.92f, 1);
            var sum = Vector3.zero;
            int spots = 0;
            foreach (var spot in WorldPoint.All(world, PointId.JunkSpawn))
            {
                var at = spot.transform.position;
                sum += at;
                var item = data.Item(CleanJunk[spots++ % CleanJunk.Length]);
                if (!item || !item.prefab) continue;
                var junk = Instantiate(item.prefab, at + Vector3.up * 0.4f, Random.rotation, cleanRoot.transform).transform;
                junk.localScale *= 2;     // read from far off
                dirt.Add((junk, junk.localScale.x, false));
            }
            cleanCenter = spots > 0 ? sum / spots : cleanWorld.ferry.position;
            for (int i = 0; i < 70; i++)
            {
                var flat = Random.insideUnitCircle * 30;
                float size = Random.Range(2.5f, 6f);
                var cloud = Puff(cleanRoot.transform, cleanCenter + new Vector3(flat.x, Random.Range(0.5f, 7f), flat.y), Toxic);
                cloud.localScale = Vector3.one * size;
                dirt.Add((cloud, size, true));
            }
            MakeRings(cleanRoot.transform);
            sound.Play("sfx_fragment_pasang");
            ui.ShowRadio("", UIStrings.Cleaned.Replace("{map}", UIStrings.Maps[map]), CleanSeconds);
        }

        static Transform Puff(Transform parent, Vector3 at, Color color)
        {
            var puff = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(puff.GetComponent<Collider>());
            puff.transform.SetParent(parent, false);
            puff.transform.position = at;
            var look = puff.GetComponent<Renderer>();
            look.sharedMaterial = Enemy.PuffMaterial;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            look.SetPropertyBlock(block);
            return puff.transform;
        }

        void MakeRings(Transform parent)
        {
            rings.Clear();
            for (int i = 0; i < 3; i++)
            {
                var line = new GameObject("CleanRing").AddComponent<LineRenderer>();
                line.transform.SetParent(parent, false);
                line.sharedMaterial = Enemy.PuffMaterial;
                line.loop = true;
                line.positionCount = 64;
                line.widthMultiplier = 3 - i * 0.8f;
                line.startColor = line.endColor = Glow;
                rings.Add(line);
            }
        }

        // The rings trail one another outwards and rise a little.
        void DrawRings(Vector3 center, float radius)
        {
            for (int i = 0; i < rings.Count; i++)
            {
                if (!rings[i]) continue;
                float r = radius - i * 4;
                rings[i].enabled = r > 0.5f && radius < WaveReach;
                for (int p = 0; p < 64; p++)
                {
                    float a = p * Mathf.PI * 2 / 64;
                    rings[i].SetPosition(p, center + new Vector3(Mathf.Cos(a) * r, 0.5f + i * 1.5f, Mathf.Sin(a) * r));
                }
            }
        }

        // Called from LateUpdate while no game world is loaded.
        void MontageFrame()
        {
            if (!Montage) return;
            cleanTime += Time.deltaTime;
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) cleanTime = CleanSeconds;
            float t = cleanTime / CleanSeconds, radius = Mathf.SmoothStep(0, 1, (t - 0.2f) / 0.65f) * WaveReach;
            float clear = Mathf.SmoothStep(0, 1, (t - 0.25f) / 0.6f);

            // Low and close among the filth, then up and back as the wave opens the view.
            float pull = Mathf.SmoothStep(0, 1, (t - 0.15f) / 0.8f);
            var eye = cleanCenter + Quaternion.Euler(0, 30 + 60 * t, 0) * Vector3.forward * Mathf.Lerp(12, 28, pull);
            eye.y = Mathf.Min(cleanCenter.y + Mathf.Lerp(3, 14, pull), cleanWorld.waterY - 1.5f);
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(cleanCenter + Vector3.up * 2 - eye));

            DrawRings(cleanCenter, radius);
            foreach (var d in dirt)
            {
                if (!d.piece.gameObject.activeSelf) continue;
                if (d.cloud) d.piece.rotation = view.transform.rotation;
                var from = d.piece.position - cleanCenter;
                from.y = 0;
                if (radius < from.magnitude) continue;
                float left = d.piece.localScale.x / d.size - Time.deltaTime * 2.5f;
                d.piece.position += Vector3.up * (4 * Time.deltaTime);
                d.piece.localScale = Vector3.one * (d.size * Mathf.Max(0, left));
                if (left > 0) continue;
                d.piece.gameObject.SetActive(false);
                Enemy.Burst(d.piece.position, 10, 0.3f, Glow, 2);
            }

            var fog = Color.Lerp(cleanFog, new Color(0.16f, 0.55f, 0.66f), clear);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = view.backgroundColor = fog;
            RenderSettings.fogStartDistance = 3;
            RenderSettings.fogEndDistance = Mathf.Lerp(cleanFogEnd, 90, clear);
            RenderSettings.ambientLight = Color.Lerp(cleanWorld.water.ambient, Color.white * 0.75f, clear);
            cleanSun.intensity = Mathf.Lerp(0.3f, cleanMap < 2 ? 1.5f : 3.5f, clear);
            fade.alpha = Mathf.Clamp01(Mathf.Max(1 - cleanTime / 0.5f, 1 - (CleanSeconds - cleanTime) / 0.5f));
            if (cleanTime < CleanSeconds) return;
            if (cleanMap + 1 < data.mapSites.Length) { CleanMap(cleanMap + 1); return; }
            EndMontage();
            ui.Show(UIScreenId.EndingRestoration);
        }

        void EndMontage()
        {
            ui.Hud.gameObject.SetActive(true);     // also hidden by the Heart's own shot
            if (!Montage) return;
            cleanMap = -1;
            Destroy(cleanRoot);
            ui.Radio.Hide();
            fade.alpha = 0;
        }
    }
}
