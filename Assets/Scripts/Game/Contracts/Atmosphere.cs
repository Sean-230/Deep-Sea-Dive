using System;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // Look of one medium (air or water). Gameplay writes these into RenderSettings and the camera.
    [Serializable]
    public struct Atmosphere
    {
        public Color fogColor;
        public float fogStart, fogEnd;      // linear fog, metres
        public Color ambient;               // flat ambient light
        public Color background;            // camera solid colour
        public Color sunColor;
        public float sunIntensity;
        public Vector3 sunEuler;
    }
}
