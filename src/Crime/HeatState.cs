using System;

namespace Gecko.Crime;

/// <summary>
/// How hot you are with the law (0-100). Rises with crimes, cools off over time.
/// Police (step 7) will react to it; for now it's tracked and shown.
/// </summary>
public sealed class HeatState
{
    public const float Max = 100f;
    /// <summary>Heat lost per game hour while nothing new happens.</summary>
    public const float CoolPerGameHour = 6f;

    public float Value { get; private set; }

    /// <summary>Raised with (amount, reason) whenever heat is added.</summary>
    public event Action<float, string>? Raised;

    public void Add(float amount, string reason)
    {
        if (amount <= 0f)
            return;
        Value = Math.Min(Max, Value + amount);
        Raised?.Invoke(amount, reason);
    }

    public void Tick(double gameMinutes) => Value = Math.Max(0f, Value - (float)(gameMinutes / 60.0 * CoolPerGameHour));

    public void Set(float value) => Value = Math.Clamp(value, 0f, Max);
}

/// <summary>Global access to the player's heat.</summary>
public static class Heat
{
    public static HeatState Current { get; } = new();
}
