using System.Collections.Generic;
using System.Linq;
using Unbounded.Core;
using UnityEngine;

namespace Unbounded.Editor
{
    /// <summary>
    /// The light, air, and surface colours of a Track with generated scenery.
    /// The first Track has none: its look is <see cref="ArtPalette"/>'s own.
    /// Colours are as they look on screen, which is what Unity expects of a
    /// light, the fog, and a material.
    /// </summary>
    internal sealed class TrackTheme
    {
        public TrackChoice Track;

        /// <summary>A panorama in the sky folder, its sun in the middle column.</summary>
        public string Sky;

        // Light. The sun's first angle is its height, as painted in the sky.
        public Vector3 SunAngles;
        public Color Sun;
        public float SunIntensity;
        public float ShadowStrength = 0.85f;
        public Color Fill;
        public float FillIntensity;
        public Color AmbientSky;
        public Color AmbientHorizon;
        public Color AmbientGround;
        public Color Fog;
        public float FogDensity;

        // Lens.
        public float Exposure = 0.35f;
        public float Contrast = 4f;
        public float Saturation = 10f;
        public float Warmth;
        public float BloomThreshold = 1f;
        public float BloomIntensity = 0.3f;
        public Color ShadowTone;
        public Color HighlightTone;

        // The Road and its edges.
        public float RoadBrightness = 1.3f;
        public Color RoadTint = Color.white;
        public float RoadSmoothness = 0.18f;
        public Color KerbStripe;
        public Color KerbBody;
        public Color BarrierStripe;
        public Color BarrierBody;

        /// <summary>The stands, garages, and flags by the start.</summary>
        public Color Accent;

        // The ground: its colour, and the lighter and darker patches on it.
        public Color Ground;
        public Color GroundLight;
        public Color GroundDark;
        public Color Shore = Color.white;
        public Color ShoreLight = Color.white;
        public Color ShoreDark = Color.white;
        public Color Water = Color.black;

        // What the wheels throw up beside the Road.
        public Color DustLight;
        public Color DustDark;
        public Color BitsLight;
        public Color BitsDark;

        /// <summary>Whether the cars drive with their lamps on.</summary>
        public bool Night;

        private static Color C(uint rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        private static Color C(uint rgb, float alpha)
        {
            Color color = C(rgb);
            color.a = alpha;
            return color;
        }

        /// <summary>A track's theme, or null for the first Track.</summary>
        public static TrackTheme For(TrackChoice track) => All.FirstOrDefault(theme => theme.Track.Equals(track));

        private static IEnumerable<TrackTheme> All => new[]
        {
            new TrackTheme
            {
                Track = TrackChoice.NeonHarbour,
                Night = true,
                Sky = "HarbourNight",
                SunAngles = new Vector3(34f, 205f, 0f),
                Sun = C(0xA8BCFF),
                SunIntensity = 0.9f,
                ShadowStrength = 0.7f,
                Fill = C(0xFF9A6E),
                FillIntensity = 0.22f,
                AmbientSky = C(0x5A6698),
                AmbientHorizon = C(0x5C5480),
                AmbientGround = C(0x3A3448),
                Fog = C(0x37325A),
                FogDensity = 0.0014f,
                Exposure = 0.6f,
                Contrast = 6f,
                Saturation = 12f,
                BloomThreshold = 1.05f,
                BloomIntensity = 0.55f,
                ShadowTone = C(0x4C5A94),
                HighlightTone = C(0xFFD2B0),
                RoadBrightness = 1.35f,
                RoadTint = C(0xE6EAFF),
                RoadSmoothness = 0.35f,
                KerbStripe = C(0x1D5FD0),
                KerbBody = C(0xF2EEE2),
                BarrierStripe = C(0x2A3350),
                BarrierBody = C(0xAAB0BD),
                Accent = C(0x2A62D8),
                Ground = C(0x343844),
                GroundLight = C(0x3F4350),
                GroundDark = C(0x2A2D38),
                Water = C(0x0C2244),
                DustLight = C(0x9A9CA8, 0.5f),
                DustDark = C(0x6E707C, 0.4f),
                BitsLight = C(0x6A6C76),
                BitsDark = C(0x3A3C44)
            },
            new TrackTheme
            {
                Track = TrackChoice.RedCanyon,
                Sky = "CanyonNoon",
                SunAngles = new Vector3(40f, 38f, 0f),
                Sun = C(0xFFF0D8),
                SunIntensity = 2.3f,
                Fill = C(0xFFC9A0),
                FillIntensity = 0.25f,
                AmbientSky = C(0xBFD2E6),
                AmbientHorizon = C(0xDCC2AC),
                AmbientGround = C(0xA87858),
                Fog = C(0xE6D2B8),
                FogDensity = 0.00085f,
                Warmth = 5f,
                ShadowTone = C(0x6A7088),
                HighlightTone = C(0xFFE4C4),
                RoadTint = C(0xFFF2E4),
                KerbStripe = C(0xC8402A),
                KerbBody = C(0xF2E8D4),
                BarrierStripe = C(0xB8452A),
                BarrierBody = C(0xF0DFC2),
                Accent = C(0xC8452B),
                Ground = C(0xC27A48),
                GroundLight = C(0xD08A56),
                GroundDark = C(0xAA663C),
                DustLight = C(0xE0A472, 0.8f),
                DustDark = C(0xC07F50, 0.65f),
                BitsLight = C(0xB06A3C),
                BitsDark = C(0x7C4426)
            },
            new TrackTheme
            {
                Track = TrackChoice.FrostPass,
                Sky = "FrostMorning",
                SunAngles = new Vector3(26f, -52f, 0f),
                Sun = C(0xFFE6CC),
                SunIntensity = 1.9f,
                ShadowStrength = 0.75f,
                Fill = C(0xB8D0FF),
                FillIntensity = 0.3f,
                AmbientSky = C(0xA8BEDE),
                AmbientHorizon = C(0xB4C0D8),
                AmbientGround = C(0xA4B2CC),
                Fog = C(0xDCDDE8),
                FogDensity = 0.0005f,
                Exposure = 0.1f,
                Saturation = 12f,
                BloomThreshold = 1.15f,
                BloomIntensity = 0.2f,
                ShadowTone = C(0x6484A8),
                HighlightTone = C(0xFFECD8),
                RoadBrightness = 1.45f,
                RoadTint = C(0xF0F4FF),
                RoadSmoothness = 0.3f,
                KerbStripe = C(0x2B6FC4),
                KerbBody = C(0xF2F2EE),
                BarrierStripe = C(0x2B5F9E),
                BarrierBody = C(0xF4F4F0),
                Accent = C(0xC8452B),
                Ground = C(0xE6ECF6),
                GroundLight = C(0xF4F8FD),
                GroundDark = C(0xD0DCEE),
                DustLight = C(0xFFFFFF, 0.85f),
                DustDark = C(0xDCE6F4, 0.7f),
                BitsLight = C(0xFFFFFF),
                BitsDark = C(0xC6D4E8)
            },
            new TrackTheme
            {
                Track = TrackChoice.PalmCoast,
                Sky = "PalmDay",
                SunAngles = new Vector3(48f, 150f, 0f),
                Sun = C(0xFFF6E0),
                SunIntensity = 2.3f,
                Fill = C(0xBFE4FF),
                FillIntensity = 0.25f,
                AmbientSky = C(0xB4D6F0),
                AmbientHorizon = C(0xC6DCD8),
                AmbientGround = C(0x98A478),
                Fog = C(0xCDE8F2),
                FogDensity = 0.0004f,
                Saturation = 14f,
                Warmth = 2f,
                ShadowTone = C(0x5C88A0),
                HighlightTone = C(0xFFF0D0),
                RoadTint = C(0xFFF8EE),
                KerbStripe = C(0x0AA5A5),
                KerbBody = C(0xF6F4EC),
                BarrierStripe = C(0xF0683C),
                BarrierBody = C(0xF6F4EE),
                Accent = C(0x0E8F96),
                Ground = C(0x86A24C),
                GroundLight = C(0x9CB55A),
                GroundDark = C(0x6C8C3C),
                Shore = C(0xF0DCAE),
                ShoreLight = C(0xF8E8C2),
                ShoreDark = C(0xE0C68E),
                Water = C(0x0A78AC),
                DustLight = C(0xE0C89A, 0.7f),
                DustDark = C(0xC0A878, 0.55f),
                BitsLight = C(0x7FA040),
                BitsDark = C(0x3F5A1C)
            }
        };
    }
}
