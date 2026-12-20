namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

public enum MoveOutcome { Invalid, Moved, BattlePending }

public sealed record PendingClash(
    string SectorId,
    string AttackerArmyId,
    string DefenderArmyId,
    SectorPoint? AttackerOrigin = null,
    bool IsCityAssault = false);

/// <summary>Pure C# turn-based campaign simulation over 1914 Europe.</summary>
public sealed class CampaignSim
{
    public const float EnemyCitiesCaptureFraction = 0.75f;
    public const int MaxTurns = 40;

    public static int EnemyStartingCityCount(Alliance side) =>
        EuropeMapData.Cities.Count(c => FactionInfo.AllianceOf(c.DefaultFaction) != side);

    public static int EnemyCitiesRequiredToWin(Alliance side) =>
        (int)MathF.Ceiling(EnemyStartingCityCount(side) * EnemyCitiesCaptureFraction);

    public int EnemyStartingCitiesCapturedBy(Alliance side) =>
        Provinces.Cities.Count(c => FactionInfo.AllianceOf(c.Def.DefaultFaction) != side && c.OwnerAlliance == side);
    public const float ZoneOfControlRadius = 2.6f;
    public const float CitySnapRadius = 1.75f;

    private readonly GameState _state;
    private readonly Random _rng = new(1914);
    private int _nextArmyNum = 5;

    public ProvinceManager Provinces { get; } = new();
    public EconomyManager Economy { get; } = new();
    public FreeRoamNav Nav { get; } = new();
    public CampaignAIManager Ai { get; }

    public List<Army> Armies { get; } = new();
    public PendingClash? PendingClash { get; private set; }
    public bool IsCampaignOver { get; private set; }
    public Alliance? Winner { get; private set; }
    public int BattlesFought { get; private set; }
    public int BattlesWonByPlayer { get; private set; }
    public int NextArmyNum => _nextArmyNum;
    public string LastLog { get; private set; } = "Left-click an army or city; right-click terrain to march.";

    public CampaignSim(GameState state, bool seedDefaultArmies = true)
    {
        _state = state;
        Ai = new CampaignAIManager(Nav);
        if (seedDefaultArmies) SeedStartingArmies();
    }

    internal void RestoreMeta(bool isOver, Alliance? winner, int battlesFought, int battlesWon, int nextArmyNum, string lastLog, PendingClash? clash)
    {
        IsCampaignOver = isOver;
        Winner = winner;
        BattlesFought = battlesFought;
        BattlesWonByPlayer = battlesWon;
        _nextArmyNum = nextArmyNum;
        LastLog = lastLog;
        PendingClash = clash;
    }

    private void SeedStartingArmies()
    {
        var fr = new Army("ent_1", "1st French Army", Alliance.Entente, Nation.France, "verdun");
        fr.Regiments.AddRange(new[]
        {
            new Regiment("fr_poilu"),
            new Regiment("fr_chasseurs"),
            new Regiment("fr_canon75"),
            new Regiment("fr_templars"),
        });

        var gb = new Army("ent_2", "BEF Expeditionary", Alliance.Entente, Nation.Britain, "london");
        gb.Regiments.AddRange(new[]
        {
            new Regiment("gb_tommy"),
            new Regiment("gb_vickers"),
            new Regiment("gb_markiv"),
            new Regiment("gb_mistwalkers"),
        });

        var de = new Army("cp_1", "4th German Army", Alliance.CentralPowers, Nation.Germany, "metz");
        de.Regiments.AddRange(new[]
        {
            new Regiment("de_infanterie"),
            new Regiment("de_sturm"),
            new Regiment("de_minenwerfer"),
            new Regiment("de_ironhex"),
        });

        var ah = new Army("cp_2", "k.u.k. Veil Corps", Alliance.CentralPowers, Nation.AustriaHungary, "prague");
        ah.Regiments.AddRange(new[]
        {
            new Regiment("ah_landwehr"),
            new Regiment("ah_bosniaks"),
            new Regiment("ah_skoda"),
            new Regiment("ah_muddead"),
        });

        Armies.AddRange(new[] { fr, gb, de, ah });
    }

    public Army? ArmyById(string id) => Armies.FirstOrDefault(a => a.Id == id);
    public Army? ArmyAtSector(string sectorId) => Armies.FirstOrDefault(a => a.SectorId == sectorId);

    public MoveOutcome CompleteFreeRoamMove(Army army, SectorPoint dest, string? snappedCityId, SectorPoint? originBeforeMove = null)
    {
        if (IsCampaignOver || PendingClash is not null) return MoveOutcome.Invalid;

        var origin = originBeforeMove ?? army.WorldPos;
        army.WorldPos = dest;

        // Check enemy army Zone of Control interception
        var enemyArmy = Armies
            .Where(e => e.Owner != army.Owner)
            .OrderBy(e => e.WorldPos.DistanceTo(dest))
            .FirstOrDefault(e => e.WorldPos.DistanceTo(dest) <= ZoneOfControlRadius);

        if (enemyArmy is not null)
        {
            string clashCity = snappedCityId ?? enemyArmy.SectorId;
            var cityDef = EuropeMapData.GetCity(clashCity);
            bool isCityAssault = snappedCityId is not null
                || enemyArmy.WorldPos.DistanceTo(new SectorPoint(cityDef.X, cityDef.Z)) <= CitySnapRadius;
            PendingClash = new PendingClash(clashCity, army.Id, enemyArmy.Id, origin, isCityAssault);
            LastLog = $"{army.Name} intercepts {enemyArmy.Name} near {cityDef.Name}!";
            return MoveOutcome.BattlePending;
        }

        if (snappedCityId is not null)
        {
            var city = Provinces.GetCity(snappedCityId);
            if (city.OwnerAlliance != army.Owner && city.OwnerAlliance.HasValue)
            {
                // Spawn automatic tier-based city garrison defender -> standard Fight / Auto-Resolve / Cancel modal
                var garrison = BuildGarrisonArmy(city);
                Armies.RemoveAll(a => a.IsGarrison && a.Id == garrison.Id);
                Armies.Add(garrison);
                PendingClash = new PendingClash(snappedCityId, army.Id, garrison.Id, origin, IsCityAssault: true);
                LastLog = $"{army.Name} besieges {city.Def.Name} (defended by {garrison.Regiments.Count}-regiment garrison)!";
                return MoveOutcome.BattlePending;
            }

            army.SectorId = snappedCityId;
            army.GarrisonedCityId = snappedCityId;
            LastLog = $"{army.Name} arrived at {city.Def.Name}.";
            return MoveOutcome.Moved;
        }

        var nearest = EuropeMapData.NearestCity(dest.X, dest.Z);
        army.SectorId = nearest.Id;
        army.GarrisonedCityId = null;
        LastLog = $"{army.Name} marched into {nearest.Name} countryside.";
        return MoveOutcome.Moved;
    }

    public MoveOutcome TryMoveFreeRoam(string armyId, SectorPoint target)
    {
        if (IsCampaignOver || PendingClash is not null) return MoveOutcome.Invalid;
        var army = ArmyById(armyId);
        if (army is null || !army.CanMove) return MoveOutcome.Invalid;

        var (path, _) = Nav.FindPath(army.WorldPos, target);
        if (path.Count < 2) return MoveOutcome.Invalid;

        var origin = army.WorldPos;
        var enemyPositions = Armies.Where(e => e.Owner != army.Owner).Select(e => e.WorldPos).ToList();
        var step = FreeRoamStepper.WalkPath(Nav, origin, path, army.FreeMp, enemyPositions);

        if (step.Reached.DistanceTo(origin) < 0.25f && !step.InterceptedByZoC)
        {
            army.SpendMovement(0f, hitTurnLimit: true);
            LastLog = $"{army.Name} is exhausted — End Turn to rest.";
            return MoveOutcome.Invalid;
        }

        army.SpendMovement(step.SpentMp, hitTurnLimit: step.HitTurnLimit);
        var outcome = CompleteFreeRoamMove(army, step.Reached, step.SnappedCityId, origin);
        if (outcome == MoveOutcome.Moved && !army.CanMove)
            LastLog += " (Exhausted — End Turn to rest)";
        return outcome;
    }

    public CombatOddsEstimate EstimateCombatOdds(Army attacker, Army defender, string? cityId = null)
    {
        string? resolvedCity = cityId ?? defender.GarrisonedCityId;
        int fortLevel = resolvedCity is not null ? Provinces.GetCity(resolvedCity).FortLevel : 0;
        var terrain = EuropeMapData.SampleTerrainKind(defender.WorldPos.X, defender.WorldPos.Z);
        return AutoResolve.EstimateOdds(attacker, defender, fortLevel, terrain, defender.IsEntrenched);
    }

    private static Army BuildGarrisonArmy(CityState city)
    {
        var alliance = city.OwnerAlliance ?? Alliance.CentralPowers;
        var nation = FactionInfo.UnitNationOf(city.OwnerFaction);
        var garrison = new Army($"garrison_{city.Def.Id}", $"{city.Def.Name} Garrison", alliance, nation, city.Def.Id)
        {
            Faction = city.OwnerFaction,
            IsGarrison = true,
            CarriedMunitions = city.Def.Tier == SettlementTier.Capital ? 140 : (city.Def.Tier == SettlementTier.MajorCity ? 100 : 60),
        };
        if (city.FortLevel > 0) garrison.IsEntrenched = true;

        var roster = UnitRoster.ForNation(nation).ToList();
        var lineInf = roster.First(u => !u.IsSupernatural && !u.Has(UnitTrait.Artillery) && !u.Has(UnitTrait.Armored));
        var second = roster.Skip(1).FirstOrDefault(u => !u.IsSupernatural && !u.Has(UnitTrait.Artillery)) ?? lineInf;
        var art = roster.FirstOrDefault(u => u.Has(UnitTrait.Artillery));
        var elite = roster.FirstOrDefault(u => u.IsSupernatural);

        switch (city.Def.Tier)
        {
            case SettlementTier.Capital:
                garrison.Regiments.Add(new Regiment(lineInf.Id));
                garrison.Regiments.Add(new Regiment(lineInf.Id));
                garrison.Regiments.Add(new Regiment((elite ?? second).Id));
                garrison.Regiments.Add(new Regiment((art ?? second).Id));
                break;
            case SettlementTier.MajorCity:
                garrison.Regiments.Add(new Regiment(lineInf.Id));
                garrison.Regiments.Add(new Regiment(lineInf.Id));
                garrison.Regiments.Add(new Regiment(second.Id));
                if (city.FortLevel >= 2) garrison.Regiments.Add(new Regiment((art ?? second).Id));
                break;
            default:
                garrison.Regiments.Add(new Regiment(lineInf.Id));
                garrison.Regiments.Add(new Regiment(second.Id));
                if (city.FortLevel >= 2) garrison.Regiments.Add(new Regiment(lineInf.Id));
                break;
        }
        return garrison;
    }

    public bool CanCancelPendingClash =>
        PendingClash is not null && ArmyById(PendingClash.AttackerArmyId)?.Owner == _state.PlayerAlliance;

    public void RetreatPendingClash()
    {
        if (!CanCancelPendingClash) return;
        var clash = PendingClash!;
        var atk = ArmyById(clash.AttackerArmyId);
        if (atk is not null && clash.AttackerOrigin.HasValue)
        {
            atk.WorldPos = clash.AttackerOrigin.Value;
            var nearest = EuropeMapData.NearestCity(atk.WorldPos.X, atk.WorldPos.Z);
            atk.SectorId = nearest.Id;
            bool snappedFriendly = atk.WorldPos.DistanceTo(new SectorPoint(nearest.X, nearest.Z)) <= CitySnapRadius
                && Provinces.GetCity(nearest.Id).OwnerAlliance == atk.Owner;
            atk.GarrisonedCityId = snappedFriendly ? nearest.Id : null;
        }
        Armies.RemoveAll(a => a.IsGarrison && (a.Id == clash.DefenderArmyId || a.Id == clash.AttackerArmyId));
        PendingClash = null;
        LastLog = $"{atk?.Name ?? "Attacker"} called off the attack and held position.";
    }

    public bool TryQueueBuilding(string cityId, BuildingType type) =>
        Provinces.TryQueueBuilding(cityId, type, _state, _state.PlayerAlliance);

    public bool TryQueueCityRecruit(string cityId, string unitId) =>
        Provinces.TryQueueRecruit(cityId, unitId, _state, _state.PlayerAlliance);

    public bool TryReinforceRegiment(string armyId, int regimentIndex)
    {
        var army = ArmyById(armyId);
        if (army is null || regimentIndex < 0 || regimentIndex >= army.Regiments.Count) return false;
        if (Provinces.GetCity(army.SectorId).OwnerAlliance != army.Owner) return false;

        var reg = army.Regiments[regimentIndex];
        var def = reg.Definition;
        if (reg.CurrentModels >= def.ModelCount) return false;

        float missingFrac = (float)(def.ModelCount - reg.CurrentModels) / def.ModelCount;
        var cost = new ResourceBundle(
            Treasury: Math.Max(10, (int)MathF.Ceiling(missingFrac * def.ReqCost * 0.75f)),
            Food: 0,
            CoalSteel: 0,
            Munitions: Math.Max(5, (int)MathF.Ceiling(missingFrac * 15f)),
            Manpower: Math.Max(4, (int)MathF.Ceiling((def.ModelCount - reg.CurrentModels) * 1.5f)),
            Aether: (int)MathF.Ceiling(missingFrac * def.AetherCost * 0.75f));

        if (!_state.TrySpendBundle(army.Owner, cost)) return false;

        reg.CurrentModels = def.ModelCount;
        LastLog = $"Reinforced {def.Name} in {army.Name}.";
        return true;
    }

    public int TryReinforceArmy(string armyId)
    {
        var army = ArmyById(armyId);
        if (army is null) return 0;
        int count = 0;
        for (int i = 0; i < army.Regiments.Count; i++)
            if (TryReinforceRegiment(armyId, i)) count++;
        return count;
    }

    public bool TryMergeArmies(string sourceArmyId, string targetArmyId)
    {
        if (sourceArmyId == targetArmyId) return false;
        var src = ArmyById(sourceArmyId);
        var dst = ArmyById(targetArmyId);
        if (src is null || dst is null || src.Owner != dst.Owner || src.FreeMp <= 0.4f) return false;
        if (src.WorldPos.DistanceTo(dst.WorldPos) > 6.5f) return false;

        bool changed = false;
        foreach (var sr in src.Regiments)
        {
            if (sr.CurrentModels <= 0) continue;
            foreach (var dr in dst.Regiments)
            {
                if (dr.UnitId != sr.UnitId || dr.CurrentModels >= dr.Definition.ModelCount) continue;
                int transfer = Math.Min(sr.CurrentModels, dr.Definition.ModelCount - dr.CurrentModels);
                dr.CurrentModels += transfer;
                sr.CurrentModels -= transfer;
                changed = true;
                if (sr.CurrentModels <= 0) break;
            }
        }
        src.Regiments.RemoveAll(r => r.IsDestroyed);

        for (int i = 0; i < src.Regiments.Count && dst.Regiments.Count < 8;)
        {
            dst.Regiments.Add(src.Regiments[i]);
            src.Regiments.RemoveAt(i);
            changed = true;
        }

        if (!changed) return false;
        dst.CarriedMunitions = Math.Min(Army.MaxCarriedMunitions, dst.CarriedMunitions + src.CarriedMunitions / 2);
        src.FreeMp = 0f;
        src.SyncMovementFromFreeMp();
        if (src.Regiments.Count == 0) Armies.Remove(src);
        LastLog = $"Merged forces from {src.Name} into {dst.Name}.";
        return true;
    }

    public bool TryEntrench(string armyId)
    {
        var army = ArmyById(armyId);
        if (army is null || army.IsEntrenched || !army.CanMove) return false;
        army.Entrench();
        LastLog = $"{army.Name} dug in and fortified its position (+1 Fort bonus).";
        return true;
    }

    public bool TryRecruit(string armyId, string unitId, bool allowFieldOutsideFriendly = false)
    {
        var army = ArmyById(armyId);
        if (army is null || army.Regiments.Count >= 8) return false;
        if (!allowFieldOutsideFriendly)
        {
            var nearest = EuropeMapData.NearestCity(army.WorldPos.X, army.WorldPos.Z);
            if (Provinces.GetCity(nearest.Id).OwnerAlliance != army.Owner)
            {
                LastLog = $"{army.Name} must be in friendly territory to recruit.";
                return false;
            }
        }
        var def = UnitRoster.Get(unitId);
        if (def.Alliance != army.Owner) return false;
        var cost = ProvinceManager.UnitCostBundle(def);
        if (!_state.TrySpendBundle(army.Owner, cost)) return false;

        army.Regiments.Add(new Regiment(unitId));
        LastLog = $"Recruited {def.Name} into {army.Name}.";
        return true;
    }

    public BattleSetup CreateBattleSetup()
    {
        var clash = PendingClash ?? throw new InvalidOperationException("No pending clash.");
        var atk = ArmyById(clash.AttackerArmyId)!;
        var def = ArmyById(clash.DefenderArmyId)!;
        var city = EuropeMapData.GetCity(clash.SectorId);
        string terrain = EuropeMapData.SampleTerrainKind(def.WorldPos.X, def.WorldPos.Z).ToString().ToLowerInvariant();
        int fortLevel = clash.IsCityAssault ? Provinces.GetCity(clash.SectorId).FortLevel : 0;

        BattleFatigueTier ToTier(ArmyFatigue f) => f switch
        {
            ArmyFatigue.Winded => BattleFatigueTier.Winded,
            ArmyFatigue.Exhausted => BattleFatigueTier.Exhausted,
            _ => BattleFatigueTier.Fresh,
        };

        float atkAetherBonus = Math.Clamp(_state.Aether(atk.Owner) * 0.25f, 0f, 30f);
        float defAetherBonus = Math.Clamp(_state.Aether(def.Owner) * 0.25f, 0f, 30f);

        return new BattleSetup(
            city.Id,
            city.Name,
            atk.Owner,
            def.Owner,
            atk.Regiments.Select(r => new BattleRegimentSpec(r.UnitId, r.CurrentModels)).ToList(),
            def.Regiments.Select(r => new BattleRegimentSpec(r.UnitId, r.CurrentModels)).ToList(),
            outcome => ApplyBattleOutcome(outcome),
            PlayerSide: _state.PlayerAlliance,
            TerrainType: terrain,
            AttackerMunitions: atk.CarriedMunitions,
            DefenderMunitions: def.CarriedMunitions,
            DefenderFortLevel: fortLevel,
            DefenderEntrenched: def.IsEntrenched,
            AttackerFatigue: ToTier(atk.Fatigue),
            DefenderFatigue: ToTier(def.Fatigue),
            AttackerAetherBonus: atkAetherBonus,
            DefenderAetherBonus: defAetherBonus,
            AttackerName: atk.Name,
            DefenderName: def.Name,
            IsCityAssault: clash.IsCityAssault);
    }

    public AutoResolveResult ResolvePendingAuto()
    {
        var clash = PendingClash ?? throw new InvalidOperationException("No pending clash.");
        var atk = ArmyById(clash.AttackerArmyId)!;
        var def = ArmyById(clash.DefenderArmyId)!;
        int fortLevel = clash.IsCityAssault ? Provinces.GetCity(clash.SectorId).FortLevel : 0;
        var terrain = EuropeMapData.SampleTerrainKind(def.WorldPos.X, def.WorldPos.Z);
        var res = AutoResolve.Resolve(atk, def, _rng, fortLevel, terrain, def.IsEntrenched);
        FinalizeClash(atk, def, clash.SectorId, res.AttackerWon, clash.IsCityAssault);
        LastLog = $"{EuropeMapData.GetCity(clash.SectorId).Name}: {(res.AttackerWon ? atk.Name : def.Name)} victorious (losses: {res.AttackerLosses} / {res.DefenderLosses}).";
        return res;
    }

    public void ApplyBattleOutcome(BattleOutcome outcome)
    {
        if (PendingClash is null) return;
        var clash = PendingClash;
        var atk = ArmyById(clash.AttackerArmyId)!;
        var def = ArmyById(clash.DefenderArmyId)!;

        SyncModels(atk, outcome.AttackerSurvivingModels);
        SyncModels(def, outcome.DefenderSurvivingModels);
        atk.CarriedMunitions = Math.Max(0, outcome.AttackerMunitionsRemaining);
        def.CarriedMunitions = Math.Max(0, outcome.DefenderMunitionsRemaining);
        if (atk.Fatigue == ArmyFatigue.Fresh) atk.SpendMovement(atk.FreeMp * 0.6f);
        if (def.Fatigue == ArmyFatigue.Fresh) def.SpendMovement(def.FreeMp * 0.6f);
        FinalizeClash(atk, def, clash.SectorId, outcome.AttackerWon, clash.IsCityAssault);
        LastLog = $"{EuropeMapData.GetCity(clash.SectorId).Name}: Tactical battle {(outcome.AttackerWon ? "won by attacker" : "held by defender")} ({outcome.WinReason}).";
    }

    private static void SyncModels(Army army, IReadOnlyList<int> surviving)
    {
        for (int i = 0; i < army.Regiments.Count && i < surviving.Count; i++)
            army.Regiments[i].CurrentModels = Math.Max(0, surviving[i]);
        army.Regiments.RemoveAll(r => r.IsDestroyed);
    }

    private void FinalizeClash(Army atk, Army def, string cityId, bool attackerWon, bool isCityAssault)
    {
        BattlesFought++;
        var winnerAlliance = attackerWon ? atk.Owner : def.Owner;
        if (winnerAlliance == _state.PlayerAlliance) BattlesWonByPlayer++;

        if (attackerWon)
        {
            var clashPos = def.WorldPos;
            if (!atk.IsDefeated)
            {
                if (isCityAssault)
                {
                    var c = EuropeMapData.GetCity(cityId);
                    var cs = Provinces.GetCity(cityId);
                    atk.SectorId = cityId;
                    atk.WorldPos = new SectorPoint(c.X, c.Z);
                    atk.GarrisonedCityId = cityId;
                    if (cs.OwnerAlliance != atk.Owner)
                    {
                        cs.OwnerFaction = atk.Faction;
                        cs.RecentConquestUnrest = 18;
                        var prov = Provinces.GetProvince(c.ProvinceId);
                        prov.PublicOrder = Math.Max(0, prov.PublicOrder - 18);
                    }
                }
                else
                {
                    atk.WorldPos = clashPos;
                    atk.GarrisonedCityId = null;
                    atk.SectorId = EuropeMapData.NearestCity(clashPos.X, clashPos.Z).Id;
                }
            }

            if (def.IsDefeated || def.IsGarrison) Armies.Remove(def);
            else RetreatArmy(def, clashPos);
        }
        else
        {
            if (def.IsGarrison) Armies.Remove(def);
            if (atk.IsDefeated)
            {
                Armies.Remove(atk);
            }
            else if (PendingClash?.AttackerOrigin is { } orig)
            {
                atk.WorldPos = orig;
                atk.SectorId = EuropeMapData.NearestCity(orig.X, orig.Z).Id;
            }
        }

        Armies.RemoveAll(a => a.IsGarrison && (a.Id == def.Id || a.Id == atk.Id));
        PendingClash = null;
        CheckCampaignVictory();
    }

    public void CheckCampaignVictory()
    {
        if (IsCampaignOver) return;
        int entCities = Provinces.Cities.Count(c => c.OwnerAlliance == Alliance.Entente);
        int cpCities = Provinces.Cities.Count(c => c.OwnerAlliance == Alliance.CentralPowers);
        int entCaptured = EnemyStartingCitiesCapturedBy(Alliance.Entente);
        int cpCaptured = EnemyStartingCitiesCapturedBy(Alliance.CentralPowers);
        int entNeed = EnemyCitiesRequiredToWin(Alliance.Entente);
        int cpNeed = EnemyCitiesRequiredToWin(Alliance.CentralPowers);
        int entArmies = Armies.Count(a => a.Owner == Alliance.Entente);
        int cpArmies = Armies.Count(a => a.Owner == Alliance.CentralPowers);

        if (entCaptured >= entNeed || (cpCities == 0 && cpArmies == 0))
        {
            IsCampaignOver = true;
            Winner = Alliance.Entente;
        }
        else if (cpCaptured >= cpNeed || (entCities == 0 && entArmies == 0))
        {
            IsCampaignOver = true;
            Winner = Alliance.CentralPowers;
        }
        else if (_state.Turn >= MaxTurns)
        {
            IsCampaignOver = true;
            float entFrac = entCaptured / (float)Math.Max(1, EnemyStartingCityCount(Alliance.Entente));
            float cpFrac = cpCaptured / (float)Math.Max(1, EnemyStartingCityCount(Alliance.CentralPowers));
            Winner = entFrac > cpFrac || (MathF.Abs(entFrac - cpFrac) < 1e-4f && entCities >= cpCities)
                ? Alliance.Entente
                : Alliance.CentralPowers;
        }
    }

    private void RetreatArmy(Army army, SectorPoint avoidPos)
    {
        var fallbackCity = EuropeMapData.Cities
            .Where(c => Provinces.GetCity(c.Id).OwnerAlliance == army.Owner)
            .OrderBy(c => new SectorPoint(c.X, c.Z).DistanceTo(avoidPos))
            .FirstOrDefault();

        if (fallbackCity is not null)
        {
            army.SectorId = fallbackCity.Id;
            army.WorldPos = new SectorPoint(fallbackCity.X, fallbackCity.Z);
            army.GarrisonedCityId = fallbackCity.Id;
        }
        else
        {
            Armies.Remove(army);
        }
    }

    public void EndTurn()
    {
        if (IsCampaignOver || PendingClash is not null) return;
        _state.AdvanceTurn();

        bool entDeficit = Economy.ProcessTurn(Alliance.Entente, _state, Provinces, Armies);
        bool cpDeficit = Economy.ProcessTurn(Alliance.CentralPowers, _state, Provinces, Armies);

        var recruits = Provinces.AdvanceTurnQueues((_, alliance) =>
            alliance == Alliance.Entente ? entDeficit : cpDeficit, Armies);

        foreach (var (cityId, unitId) in recruits)
            SpawnRecruitedUnit(cityId, unitId);

        foreach (var a in Armies)
        {
            var nearest = EuropeMapData.NearestCity(a.WorldPos.X, a.WorldPos.Z);
            bool inHostile = Provinces.GetCity(nearest.Id).OwnerAlliance != a.Owner;
            bool deficit = a.Owner == Alliance.Entente ? entDeficit : cpDeficit;
            a.RestForNewTurn(inHostile, deficit);
        }

        Ai.RunAiTurn(
            _state,
            Armies,
            cid => Provinces.GetCity(cid).OwnerAlliance ?? Alliance.Entente,
            (cid, _) => Provinces.GetCity(cid).OwnerAlliance != _state.AiAlliance,
            (army, pt) =>
            {
                var nearest = EuropeMapData.NearestCity(pt.X, pt.Z);
                string? snapped = pt.DistanceTo(new SectorPoint(nearest.X, nearest.Z)) <= CitySnapRadius
                    ? nearest.Id : null;
                return CompleteFreeRoamMove(army, pt, snapped, army.WorldPos);
            },
            (army, uid) => TryRecruit(army.Id, uid),
            army => TryReinforceArmy(army.Id),
            Provinces);

        CheckCampaignVictory();
        if (!IsCampaignOver) RespawnIfEliminated();
    }

    private void SpawnRecruitedUnit(string cityId, string unitId)
    {
        var cs = Provinces.GetCity(cityId);
        if (cs.OwnerAlliance is null) return;
        var alliance = cs.OwnerAlliance.Value;
        var cp = new SectorPoint(cs.Def.X, cs.Def.Z);

        var host = Armies.FirstOrDefault(a => a.Owner == alliance && a.Regiments.Count < 8 && a.WorldPos.DistanceTo(cp) < 5f);
        if (host is not null)
        {
            host.Regiments.Add(new Regiment(unitId));
            return;
        }

        var nation = FactionInfo.UnitNationOf(cs.OwnerFaction);
        var army = new Army($"army_{_nextArmyNum++}", $"{cs.Def.Name} Corps", alliance, nation, cityId)
        {
            Faction = cs.OwnerFaction,
        };
        army.Regiments.Add(new Regiment(unitId));
        Armies.Add(army);
    }

    private void RespawnIfEliminated()
    {
        foreach (Alliance a in Enum.GetValues<Alliance>())
        {
            if (Armies.Any(x => x.Owner == a)) continue;
            var home = Provinces.Cities.FirstOrDefault(c => c.OwnerAlliance == a);
            if (home is null) continue;
            var nation = FactionInfo.UnitNationOf(home.OwnerFaction);
            var army = new Army($"army_{_nextArmyNum++}", $"{NationInfo.DisplayName(a)} Reserve", a, nation, home.Def.Id)
            {
                Faction = home.OwnerFaction,
            };
            army.Regiments.Add(new Regiment(UnitRoster.ForNation(nation).First().Id));
            Armies.Add(army);
        }
    }
}
