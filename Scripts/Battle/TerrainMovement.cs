namespace OverTheVeil.Battle;

/// <summary>
/// Pure C# terrain traversal queries: directional uphill slope, trench crossing, and crater mud
/// penalties shared by BattleSim and unit tests.
/// </summary>
public static class TerrainMovement
{
    /// <summary>Directional slope (rise / run) along (dirX, dirZ) averaged over 0.9 m and 1.8 m ahead.</summary>
    public static float SampleSlope(float x, float z, float dirX, float dirZ)
    {
        float len = MathF.Sqrt(dirX * dirX + dirZ * dirZ);
        if (len < 1e-4f) return 0f;
        float nx = dirX / len, nz = dirZ / len;
        float h0 = TerrainField.SampleHeight(x, z);
        float h1 = TerrainField.SampleHeight(x + nx * 0.9f, z + nz * 0.9f);
        float h2 = TerrainField.SampleHeight(x + nx * 1.8f, z + nz * 1.8f);
        return ((h1 - h0) / 0.9f + (h2 - h0) / 1.8f) * 0.5f;
    }

    /// <summary>Smooth speed multiplier for uphill slopes (flat/downhill = 1.0, steep uphill down to 0.50).</summary>
    public static float SlopeSpeedMultiplier(float slope)
    {
        if (slope <= 0.05f) return 1f;
        float penalty = Math.Clamp((slope - 0.05f) * 1.15f, 0f, 0.50f);
        return 1f - penalty;
    }

    /// <summary>True when (x, z) is inside or climbing over any fire/communication/sap trench parapet/carve.</summary>
    public static bool IsCrossingTrench(float x, float z)
    {
        if (MathF.Abs(x) > TrenchLines.HalfLength + 2.5f) return false;
        foreach (var l in TrenchLines.All)
        {
            if (z < l.MinZ - 4.5f || z > l.MaxZ + 4.5f) continue;
            var (dist, _) = l.Query(x, z);
            if (dist < TrenchLines.TopHalfWidth + 0.85f) return true;
        }
        foreach (var l in TrenchLines.AuxLines)
        {
            if (z < l.MinZ - 3.5f || z > l.MaxZ + 3.5f || x < l.MinX - 3f || x > l.MaxX + 3f) continue;
            var (dist, _) = l.Query(x, z);
            if (dist < TrenchLines.TopHalfWidth * 0.78f + 0.65f) return true;
        }
        return false;
    }

    /// <summary>True when (x, z) lies over the open gap of a fire trench. Communication trenches run towards the enemy, so they do not count.</summary>
    public static bool IsOverFireTrench(float x, float z)
    {
        if (MathF.Abs(x) > TrenchLines.HalfLength) return false;
        foreach (var l in TrenchLines.All)
            if (l.Query(x, z).Item1 < TrenchLines.TopHalfWidth) return true;
        return false;
    }

    public static float TrenchSpeedMultiplier(float x, float z, bool trenchRaider, bool heavyCrusher, bool trenchCrosser = false)
    {
        if (trenchCrosser) return 1f;
        if (!IsCrossingTrench(x, z)) return 1f;
        return (trenchRaider || heavyCrusher) ? 0.78f : 0.55f;
    }

    public static float CraterSpeedMultiplier(float x, float z, bool heavyCrusher, bool lightFoot = false)
    {
        if (!TerrainField.IsInCrater(x, z)) return 1f;
        if (heavyCrusher) return 0.86f;
        return lightFoot ? 0.86f : 0.72f;
    }

    public static float MovementSpeedMultiplier(
        float x, float z, float dirX, float dirZ,
        bool trenchRaider = false, bool heavyCrusher = false,
        bool lightFoot = false, bool trenchCrosser = false)
    {
        float slopeMult = SlopeSpeedMultiplier(SampleSlope(x, z, dirX, dirZ));
        float trenchMult = TrenchSpeedMultiplier(x, z, trenchRaider, heavyCrusher, trenchCrosser);
        float craterMult = CraterSpeedMultiplier(x, z, heavyCrusher, lightFoot);
        return slopeMult * trenchMult * craterMult;
    }
}
