namespace Unbounded.Core
{
    /// <summary>
    /// The speed the HUD needs. A contract rather than a shared type, so the UI
    /// can draw a speedometer without depending on the handling assembly.
    /// </summary>
    public interface ISpeedReadout
    {
        /// <summary>The car's current speed, in metres per second.</summary>
        float SpeedMetresPerSecond { get; }
    }
}
