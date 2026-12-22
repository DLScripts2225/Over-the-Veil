namespace OverTheVeil.Battle;

using OverTheVeil.Core;

/// <summary>Gunnery of one war year: overall scatter, extra scatter on a new target, and how much of that extra each salvo removes.</summary>
public readonly record struct ArtilleryEra(float Scatter, float FirstSalvoPenalty, float RecoveryPerSalvo);

/// <summary>Elliptical shell pattern on the ground. Axis is the unit direction of fire; both sizes are half-lengths in metres.</summary>
public readonly record struct ShellSpread(float AlongRange, float AcrossRange, Vec2 Axis)
{
    /// <summary>Offset from the aim point, evenly spread over the ellipse. Both inputs run from 0 to 1.</summary>
    public Vec2 Sample(double angleRoll, double radiusRoll)
    {
        float ang = (float)(angleRoll * Math.PI * 2.0);
        float rad = (float)Math.Sqrt(radiusRoll);
        float along = MathF.Sin(ang) * rad * AlongRange;
        float across = MathF.Cos(ang) * rad * AcrossRange;
        return new Vec2(Axis.X * along + Axis.Z * across, Axis.Z * along - Axis.X * across);
    }

    /// <summary>True when a point lies inside the scaled ellipse after growing it by a margin (normally the splash radius).</summary>
    public bool Covers(Vec2 aim, Vec2 point, float margin, float scale = 1f)
    {
        var d = point - aim;
        float along = (d.X * Axis.X + d.Z * Axis.Z) / Math.Max(0.01f, AlongRange * scale + margin);
        float across = (d.X * Axis.Z - d.Z * Axis.X) / Math.Max(0.01f, AcrossRange * scale + margin);
        return along * along + across * across <= 1f;
    }
}

/// <summary>
/// Artillery accuracy by war year: observed ranging (1914-15), aerial spotting (1916), predicted fire and
/// sound ranging (1917-18). Repeated salvos on one target remove the first-salvo penalty.
/// </summary>
public static class ArtilleryDispersion
{
    public const float SameTargetRadius = 8f;
    public const float BatteryMoveTolerance = 3f;
    public const float MaxAlongRange = 18f;
    public const float MaxAcrossRange = 11f;
    public const float MaxAlongShareOfDistance = 0.45f; // keeps short rounds away from the gun itself

    public static ArtilleryEra EraFor(int warYear) => warYear switch
    {
        <= 1914 => new(1.75f, 0.35f, 0.5f),
        1915 => new(1.60f, 0.30f, 0.5f),
        1916 => new(1.25f, 0.20f, 1f),
        1917 => new(1.00f, 0.10f, 1f),
        _ => new(0.95f, 0.05f, 1f),
    };

    /// <summary>Share of the first-salvo penalty still left: 1 on a new target, 0 once zeroed in.</summary>
    public static float RangingError(ArtilleryBatterySpec spec, ArtilleryEra era, int salvosOnTarget) =>
        Math.Clamp(1f - era.RecoveryPerSalvo * spec.BracketRate * salvosOnTarget, 0f, 1f);

    public static ShellSpread SpreadFor(ArtilleryBatterySpec spec, ArtilleryEra era, float rangingError, Vec2 gun, Vec2 aim)
    {
        float radius = spec.DispersionRadius * era.Scatter * (1f + era.FirstSalvoPenalty * rangingError);
        float distance = Math.Max(spec.MinRange, gun.DistanceTo(aim));
        float along = Math.Min(radius * spec.RangeStretch, Math.Min(MaxAlongRange, distance * MaxAlongShareOfDistance));
        float across = Math.Min(radius * spec.WidthStretch, Math.Min(MaxAcrossRange, along));
        return new ShellSpread(along, across, (aim - gun).Normalized());
    }
}
