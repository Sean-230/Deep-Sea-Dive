using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class AudioSetup
{
    [MenuItem("Deep Sea Dive/Audio Import Settings")]
    public static void Run()
    {
        var paths = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" })
            .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToArray();
        foreach (var path in paths)
        {
            // Long loops are streamed so they do not sit decompressed in memory; SFX keep the defaults.
            if (path.StartsWith("Assets/Audio/SFX/")) continue;
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        foreach (var path in paths)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            var channels = path.StartsWith("Assets/Audio/SFX/") ? 1 : 2;
            if (clip == null || clip.length <= 0 || clip.frequency != 44100 || clip.channels != channels)
                throw new Exception("AudioSetup: bad clip " + path);
            Debug.Log($"AudioSetup: {path} {clip.length:0.00}s ch{clip.channels}");
        }
        int Count(string folder) => paths.Count(p => p.StartsWith($"Assets/Audio/{folder}/"));
        if (Count("SFX") != 69 || Count("Ambience") != 10 || Count("Music") != 7)
            throw new Exception($"AudioSetup: wrong counts {Count("SFX")}/{Count("Ambience")}/{Count("Music")}");
        Debug.Log("AudioSetup: PASS");
    }
}
