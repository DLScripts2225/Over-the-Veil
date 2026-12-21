namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

/// <summary>
/// Pure-C# Campaign AI manager for 1914 Europe: manages edicts and economy queues,
/// recruits balanced combined-arms rosters in a two-pass turn loop,
/// spawns extra field armies when income permits, defends threatened capitals,
/// and evaluates garrison defense + VP value when picking targets.
/// </summary>
public sealed class CampaignAIManager
{
    private readonly FreeRoamNav _nav;
    private readonly Random _rng;
    private readonly EconomyManager _economy = new();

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

        // Pass 0: Edicts & economy construction pass
        if (provinces is not null)
        {
            var curRes = state.GetResources(ai);
            var initNet = _economy.CalculateNetIncome(ai, provinces, armies, curRes.Manpower, curRes.CoalSteel, state.Turn);
            RunAiEdicts(provinces, ai, curRes, initNet);
            RunAiEconomy(state, provinces, armies, ai);
        }

        // Pass 1: Reinforce, recruit, and spawn 3rd/4th army before any movement (prevents BattlePending from starving Army 2)
        var aiArmies = armies.Where(a => a.Owner == ai && !a.IsGarrison).ToList();
        foreach (var army in aiArmies)
        {
            if (!armies.Contains(army)) continue;

            int maxModels = army.Regiments.Sum(r => r.Definition.ModelCount);
            float modelRatio = maxModels > 0 ? (float)army.TotalModels / maxModels : 1f;
            if (modelRatio < 0.72f)
                tryReinforce(army);

            if (army.Regiments.Count < 8)
            {
                bool allowRecruit = true;
                bool allowSupernatural = true;
                if (provinces is not null)
                {
                    var res = state.GetResources(ai);
                    var net = _economy.CalculateNetIncome(ai, provinces, armies, res.Manpower, res.CoalSteel, state.Turn);
                    allowRecruit = net.Food >= 30 && net.Treasury >= 50;
                    allowSupernatural = net.Aether >= 2;
                }

                if (allowRecruit)
                {
                    var pick = PickBalancedUnit(army, state, ai, provinces, allowSupernatural);
                    if (pick is not null)
                        tryRecruit(army, pick.Id);
                }
            }
        }

        if (provinces is not null)
            TrySpawnAdditionalArmy(state, provinces, armies, ai);

        // Pass 2: Movement & garrison/VP-aware targeting
        foreach (var army in aiArmies)
        {
            if (!armies.Contains(army)) continue;
            if (!army.CanMove || army.FreeMp < 1.5f) continue;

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
                targetPt = PickBestOffensiveTarget(army, armies, ai, isHostileTarget, provinces);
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

    private static void RunAiEdicts(ProvinceManager provinces, Alliance ai, ResourceBundle res, ResourceBundle net)
    {
        int veilCount = 0;
        foreach (var prov in provinces.Provinces)
        {
            if (!provinces.ControlsEntireProvince(prov.Def.Id, ai)) continue;
            if (prov.PublicOrder < 50)
            {
                prov.Edict = ProvincialEdict.None;
                continue;
            }
            if (net.Food < 60)
            {
                prov.Edict = ProvincialEdict.RationingAndHarvest;
            }
            else if (res.Aether < 60 && prov.PublicOrder >= 65 && veilCount < 2)
            {
                prov.Edict = ProvincialEdict.VeilSanction;
                veilCount++;
            }
            else if (prov.PublicOrder >= 65)
            {
                prov.Edict = ProvincialEdict.WarBonds;
            }
        }
    }

    private void RunAiEconomy(GameState state, ProvinceManager provinces, List<Army> armies, Alliance ai)
    {
        var candidates = provinces.Cities
            .Where(c => c.OwnerAlliance == ai &&
                c.Def.Tier is SettlementTier.Capital or SettlementTier.MajorCity &&
                c.BuildQueue.Count == 0)
            .OrderByDescending(c => c.Def.Tier == SettlementTier.Capital ? 2 : 1)
            .ThenByDescending(c => c.Def.IsFortified ? 1 : 0)
            .ToList();

        if (candidates.Count == 0) return;

        int buildsQueued = 0;
        foreach (var target in candidates)
        {
            if (buildsQueued >= 2) break;
            var res = state.GetResources(ai);
            if (res.Treasury < 280 || res.CoalSteel < 120) break;

            var net = _economy.CalculateNetIncome(ai, provinces, armies, res.Manpower, res.CoalSteel, state.Turn);
            var priorities = new List<BuildingType>(6);
            if (net.Food < 60) priorities.Add(BuildingType.Farmstead);
            if (net.CoalSteel < 60)
            {
                priorities.Add(BuildingType.CoalIronMine);
                priorities.Add(BuildingType.SteelMill);
            }
            if (res.Munitions < 120) priorities.Add(BuildingType.MunitionsPlant);
            if (net.Aether < 12) priorities.Add(BuildingType.AetherSanctum);
            priorities.Add(BuildingType.Fortifications);
            priorities.Add(BuildingType.Barracks);
            priorities.Add(BuildingType.Farmstead);
            priorities.Add(BuildingType.CoalIronMine);

            foreach (var bType in priorities)
            {
                if (provinces.TryQueueBuilding(target.Def.Id, bType, state, ai))
                {
                    buildsQueued++;
                    break;
                }
            }
        }
    }

    private void TrySpawnAdditionalArmy(GameState state, ProvinceManager provinces, List<Army> armies, Alliance ai)
    {
        int fieldArmies = armies.Count(a => a.Owner == ai && !a.IsGarrison);
        int desiredCap = state.Turn >= 12 ? 4 : 3;
        if (fieldArmies >= desiredCap) return;

        var res = state.GetResources(ai);
        var net = _economy.CalculateNetIncome(ai, provinces, armies, res.Manpower, res.CoalSteel, state.Turn);
        if (net.Treasury < 180 || net.Food < 80 || res.Treasury < 350) return;

        var rearCapital = provinces.Cities
            .Where(c => c.OwnerAlliance == ai && c.Def.IsCapital && c.RecruitQueue.Count == 0)
            .OrderByDescending(c => armies.Where(e => e.Owner != ai)
                .Select(e => e.WorldPos.DistanceTo(new SectorPoint(c.Def.X, c.Def.Z)))
                .DefaultIfEmpty(999f).Min())
            .FirstOrDefault();

        if (rearCapital is null) return;

        var coreInf = UnitRoster.ForAlliance(ai)
            .Where(u => !u.IsSupernatural && !u.Has(UnitTrait.Artillery) && !u.Has(UnitTrait.Armored) &&
                        provinces.CanRecruitAt(rearCapital, u))
            .OrderByDescending(u => u.TotalHp)
            .ToList();
        if (coreInf.Count == 0) return;

        provinces.TryQueueRecruit(rearCapital.Def.Id, coreInf[0].Id, state, ai);
        if (coreInf.Count > 1 && res.Treasury >= 500)
            provinces.TryQueueRecruit(rearCapital.Def.Id, coreInf[0].Id, state, ai);
    }

    private UnitDefinition? PickBalancedUnit(
        Army army,
        GameState state,
        Alliance ai,
        ProvinceManager? provinces,
        bool allowSupernatural)
    {
        var res = state.GetResources(ai);
        CityState? nearestCity = null;
        if (provinces is not null)
        {
            var nearest = EuropeMapData.NearestCity(army.WorldPos.X, army.WorldPos.Z);
            nearestCity = provinces.GetCity(nearest.Id);
            if (nearestCity.OwnerAlliance != ai) return null;
        }

        var pool = UnitRoster.ForAlliance(ai)
            .Where(u => (allowSupernatural || !u.IsSupernatural))
            .Where(u => res.CanAfford(ProvinceManager.UnitCostBundle(u)))
            .Where(u => provinces is null || nearestCity is null || provinces.CanRecruitAt(nearestCity, u))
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

    private SectorPoint? PickBestOffensiveTarget(
        Army army,
        List<Army> armies,
        Alliance ai,
        Func<string, CityDef, bool> isHostileTarget,
        ProvinceManager? provinces)
    {
        float bestScore = float.NegativeInfinity;
        SectorPoint? bestPt = null;
        bool cpBlockaded = ai == Alliance.CentralPowers && provinces is not null && EconomyManager.IsCentralBlockaded(provinces);

        // Score hostile cities
        foreach (var c in EuropeMapData.Cities.Where(c => isHostileTarget(c.Id, c)))
        {
            var cp = new SectorPoint(c.X, c.Z);
            var def = armies.FirstOrDefault(e => e.Owner != ai && e.WorldPos.DistanceTo(cp) < 3.0f);
            if (def is not null && army.TotalStrength < def.TotalStrength * 0.85f) continue;

            if (def is null && provinces is not null)
            {
                var cs = provinces.GetCity(c.Id);
                float estGarrison = cs.EstimatedGarrisonRegiments * 130f * cs.GarrisonHealthRatio * (1f + cs.FortLevel * 0.15f);
                if (army.TotalStrength < estGarrison * 0.90f) continue;
            }

            float dist = army.WorldPos.DistanceTo(cp);
            float roleBonus = c.Tier == SettlementTier.Capital ? 45f : (c.Tier == SettlementTier.MajorCity ? 25f : 10f);
            if (cpBlockaded && c.IsPort && FactionInfo.AllianceOf(c.DefaultFaction) == Alliance.Entente)
            {
                var (portPath, _) = _nav.FindPath(army.WorldPos, cp);
                if (portPath.Count >= 2)
                    roleBonus += 20f;
            }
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
