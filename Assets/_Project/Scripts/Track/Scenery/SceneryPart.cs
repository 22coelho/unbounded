namespace Unbounded.Track
{
    /// <summary>What a piece of generated scenery is covered with. Each part has one material.</summary>
    public enum SceneryPart
    {
        /// <summary>The flat ground the whole Track stands on.</summary>
        Ground,

        /// <summary>A second ground, such as a beach.</summary>
        Shore,

        Water,

        /// <summary>Flat colours from <see cref="SceneryPalette"/>.</summary>
        Solid,

        /// <summary>The same colours, giving off light.</summary>
        Glow,

        WarmWindows,
        CoolWindows,

        /// <summary>A pool of light on the ground, tinted by its vertex colours.</summary>
        LightPool,

        SignGrip,
        SignDrift,
        SignNitro,
        SignHoldTheLine
    }
}
