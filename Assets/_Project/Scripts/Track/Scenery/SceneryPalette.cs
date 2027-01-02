using UnityEngine;

namespace Unbounded.Track
{
    /// <summary>A colour of <see cref="SceneryPalette"/>, by what it is used for.</summary>
    public enum SceneryColor
    {
        White, Cream, Peach, Sky, Terracotta, DarkGrey, Steel, Concrete,
        Roof, Wood, DarkWood, Snow, SnowShade, Rock, DarkRock, Pine,
        Palm, PalmLight, PalmTrunk, Bush, Hill, HillLight, Cactus, DryBush,
        Rust, DeepRed, Orange, Brick, Sand, Clay, Amber, Maroon,
        ContainerRed, ContainerBlue, ContainerYellow, ContainerGreen, ContainerGrey, ContainerPurple, CraneRed, Night,
        NeonPink, NeonBlue, NeonAmber, NeonPurple, NeonGreen, LampWarm, LampRed, WindowGlow,
        Red, Foam, WindowBlue, Navy
    }

    /// <summary>
    /// The colours of the generated scenery, in one small texture, so everything
    /// in a part of the Track can be a single mesh with a single material.
    /// </summary>
    public static class SceneryPalette
    {
        /// <summary>Colours along each side of the texture.</summary>
        public const int Side = 8;

        private static readonly uint[] Values =
        {
            0xF6F4EE, 0xF9E3C0, 0xF4C4A0, 0xC9E2E8, 0xC2572F, 0x2A303C, 0x566070, 0x8A909C,
            0x1E2330, 0x7A4A2C, 0x4A3426, 0xF4F7FC, 0xD3DFF0, 0x6C7686, 0x505A6A, 0x2C5246,
            0x4F963A, 0x6FB04A, 0x9A7A56, 0x5C9040, 0x5F8A3C, 0x779E4A, 0x4F7A3E, 0x8A8A4E,
            0x9C4526, 0x8F3D22, 0xCF7740, 0xB55A30, 0xDD9F68, 0xC86A3A, 0xE8A870, 0x7E3520,
            0xB8402E, 0x2C64A8, 0xD99A2B, 0x3B8A5A, 0x8B8F99, 0x6A3F86, 0xE0552C, 0x10141F,
            0xFF2F7E, 0x25D0FF, 0xFFA12E, 0x8D5BFF, 0x3DFFB0, 0xFFD9A0, 0xFF3030, 0xFFC26A,
            0xD93A2C, 0xFFFFFF, 0x2E6F92, 0x1C2A48
        };

        /// <summary>The colour as it is painted into the texture.</summary>
        public static Color32 ColorAt(int index)
        {
            uint value = index < Values.Length ? Values[index] : 0xFF00FF;
            return new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);
        }

        /// <summary>Where a colour is in the texture: the middle of its square.</summary>
        public static Vector2 UvOf(SceneryColor color) =>
            new Vector2(((int)color % Side + 0.5f) / Side, ((int)color / Side + 0.5f) / Side);
    }
}
