namespace OverTheVeil.Campaign;

public readonly record struct SectorPoint(float X, float Z)
{
    public float DistanceTo(SectorPoint other)
    {
        float dx = X - other.X;
        float dz = Z - other.Z;
        return MathF.Sqrt(dx * dx + dz * dz);
    }
}

public readonly record struct FreeRoamStepResult(
    SectorPoint Reached,
    float SpentMp,
    bool HitTurnLimit,
    bool InterceptedByZoC,
    string? SnappedCityId);

/// <summary>
/// Single pure-C# authority for stepping an army along a FreeRoamNav path.
/// Uses exact terrain/sea-lane costs, checks enemy Zone of Control en route,
/// and applies consistent city-snapping rules for sim, UI, and AI.
/// </summary>
public static class FreeRoamStepper
{
    public static float SegmentCost(FreeRoamNav nav, SectorPoint a, SectorPoint b)
    {
        float dist = a.DistanceTo(b);
        if (dist <= 1e-4f) return 0f;

        if (nav.TryGetSeaLaneCost(a, b, out float seaCost))
            return seaCost;

        float cellCost = nav.CostAt(b.X, b.Z);
        if (cellCost >= FreeRoamNav.Impassable) cellCost = 1.5f;
        return dist * cellCost;
    }

    public static FreeRoamStepResult WalkPath(
        FreeRoamNav nav,
        SectorPoint start,
        IReadOnlyList<SectorPoint> path,
        float availableMp,
        IReadOnlyList<SectorPoint>? enemyPositions = null,
        float zocRadius = CampaignSim.ZoneOfControlRadius,
        float citySnapRadius = CampaignSim.CitySnapRadius)
    {
        if (path.Count < 2)
            return new FreeRoamStepResult(start, 0f, false, false, null);

        SectorPoint reached = start;
        float spent = 0f;
        bool hitLimit = false;
        bool intercepted = false;

        for (int i = 1; i < path.Count; i++)
        {
            var prev = path[i - 1];
            var next = path[i];
            float cost = SegmentCost(nav, prev, next);
            if (spent + cost > availableMp)
            {
                hitLimit = true;
                break;
            }

            spent += cost;
            reached = next;

            if (enemyPositions is not null && IsInEnemyZoC(reached, enemyPositions, zocRadius))
            {
                intercepted = true;
                break;
            }
        }

        string? snapped = null;
        if (!intercepted)
        {
            var nearest = EuropeMapData.NearestCity(reached.X, reached.Z);
            if (reached.DistanceTo(new SectorPoint(nearest.X, nearest.Z)) <= citySnapRadius)
                snapped = nearest.Id;
        }

        return new FreeRoamStepResult(reached, spent, hitLimit, intercepted, snapped);
    }

    public static bool IsInEnemyZoC(SectorPoint point, IReadOnlyList<SectorPoint> enemyPositions, float zocRadius)
    {
        for (int i = 0; i < enemyPositions.Count; i++)
        {
            if (point.DistanceTo(enemyPositions[i]) <= zocRadius)
                return true;
        }
        return false;
    }
}
