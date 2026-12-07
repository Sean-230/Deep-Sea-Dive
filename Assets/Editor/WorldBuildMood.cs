using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using M = WorldBuildMap;

// The mood of every world (GDD 21.3 to 21.5): sky, sea surface, colour grade, caustics, light shafts, particles,
// weather and the landmark seen from the ferry. Each map gets worse weather and a later hour than the one before.
public static class WorldBuildMood
{
    const string Fx = "Assets/Art/Mood/";

    public class Grade
    {
        public float exposure, contrast, saturation, bloom = 0.6f, threshold = 0.95f, vignette = 0.25f, grain = 0.12f;
        public Color filter = Color.white, shadows = new Color(0.5f, 0.5f, 0.5f), highlights = new Color(0.5f, 0.5f, 0.5f);
    }

    public class Look
    {
        public string key;
        public Atmosphere air, water;
        public Color skyTop, skySun, cloud;
        public float sunSize = 0.015f, glow = 0.6f, cover = 0.3f, drift = 0.012f;
        public Color[] sea;         // from above down, from above grazing, from below up, from below grazing
        public Grade above, below;
    }

    static Color Hex(string h) => M.Hex(h);
    static Color C(float r, float g, float b, float a = 1) => new Color(r, g, b, a);

    static Atmosphere Air(string fog, float start, float end, Color ambient, Color sun, float intensity, float pitch, float yaw) =>
        new Atmosphere { fogColor = Hex(fog), background = Hex(fog), fogStart = start, fogEnd = end, ambient = ambient,
            sunColor = sun, sunIntensity = intensity, sunEuler = new Vector3(pitch, yaw, 0) };

    // In the order of the Map screen.
    public static readonly Look[] Maps =
    {
        new Look { key = "teluk",      // Plastic Cove: a warm hazy afternoon, dirty but alive
            air = Air("#CDB79A", 40, 230, C(0.55f, 0.55f, 0.60f), C(1, 0.82f, 0.55f), 1.35f, 22, 200),
            water = Air("#1F6674", 5, 46, C(0.46f, 0.66f, 0.68f), C(0.78f, 0.97f, 0.88f), 1.55f, 62, 35),
            skyTop = Hex("#5E97B8"), skySun = C(1, 0.84f, 0.55f), cloud = C(0.97f, 0.89f, 0.76f), sunSize = 0.022f, glow = 0.9f, cover = 0.36f,
            sea = new[] { C(0.05f, 0.27f, 0.28f, 0.93f), C(0.66f, 0.62f, 0.52f, 0.97f), C(0.70f, 0.95f, 0.84f, 0.85f), C(0.10f, 0.34f, 0.38f, 0.95f) },
            above = new Grade { exposure = 0.05f, contrast = 12, saturation = 8, filter = C(1, 0.97f, 0.92f), bloom = 0.7f,
                shadows = C(0.44f, 0.49f, 0.60f), highlights = C(0.62f, 0.54f, 0.43f), vignette = 0.22f },
            below = new Grade { exposure = 0.15f, contrast = 14, saturation = 10, filter = C(0.93f, 1, 0.97f), bloom = 0.8f, threshold = 0.85f,
                shadows = C(0.38f, 0.52f, 0.60f), highlights = C(0.60f, 0.57f, 0.45f), vignette = 0.3f } },
        new Look { key = "karang",     // Dead Reef: flat white overcast, all colour drained, silent
            air = Air("#CBD2D4", 30, 170, C(0.60f, 0.64f, 0.68f), C(0.86f, 0.90f, 0.95f), 0.7f, 48, 170),
            water = Air("#62686B", 3, 29, C(0.43f, 0.46f, 0.48f), C(0.80f, 0.84f, 0.86f), 0.78f, 70, 20),
            skyTop = Hex("#9DA8B0"), skySun = C(0.9f, 0.92f, 0.95f), cloud = C(0.87f, 0.89f, 0.9f), sunSize = 0.008f, glow = 0.18f, cover = 0.8f, drift = 0.004f,
            sea = new[] { C(0.25f, 0.28f, 0.29f, 1), C(0.70f, 0.72f, 0.73f, 1), C(0.79f, 0.82f, 0.83f, 0.85f), C(0.34f, 0.37f, 0.38f, 0.95f) },
            above = new Grade { contrast = 6, saturation = -45, filter = C(0.95f, 0.98f, 1), bloom = 0.35f, vignette = 0.24f },
            below = new Grade { exposure = -0.12f, contrast = 12, saturation = -50, bloom = 0.7f, shadows = C(0.48f, 0.49f, 0.50f),
                highlights = C(0.53f, 0.53f, 0.52f), vignette = 0.3f, grain = 0.2f } },
        new Look { key = "kapal",      // Ship Graveyard: a storm at dusk, cold water, a few failing amber lamps
            air = Air("#353E4C", 22, 145, C(0.30f, 0.35f, 0.45f), C(0.62f, 0.70f, 0.92f), 0.45f, 18, 190),
            water = Air("#07131D", 3, 28, C(0.11f, 0.15f, 0.21f), C(0.62f, 0.79f, 0.91f), 0.19f, 75, 15),
            skyTop = Hex("#0C1119"), skySun = C(0.95f, 0.50f, 0.26f), cloud = C(0.12f, 0.15f, 0.20f), sunSize = 0.004f, glow = 0.35f, cover = 0.78f, drift = 0.06f,
            sea = new[] { C(0.02f, 0.07f, 0.10f, 0.96f), C(0.20f, 0.25f, 0.32f, 0.98f), C(0.30f, 0.48f, 0.55f, 0.88f), C(0.03f, 0.13f, 0.17f, 0.97f) },
            above = new Grade { exposure = 0.1f, contrast = 20, saturation = -12, filter = C(0.9f, 0.95f, 1), bloom = 0.9f, threshold = 0.85f,
                shadows = C(0.35f, 0.50f, 0.62f), highlights = C(0.66f, 0.50f, 0.35f), vignette = 0.35f, grain = 0.28f },
            below = new Grade { exposure = -0.45f, contrast = 14, saturation = -4, bloom = 1.2f, threshold = 0.75f,
                shadows = C(0.33f, 0.50f, 0.62f), highlights = C(0.68f, 0.50f, 0.34f), vignette = 0.36f, grain = 0.25f } },
        new Look { key = "palung",     // Waste Trench: night, green mist, the water itself looks sick
            air = Air("#0F2A1C", 15, 125, C(0.14f, 0.26f, 0.18f), C(0.52f, 1, 0.70f), 0.25f, 30, 195),
            water = Air("#061409", 2, 24, C(0.062f, 0.105f, 0.074f), C(0.56f, 0.78f, 0.60f), 0.13f, 80, 0),
            skyTop = Hex("#010605"), skySun = C(0.62f, 1, 0.70f), cloud = C(0.04f, 0.12f, 0.06f), sunSize = 0.016f, glow = 0.35f, cover = 0.55f, drift = 0.02f,
            sea = new[] { C(0.01f, 0.05f, 0.03f, 0.97f), C(0.07f, 0.20f, 0.12f, 0.98f), C(0.18f, 0.42f, 0.24f, 0.9f), C(0.02f, 0.10f, 0.06f, 0.97f) },
            above = new Grade { exposure = 0.1f, contrast = 16, filter = C(0.9f, 1, 0.9f), bloom = 1.4f, threshold = 0.75f,
                shadows = C(0.36f, 0.54f, 0.42f), highlights = C(0.56f, 0.66f, 0.40f), vignette = 0.38f, grain = 0.25f },
            below = new Grade { exposure = -0.58f, contrast = 12, bloom = 1.25f, threshold = 0.75f,
                filter = C(0.94f, 1, 0.91f), shadows = C(0.43f, 0.52f, 0.43f), highlights = C(0.52f, 0.57f, 0.52f),
                vignette = 0.38f, grain = 0.3f } },
    };

    static readonly Look Island = new Look { key = "pulau",      // the station at dusk: warm lamps against a cool sky
        skyTop = Hex("#41607F"), skySun = C(1, 0.68f, 0.42f), cloud = C(0.93f, 0.68f, 0.55f), sunSize = 0.02f, glow = 0.85f, cover = 0.44f,
        above = new Grade { exposure = 0.08f, contrast = 11, saturation = 8, filter = C(1, 0.97f, 0.94f), bloom = 0.85f, threshold = 0.9f,
            shadows = C(0.40f, 0.48f, 0.62f), highlights = C(0.65f, 0.54f, 0.42f), vignette = 0.24f, grain = 0.1f } };

    // ---------------------------------------------------------------- entry points

    public static void ForIsland(GameObject root, WorldRoot world)
    {
        Folder();
        var mood = Base(root, world, Island, world.air);
        mood.title = mood.radio = mood.music = "";
        mood.soundAbove = mood.soundBelow = "amb_pulau";
        mood.gradeBelow = mood.gradeAbove;
    }

    public static void ForMap(GameObject root, WorldRoot world, int index, M.MapData data, Transform env)
    {
        Folder();
        var look = Maps[index];
        var rng = new System.Random(40 + index);
        var mood = Base(root, world, look, look.air);
        mood.title = UIStrings.Maps[index];
        mood.radio = UIStrings.MapLines[index];
        mood.music = "mus_" + look.key;
        mood.soundAbove = $"amb_{look.key}_atas";
        mood.soundBelow = $"amb_{look.key}_bawah";
        mood.dark = index >= 2;
        mood.storm = index == 2;
        var follow = Child(root.transform, "Follow");
        mood.follow = follow;
        var above = Child(follow, "Above");
        var below = Child(follow, "Below");
        mood.above = above.gameObject;
        mood.below = below.gameObject;
        var far = Child(root.transform, "Horizon");
        float depth = -world.seabedY, reach = world.halfExtent.x;

        // fine motes in every sea
        Emit(below, "Motes", Mote("mat_mood_motes", 0, false), new Vector3(18, 12, 18), 90, 9, 0.025f, 0.06f,
            C(1, 1, 1, 0.45f), Color.Lerp(look.water.sunColor, Color.white, 0.4f) * C(1, 1, 1, 0.3f), new Vector3(0.05f, -0.02f, 0.03f), 0.12f);

        if (index == 0)
        {
            mood.caustics = Caustics("mood_caustics", 0.5f);
            mood.causticSize = 13;
            Emit(below, "PlasticScraps", Mote("mat_mood_scraps", 1, false), new Vector3(20, 12, 20), 26, 14, 0.07f, 0.2f,
                C(0.85f, 0.92f, 0.95f, 0.75f), C(0.95f, 0.45f, 0.35f, 0.65f), new Vector3(0.14f, 0.015f, 0.08f), 0.25f, spin: 60);
            Shafts(env, rng, 16, reach, depth, C(0.75f, 1, 0.85f, 0.22f), 1.4f, 3.6f);
            TrashIslet(far, rng, reach);
        }
        else if (index == 1)
        {
            mood.caustics = Caustics("mood_caustics_soft", 0.78f);
            mood.causticSize = 18;
            Emit(below, "Snow", Mote("mat_mood_snow", 0, false), new Vector3(20, 14, 20), 170, 12, 0.04f, 0.11f,
                C(0.95f, 0.97f, 1, 0.8f), C(0.85f, 0.9f, 0.95f, 0.45f), new Vector3(0.02f, -0.22f, 0.01f), 0.1f);
            Shafts(env, rng, 7, reach, depth, C(0.8f, 0.88f, 0.95f, 0.1f), 2.5f, 5f);
            BoneSpires(far, rng, reach);
        }
        else if (index == 2)
        {
            Emit(below, "Silt", Mote("mat_mood_silt", 0, false), new Vector3(16, 8, 16), 16, 13, 0.7f, 2.2f,
                C(0.42f, 0.30f, 0.20f, 0.14f), C(0.28f, 0.24f, 0.20f, 0.10f), new Vector3(0.1f, 0.01f, 0.05f), 0.15f, offset: new Vector3(0, -2, 0));
            Emit(above, "Rain", Mote("mat_mood_rain", 0, false), new Vector3(34, 1, 34), 900, 0.8f, 0.025f, 0.04f,
                C(0.75f, 0.82f, 0.95f, 0.55f), C(0.65f, 0.72f, 0.85f, 0.35f), new Vector3(-2.5f, -19, -1), 0, offset: new Vector3(0, 10, 0), streak: 22);
            Wreck(far, reach);
            mood.flickering = data.hazards.Where(h => h.type == "lorong")
                .Select(h => M.PointLight(env, h.id + "_lamp", M.U(h.pos) + Vector3.up * 0.8f, C(1, 0.55f, 0.18f), 13, 6)).ToArray();
            DeckLamp(world.ferry, C(1, 0.7f, 0.35f));
        }
        else
        {
            Emit(below, "Bubbles", Mote("mat_mood_bubbles", 0, true), new Vector3(18, 5, 18), 38, 7, 0.04f, 0.16f,
                C(0.45f, 1, 0.3f, 0.65f), C(0.7f, 1, 0.45f, 0.35f), new Vector3(0, 0.75f, 0), 0.22f, offset: new Vector3(0, -3.5f, 0));
            Emit(below, "Spores", Mote("mat_mood_spores", 0, true), new Vector3(20, 12, 20), 45, 10, 0.03f, 0.08f,
                C(0.5f, 1, 0.35f, 0.5f), C(0.3f, 0.9f, 0.5f, 0.25f), new Vector3(0.05f, 0.04f, -0.04f), 0.3f);
            Emit(above, "Mist", Mote("mat_mood_mist", 0, false), new Vector3(60, 1.2f, 60), 9, 14, 6, 13,
                C(0.30f, 0.62f, 0.38f, 0.10f), C(0.20f, 0.45f, 0.30f, 0.07f), new Vector3(0.35f, 0.02f, 0.12f), 0.1f, offset: new Vector3(0, -2.4f, 0));
            Barge(far, rng, reach);
            mood.pulsing = ToxicLights(env, data);
            DeckLamp(world.ferry, C(0.75f, 0.95f, 0.7f));
        }
    }

    // ---------------------------------------------------------------- shared parts

    static void Folder()
    {
        Directory.CreateDirectory(Fx);
        // the caustics are a light cookie on the sun
        foreach (var path in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets/Settings" }).Select(AssetDatabase.GUIDToAssetPath))
        {
            var pipeline = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path));
            var cookies = pipeline.FindProperty("m_SupportsLightCookies");
            if (cookies == null) throw new Exception("no light cookie setting in " + path);
            if (cookies.boolValue) continue;
            cookies.boolValue = true;
            pipeline.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static MapMood Base(GameObject root, WorldRoot world, Look look, Atmosphere air)
    {
        var mood = root.AddComponent<MapMood>();
        var sky = WorldBuild.Material("mat_sky_" + look.key, "DeepSeaDive/Sky");
        sky.SetColor("_Top", look.skyTop);
        sky.SetColor("_Horizon", air.fogColor);
        sky.SetColor("_Sun", look.skySun);
        sky.SetVector("_SunDir", -(Quaternion.Euler(air.sunEuler) * Vector3.forward));
        sky.SetFloat("_SunSize", look.sunSize);
        sky.SetFloat("_Glow", look.glow);
        sky.SetColor("_Cloud", look.cloud);
        sky.SetFloat("_Cover", look.cover);
        sky.SetFloat("_Speed", look.drift);
        EditorUtility.SetDirty(sky);
        mood.sky = sky;
        var volume = Child(root.transform, "Grade").gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10;
        mood.volume = volume;
        mood.gradeAbove = Profile($"grade_{look.key}_atas", look.above);
        if (look.below != null) mood.gradeBelow = Profile($"grade_{look.key}_bawah", look.below);
        volume.sharedProfile = mood.gradeAbove;
        return mood;
    }

    static VolumeProfile Profile(string name, Grade g)
    {
        var path = Fx + name + ".asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (!profile)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }
        foreach (var old in profile.components.ToArray()) if (old) UnityEngine.Object.DestroyImmediate(old, true);
        profile.components.Clear();
        T Add<T>() where T : VolumeComponent
        {
            var part = profile.Add<T>();
            part.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(part, profile);
            return part;
        }
        Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
        var colour = Add<ColorAdjustments>();
        colour.postExposure.Override(g.exposure);
        colour.contrast.Override(g.contrast);
        colour.saturation.Override(g.saturation);
        colour.colorFilter.Override(g.filter);
        var bloom = Add<Bloom>();
        bloom.intensity.Override(g.bloom);
        bloom.threshold.Override(g.threshold);
        bloom.scatter.Override(0.68f);
        var vignette = Add<Vignette>();
        vignette.intensity.Override(g.vignette);
        vignette.smoothness.Override(0.45f);
        var split = Add<SplitToning>();
        split.shadows.Override(g.shadows);
        split.highlights.Override(g.highlights);
        var grain = Add<FilmGrain>();
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(g.grain);
        grain.response.Override(0.75f);
        EditorUtility.SetDirty(profile);
        return profile;
    }

    // The sea surface in the colours of one map.
    public static Material Sea(int index)
    {
        var look = Maps[index];
        var mat = WorldBuild.Material("mat_air_" + look.key, "DeepSeaDive/Water");
        var names = new[] { "_Deep", "_Sky", "_Light", "_Shade" };
        for (int i = 0; i < 4; i++) mat.SetColor(names[i], look.sea[i]);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material Mote(string name, float shard, bool glow)
    {
        var mat = WorldBuild.Material(name, "DeepSeaDive/Mote");
        mat.SetColor("_Color", glow ? C(1.6f, 1.6f, 1.6f) : Color.white);
        mat.SetFloat("_Shard", shard);
        mat.SetFloat("_Src", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_Dst", (float)(glow ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void Emit(Transform parent, string name, Material mat, Vector3 box, float rate, float life, float small, float big,
        Color a, Color b, Vector3 drift, float wander, float spin = 0, Vector3 offset = default, float streak = 0)
    {
        var go = Child(parent, name).gameObject;
        go.transform.localPosition = offset;
        var system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.duration = life;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = life;
        main.startSpeed = 0;
        main.startSize = new ParticleSystem.MinMaxCurve(small, big);
        main.startColor = new ParticleSystem.MinMaxGradient(a, b);
        main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.CeilToInt(rate * life * 1.2f);
        var emission = system.emission;
        emission.rateOverTime = rate;
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = box;
        var velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = drift.x;
        velocity.y = drift.y;
        velocity.z = drift.z;
        if (wander > 0)
        {
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = wander;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.1f;
        }
        if (spin > 0)
        {
            var turn = system.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-spin * Mathf.Deg2Rad, spin * Mathf.Deg2Rad);
        }
        var fade = system.colorOverLifetime;
        fade.enabled = true;
        var curve = new Gradient();
        curve.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(1, 0.8f), new GradientAlphaKey(0, 1) });
        fade.color = curve;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        if (streak > 0)
        {
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = streak;
            renderer.velocityScale = 0;
        }
        system.Play();
    }

    // Bow foam and the streaks rushing past the helm view. Both stay silent until GameDirectorFerry sets their rates.
    public static void Feel(Transform ferry)
    {
        Emit(ferry, "BowFoam", Mote("mat_mood_foam", 0, false), new Vector3(2.8f, 0.3f, 0.6f), 0, 1.4f, 0.3f, 0.9f,
            C(0.85f, 0.95f, 0.95f, 0.5f), C(1f, 1f, 1f, 0.4f), Vector3.zero, 0.15f, offset: new Vector3(0f, 0.2f, 7.4f));
        Emit(ferry, "Streaks", Mote("mat_mood_streak", 0, false), new Vector3(9f, 3f, 9f), 0, 0.7f, 0.05f, 0.12f,
            C(0.8f, 0.95f, 1f, 0.35f), C(1f, 1f, 1f, 0.25f), Vector3.zero, 0, streak: 6f);
    }

    // Dark smoke rising from a vent.
    public static void Smoke(Transform vent, Vector3 local) =>
        Emit(vent, "Smoke", Mote("mat_mood_silt", 0, false), new Vector3(0.5f, 0.2f, 0.5f), 7, 6, 0.6f, 1.6f,
            C(0.10f, 0.11f, 0.14f, 0.5f), C(0.30f, 0.18f, 0.14f, 0.35f), new Vector3(0.1f, 1.1f, 0.05f), 0.3f, offset: local);

    // A tileable net of bright lines, the light the waves throw on the sea floor.
    static Texture2D Caustics(string name, float floor)
    {
        var path = Fx + name + ".png";
        const int Size = 256, Cells = 6;
        var rng = new System.Random(5);
        var points = Enumerable.Range(0, Cells * Cells)
            .Select(i => new Vector2(i % Cells + (float)rng.NextDouble(), i / Cells + (float)rng.NextDouble())).ToArray();
        var texture = new Texture2D(Size, Size, TextureFormat.RGB24, false, true);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                // wavy lines: bend the sample point with whole waves so the tile still repeats
                float u = (float)x / Size, v = (float)y / Size;
                var p = new Vector2(u * Cells + 0.28f * Mathf.Sin(v * Mathf.PI * 6), v * Cells + 0.28f * Mathf.Sin(u * Mathf.PI * 4));
                float first = 99, second = 99;
                foreach (var q in points)
                {
                    var d = new Vector2(Mathf.Repeat(q.x - p.x + Cells / 2f, Cells) - Cells / 2f, Mathf.Repeat(q.y - p.y + Cells / 2f, Cells) - Cells / 2f).magnitude;
                    if (d < first) { second = first; first = d; }
                    else if (d < second) second = d;
                }
                float line = Mathf.Pow(Mathf.Clamp01(1 - (second - first) * 2.2f), 3);
                float light = Mathf.Lerp(floor, 1, line);
                texture.SetPixel(x, y, new Color(light, light, light));
            }
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = false;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void Shafts(Transform env, System.Random rng, int count, float reach, float depth, Color colour, float narrow, float wide)
    {
        var mat = WorldBuild.Material($"mat_shaft_{count}", "DeepSeaDive/Shaft");
        mat.SetColor("_Color", colour);
        EditorUtility.SetDirty(mat);
        var mesh = M.MeshAsset("mood_shaft", new[] { new Vector3(-0.5f, -1), new Vector3(0.5f, -1), new Vector3(0.5f, 0), new Vector3(-0.5f, 0) },
            new[] { 0, 2, 1, 0, 3, 2 });
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        mesh.RecalculateNormals();
        var group = Child(env, "Shafts");
        for (int i = 0; i < count; i++)
        {
            // the first few stand where a diver goes in
            float spread = i < 4 ? 14 : reach * 0.8f;
            var at = new Vector3(R(rng, -spread, spread), -0.1f, R(rng, -spread, spread));
            var shaft = Child(group, "Shaft" + i);
            shaft.position = at;
            shaft.rotation = Quaternion.Euler(R(rng, 8, 20), 215, R(rng, -6, 6));
            float width = R(rng, narrow, wide);
            for (int k = 0; k < 2; k++)
            {
                var card = Child(shaft, "Card" + k);
                card.localRotation = Quaternion.Euler(0, k * 90, 0);
                card.localScale = new Vector3(width, depth * R(rng, 0.75f, 1.02f), 1);
                card.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = card.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }
    }

    static float R(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

    static Material Flat(string name, Color colour, float glow = 0)
    {
        var mat = WorldBuild.Material(name, "Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", colour);
        mat.SetFloat("_Smoothness", 0.08f);
        mat.SetFloat("_EnvironmentReflections", 0);
        mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        if (glow > 0)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", colour * glow);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static GameObject Prop(Transform parent, string asset, Vector3 at, Vector3 euler, Vector3 scale, Material mat = null)
    {
        var go = WorldBuild.Spawn(asset, parent);
        go.transform.position = at;
        go.transform.rotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        if (mat) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => mat).ToArray();
        return go;
    }

    static GameObject Block(Transform parent, string name, Vector3 at, Vector3 euler, Vector3 size, Material mat, PrimitiveType shape = PrimitiveType.Cube)
    {
        var go = GameObject.CreatePrimitive(shape);
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        go.transform.rotation = Quaternion.Euler(euler);
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    // ---------------------------------------------------------------- what each map shows from the deck (+Z is the bow)

    static void TrashIslet(Transform parent, System.Random rng, float reach)
    {
        var centre = new Vector3(-12, 0, reach + 32);
        var sand = Flat("mat_mood_sand", Hex("#E3CF9E"));
        foreach (var (x, z, w, h) in new[] { (0f, 2f, 19f, 1.3f), (11f, 4f, 11f, 1f), (-13f, 0f, 11f, 0.8f) })
            Prop(parent, "map_batu_03", centre + new Vector3(x, -0.4f, z), new Vector3(0, R(rng, 0, 360), 0), new Vector3(w, h, w * 0.7f), sand);
        foreach (var (x, y, z, s) in new[] { (-3f, 1.1f, -3f, 5.5f), (6f, 0.5f, -5f, 3.6f), (-11f, 0.1f, -6f, 3f), (14f, 0.1f, -3f, 2.6f), (1f, 0.2f, -8f, 2.4f) })
            Prop(parent, "map_gumpalan_plastik", centre + new Vector3(x, y, z), new Vector3(0, R(rng, 0, 360), 0), Vector3.one * s);
        foreach (var (x, z, s) in new[] { (3f, 4f, 2.3f), (9f, 5f, 1.8f), (-8f, 3f, 2f), (14f, 2f, 1.4f) })
            Prop(parent, "veg_palem", centre + new Vector3(x, 1.2f, z), new Vector3(0, R(rng, 0, 360), 0), Vector3.one * s);
        Prop(parent, "struct_perahu_karam", centre + new Vector3(-6, 0.9f, -9), new Vector3(6, 70, 14), Vector3.one * 1.5f);
        for (int i = 0; i < 16; i++)      // litter bobbing between the ferry and the beach
            Prop(parent, WorldBuild.Junk[new[] { 3, 8, 1, 2 }[i % 4]], new Vector3(R(rng, -24, 22), 0.04f, R(rng, 12, reach + 20)),
                new Vector3(R(rng, -40, 40), R(rng, 0, 360), R(rng, -40, 40)), Vector3.one * R(rng, 1.4f, 2.3f));
    }

    static void BoneSpires(Transform parent, System.Random rng, float reach)
    {
        var bone = Flat("mat_mood_bone", Hex("#D9D6CC"));
        for (int i = 0; i < 17; i++)
        {
            float x = (i % 2 == 0 ? 1 : -1) * R(rng, 3, 48), z = reach + R(rng, 14, 55);
            float tall = R(rng, 5, 17) * (i < 3 ? 1.5f : 1);
            Prop(parent, "map_batu_0" + (1 + i % 3), new Vector3(x, -1, z), new Vector3(R(rng, -6, 6), R(rng, 0, 360), R(rng, -6, 6)),
                new Vector3(R(rng, 1.6f, 3.4f), tall, R(rng, 1.6f, 3.4f)), bone);
            if (i % 3 == 0)
                Prop(parent, "map_karang_0" + (1 + i % 3), new Vector3(x + R(rng, -4, 4), -0.3f, z - R(rng, 2, 8)), new Vector3(0, R(rng, 0, 360), 0), Vector3.one * R(rng, 1.8f, 3), bone);
        }
    }

    static void Wreck(Transform parent, float reach)
    {
        // The bow of a cargo ship, stuck at an angle, with its masts against the storm.
        Prop(parent, "struct_kapal_kargo", new Vector3(-13, -3.5f, reach + 20), new Vector3(-13, 62, 17), Vector3.one);
        var rust = Flat("mat_mood_rust", Hex("#2A1C18"));
        foreach (var (x, z, h, lean) in new[] { (12f, 16f, 17f, 14f), (19f, 30f, 11f, -22f), (-30f, 38f, 9f, 28f) })
        {
            var foot = new Vector3(x, -1, reach + z);
            var turn = Quaternion.Euler(0, 0, lean);
            Block(parent, "Mast", foot + turn * (Vector3.up * h / 2), new Vector3(0, 0, lean), new Vector3(0.45f, h / 2, 0.45f), rust, PrimitiveType.Cylinder);
            Block(parent, "Yard", foot + turn * (Vector3.up * h * 0.78f), new Vector3(0, 0, lean + 90), new Vector3(0.25f, h * 0.2f, 0.25f), rust, PrimitiveType.Cylinder);
        }
        var lamp = Flat("mat_mood_lamp", Hex("#FFA235"), 3);
        var at = new Vector3(12, -1, reach + 16) + Quaternion.Euler(0, 0, 14) * (Vector3.up * 17.3f);
        Block(parent, "MastLamp", at, Vector3.zero, Vector3.one * 0.6f, lamp, PrimitiveType.Sphere);
        M.PointLight(parent, "mast_light", at, C(1, 0.6f, 0.2f), 16, 5);
    }

    static void Barge(Transform parent, System.Random rng, float reach)
    {
        var steel = Flat("mat_mood_barge", Hex("#1C2420"));
        var slime = Flat("mat_mood_slime", Hex("#63F23A"), 2.4f);
        var centre = new Vector3(9, 0, reach + 22);
        var turn = Quaternion.Euler(0, -18, 3);
        GameObject Part(string name, Vector3 local, Vector3 size, Material mat) => Block(parent, name, centre + turn * local, turn.eulerAngles, size, mat);
        Part("Hull", new Vector3(0, 0.9f, 0), new Vector3(34, 3.4f, 10), steel);
        Part("Cabin", new Vector3(-13, 4.4f, 0), new Vector3(5, 4, 6), steel);
        Part("Window", new Vector3(-13, 5.2f, -3.05f), new Vector3(2.6f, 0.8f, 0.1f), slime);
        Part("Chimney", new Vector3(-15, 8.5f, 1), new Vector3(1.4f, 5, 1.4f), steel);
        for (int i = 0; i < 9; i++) Part("Drip", new Vector3(R(rng, -15, 15), R(rng, -0.2f, 1.2f), -5.03f), new Vector3(R(rng, 0.2f, 0.5f), R(rng, 1.2f, 2.8f), 0.08f), slime);
        for (int i = 0; i < 22; i++)
        {
            var local = new Vector3(-7 + i % 11 * 2.1f, 2.6f + (i / 11) * 1.9f, R(rng, -2.5f, 2.5f));
            Prop(parent, "map_drum_limbah", centre + turn * local, new Vector3(R(rng, -8, 8), R(rng, 0, 360), i % 7 == 3 ? 82 : R(rng, -8, 8)), Vector3.one * 1.7f);
        }
        foreach (var x in new[] { -9f, 3f, 13f })
            M.PointLight(parent, "barge_light", centre + turn * new Vector3(x, 4.5f, -6.5f), C(0.4f, 1, 0.25f), 17, 7);
        // the slick: soft glows lying on the water between the ferry and the barge
        var glow = Mote("mat_mood_slick", 0, true);
        var quad = M.MeshAsset("mood_slick", new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f) },
            new[] { 0, 2, 1, 0, 3, 2 });
        quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        quad.colors = Enumerable.Repeat(C(0.25f, 0.8f, 0.12f, 0.45f), 4).ToArray();
        for (int i = 0; i < 26; i++)
        {
            var slick = Child(parent, "Slick" + i);
            slick.position = new Vector3(R(rng, -30, 34), 0.05f + i * 0.001f, R(rng, 11, reach + 24));
            slick.rotation = Quaternion.Euler(0, R(rng, 0, 360), 0);
            slick.localScale = new Vector3(R(rng, 4, 13), 1, R(rng, 2, 6));
            slick.gameObject.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = slick.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = glow;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    // Green light over the pools and over every heap of drums.
    static Light[] ToxicLights(Transform env, M.MapData data)
    {
        var spots = data.hazards.Where(h => h.type == "racun").Select(h => M.U(h.pos) + Vector3.up * 1.2f).ToList();
        var drums = data.objects.Where(o => o.asset == "map_drum_limbah").Select(o => M.U(o.pos)).ToList();
        var heaps = new List<(Vector3 at, int count)>();
        while (drums.Count > 0)
        {
            var near = drums.Where(d => Vector3.Distance(d, drums[0]) < 7).ToList();
            heaps.Add((near.Aggregate(Vector3.zero, (a, b) => a + b) / near.Count, near.Count));
            drums.RemoveAll(near.Contains);
        }
        spots.AddRange(heaps.Where(h => h.count >= 5).OrderByDescending(h => h.count).Take(16).Select(h => h.at + Vector3.up * 3.2f));
        return spots.Select((p, i) => M.PointLight(env, "toxic_light_" + i, p, C(0.42f, 1, 0.22f), 13, 6)).ToArray();
    }

    // A work lamp on the deck, so the ferry is never lost in the dark.
    static void DeckLamp(Transform ferry, Color colour)
    {
        M.PointLight(ferry, "deck_lamp", ferry.TransformPoint(new Vector3(0, 3.6f, -1)), colour, 11, 3.2f);
        M.PointLight(ferry, "stern_lamp", ferry.TransformPoint(new Vector3(0, 2.8f, -5.5f)), colour, 8, 2.2f);
    }
}
