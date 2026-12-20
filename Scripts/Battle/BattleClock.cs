namespace OverTheVeil.Battle;

/// <summary>
/// Fixed-tick accumulator driving BattleScreen so simulation runs in deterministic ticks,
/// visuals interpolate smoothly between ticks, and pause freezes battle time cleanly.
/// Pure C# (no Godot types).
/// </summary>
public sealed class BattleClock
{
    public const float FixedTick = 1f / 30f;
    public const int MaxTicksPerFrame = 8;

    public float Accumulator { get; private set; }
    public float VisualTime { get; private set; }
    public float Alpha => Math.Clamp(Accumulator / FixedTick, 0f, 1f);

    /// <summary>
    /// Advances the clock by <paramref name="rawDelta"/> scaled by <paramref name="speedMultiplier"/>.
    /// Returns the number of fixed simulation ticks to run this frame.
    /// </summary>
    public int Advance(float rawDelta, float speedMultiplier, out float scaledDelta)
    {
        if (speedMultiplier <= 0f || rawDelta <= 0f)
        {
            scaledDelta = 0f;
            return 0;
        }

        float clamped = Math.Min(rawDelta, 0.1f);
        scaledDelta = clamped * speedMultiplier;
        VisualTime += scaledDelta;
        Accumulator += scaledDelta;

        int ticks = 0;
        while (Accumulator >= FixedTick && ticks < MaxTicksPerFrame)
        {
            Accumulator -= FixedTick;
            ticks++;
        }

        if (ticks == MaxTicksPerFrame && Accumulator >= FixedTick)
            Accumulator = FixedTick * 0.999f;

        return ticks;
    }

    public void Reset()
    {
        Accumulator = 0f;
        VisualTime = 0f;
    }
}
