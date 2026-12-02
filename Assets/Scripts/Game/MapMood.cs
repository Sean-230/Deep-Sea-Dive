using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeepSeaDive.Game
{
    // How one world looks and sounds (GDD 21.3 to 21.5): sky, colour grade, caustics, particles, lamps and storm.
    // WorldBuild fills it; the director calls Apply every frame after setting the atmosphere.
    public class MapMood : MonoBehaviour
    {
        public string title, radio;                 // shown and said when the ferry arrives
        public string music, soundAbove, soundBelow;
        public bool dark, storm;                    // dark: the flashlight is suggested on arrival
        public Material sky;
        public Volume volume;
        public VolumeProfile gradeAbove, gradeBelow;
        public Texture caustics;
        public float causticSize = 14;
        public Transform follow;                    // carries the particle emitters around with the camera
        public GameObject above, below;             // the emitters for each side of the surface
        public Light[] flickering = new Light[0], pulsing = new Light[0];
        public Texture2D chart;                     // the sea chart on the ferry's chart table, made by WorldBuild
        public float chartHalf;                     // metres from the chart's middle to its edge

        float[] flickerBase, pulseBase;
        float nextFlash = 2.5f, thunderIn = -1;
        Material skyNow;

        public Material Sky => skyNow;
        public float Flash { get; private set; }

        void Awake()
        {
            if (sky) skyNow = new Material(sky);       // lightning must not change the asset
            flickerBase = System.Array.ConvertAll(flickering, l => l.intensity);
            pulseBase = System.Array.ConvertAll(pulsing, l => l.intensity);
        }

        void OnDestroy()
        {
            if (skyNow) Destroy(skyNow);
        }

        public void Apply(Camera view, bool under, Light sun, AudioManager audio, float dt)
        {
            if (volume) volume.sharedProfile = under ? gradeBelow : gradeAbove;
            if (follow) follow.position = view.transform.position;
            if (above) above.SetActive(!under);
            if (below) below.SetActive(under);
            float time = Time.time;
            for (int i = 0; i < flickering.Length; i++)
            {
                // a failing lamp: a restless glow with short drop-outs
                float on = Mathf.PerlinNoise(time * 1.3f, i * 5.1f) > 0.3f ? 1 : 0.12f;
                flickering[i].intensity = flickerBase[i] * on * (0.6f + 0.4f * Mathf.PerlinNoise(time * 8, i * 3.7f));
            }
            for (int i = 0; i < pulsing.Length; i++)
                pulsing[i].intensity = pulseBase[i] * (0.72f + 0.28f * Mathf.Sin(time * 1.6f + i * 1.3f));
            if (storm) Storm(dt, audio);
            if (skyNow) skyNow.SetFloat("_Flash", Flash);
            if (!sun) return;
            sun.intensity *= 1 + Flash * (under ? 1.6f : 5);
            sun.cookie = under ? caustics : null;
            if (!sun.cookie) return;
            var data = sun.GetUniversalAdditionalLightData();
            data.lightCookieSize = Vector2.one * causticSize;
            data.lightCookieOffset = new Vector2(Mathf.Repeat(time * 0.45f, causticSize), Mathf.Repeat(time * 0.3f, causticSize));
        }

        // A flash now and then, with its thunder a moment later.
        void Storm(float dt, AudioManager audio)
        {
            Flash = Mathf.MoveTowards(Flash, 0, dt * 3);
            if (thunderIn > 0 && (thunderIn -= dt) <= 0) audio.Play("sfx_petir", 0.8f);
            if ((nextFlash -= dt) > 0) return;
            nextFlash = Random.Range(6f, 13f);
            thunderIn = Random.Range(0.4f, 1.5f);
            Flash = 1;
        }
    }
}
