namespace OverTheVeil.Battle;

/// <summary>
/// Walk cycle shared with soldier_anim.gdshaderinc. One step covers exactly <c>stepLength</c> metres of ground:
/// the planted foot moves back relative to the body at walking speed, so boots do not slide. Pure C#.
/// </summary>
public static class SoldierGait
{
    /// <summary>Hip height in the soldier meshes. Must match LEG_LENGTH in soldier_anim.gdshaderinc.</summary>
    public const float LegLength = 0.93f;
    public const float MaxStepLength = 1.2f;
    public const float MinStepLength = 0.22f;

    /// <summary>Natural step length at a ground speed: short when shuffling, long when running.</summary>
    public static float StepLengthAt(float speed)
    {
        if (speed <= 0.02f) return 0f;
        if (speed < 0.3f) return MinStepLength + (0.452f - MinStepLength) * (speed / 0.3f);
        return MathF.Min(MaxStepLength, 0.38f + 0.24f * speed);
    }

    /// <summary>Stride radians (pi per step) covered by walking <paramref name="distance"/> metres.</summary>
    public static float PhaseAdvance(float distance, float stepLength) =>
        distance * MathF.PI / MathF.Max(MinStepLength, stepLength);

    /// <summary>
    /// Forward offset of a foot from the hip, in metres. The foot is planted while the phase is in 0..pi and
    /// swings forward in pi..2pi. The other leg uses phase + pi.
    /// </summary>
    public static float FootOffset(float phase, float stepLength)
    {
        float p = phase / MathF.Tau;
        p -= MathF.Floor(p);
        if (p < 0.5f) return stepLength * (0.5f - 2f * p);
        float t = (p - 0.5f) * 2f;
        return stepLength * (t * t * (3f - 2f * t) - 0.5f);
    }
}
