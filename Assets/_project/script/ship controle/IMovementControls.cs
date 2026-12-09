public interface IMovementControls
{
    float YawAmount { get; }
    float PitchAmount { get; }
    float RollAmount { get; }
    float ThrustAmount { get; }

    /// <summary>
    /// Normalized throttle 0..1 (base thrust, without afterburner multiplier).
    /// </summary>
    float Throttle { get; }

    /// <summary>
    /// True when afterburner/boost is actively engaged.
    /// </summary>
    bool IsBoosting { get; }

    /// <summary>
    /// Current boost energy 0..1 (for HUD gauge).
    /// </summary>
    float BoostEnergy { get; }
}
