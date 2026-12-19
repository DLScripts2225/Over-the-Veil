namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

/// <summary>
/// Pure-C# Campaign AI manager for 1914 Europe: manages basic economy queues,
/// recruits balanced combined-arms rosters, spends MP/fatigue via FreeRoamStepper,
/// defends threatened capitals, pursues vulnerable field armies, and attacks hostile cities.
/// </summary>
public sealed class CampaignAIManager
{
    private readonly FreeRoamNav _nav;
    private readonly Random _rng;

    public CampaignAIManager(FreeRoamNav nav, int seed = 1914)
    {
        _nav = nav;
        _rng = new Random(seed);
    }

    public void RunAiTurn(
        GameState state,
        List<Army> armies,
        Func<string, Alliance> getCityOwner,
        Func<string, CityDef, bool> isHostileTarget,
        Func<Army, SectorPoint, MoveOutcome> executeFreeRoamStep,
        Func<Army, string, bool> tryRecruit,
        Func<Army, int> tryReinforce,
        ProvinceManager? provinces = null)
    {
        var ai = state.AiAlliance;

        // 0. Basic economy pass: invest surplus in munitions, fortifications, or Aether sanctums
        if (provinces is not null)
            RunAiEconomy(state, provinces, ai);

        foreach (var army in armies.Where(a => a.Owner == ai).ToList())
        {
            if (!armies.Contains(army)) continue;

            // 1. Reinforce depleted regiments if in friendly territory
            int maxModels = army.Regiments.Sum(r => r.Definition.ModelCount);
            float modelRatio = maxModels > 0 ? (float)army.TotalModels / maxModels : 1f;
            if (modelRatio < 0.72f)
                tryReinforce(army);

            // 2. Balanced combined-arms recruitment (infantry + artillery/AP + supernatural)
            if (army.Regiments.Count < 7)
            {
                var pick = PickBalancedUnit(army, state, ai);
                if (pick is not null)
                    tryRecruit(army, pick.Id);
            }

            if (!army.CanMove || army.FreeMp < 1.5f) continue;

            // 3. Evaluate threatened friendly capitals first
            var threatenedCapital = EuropeMapData.Cities
                .Where(c => c.IsCapital && getCityOwner(c.Id) == ai)
                .FirstOrDefault(c => armies.Any(e => e.Owner != ai &&
                    e.WorldPos.DistanceTo(new SectorPoint(c.X, c.Z)) < 10f));

            SectorPoint? targetPt = null;
            if (threatenedCapital is not null &&
                army.WorldPos.DistanceTo(new SectorPoint(threatenedCapital.X, threatenedCapital.Z)) > 3.5f &&
                army.TotalStrength >= 25f)
            {
                targetPt = new SectorPoint(threatenedCapital.X, threatenedCapital.Z);
            }
            else
            {
                targetPt = PickBestOffensiveTarget(army, armies, ai, isHostileTarget);
            }

            if (targetPt is null) continue;

            var (path, _) = _nav.FindPath(army.WorldPos, targetPt.Value);
            if (path.Count < 2) continue;

            var enemyPositions = armies.Where(e => e.Owner != ai).Select(e => e.WorldPos).ToList();
            var step = FreeRoamStepper.WalkPath(_nav, army.WorldPos, path, army.FreeMp, enemyPositions);

            if (step.Reached.DistanceTo(army.WorldPos) > 0.5f)
            {
                army.SpendMovement(step.SpentMp, hitTurnLimit: step.HitTurnLimit);
                var outcome = executeFreeRoamStep(army, step.Reached);
                if (outcome == MoveOutcome.BattlePending)
                    break; // CampaignSim holds one PendingClash slot
            }
        }
    }

    private static void RunAiEconomy(GameState state, ProvinceManager provinces, Alliance ai)
    {
        var ownedCapitals = provinces.Cities
            .Where(c => c.OwnerAlliance == ai && c.Def.IsCapital && c.BuildQueue.Count == 0)
            .OrderByDescending(c => c.Def.IsFortified ? 1 : 0)
            .ToList();

        if (ownedCapitals.Count == 0) return;

        var res = state.GetResources(ai);
        if (res.Treasury < 350 || res.CoalSteel < 180) return;

        var target = ownedCapitals[0];
        BuildingType[] priorities =
        {
            BuildingType.MunitionsPlant,
            BuildingType.AetherSanctum,
            BuildingType.Fortifications,
            BuildingType.RailHub,
        };

        foreach (var bType in priorities)
        {
            if (provinces.TryQueueBuilding(target.Def.Id, bType, state, ai))
                break;
        }
    }

    private UnitDefinition? PickBalancedUnit(Army army, GameState state, Alliance ai)
    {
        var res = state.GetResources(ai);
        var pool = UnitRoster.ForAlliance(ai)
            .Where(u => res.CanAfford(ProvinceManager.UnitCostBundle(u)))
            .ToList();
        if (pool.Count == 0) return null;

        bool hasArtillery = army.Regiments.Any(r => r.Definition.Has(UnitTrait.Artillery));
        bool hasSupernatural = army.Regiments.Any(r => r.Definition.IsSupernatural);
        bool hasAp = army.Regiments.Any(r => r.Definition.Has(UnitTrait.ArmorPiercing));
        int infCount = army.Regiments.Count(r => !r.Definition.Has(UnitTrait.Artillery) && !r.Definition.IsSupernatural);

        if (!hasArtillery)
        {
            var arty = pool.FirstOrDefault(u => u.Has(UnitTrait.Artillery));
            if (arty is not null) return arty;
        }
        if (infCount < 2)
        {
            var inf = pool.Where(u => !u.Has(UnitTrait.Artillery) && !u.IsSupernatural)
                .OrderByDescending(u => u.TotalHp).FirstOrDefault();
            if (inf is not null) return inf;
        }
        if (!hasSupernatural)
        {
            var occ = pool.FirstOrDefault(u => u.IsSupernatural);
            if (occ is not null) return occ;
        }
        if (!hasAp)
        {
            var ap = pool.FirstOrDefault(u => u.Has(UnitTrait.ArmorPiercing));
            if (ap is not null) return ap;
        }

        return pool[_rng.Next(pool.Count)];
    }

    private static SectorPoint? PickBestOffensiveTarget(
        Army army,
        List<Army> armies,
        Alliance ai,
        Func<string, CityDef, bool> isHostileTarget)
    {
        float bestScore = float.NegativeInfinity;
        SectorPoint? bestPt = null;

        // Score hostile cities
        foreach (var c in EuropeMapData.Cities.Where(c => isHostileTarget(c.Id, c)))
        {
            var cp = new SectorPoint(c.X, c.Z);
            var def = armies.FirstOrDefault(e => e.Owner != ai && e.WorldPos.DistanceTo(cp) < 3.0f);
            if (def is not null && army.TotalStrength < def.TotalStrength * 0.85f) continue;

            float dist = army.WorldPos.DistanceTo(cp);
            float roleBonus = c.IsCapital ? 35f : (c.Role == CityRole.Industrial ? 24f : 14f);
            float strengthMargin = def is null ? 45f : (army.TotalStrength - def.TotalStrength * 0.9f);
            float score = roleBonus + strengthMargin - dist * 1.4f;
            if (score > bestScore)
            {
                bestScore = score;
                bestPt = cp;
            }
        }

        // Score vulnerable enemy field armies outside cities
        foreach (var enemy in armies.Where(e => e.Owner != ai && e.GarrisonedCityId is null))
        {
            if (army.TotalStrength < enemy.TotalStrength * 1.1f) continue;
            float dist = army.WorldPos.DistanceTo(enemy.WorldPos);
            float score = 20f + (army.TotalStrength - enemy.TotalStrength) - dist * 1.6f;
            if (score > bestScore)
            {
                bestScore = score;
                bestPt = enemy.WorldPos;
            }
        }

        return bestPt;
    }
}
