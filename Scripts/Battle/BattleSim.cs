namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

/// <summary>Pure C# real-time-with-pause tactical trench battle simulation.</summary>
public sealed class BattleSim
{
    public const float FieldHalfWidth = 55f;
    public const float FieldHalfDepth = 45f;

    public BattleSetup Setup { get; }
    public BattleRulesConfig Rules { get; }
    public BattlefieldLayout Layout { get; private set; } = null!;
    public List<SquadState> Squads { get; } = new();
    private readonly Dictionary<string, SquadState> _squadsById = new();
    public List<TrenchSegment> Trenches { get; } = new();
    public List<BattleObjective> Objectives { get; } = new();
    public AetherPool Aether { get; } = new();
    public ArtillerySystem Artillery { get; }
    public List<ActiveSpellZone> ActiveSpells { get; } = new();
    public List<ReserveEntry> Reserves { get; } = new();
    public List<PendingMortarImpact> PendingMortarImpacts { get; } = new();
    public List<PendingSpellOrder> QueuedSpells { get; } = new();
    public List<DynamicCraterEntry> DynamicCraters { get; } = new();
    public AiTacticalMemory AiMemory { get; } = new();
    public SquadSlotPlanner SlotPlanner { get; } = new();
    private readonly Dictionary<(Alliance, string), float> _cooldowns = new();
    private readonly Dictionary<Alliance, float> _reserveCooldowns = new();
    private readonly List<(Alliance, string)> _spellCooldownKeyBuf = new();
    private readonly List<Alliance> _reserveCooldownKeyBuf = new();

    public float StartingAssaultMomentum { get; private set; }
    public float AssaultMomentum { get; private set; }
    public int HastyTrenchesUsed { get; private set; }
    public int HastyTrenchesRemaining => Math.Max(0, Rules.HastyTrenchMaxUses - HastyTrenchesUsed);
    public int ActiveHastyDigsCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Squads.Count; i++)
            {
                var s = Squads[i];
                if (s.IsCombatEffective && s.IsDiggingHastyTrench) count++;
            }
            return count;
        }
    }
    public int HastyTrenchesAvailableToOrder => Math.Max(0, Rules.HastyTrenchMaxUses - HastyTrenchesUsed - ActiveHastyDigsCount);
    public float TimeRemaining => Math.Max(0f, Rules.StalemateTimerSeconds - ElapsedTime);
    public string WinReason { get; private set; } = "Defenders Broken";

    private float _resumeSpeed = 1f;
    public float SpeedMultiplier { get; set; } = 1f; // 0 = paused, 1 = 1x, 2 = 2x
    public bool IsPaused
    {
        get => SpeedMultiplier <= 0f;
        set => SpeedMultiplier = value ? 0f : (_resumeSpeed > 0f ? _resumeSpeed : 1f);
    }
    public float ElapsedTime { get; private set; }
    public bool IsFinished { get; private set; }
    public Alliance? Winner { get; private set; }
    public event Action<ActiveSpellZone>? SpellCast;
    public event Action<Vec2, Vec2, SquadMortarKind>? SquadMortarFired;
    public event Action<Vec2, float, float, bool>? ImpactTelegraphed;
    public event Action<float, float, float, float>? CraterSpawned;
    public event Action<SquadState>? ReinforcementDeployed;
    public event Action<BattleObjective, float>? BreakthroughRefundTriggered;
    public event Action<TrenchSegment>? HastyTrenchConstructed;

    public const float FrontlineMortarRange = 46f;
    public const float FrontlineMortarCooldown = 8f;
    public const float ReserveMobilizationCooldown = 8f;

    /// <summary>When set, replaces the built-in single-side AI each step (sim, scaled dt). Used by playtests.</summary>
    public Action<BattleSim, float>? AiOverride { get; set; }

    public BattleSim(BattleSetup setup, bool startPaused = false)
    {
        Setup = setup;
        Rules = setup.Rules ?? new BattleRulesConfig();
        if (startPaused) SpeedMultiplier = 0f;
        Artillery = new ArtillerySystem(setup.AttackerMunitions, setup.DefenderMunitions, setup.AttackerAlliance, setup.DefenderAlliance);
        if (setup.AttackerAetherBonus > 0f) Aether.Add(setup.AttackerAlliance, setup.AttackerAetherBonus);
        if (setup.DefenderAetherBonus > 0f) Aether.Add(setup.DefenderAlliance, setup.DefenderAetherBonus);
        BuildLayout();
        SpawnSide(setup.AttackerAlliance, setup.AttackerRegiments, setup.AttackerFatigue, isDefender: false);
        SpawnSide(setup.DefenderAlliance, setup.DefenderRegiments, setup.DefenderFatigue, isDefender: true);
        SeedReserves(setup.AttackerAlliance, setup.AttackerRegiments, setup.AttackerReserves);
        SeedReserves(setup.DefenderAlliance, setup.DefenderRegiments, setup.DefenderReserves);
        InitializeAssaultMomentum(setup.AttackerRegiments);
        Artillery.SyncBatteryStatusTags(this);
        UpdateCoverStates();
    }

    private void InitializeAssaultMomentum(IReadOnlyList<BattleRegimentSpec> attackerSpecs)
    {
        float totalWeight = 0f;
        foreach (var spec in attackerSpecs)
        {
            var def = UnitRoster.Get(spec.UnitId);
            float ratio = Math.Clamp((float)spec.ModelCount / Math.Max(1, def.ModelCount), 0.1f, 1f);
            totalWeight += ratio * Rules.MomentumPerRegiment;
        }
        StartingAssaultMomentum = Math.Max(Rules.MinStartingMomentum, totalWeight);
        AssaultMomentum = StartingAssaultMomentum;
    }

    /// <summary>Unified casualty hook: updates Aether gain, morale shock, and attacker Assault Momentum drain.</summary>
    public void OnModelsLost(SquadState squad, int modelsLost)
    {
        if (modelsLost <= 0) return;
        Aether.OnModelsLost(squad.Side, modelsLost, squad.Def.Has(UnitTrait.MassConscription));
        ApplyCasualtyMoraleShock(squad, modelsLost);
        if (squad.Side == Setup.AttackerAlliance)
        {
            float drain = ((float)modelsLost / Math.Max(1, squad.Def.ModelCount))
                * Rules.MomentumPerRegiment
                * Rules.CasualtyDrainMultiplier;
            AssaultMomentum = Math.Max(0f, AssaultMomentum - drain);
        }
    }

    public void RegisterDynamicCrater(float x, float z, float radius, float depth)
    {
        if (DynamicCraters.Count >= TerrainField.MaxDynamicCraters)
            DynamicCraters.RemoveAt(0);
        DynamicCraters.Add(new DynamicCraterEntry(x, z, radius, depth));
        CraterSpawned?.Invoke(x, z, radius, depth);
    }

    public bool IsInAnyCrater(float x, float z)
    {
        if (TerrainField.IsInCrater(x, z)) return true;
        for (int i = 0; i < DynamicCraters.Count; i++)
        {
            var c = DynamicCraters[i];
            float dx = x - c.X, dz = z - c.Z;
            if (dx * dx + dz * dz <= c.Radius * c.Radius) return true;
        }
        return false;
    }

    public CoverState EvaluateCoverFor(SquadState sq)
    {
        if (sq.IsDiggingHastyTrench) return CoverState.Open;
        if (sq.HasGarrisonOrder && sq.Position.DistanceTo(sq.TargetPos) <= 2.2f)
        {
            for (int i = 0; i < Trenches.Count; i++)
            {
                var tr = Trenches[i];
                if (tr.Id == sq.GarrisonTrenchId && !tr.IsDestroyed)
                    return tr.IsHasty ? CoverState.HastyTrench : CoverState.Trench;
            }
        }
        if (IsInAnyCrater(sq.Position.X, sq.Position.Z)) return CoverState.Crater;
        return CoverState.Open;
    }

    public static CoverState EvaluateCover(SquadState sq)
    {
        if (sq.IsDiggingHastyTrench) return CoverState.Open;
        if (sq.HasGarrisonOrder && sq.Position.DistanceTo(sq.TargetPos) <= 2.2f) return CoverState.Trench;
        if (TerrainField.IsInCrater(sq.Position.X, sq.Position.Z)) return CoverState.Crater;
        return CoverState.Open;
    }

    public static (float DamageMult, float SuppressionMult) ArtilleryCoverMultipliers(CoverState cover, bool directHit = false, BattleRulesConfig? rules = null) =>
        cover switch
        {
            CoverState.Trench => directHit ? (0.45f, 0.60f) : (0.30f, 0.50f), // -70% dmg, -50% sup (direct still reduced)
            CoverState.HastyTrench => directHit
                ? (0.95f, 0.95f)
                : (rules?.HastyTrenchArtilleryDamageMult ?? 0.80f, rules?.HastyTrenchArtillerySuppressionMult ?? 0.85f),
            CoverState.Crater => (0.50f, 0.65f), // -50% dmg, -35% sup
            _ => (1.0f, 1.0f),
        };

    private void UpdateCoverStates()
    {
        foreach (var sq in Squads)
            sq.CurrentCover = EvaluateCoverFor(sq);
    }

    public void ApplyCasualtyMoraleShock(SquadState sq, int modelsLost)
    {
        if (modelsLost <= 0 || sq.Def.IsUnbreakable || sq.IsRouted) return;
        float mult = sq.Def.Has(UnitTrait.FierceResolve) ? 0.65f : 1f;
        sq.Morale = Math.Max(0f, sq.Morale - modelsLost * 2.5f * mult);
        if (sq.Morale <= 0f)
        {
            sq.IsRouted = true;
            AiMemory.GetPlan(sq.Side).HasAnyUrgent = true;
            SlotPlanner.Release(sq.Id);
            CancelDigHastyTrench(sq);
            LeaveTrench(sq);
        }
    }

    private void SeedReserves(Alliance side, IReadOnlyList<BattleRegimentSpec> specs, IReadOnlyList<BattleRegimentSpec>? explicitReserves)
    {
        if (explicitReserves is not null)
        {
            for (int i = 0; i < explicitReserves.Count; i++)
                Reserves.Add(new ReserveEntry($"res_{side}_{i}", side, explicitReserves[i].UnitId, explicitReserves[i].ModelCount));
            return;
        }

        // Default Fixed-Army model: do not synthesize phantom reserves unlinked to campaign armies.
        if (!Rules.AllowSyntheticReserves)
            return;

        var nonArtillery = specs
            .Select(s => (Spec: s, Def: UnitRoster.Get(s.UnitId)))
            .Where(x => !x.Def.Has(UnitTrait.Artillery))
            .ToList();

        if (nonArtillery.Count == 0)
        {
            var fallbackNation = NationInfo.NationsOf(side).First();
            var fallbackUnit = UnitRoster.ForNation(fallbackNation).First(u => !u.Has(UnitTrait.Artillery));
            nonArtillery.Add((new BattleRegimentSpec(fallbackUnit.Id, fallbackUnit.ModelCount), fallbackUnit));
        }

        int reserveCount = Math.Clamp(nonArtillery.Count, 2, 4);
        for (int i = 0; i < reserveCount; i++)
        {
            var pick = nonArtillery[i % nonArtillery.Count];
            Reserves.Add(new ReserveEntry($"res_{side}_{i}", side, pick.Spec.UnitId, pick.Def.ModelCount));
        }
    }

    public float GetReserveCooldown(Alliance side) =>
        _reserveCooldowns.TryGetValue(side, out float cd) ? Math.Max(0f, cd) : 0f;

    public SquadState? TryDeployReserve(Alliance side, string reserveId, Vec2? rallyPos = null)
    {
        if (IsFinished) return null;
        if (GetReserveCooldown(side) > 0f) return null;

        var entry = Reserves.FirstOrDefault(r => r.Id == reserveId && r.Side == side && !r.Deployed);
        if (entry is null) return null;

        entry.Deployed = true;
        _reserveCooldowns[side] = ReserveMobilizationCooldown;

        int deployedIdx = Reserves.Count(r => r.Side == side && r.Deployed) - 1;
        float spawnX = Math.Clamp(((deployedIdx % 4) - 1.5f) * 14f, -34f, 34f);
        float spawnZ = side == Alliance.Entente ? -42f : 42f;
        Vec2 spawnPos = new(spawnX, spawnZ);
        Vec2 facing = side == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);

        var def = UnitRoster.Get(entry.UnitId);
        var sq = new SquadState($"res_sq_{side}_{deployedIdx}_{Squads.Count}", -1, side, def, entry.ModelCount, spawnPos, facing);
        Vec2 dest = rallyPos ?? new Vec2(spawnX, side == Alliance.Entente ? -28f : 28f);
        sq.Order = OrderKind.Move;
        sq.TargetPos = ClampToField(dest);
        sq.CurrentCover = EvaluateCover(sq);

        AddSquad(sq);
        ReinforcementDeployed?.Invoke(sq);
        return sq;
    }

    public void SetSpeed(float speed)
    {
        if (speed > 0f) _resumeSpeed = speed;
        SpeedMultiplier = speed;
    }

    private void BuildLayout()
    {
        Layout = BattlefieldLayout.Generate(
            Setup.BattleSeed,
            Setup.SectorId,
            Setup.TerrainType,
            Setup.DefenderFortLevel + (Setup.DefenderEntrenched ? 1 : 0),
            Setup.DefenderAlliance);
        TerrainField.ApplyLayout(Layout);

        int idx = 0;
        foreach (var g in Layout.Garrisons)
            Trenches.Add(new TrenchSegment(g.Id, g.Side, g.Center, g.HalfWidth));

        // Campaign fort/entrenchment continuity: add forward reinforced redoubts for defender
        int effectiveFort = Setup.DefenderFortLevel + (Setup.DefenderEntrenched ? 1 : 0);
        if (effectiveFort > 0)
        {
            float defZ = Setup.DefenderAlliance == Alliance.Entente ? -10f : 10f;
            float[] fortX = effectiveFort >= 2 ? new[] { -12f, 12f } : new[] { 0f };
            foreach (float fx in fortX)
                Trenches.Add(new TrenchSegment($"tr_fort_{idx++}", Setup.DefenderAlliance, new Vec2(fx, defZ), 7.5f));
        }

        // Campaign terrain continuity: add battle-specific craters/cover zones
        if (Setup.TerrainType is "hills" or "mountain")
        {
            DynamicCraters.Add(new DynamicCraterEntry(-12f, -4f, 4.2f, 0.35f));
            DynamicCraters.Add(new DynamicCraterEntry(14f, 5f, 4.0f, 0.35f));
        }
        else if (Setup.TerrainType == "forest")
        {
            DynamicCraters.Add(new DynamicCraterEntry(-8f, 3f, 5.0f, 0.2f));
            DynamicCraters.Add(new DynamicCraterEntry(8f, -3f, 5.0f, 0.2f));
        }

        foreach (var o in Layout.Objectives)
            Objectives.Add(new BattleObjective(o.Id, o.Name, o.Position, o.Kind, Setup.DefenderAlliance));
    }

    private void SpawnSide(Alliance side, IReadOnlyList<BattleRegimentSpec> specs, BattleFatigueTier fatigue = BattleFatigueTier.Fresh, bool isDefender = false)
    {
        float sideSign = side == Alliance.Entente ? -1f : 1f;
        Vec2 facing = side == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);
        int count = specs.Count;

        float moralePenalty = fatigue switch
        {
            BattleFatigueTier.Winded => 12f,
            BattleFatigueTier.Exhausted => 25f,
            _ => 0f,
        };

        if (isDefender)
        {
            // Order defender trenches: front sector trenches first (West, Center, East), then rear/Command/fort trenches.
            var frontObjs = Objectives.Where(o => o.Kind == ObjectiveKind.FrontSector).ToList();
            var cmdObj = Objectives.FirstOrDefault(o => o.Kind == ObjectiveKind.CommandTrench);
            var sideTrenches = Trenches.Where(t => t.Side == side && !t.IsDestroyed).ToList();
            var orderedTrenches = new List<TrenchSegment>();
            foreach (var obj in frontObjs)
            {
                var nearest = sideTrenches
                    .Where(t => !orderedTrenches.Contains(t))
                    .OrderBy(t => t.Center.DistanceTo(obj.Position))
                    .FirstOrDefault();
                if (nearest is not null) orderedTrenches.Add(nearest);
            }
            if (cmdObj is not null)
            {
                var cmdTrench = sideTrenches
                    .Where(t => !orderedTrenches.Contains(t))
                    .OrderBy(t => t.Center.DistanceTo(cmdObj.Position))
                    .FirstOrDefault();
                if (cmdTrench is not null) orderedTrenches.Add(cmdTrench);
            }
            foreach (var t in sideTrenches)
            {
                if (!orderedTrenches.Contains(t)) orderedTrenches.Add(t);
            }

            int trenchIdx = 0;
            int supportIdx = 0;
            int artIdx = 0;
            float rearBaseZ = sideSign * 36f;
            float supportBaseZ = sideSign * 22f;

            for (int i = 0; i < count; i++)
            {
                var spec = specs[i];
                var def = UnitRoster.Get(spec.UnitId);
                bool canGarrison = !def.Has(UnitTrait.Artillery) && !def.Has(UnitTrait.Armored) && !def.Has(UnitTrait.ColossusTerror);
                SquadState sq;
                if (canGarrison && trenchIdx < orderedTrenches.Count)
                {
                    var tr = orderedTrenches[trenchIdx++];
                    sq = new SquadState($"{side}_{i}", i, side, def, spec.ModelCount, tr.Center, facing)
                    {
                        Order = OrderKind.Garrison,
                        GarrisonTrenchId = tr.Id,
                        IsGarrisoned = true,
                        TargetPos = tr.Center,
                        CurrentCover = CoverState.Trench,
                    };
                    tr.OccupantSquadId = sq.Id;
                }
                else if (def.Has(UnitTrait.Artillery))
                {
                    float x = (artIdx++ - 0.5f) * 14f;
                    sq = new SquadState($"{side}_{i}", i, side, def, spec.ModelCount, ClampToField(new Vec2(x, rearBaseZ)), facing);
                }
                else
                {
                    float x = (supportIdx++ - 0.5f) * 14f;
                    sq = new SquadState($"{side}_{i}", i, side, def, spec.ModelCount, ClampToField(new Vec2(x, supportBaseZ)), facing);
                }
                if (!def.IsUnbreakable && moralePenalty > 0f)
                    sq.Morale = Math.Max(20f, sq.Morale - moralePenalty);
                AddSquad(sq);
            }
            return;
        }

        // Attacker staging deployment across No Man's Land
        float baseZ = sideSign * 26f;
        for (int i = 0; i < count; i++)
        {
            var spec = specs[i];
            var def = UnitRoster.Get(spec.UnitId);
            float spread = (i - (count - 1) * 0.5f) * 12f;
            float z = baseZ + (def.Has(UnitTrait.Artillery) ? sideSign * 10f : 0f);
            var sq = new SquadState($"{side}_{i}", i, side, def, spec.ModelCount, ClampToField(new Vec2(spread, z)), facing);
            if (!def.IsUnbreakable && moralePenalty > 0f)
                sq.Morale = Math.Max(20f, sq.Morale - moralePenalty);
            AddSquad(sq);
        }
    }

    private void AddSquad(SquadState sq)
    {
        Squads.Add(sq);
        _squadsById[sq.Id] = sq;
    }

    public SquadState? GetSquad(string id) => _squadsById.TryGetValue(id, out var sq) ? sq : null;

    public void IssueMove(string squadId, Vec2 pos, Vec2? facing = null, bool keepSlotReservation = false)
    {
        var s = GetSquad(squadId);
        if (s is null || !s.IsCombatEffective) return;
        if (!keepSlotReservation) SlotPlanner.Release(s.Id);
        CancelDigHastyTrench(s);
        LeaveTrench(s);
        s.Order = OrderKind.Move;
        s.TargetSquadId = null;
        s.TargetPos = ClampToField(pos);
        PlanSquadPath(s);
        s.HoldFacing = facing?.Normalized();
        if (facing is not null) s.Facing = facing.Value.Normalized();
    }

    public void IssueAttack(string squadId, string targetId)
    {
        var s = GetSquad(squadId);
        var t = GetSquad(targetId);
        if (s is null || t is null || !s.IsCombatEffective || s.Side == t.Side) return;
        SlotPlanner.Release(s.Id);
        CancelDigHastyTrench(s);
        // Keep garrisoned ranged squads in cover if target is already within firing range
        bool keepCover = s.IsInTrench && s.Def.HasRanged && s.Position.DistanceTo(t.Position) <= s.Def.Range;
        if (!keepCover)
        {
            LeaveTrench(s);
            s.Order = OrderKind.Attack;
            s.Waypoints.Clear();
            s.WaypointIndex = 0;
            s.March.ClearRoute();
        }
        s.TargetSquadId = targetId;
    }

    public void IssueGarrison(string squadId, string trenchId)
    {
        var s = GetSquad(squadId);
        var tr = Trenches.FirstOrDefault(x => x.Id == trenchId);
        if (s is null || tr is null || tr.IsDestroyed || !s.IsCombatEffective) return;
        if (tr.OccupantSquadId is not null && tr.OccupantSquadId != s.Id) return;
        SlotPlanner.Release(s.Id);
        CancelDigHastyTrench(s);
        LeaveTrench(s);
        s.Order = OrderKind.Garrison;
        s.GarrisonTrenchId = trenchId;
        s.TargetPos = tr.Center;
        s.IsGarrisoned = s.Position.DistanceTo(tr.Center) <= 1.2f;
        tr.OccupantSquadId = s.Id;
        if (!s.IsGarrisoned) PlanSquadPath(s);
        else { s.Waypoints.Clear(); s.WaypointIndex = 0; }
        s.CurrentCover = EvaluateCoverFor(s);
    }

    public void IssueGarrisonGroup(IEnumerable<string> squadIds, TrenchSegment primaryTrench)
    {
        var ids = squadIds.ToList();
        if (ids.Count == 0) return;

        var available = Trenches
            .Where(t => !t.IsDestroyed && t.Side == primaryTrench.Side && (t.OccupantSquadId is null || ids.Contains(t.OccupantSquadId)))
            .OrderBy(t => t.Center.DistanceTo(primaryTrench.Center))
            .ToList();

        int idx = 0;
        foreach (var id in ids)
        {
            if (idx < available.Count)
                IssueGarrison(id, available[idx++].Id);
            else
            {
                var sq = GetSquad(id);
                if (sq is null) continue;
                var facing = primaryTrench.Side == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);
                var spot = SlotPlanner.ReserveSpot(id, primaryTrench.Center, facing, sq.FootprintHalfWidth, sq.FootprintHalfDepth, this, $"garrison_{primaryTrench.Id}");
                IssueMove(id, spot, keepSlotReservation: true);
            }
        }
    }

    public void IssueAssault(string squadId, Vec2 targetPos, bool keepSlotReservation = false)
    {
        var s = GetSquad(squadId);
        if (s is null || !s.IsCombatEffective) return;
        if (!keepSlotReservation) SlotPlanner.Release(s.Id);
        CancelDigHastyTrench(s);
        LeaveTrench(s);
        s.Stance = UnitStance.Charge;
        s.Order = OrderKind.Assault;
        s.TargetSquadId = null;
        s.TargetPos = ClampToField(targetPos);
        PlanSquadPath(s);
        var dir = s.TargetPos - s.Position;
        if (dir.Length > 0.1f) s.Facing = dir.Normalized();
    }

    public void IssueStance(string squadId, UnitStance stance)
    {
        var s = GetSquad(squadId);
        if (s is null || !s.IsCombatEffective) return;
        s.Stance = stance;
        if (stance == UnitStance.FallBack)
        {
            SlotPlanner.Release(s.Id);
            CancelDigHastyTrench(s);
            LeaveTrench(s);
            s.Order = OrderKind.Move;
            s.TargetSquadId = null;
            s.TargetPos = new Vec2(s.Position.X, s.Side == Alliance.Entente ? -FieldHalfDepth + 6f : FieldHalfDepth - 6f);
            PlanSquadPath(s);
        }
    }

    private void PlanSquadPath(SquadState s)
    {
        BattlePathfinder.PlanPath(s.Position, s.TargetPos, s, Layout, s.Waypoints, s.March.Passages);
        s.WaypointIndex = 0;
        s.March.StartRoute();
    }

    public bool TryResolveHastyTrenchSpot(Vec2 requested, out Vec2 resolved, out string reason)
    {
        float x = Math.Clamp(requested.X, -40f, 40f);
        float zMin = Setup.AttackerAlliance == Alliance.Entente ? -13.5f : -8.5f;
        float zMax = Setup.AttackerAlliance == Alliance.Entente ? 8.5f : 13.5f;
        if (requested.Z < zMin || requested.Z > zMax)
        {
            resolved = new Vec2(x, Math.Clamp(requested.Z, zMin, zMax));
            reason = "Must dig in No Man's Land";
            return false;
        }

        Vec2 candidate = new(x, requested.Z);
        var crater = TerrainField.FindNearestCrater(candidate.X, candidate.Z, 3.5f);
        if (crater is { } c && c.Z >= zMin && c.Z <= zMax)
            candidate = new Vec2(Math.Clamp(c.X, -40f, 40f), c.Z);

        if (Layout.IsInWire(candidate.X, candidate.Z, 2.2f))
        {
            resolved = candidate;
            reason = "Blocked by barbed wire";
            return false;
        }
        foreach (var pb in Layout.Pillboxes)
        {
            if (candidate.DistanceTo(new Vec2(pb.X, pb.Z)) < 4.5f)
            {
                resolved = candidate;
                reason = "Too close to pillbox";
                return false;
            }
        }
        foreach (var tr in Trenches)
        {
            if (tr.IsDestroyed) continue;
            if (candidate.DistanceTo(tr.Center) < 6.5f)
            {
                resolved = candidate;
                reason = "Too close to existing trench";
                return false;
            }
        }
        foreach (var sq in Squads)
        {
            if (!sq.IsCombatEffective || !sq.IsDiggingHastyTrench) continue;
            if (candidate.DistanceTo(sq.DigTargetPos) < 6.5f)
            {
                resolved = candidate;
                reason = "Another squad is digging nearby";
                return false;
            }
        }
        foreach (var obj in Objectives)
        {
            if (candidate.DistanceTo(obj.Position) < 5.5f)
            {
                resolved = candidate;
                reason = "Too close to capture objective";
                return false;
            }
        }

        resolved = candidate;
        reason = "";
        return true;
    }

    public bool TryOrderDigHastyTrench(string squadId, Vec2 requestedPos, out string reason)
    {
        if (IsFinished) { reason = "Battle is finished"; return false; }
        var sq = GetSquad(squadId);
        if (sq is null || !sq.IsCombatEffective) { reason = "Squad unavailable"; return false; }
        if (sq.Side != Setup.AttackerAlliance) { reason = "Only attackers can dig hasty trenches"; return false; }
        if (!sq.CanDigHastyTrench) { reason = "Unit cannot dig trenches"; return false; }
        if (sq.IsDiggingHastyTrench) { reason = "Already digging"; return false; }
        if (HastyTrenchesAvailableToOrder <= 0) { reason = "No hasty trench charges left"; return false; }
        if (!TryResolveHastyTrenchSpot(requestedPos, out var spot, out reason)) return false;

        SlotPlanner.Release(sq.Id);
        LeaveTrench(sq);
        sq.IsDiggingHastyTrench = true;
        sq.DigTargetPos = spot;
        sq.DigElapsed = 0f;
        sq.DigDuration = Math.Max(1f, Rules.HastyTrenchDigSeconds);
        sq.Order = OrderKind.Move;
        sq.TargetPos = spot;
        PlanSquadPath(sq);
        sq.TargetSquadId = null;
        sq.Stance = UnitStance.Standard;
        sq.CurrentCover = EvaluateCoverFor(sq);
        return true;
    }

    public void CancelDigHastyTrench(SquadState sq)
    {
        if (!sq.IsDiggingHastyTrench) return;
        sq.IsDiggingHastyTrench = false;
        sq.DigElapsed = 0f;
        sq.DigDuration = 0f;
    }

    private void UpdateHastyDigging(float dt)
    {
        foreach (var sq in Squads)
        {
            if (!sq.IsDiggingHastyTrench) continue;
            if (!sq.IsCombatEffective)
            {
                CancelDigHastyTrench(sq);
                continue;
            }
            if (sq.Position.DistanceTo(sq.DigTargetPos) > 1.6f) continue;

            sq.Order = OrderKind.Hold;
            sq.TargetPos = sq.DigTargetPos;
            sq.Velocity = default;
            sq.CurrentSpeed = 0f;
            sq.DigElapsed += dt;
            if (sq.DigElapsed >= sq.DigDuration)
            {
                Vec2 digPos = sq.DigTargetPos;
                sq.IsDiggingHastyTrench = false;
                sq.DigElapsed = 0f;
                sq.DigDuration = 0f;
                HastyTrenchesUsed++;

                var tr = new TrenchSegment($"tr_hasty_{HastyTrenchesUsed}", Setup.AttackerAlliance, digPos, halfWidth: 4.5f, isHasty: true)
                {
                    OccupantSquadId = sq.Id,
                };
                Trenches.Add(tr);
                sq.GarrisonTrenchId = tr.Id;
                sq.IsGarrisoned = true;
                sq.Order = OrderKind.Garrison;
                sq.TargetPos = tr.Center;
                sq.Position = tr.Center;
                sq.Waypoints.Clear();
                sq.WaypointIndex = 0;
                sq.Facing = Setup.AttackerAlliance == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);
                sq.CurrentCover = CoverState.HastyTrench;
                HastyTrenchConstructed?.Invoke(tr);
            }
        }
    }

    public void DestroyTrench(string? trenchId)
    {
        if (trenchId is null) return;
        var tr = Trenches.FirstOrDefault(x => x.Id == trenchId);
        if (tr is null || tr.IsDestroyed) return;
        tr.IsDestroyed = true;
        AiMemory.GetPlan(tr.Side).HasAnyUrgent = true;
        if (tr.OccupantSquadId is not null)
        {
            var occ = GetSquad(tr.OccupantSquadId);
            if (occ is not null && occ.GarrisonTrenchId == trenchId)
            {
                occ.GarrisonTrenchId = null;
                occ.IsGarrisoned = false;
                if (occ.Order == OrderKind.Garrison) occ.Order = OrderKind.Hold;
                occ.CurrentCover = EvaluateCoverFor(occ);
            }
            tr.OccupantSquadId = null;
        }
    }

    private void LeaveTrench(SquadState s)
    {
        if (s.GarrisonTrenchId is null) return;
        var tr = Trenches.FirstOrDefault(x => x.Id == s.GarrisonTrenchId);
        if (tr is not null && tr.OccupantSquadId == s.Id) tr.OccupantSquadId = null;
        s.GarrisonTrenchId = null;
        s.IsGarrisoned = false;
        s.CurrentCover = EvaluateCoverFor(s);
    }

    public bool TryOrderSquadMortar(string squadId, SquadMortarKind kind, Vec2 targetPos)
    {
        if (IsFinished || kind == SquadMortarKind.None) return false;
        var sq = GetSquad(squadId);
        if (sq is null || !sq.IsCombatEffective || !sq.HasFrontlineMortar) return false;
        if (sq.MortarCooldown > 0f) return false;
        int ammo = kind == SquadMortarKind.HighExplosive ? sq.HeMortarAmmo : sq.SmokeMortarAmmo;
        if (ammo <= 0) return false;

        var clamped = ClampToField(targetPos);
        if (sq.Position.DistanceTo(clamped) > FrontlineMortarRange) return false;

        if (IsPaused)
        {
            sq.PendingMortar = new QueuedMortarOrder(kind, clamped);
            return true;
        }

        ExecuteSquadMortar(sq, kind, clamped);
        return true;
    }

    private void ExecuteSquadMortar(SquadState sq, SquadMortarKind kind, Vec2 target)
    {
        if (kind == SquadMortarKind.HighExplosive)
        {
            if (sq.HeMortarAmmo <= 0) return;
            sq.HeMortarAmmo--;
            sq.MortarCooldown = FrontlineMortarCooldown;
            const float radius = 5.2f;
            const float flightTime = 1.15f;
            PendingMortarImpacts.Add(new PendingMortarImpact(target, kind, flightTime, radius));
            ImpactTelegraphed?.Invoke(target, radius, flightTime, false);
        }
        else if (kind == SquadMortarKind.Smoke)
        {
            if (sq.SmokeMortarAmmo <= 0) return;
            sq.SmokeMortarAmmo--;
            sq.MortarCooldown = FrontlineMortarCooldown;
            Artillery.SpawnSmokeCloud(target, 9.5f, 18f, sq.Side);
        }

        SquadMortarFired?.Invoke(sq.Position, target, kind);
    }

    private void StepPendingMortars(float dt)
    {
        for (int i = PendingMortarImpacts.Count - 1; i >= 0; i--)
        {
            var m = PendingMortarImpacts[i];
            var next = m with { Remaining = m.Remaining - dt };
            if (next.Remaining <= 0f)
            {
                PendingMortarImpacts.RemoveAt(i);
                RegisterDynamicCrater(m.TargetPos.X, m.TargetPos.Z, 1.85f, 0.30f);
                foreach (var enemy in Squads)
                {
                    if (!enemy.IsAlive) continue;
                    float d = enemy.Position.DistanceTo(m.TargetPos);
                    if (d > m.Radius) continue;
                    float falloff = 1f - 0.55f * (d / m.Radius);
                    var cover = EvaluateCoverFor(enemy);
                    bool directHit = d < m.Radius * 0.25f;
                    var (dmgMult, supMult) = ArtilleryCoverMultipliers(cover, directHit, Rules);
                    int lost = enemy.ApplyDamage(125f * falloff * dmgMult);
                    OnModelsLost(enemy, lost);
                    if (enemy.HexSurgeTimer <= 0f)
                        enemy.Suppression = Math.Min(100f, enemy.Suppression + 45f * falloff * supMult);
                    if (cover == CoverState.HastyTrench && directHit && enemy.IsInTrench)
                        DestroyTrench(enemy.GarrisonTrenchId);
                }
            }
            else
            {
                PendingMortarImpacts[i] = next;
            }
        }
    }

    public float SpellCooldown(Alliance side, string spellId) =>
        _cooldowns.TryGetValue((side, spellId), out var cd) ? Math.Max(0f, cd) : 0f;

    public bool TryCastSpell(Alliance side, string spellId, Vec2 center)
    {
        if (IsFinished) return false;
        var spell = SpellBook.Get(spellId);
        if (spell.Alliance != side || SpellCooldown(side, spellId) > 0f) return false;
        if (Aether.Get(side) < spell.AetherCost) return false;

        if (IsPaused)
        {
            QueuedSpells.RemoveAll(q => q.Side == side && q.SpellId == spellId);
            QueuedSpells.Add(new PendingSpellOrder(side, spellId, ClampToField(center)));
            return true;
        }

        if (!Aether.TrySpend(side, spell.AetherCost)) return false;

        _cooldowns[(side, spellId)] = spell.Cooldown;
        var zone = new ActiveSpellZone(spellId, side, ClampToField(center), spell.Radius, spell.Duration);
        ActiveSpells.Add(zone);
        ApplyInstantSpell(zone);
        SpellCast?.Invoke(zone);
        return true;
    }

    private void ApplyInstantSpell(ActiveSpellZone zone)
    {
        foreach (var sq in Squads.Where(s => s.Position.DistanceTo(zone.Center) <= zone.Radius))
        {
            bool ally = sq.Side == zone.Caster;
            switch (zone.SpellId)
            {
                case "fr_aegis_sigil" when ally && sq.IsAlive:
                    sq.AegisTimer = Math.Max(sq.AegisTimer, zone.Remaining);
                    break;
                case "fr_solar_flare" when !ally && sq.IsCombatEffective:
                    if (sq.HexSurgeTimer <= 0f)
                        sq.Suppression = Math.Min(100f, sq.Suppression + 55f);
                    sq.BlindedTimer = Math.Max(sq.BlindedTimer, zone.Remaining);
                    sq.ConcealedTimer = 0f;
                    break;
                case "gb_spectral_mist" when ally && sq.IsAlive:
                    sq.ConcealedTimer = Math.Max(sq.ConcealedTimer, zone.Remaining);
                    break;
                case "gb_arc_tempest" when !ally && sq.IsAlive:
                    int lost = sq.ApplyDamage(240f);
                    OnModelsLost(sq, lost);
                    if (sq.HexSurgeTimer <= 0f)
                        sq.Suppression = Math.Min(100f, sq.Suppression + 30f);
                    break;
                case "de_viridian_barrage" when !ally && sq.IsAlive:
                    int vLost = sq.ApplyDamage(160f);
                    OnModelsLost(sq, vLost);
                    sq.CorrodedTimer = Math.Max(sq.CorrodedTimer, zone.Remaining);
                    break;
                case "de_iron_hex_surge" when ally && sq.IsAlive:
                    sq.HexSurgeTimer = Math.Max(sq.HexSurgeTimer, zone.Remaining);
                    sq.Suppression = 0f;
                    break;
                case "ah_raise_muddead" when ally && sq.IsAlive:
                    sq.HealModels(sq.Def.Has(UnitTrait.DreadUndying)
                        ? Math.Max(4, sq.Def.ModelCount / 2)
                        : Math.Max(2, sq.Def.ModelCount / 4));
                    break;
                case "ah_dread_toll" when !ally && sq.IsCombatEffective && !sq.Def.IsUnbreakable:
                    float drainMult = sq.Def.Has(UnitTrait.FierceResolve) ? 0.65f : 1f;
                    sq.Morale = Math.Max(0f, sq.Morale - 32f * drainMult);
                    if (sq.Morale <= 0f) { sq.IsRouted = true; LeaveTrench(sq); }
                    break;
            }
        }
    }

    public void Step(float rawDelta)
    {
        if (IsFinished || SpeedMultiplier <= 0f) return;
        float dt = Math.Min(rawDelta, 0.05f) * SpeedMultiplier;
        StepInternal(dt);
    }

    /// <summary>
    /// Advances the simulation by an exact unscaled fixed tick (no SpeedMultiplier applied).
    /// Callers run multiple fixed ticks per frame for faster battle speeds.
    /// </summary>
    public void StepFixed(float fixedDt)
    {
        if (IsFinished || fixedDt <= 0f) return;
        StepInternal(fixedDt);
    }

    private void StepInternal(float dt)
    {
        for (int i = 0; i < Squads.Count; i++)
        {
            var sq = Squads[i];
            sq.PrevPosition = sq.Position;
            sq.PrevFacing = sq.Facing;
        }

        ElapsedTime += dt;

        if (_reserveCooldowns.Count > 0)
        {
            _reserveCooldownKeyBuf.Clear();
            foreach (var k in _reserveCooldowns.Keys) _reserveCooldownKeyBuf.Add(k);
            for (int i = 0; i < _reserveCooldownKeyBuf.Count; i++)
            {
                var k = _reserveCooldownKeyBuf[i];
                _reserveCooldowns[k] = Math.Max(0f, _reserveCooldowns[k] - dt);
            }
        }

        if (QueuedSpells.Count > 0)
        {
            var queued = QueuedSpells.ToList();
            QueuedSpells.Clear();
            foreach (var q in queued) TryCastSpell(q.Side, q.SpellId, q.Center);
        }

        Aether.Tick(dt);
        Artillery.Step(this, dt);
        StepPendingMortars(dt);
        UpdateSpellsAndTimers(dt);
        foreach (var sq in Squads)
        {
            if (sq.MortarCooldown > 0f) sq.MortarCooldown = Math.Max(0f, sq.MortarCooldown - dt);
            if (sq.PendingMortar is { } pm && sq.IsCombatEffective && sq.MortarCooldown <= 0f)
            {
                sq.PendingMortar = null;
                ExecuteSquadMortar(sq, pm.Kind, pm.TargetPos);
            }
        }
        if (AiOverride is not null)
            AiOverride(this, dt); // playtests: both sides commanded externally
        else
        {
            var aiSide = NationInfo.Opponent(Setup.PlayerSide);
            BattleAi.Update(this, aiSide);
        }
        UpdateMovement(dt);
        foreach (var sq in Squads)
            if (sq.IsAlive) UpdateFormation(sq, dt);
        UpdateHastyDigging(dt);
        UpdateCoverStates();
        UpdateCombat(dt);
        UpdateMoraleAndSuppression(dt);
        UpdateObjectives(dt);
        CheckVictory();
    }

    private void UpdateSpellsAndTimers(float dt)
    {
        if (_cooldowns.Count > 0)
        {
            _spellCooldownKeyBuf.Clear();
            foreach (var k in _cooldowns.Keys) _spellCooldownKeyBuf.Add(k);
            for (int i = 0; i < _spellCooldownKeyBuf.Count; i++)
            {
                var k = _spellCooldownKeyBuf[i];
                _cooldowns[k] = Math.Max(0f, _cooldowns[k] - dt);
            }
        }

        foreach (var s in Squads)
        {
            s.AegisTimer = Math.Max(0f, s.AegisTimer - dt);
            s.ConcealedTimer = Math.Max(0f, s.ConcealedTimer - dt);
            s.HexSurgeTimer = Math.Max(0f, s.HexSurgeTimer - dt);
            s.CorrodedTimer = Math.Max(0f, s.CorrodedTimer - dt);
            s.BlindedTimer = Math.Max(0f, s.BlindedTimer - dt);
        }

        for (int i = ActiveSpells.Count - 1; i >= 0; i--)
        {
            var z = ActiveSpells[i];
            z.Remaining -= dt;
            float rSq = z.Radius * z.Radius;
            for (int j = 0; j < Squads.Count; j++)
            {
                var sq = Squads[j];
                if (!sq.IsAlive) continue;
                float dx = sq.Position.X - z.Center.X;
                float dz = sq.Position.Z - z.Center.Z;
                if (dx * dx + dz * dz > rSq) continue;
                bool ally = sq.Side == z.Caster;
                switch (z.SpellId)
                {
                    case "de_viridian_barrage" when !ally:
                        int lost = sq.ApplyDamage(28f * dt);
                        OnModelsLost(sq, lost);
                        sq.CorrodedTimer = Math.Max(sq.CorrodedTimer, 2f);
                        break;
                    case "fr_aegis_sigil" when ally:
                        sq.AegisTimer = Math.Max(sq.AegisTimer, 1.5f);
                        break;
                    case "fr_solar_flare" when !ally && sq.IsCombatEffective:
                        sq.BlindedTimer = Math.Max(sq.BlindedTimer, 1.5f);
                        sq.ConcealedTimer = 0f;
                        break;
                    case "gb_spectral_mist" when ally:
                        sq.ConcealedTimer = Math.Max(sq.ConcealedTimer, 1.5f);
                        break;
                    case "ah_dread_toll" when !ally && sq.IsCombatEffective && !sq.Def.IsUnbreakable:
                        float drainMult = sq.Def.Has(UnitTrait.FierceResolve) ? 0.65f : 1f;
                        sq.Morale = Math.Max(0f, sq.Morale - 8f * drainMult * dt);
                        if (sq.Morale <= 0f) { sq.IsRouted = true; LeaveTrench(sq); }
                        break;
                }
            }
            if (z.Remaining <= 0f) ActiveSpells.RemoveAt(i);
        }
    }

    private void UpdateMovement(float dt)
    {
        foreach (var s in Squads)
        {
            if (s.FireFlashTimer > 0f) s.FireFlashTimer = Math.Max(0f, s.FireFlashTimer - dt);
            if (!s.IsAlive)
            {
                SlotPlanner.Release(s.Id);
                s.CurrentSpeed = 0f;
                s.Velocity = default;
                continue;
            }

            if (s.IsRouted)
            {
                SlotPlanner.Release(s.Id);
                Vec2 retreat = new(s.Position.X, s.Side == Alliance.Entente ? -FieldHalfDepth - 5f : FieldHalfDepth + 5f);
                Vec2 retreatDir = (retreat - s.Position).Normalized();
                MoveToward(s, retreat, EffectiveSpeed(s, retreatDir) * 1.25f, dt);
                continue;
            }

            if (s.Order == OrderKind.Attack && s.TargetSquadId is not null)
            {
                var target = GetSquad(s.TargetSquadId);
                if (target is null || !target.IsAlive)
                {
                    s.Order = OrderKind.Hold;
                    Decelerate(s, dt);
                    continue;
                }
                float dist = s.Position.DistanceTo(target.Position);
                float desiredRange = s.Def.HasRanged ? s.Def.Range * 0.85f : 2.2f;
                Vec2 toTarget = (target.Position - s.Position).Normalized();
                if (dist > desiredRange)
                    MoveToward(s, target.Position, EffectiveSpeed(s, toTarget), dt);
                else
                {
                    Decelerate(s, dt);
                    TurnToward(s, toTarget, dt);
                }
            }
            else if (s.Order is OrderKind.Move or OrderKind.Garrison or OrderKind.Assault)
            {
                // Advance through planned waypoints around pillboxes / through wire gaps.
                Vec2 steerTarget = s.TargetPos;
                if (s.Waypoints.Count > 0 && s.WaypointIndex < s.Waypoints.Count)
                {
                    while (s.WaypointIndex < s.Waypoints.Count - 1 &&
                           s.Position.DistanceTo(s.Waypoints[s.WaypointIndex]) <= 1.45f)
                    {
                        s.WaypointIndex++;
                    }
                    steerTarget = s.Waypoints[s.WaypointIndex];
                }

                float arriveRadius = s.Order == OrderKind.Garrison ? 0.75f : 0.35f;
                if (s.Position.DistanceTo(s.TargetPos) > arriveRadius)
                {
                    if (s.Order == OrderKind.Garrison) s.IsGarrisoned = false;
                    Vec2 moveDir = (steerTarget - s.Position).Normalized();
                    MoveToward(s, steerTarget, EffectiveSpeed(s, moveDir), dt);
                }
                else
                {
                    if (s.Order == OrderKind.Garrison)
                    {
                        s.IsGarrisoned = true;
                        s.Waypoints.Clear();
                        s.WaypointIndex = 0;
                    }
                    else if (s.Order is OrderKind.Move or OrderKind.Assault)
                    {
                        s.Order = OrderKind.Hold;
                        s.Waypoints.Clear();
                        s.WaypointIndex = 0;
                        if (s.Stance == UnitStance.Charge) s.Stance = UnitStance.Standard;
                    }
                    Decelerate(s, dt);
                }
            }
            else
            {
                Decelerate(s, dt);
            }
        }
    }

    /// <summary>Keeps the squad's line or column up to date with its march.</summary>
    private static void UpdateFormation(SquadState s, float dt)
    {
        bool travelling = !s.IsInTrench && (s.IsRouted || s.Order is OrderKind.Move or OrderKind.Garrison or OrderKind.Assault or OrderKind.Attack);
        s.March.Update(s, travelling, dt);

        Vec2 front = s.HoldFacing ?? (s.Side == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f));
        Vec2 wanted = travelling ? s.Facing : front;
        float now = MathF.Atan2(s.FormationFacing.X, s.FormationFacing.Z);
        float delta = MathF.Atan2(wanted.X, wanted.Z) - now;
        delta = MathF.Atan2(MathF.Sin(delta), MathF.Cos(delta));
        // Wheel gently for small turns; for a sharp one the men simply take new places.
        float turn = MathF.Abs(delta) > 1.3f || s.March.Blend >= 1f ? delta : Math.Clamp(delta, -1.0f * dt, 1.0f * dt);
        s.FormationFacing = new Vec2(MathF.Sin(now + turn), MathF.Cos(now + turn));
    }

    public static float FootprintExtentAlong(SquadState sq, Vec2 dir)
    {
        var fwd = sq.Facing.LengthSq > 1e-4f ? sq.Facing.Normalized() : new Vec2(0f, 1f);
        var right = new Vec2(fwd.Z, -fwd.X);
        float dR = MathF.Abs(dir.X * right.X + dir.Z * right.Z);
        float dF = MathF.Abs(dir.X * fwd.X + dir.Z * fwd.Z);
        return dR * sq.FootprintHalfWidth + dF * sq.FootprintHalfDepth;
    }

    public static float RequiredPairSeparation(SquadState a, SquadState b, Vec2 unitDir, float gap = 0.5f)
        => FootprintExtentAlong(a, unitDir) + FootprintExtentAlong(b, unitDir) + gap;

    private Vec2 ComputeSteeringForce(SquadState s, Vec2 desiredDir, bool forIdle = false)
    {
        float sx = 0f, sz = 0f;
        if (!s.IsInTrench)
        {
            // 1. Footprint-scaled squad-to-squad separation so friendly footprints do not overlap once settled.
            for (int j = 0; j < Squads.Count; j++)
            {
                var other = Squads[j];
                if (other.Id == s.Id || !other.IsAlive || other.IsInTrench) continue;
                float dx = s.Position.X - other.Position.X;
                float dz = s.Position.Z - other.Position.Z;
                float dSq = dx * dx + dz * dz;
                if (dSq < 1e-5f)
                {
                    float tie = string.CompareOrdinal(s.Id, other.Id) < 0 ? 1f : -1f;
                    sx += tie * 1.1f;
                    continue;
                }
                float d = MathF.Sqrt(dSq);
                Vec2 unitDir = new(dx / d, dz / d);
                float minSep = RequiredPairSeparation(s, other, unitDir, gap: forIdle ? 0.2f : 0.65f);
                if (d >= minSep) continue;
                float strength = (minSep - d) / MathF.Max(minSep, 0.5f);
                float gain = forIdle ? 1.8f : 1.9f;
                sx += unitDir.X * strength * gain;
                sz += unitDir.Z * strength * gain;
            }

            // 2. Obstacle avoidance around reinforced concrete pillboxes
            if (Layout?.Pillboxes is { Length: > 0 } pillboxes)
            {
                for (int p = 0; p < pillboxes.Length; p++)
                {
                    var pb = pillboxes[p];
                    float avoidR = MathF.Max(pb.Width, pb.Depth) * 0.58f + MathF.Min(s.FootprintHalfWidth, 2.0f) + 0.85f;
                    float dx = s.Position.X - pb.X;
                    float dz = s.Position.Z - pb.Z;
                    float dSq = dx * dx + dz * dz;
                    if (dSq >= avoidR * avoidR || dSq < 1e-5f) continue;
                    float d = MathF.Sqrt(dSq);
                    float strength = (avoidR - d) / avoidR;
                    sx += (dx / d) * strength * 2.2f;
                    sz += (dz / d) * strength * 2.2f;
                }
            }

            // 3. Lateral bias toward nearest barbed-wire breach gap when approaching wire without an active gap waypoint
            bool heavyCrusher = s.Def.Has(UnitTrait.WireCrusher) || s.Def.Has(UnitTrait.ColossusTerror);
            if (!forIdle && !heavyCrusher && Layout is not null && Layout.IsInWire(s.Position.X + desiredDir.X * 1.5f, s.Position.Z + desiredDir.Z * 1.5f))
            {
                var gap = Layout.FindNearestWireGap(s.Position.X, s.Position.Z, 6.5f);
                if (gap is { } g)
                {
                    float dx = g.X - s.Position.X;
                    float len = MathF.Abs(dx);
                    if (len > 0.35f)
                        sx += MathF.Sign(dx) * Math.Clamp(len / 3.0f, 0.25f, 0.75f);
                }
            }
        }
        return new Vec2(sx, sz);
    }

    /// <summary>Returns 0..1 speed factor so a squad behind a crowded lane slows or waits instead of pushing through.</summary>
    private float ComputeCrowdYieldFactor(SquadState s, Vec2 desiredDir)
    {
        if (s.IsInTrench || s.IsRouted) return 1f;
        float factor = 1f;
        for (int j = 0; j < Squads.Count; j++)
        {
            var other = Squads[j];
            if (other.Id == s.Id || !other.IsAlive || other.Side != s.Side || other.IsInTrench) continue;
            float dx = other.Position.X - s.Position.X;
            float dz = other.Position.Z - s.Position.Z;
            float dSq = dx * dx + dz * dz;
            if (dSq < 1e-4f || dSq > 256f) continue;
            float d = MathF.Sqrt(dSq);
            Vec2 toOther = new(dx / d, dz / d);
            float aheadDot = desiredDir.X * toOther.X + desiredDir.Z * toOther.Z;
            if (aheadDot < 0.55f) continue;

            float minSep = RequiredPairSeparation(s, other, toOther, gap: 0.6f);
            float yieldRange = minSep + 2.2f;
            if (d >= yieldRange) continue;

            // Slow/wait only when the squad ahead is stationary or moving slower than us.
            bool otherBlocking = other.CurrentSpeed < MathF.Max(0.45f, s.Def.Speed * 0.55f);
            if (!otherBlocking) continue;

            float gapRatio = Math.Clamp((d - minSep) / 2.2f, 0f, 1f);
            float myGoalDist = s.Position.DistanceTo(s.TargetPos);
            float otherGoalDist = other.Position.DistanceTo(s.TargetPos);
            // If we are already close to our own final goal, ease down smoothly instead of stalling far away.
            if (myGoalDist < otherGoalDist + 0.5f && d < minSep + 0.5f)
                factor = MathF.Min(factor, 0.2f + 0.6f * gapRatio);
            else
                factor = MathF.Min(factor, gapRatio * 0.85f);
        }
        return factor;
    }

    private float EffectiveSpeed(SquadState s, Vec2 moveDir)
    {
        float supMult = s.IsPinned ? 0.12f : (1f - 0.55f * (s.Suppression / 100f));
        bool heavyCrusher = s.Def.Has(UnitTrait.WireCrusher) || s.Def.Has(UnitTrait.ColossusTerror);
        bool inWireZone = !heavyCrusher && Layout.IsInWire(s.Position.X, s.Position.Z);
        float wireMult = !inWireZone ? 1f : (s.Def.Has(UnitTrait.TrenchRaiders) || s.Order == OrderKind.Assault ? 0.72f : 0.45f);
        float terrainMult = TerrainMovement.MovementSpeedMultiplier(
            s.Position.X, s.Position.Z, moveDir.X, moveDir.Z,
            s.Def.Has(UnitTrait.TrenchRaiders), heavyCrusher,
            s.Def.Has(UnitTrait.LightFoot), s.Def.Has(UnitTrait.TrenchCrosser));
        var fatigueTier = s.Side == Setup.AttackerAlliance ? Setup.AttackerFatigue : Setup.DefenderFatigue;
        float fatigueMult = fatigueTier switch
        {
            BattleFatigueTier.Winded => 0.90f,
            BattleFatigueTier.Exhausted => 0.80f,
            _ => 1f,
        };
        float stanceMult = s.Stance switch
        {
            UnitStance.DugIn => 0.5f,
            UnitStance.Charge => 1.25f,
            UnitStance.FallBack => 1.15f,
            _ => 1f,
        };
        float minFloor = s.IsPinned ? 0.15f : 0.4f;
        return Math.Max(minFloor, s.Def.Speed * supMult * wireMult * terrainMult * fatigueMult * stanceMult);
    }

    private void MoveToward(SquadState s, Vec2 dest, float targetMaxSpeed, float dt)
    {
        Vec2 diff = dest - s.Position;
        float dist = diff.Length;
        if (dist < 1e-4f)
        {
            Decelerate(s, dt);
            return;
        }
        Vec2 dir = diff * (1f / dist);
        Vec2 steer = ComputeSteeringForce(s, dir, forIdle: false);
        float yieldFactor = ComputeCrowdYieldFactor(s, dir);
        Vec2 combined = dir + steer;
        Vec2 steerDir = combined.Length > 1e-4f ? combined.Normalized() : dir;
        TurnToward(s, steerDir, dt);

        float dot = s.Facing.X * steerDir.X + s.Facing.Z * steerDir.Z;
        float turnFactor = Math.Clamp(0.35f + 0.65f * Math.Max(0f, dot), 0.35f, 1f);
        float arriveFactor = dist < 1.35f ? Math.Clamp(dist / 1.35f, 0.25f, 1f) : 1f;
        float desiredSpeed = targetMaxSpeed * turnFactor * arriveFactor * yieldFactor;
        Vec2 desiredVel = steerDir * desiredSpeed;

        float blend = 1f - MathF.Exp(-6.5f * dt);
        s.Velocity = new Vec2(
            s.Velocity.X + (desiredVel.X - s.Velocity.X) * blend,
            s.Velocity.Z + (desiredVel.Z - s.Velocity.Z) * blend);
        s.CurrentSpeed = s.Velocity.Length;
        if (s.CurrentSpeed < 0.03f && yieldFactor <= 0.05f)
        {
            s.Velocity = default;
            s.CurrentSpeed = 0f;
            return;
        }

        float maxStep = dist + 0.15f;
        float stepLen = s.CurrentSpeed * dt;
        Vec2 moveVec = stepLen > maxStep && s.CurrentSpeed > 1e-4f
            ? s.Velocity * (maxStep / s.CurrentSpeed)
            : s.Velocity * dt;
        s.Position = ClampToField(s.Position + moveVec);
    }

    private void Decelerate(SquadState s, float dt)
    {
        Vec2 steer = ComputeSteeringForce(s, s.Facing, forIdle: true);
        float steerMag = steer.Length;
        Vec2 desiredVel = steerMag > 0.06f ? steer * MathF.Min(steerMag * 0.9f, 1.1f) * (1f / MathF.Max(steerMag, 1e-4f)) : default;
        float blend = 1f - MathF.Exp(-8.0f * dt);
        s.Velocity = new Vec2(
            s.Velocity.X + (desiredVel.X - s.Velocity.X) * blend,
            s.Velocity.Z + (desiredVel.Z - s.Velocity.Z) * blend);
        float spd = s.Velocity.Length;
        if (spd < 0.04f && steerMag <= 0.06f)
        {
            s.Velocity = default;
            s.CurrentSpeed = 0f;
            return;
        }
        s.CurrentSpeed = spd;
        if (steerMag > 0.06f && !s.IsInTrench)
            s.Position = ClampToField(s.Position + s.Velocity * dt);
    }

    private static void TurnToward(SquadState s, Vec2 targetDir, float dt)
    {
        float cur = MathF.Atan2(s.Facing.X, s.Facing.Z);
        float tgt = MathF.Atan2(targetDir.X, targetDir.Z);
        float delta = MathF.Atan2(MathF.Sin(tgt - cur), MathF.Cos(tgt - cur));
        bool slowTurn = s.Def.Has(UnitTrait.Armored) || s.Def.Has(UnitTrait.Artillery) || s.Def.Has(UnitTrait.ColossusTerror);
        float maxStep = (slowTurn ? 2.2f : 4.5f) * dt;
        delta = Math.Clamp(delta, -maxStep, maxStep);
        float next = cur + delta;
        s.Facing = new Vec2(MathF.Sin(next), MathF.Cos(next));
    }

    private void UpdateCombat(float dt)
    {
        foreach (var atk in Squads)
        {
            if (!atk.IsCombatEffective) continue;
            var target = (atk.TargetSquadId is not null ? GetSquad(atk.TargetSquadId) : null) ?? FindNearestEnemy(atk);
            if (target is null || !target.IsAlive) continue;

            float dist = atk.Position.DistanceTo(target.Position);
            float scale = (float)atk.AliveModels / atk.Def.ModelCount;
            float supPenalty = atk.HexSurgeTimer > 0f ? 1f : 1f - 0.5f * (atk.Suppression / 100f);

            // Supernatural aura/buff & trait mitigation (HexSurge now stacks with RunicPlate)
            bool hasAegisAura = false;
            for (int j = 0; j < Squads.Count; j++)
            {
                var a = Squads[j];
                if (a.Side != target.Side || !a.IsCombatEffective || !a.Def.Has(UnitTrait.AegisAura)) continue;
                float adx = a.Position.X - target.Position.X;
                float adz = a.Position.Z - target.Position.Z;
                if (adx * adx + adz * adz < 81f)
                {
                    hasAegisAura = true;
                    break;
                }
            }
            float wardMult = (target.AegisTimer > 0f || hasAegisAura) ? 0.5f : 1f;
            if (target.Def.Has(UnitTrait.RunicPlate)) wardMult *= 0.75f;
            if (target.HexSurgeTimer > 0f) wardMult *= 0.80f;
            if (target.Def.Has(UnitTrait.Elan) && target.IsInTrench) wardMult *= 0.75f;
            if (target.Def.Has(UnitTrait.DreadUndying)) wardMult *= 0.85f;
            float concealMult = target.IsConcealed && dist > 10f ? 0.45f : 1f;

            // Directional flanking: frontDot < 0.25 = flank, < -0.35 = rear
            var dirToAtk = (atk.Position - target.Position).Normalized();
            float frontDot = target.Facing.X * dirToAtk.X + target.Facing.Z * dirToAtk.Z;
            bool isRear = frontDot < -0.35f;
            bool isFlank = !isRear && frontDot < 0.25f;
            float flankDmgMult = isRear ? 1.35f : (isFlank ? 1.20f : 1f);
            float blindMult = atk.BlindedTimer > 0f ? 0.55f : 1f;

            if (dist <= 2.8f)
            {
                float elanMult = atk.Def.Has(UnitTrait.Elan) ? 1.25f : 1f;
                float chargeMult = atk.Stance == UnitStance.Charge ? 1.30f : 1f;
                float colossusMult = (atk.Def.Has(UnitTrait.ColossusTerror) && target.Def.Has(UnitTrait.Armored)) ? 1.60f : 1f;
                if (atk.Def.Has(UnitTrait.ColossusTerror) && target.IsInTrench) DestroyTrench(target.GarrisonTrenchId);

                float parapetMult = target.CurrentCover switch
                {
                    CoverState.Trench => 0.65f,
                    CoverState.HastyTrench => 0.85f,
                    _ => 1f,
                };
                float meleeDps = atk.Def.MeleeDps * scale * supPenalty * wardMult * elanMult * chargeMult * colossusMult * flankDmgMult * parapetMult;
                int lost = target.ApplyDamage(meleeDps * dt);
                OnModelsLost(target, lost);
                if (target.HexSurgeTimer <= 0f)
                    target.Suppression = Math.Min(100f, target.Suppression + (atk.Def.Has(UnitTrait.BlindingCharge) ? 24f : 12f) * dt);
                atk.FireFlashTimer = 0.15f;
                atk.LastFireTargetId = target.Id;
                atk.LastFireWasMelee = true;
            }
            else if (atk.Def.HasRanged && !atk.Def.Has(UnitTrait.Artillery) && dist <= atk.Def.Range && atk.Stance != UnitStance.HoldFire && !(atk.IsDiggingHastyTrench && atk.Position.DistanceTo(atk.DigTargetPos) <= 1.8f))
            {
                bool ap = atk.Def.Has(UnitTrait.ArmorPiercing) || target.CorrodedTimer > 0f;
                float armorMult = ap ? 1f : 1f - target.Def.Armor / 100f;
                bool ignoresCover = isFlank || isRear
                    || atk.Def.Has(UnitTrait.Indirect)
                    || atk.Def.Has(UnitTrait.HighArcBombard)
                    || (atk.Def.Has(UnitTrait.TrenchRaiders) && dist <= 7f);
                float coverMult = 1f;
                if (!ignoresCover)
                {
                    if (target.CurrentCover == CoverState.Trench) coverMult = 0.35f;
                    else if (target.CurrentCover == CoverState.HastyTrench) coverMult = Rules.HastyTrenchRifleDamageMult;
                    else if (target.CurrentCover == CoverState.Crater) coverMult = 0.68f;
                }
                if (target.Stance == UnitStance.DugIn) coverMult *= 0.65f;
                else if (target.Stance == UnitStance.Charge) coverMult *= 1.15f;

                bool obscured = Artillery.IsObscuredBySmoke(atk.Position, target.Position);
                if (!obscured)
                {
                    for (int j = 0; j < ActiveSpells.Count; j++)
                    {
                        var z = ActiveSpells[j];
                        if (z.SpellId != "gb_spectral_mist" || z.Caster == atk.Side) continue;
                        float mdx = target.Position.X - z.Center.X;
                        float mdz = target.Position.Z - z.Center.Z;
                        if (mdx * mdx + mdz * mdz <= z.Radius * z.Radius)
                        {
                            obscured = true;
                            break;
                        }
                    }
                }
                bool defenderInSmoke = IsDefendingInSmoke(atk, target);
                float smokeMult = !obscured ? 1f : (defenderInSmoke ? 0.20f : 0.85f);
                float bombardMult = (atk.Def.Has(UnitTrait.HighArcBombard) && target.IsInTrench) ? 1.20f : 1f;
                float rapidMult = atk.Def.Has(UnitTrait.RapidFire) ? 1.25f : 1f;
                float madMinuteMult = (atk.Def.Has(UnitTrait.MadMinute) && (atk.IsStationary || atk.IsInTrench)) ? 1.35f : 1f;
                float volleyMult = (atk.Def.Has(UnitTrait.DisciplinedVolley) && atk.IsStationary && atk.Suppression < 30f) ? 1.20f : 1f;
                bool bracedInTrench = atk.CurrentCover == CoverState.Trench && atk.IsStationary;
                float bracedFireMult = bracedInTrench ? 1.15f : 1f;
                float moveFireMult = (!atk.IsStationary && !atk.Def.Has(UnitTrait.Armored)) ? 0.72f : 1f;
                float dps = atk.Def.RangedDps * scale * supPenalty * armorMult * coverMult * wardMult * concealMult * smokeMult * bombardMult * rapidMult * madMinuteMult * volleyMult * bracedFireMult * moveFireMult * flankDmgMult * blindMult;
                int lost = target.ApplyDamage(dps * dt);
                OnModelsLost(target, lost);

                if ((isFlank || isRear) && !target.Def.IsUnbreakable && !target.IsRouted)
                {
                    float flankShock = (isRear ? 15f : 8f) * (target.Def.Has(UnitTrait.FierceResolve) ? 0.65f : 1f);
                    target.Morale = Math.Max(0f, target.Morale - flankShock * dt);
                    if (target.Morale <= 0f) { target.IsRouted = true; CancelDigHastyTrench(target); LeaveTrench(target); }
                }

                // FortressBreaker: destroys trench cover, shocks morale, 45% AoE splash within 8m
                if (atk.Def.Has(UnitTrait.FortressBreaker))
                {
                    if (target.IsInTrench) DestroyTrench(target.GarrisonTrenchId);
                    if (!target.Def.IsUnbreakable && !target.IsRouted)
                    {
                        target.Morale = Math.Max(0f, target.Morale - 14f * dt);
                        if (target.Morale <= 0f) { target.IsRouted = true; CancelDigHastyTrench(target); LeaveTrench(target); }
                    }
                    for (int j = 0; j < Squads.Count; j++)
                    {
                        var splash = Squads[j];
                        if (splash.Side != target.Side || splash.Id == target.Id || !splash.IsAlive) continue;
                        float sdx = splash.Position.X - target.Position.X;
                        float sdz = splash.Position.Z - target.Position.Z;
                        if (sdx * sdx + sdz * sdz > 64f) continue;
                        int sLost = splash.ApplyDamage(dps * 0.45f * dt);
                        OnModelsLost(splash, sLost);
                    }
                }

                // ArcConduit chain lightning splash to a second nearby enemy
                if (atk.Def.Has(UnitTrait.ArcConduit))
                {
                    SquadState? chain = null;
                    for (int j = 0; j < Squads.Count; j++)
                    {
                        var e = Squads[j];
                        if (e.Side != target.Side || e.Id == target.Id || !e.IsAlive) continue;
                        float cdx = e.Position.X - target.Position.X;
                        float cdz = e.Position.Z - target.Position.Z;
                        if (cdx * cdx + cdz * cdz < 64f)
                        {
                            chain = e;
                            break;
                        }
                    }
                    if (chain is not null)
                    {
                        int cLost = chain.ApplyDamage(dps * 0.4f * dt);
                        OnModelsLost(chain, cLost);
                    }
                }
                if (atk.Def.Has(UnitTrait.ViridianHazard))
                    target.CorrodedTimer = Math.Max(target.CorrodedTimer, 3f);

                if (target.HexSurgeTimer <= 0f)
                {
                    float supGain = atk.Def.Has(UnitTrait.HeavySuppression) || atk.Def.Has(UnitTrait.Artillery) ? 28f : 14f;
                    if (atk.Def.Has(UnitTrait.RapidFire)) supGain *= 1.5f;
                    if (bracedInTrench) supGain *= 1.25f;
                    if (defenderInSmoke) supGain *= 0.25f;
                    float targetSupMult = target.CurrentCover switch
                    {
                        CoverState.Trench => 0.40f,
                        CoverState.HastyTrench => 0.62f,
                        CoverState.Crater => 0.72f,
                        _ => 1f,
                    };
                    bool targetInWire = !(target.Def.Has(UnitTrait.WireCrusher) || target.Def.Has(UnitTrait.ColossusTerror))
                        && Layout.IsInWire(target.Position.X, target.Position.Z);
                    if (targetInWire) targetSupMult *= 1.20f;
                    target.Suppression = Math.Min(100f, target.Suppression + supGain * targetSupMult * dt);
                }
                atk.FireFlashTimer = 0.2f;
                atk.LastFireTargetId = target.Id;
                atk.LastFireWasMelee = false;
            }
        }
    }

    private void UpdateMoraleAndSuppression(float dt)
    {
        foreach (var s in Squads)
        {
            if (!s.IsAlive) continue;
            float supDecay = s.CurrentCover switch
            {
                CoverState.Trench => 9f,
                CoverState.HastyTrench => 7.5f,
                CoverState.Crater => 7f,
                _ => 5f,
            };
            s.Suppression = Math.Max(0f, s.Suppression - supDecay * dt);
            if (s.Def.IsUnbreakable) continue;

            // Routed units can rally when they reach rear safety or Aegis with low suppression
            if (s.IsRouted)
            {
                bool safeDistance = true;
                for (int j = 0; j < Squads.Count; j++)
                {
                    var e = Squads[j];
                    if (e.Side == s.Side || !e.IsCombatEffective) continue;
                    float edx = e.Position.X - s.Position.X;
                    float edz = e.Position.Z - s.Position.Z;
                    if (edx * edx + edz * edz < 256f)
                    {
                        safeDistance = false;
                        break;
                    }
                }
                if (s.Suppression < 25f && (safeDistance || s.AegisTimer > 0f))
                {
                    s.Morale = Math.Min(s.Def.Morale, s.Morale + 4.0f * dt);
                    if (s.Morale >= s.Def.Morale * 0.35f)
                        s.IsRouted = false;
                }
                continue;
            }

            float drain = s.Suppression * 0.06f;
            foreach (var enemy in Squads)
            {
                if (enemy.Side == s.Side || !enemy.IsCombatEffective) continue;
                float d = s.Position.DistanceTo(enemy.Position);
                float auraRange = enemy.Def.Has(UnitTrait.ColossusTerror) ? 14f : 10f;
                if (d < auraRange)
                {
                    if (enemy.Def.Has(UnitTrait.ColossusTerror)) drain += 10f;
                    else if (enemy.Def.Has(UnitTrait.Terror)) drain += 6f;
                    else if (enemy.Def.Has(UnitTrait.DreadUndying)) drain += 6f;
                    else if (enemy.Def.Has(UnitTrait.Dread)) drain += 3.5f;
                }
            }
            if (s.Def.Has(UnitTrait.FierceResolve)) drain *= 0.65f;

            float recovery = s.IsInTrench ? 3.5f : 1.5f;
            s.Morale = Math.Clamp(s.Morale + (recovery - drain) * dt, 0f, s.Def.Morale);
            if (s.Morale <= 0f)
            {
                s.IsRouted = true;
                CancelDigHastyTrench(s);
                LeaveTrench(s);
            }
        }
    }

    private void UpdateObjectives(float dt)
    {
        int atkHeld = 0, defHeld = 0;
        float radius = Rules.CaptureZoneRadius;

        foreach (var obj in Objectives)
        {
            // Routing squads have IsCombatEffective == false and never contest or hold a sector.
            int atk = 0, def = 0;
            float radiusSq = radius * radius;
            for (int j = 0; j < Squads.Count; j++)
            {
                var s = Squads[j];
                if (!s.IsCombatEffective) continue;
                float odx = s.Position.X - obj.Position.X;
                float odz = s.Position.Z - obj.Position.Z;
                if (odx * odx + odz * odz > radiusSq) continue;
                if (s.Side == Setup.AttackerAlliance) atk++;
                else if (s.Side == Setup.DefenderAlliance) def++;
            }
            obj.AttackersInZone = atk;
            obj.DefendersInZone = def;

            float duration = Math.Max(1f, obj.Kind == ObjectiveKind.CommandTrench
                ? Rules.CommandTrenchCaptureSeconds
                : Rules.FrontSectorCaptureSeconds);

            if (atk > def)
            {
                if (obj.CaptureProgress < 1f || obj.Controller != Setup.AttackerAlliance)
                {
                    obj.CaptureProgress = Math.Min(1f, obj.CaptureProgress + dt / duration);
                    if (obj.CaptureProgress >= 1f)
                    {
                        if (obj.Controller != Setup.AttackerAlliance)
                        {
                            obj.Controller = Setup.AttackerAlliance;
                            if (obj.Kind == ObjectiveKind.FrontSector && !obj.BreakthroughRefundClaimed)
                            {
                                obj.BreakthroughRefundClaimed = true;
                                float refund = StartingAssaultMomentum * Rules.BreakthroughRefundRatio;
                                AssaultMomentum = Math.Min(StartingAssaultMomentum, AssaultMomentum + refund);
                                BreakthroughRefundTriggered?.Invoke(obj, refund);
                            }
                        }
                        obj.CaptureState = ObjectiveCaptureState.Held;
                    }
                    else
                    {
                        obj.CaptureState = ObjectiveCaptureState.Capturing;
                    }
                }
                else
                {
                    obj.CaptureState = ObjectiveCaptureState.Held;
                }
            }
            else if (atk > 0 && def >= atk)
            {
                // Equal or greater defender presence pauses capture progress without resetting it.
                obj.CaptureState = ObjectiveCaptureState.Contested;
            }
            else if (atk == 0 && def > 0 && obj.Controller == Setup.AttackerAlliance)
            {
                obj.CaptureProgress = Math.Max(0f, obj.CaptureProgress - dt / duration);
                if (obj.CaptureProgress <= 0f)
                {
                    obj.Controller = Setup.DefenderAlliance;
                    obj.CaptureState = ObjectiveCaptureState.Held;
                }
                else
                {
                    obj.CaptureState = ObjectiveCaptureState.Reclaiming;
                }
            }
            else
            {
                obj.CaptureState = ObjectiveCaptureState.Held;
            }

            if (obj.Controller == Setup.AttackerAlliance) atkHeld++;
            else if (obj.Controller == Setup.DefenderAlliance) defHeld++;
        }

        if (atkHeld > 0) Aether.Add(Setup.AttackerAlliance, atkHeld * 0.25f * dt);
        if (defHeld > 0) Aether.Add(Setup.DefenderAlliance, defHeld * 0.25f * dt);
    }

    private void CheckVictory()
    {
        bool cmdCaptured = false;
        int atkFrontSectors = 0;
        for (int i = 0; i < Objectives.Count; i++)
        {
            var o = Objectives[i];
            if (o.Controller != Setup.AttackerAlliance) continue;
            if (o.Kind == ObjectiveKind.CommandTrench) cmdCaptured = true;
            else if (o.Kind == ObjectiveKind.FrontSector) atkFrontSectors++;
        }

        // Attacker victory conditions
        if (cmdCaptured)
        {
            IsFinished = true;
            Winner = Setup.AttackerAlliance;
            WinReason = "Command Trench Captured";
            return;
        }

        if (atkFrontSectors >= 2)
        {
            IsFinished = true;
            Winner = Setup.AttackerAlliance;
            WinReason = "Trench Sectors Captured";
            return;
        }

        bool defAlive = false;
        bool atkAlive = false;
        for (int i = 0; i < Squads.Count; i++)
        {
            var s = Squads[i];
            if (!s.IsCombatEffective) continue;
            if (s.Side == Setup.DefenderAlliance) defAlive = true;
            else if (s.Side == Setup.AttackerAlliance) atkAlive = true;
            if (defAlive && atkAlive) break;
        }

        if (!defAlive)
        {
            IsFinished = true;
            Winner = Setup.AttackerAlliance;
            WinReason = "Defenders Broken";
            return;
        }

        // Defender victory conditions
        if (AssaultMomentum <= 0f)
        {
            IsFinished = true;
            Winner = Setup.DefenderAlliance;
            WinReason = "Assault Momentum Exhausted";
            return;
        }

        if (!atkAlive)
        {
            IsFinished = true;
            Winner = Setup.DefenderAlliance;
            WinReason = "Attackers Broken";
            return;
        }

        if (ElapsedTime >= Rules.StalemateTimerSeconds)
        {
            IsFinished = true;
            Winner = Setup.DefenderAlliance;
            WinReason = "Time Expired — Line Held";
        }
    }

    public BattleOutcome BuildOutcome()
    {
        var atkSurv = Squads.Where(s => s.Side == Setup.AttackerAlliance && s.SpecIndex >= 0).OrderBy(s => s.SpecIndex).Select(s => s.AliveModels).ToList();
        var defSurv = Squads.Where(s => s.Side == Setup.DefenderAlliance && s.SpecIndex >= 0).OrderBy(s => s.SpecIndex).Select(s => s.AliveModels).ToList();
        return new BattleOutcome(
            Winner == Setup.AttackerAlliance,
            atkSurv,
            defSurv,
            Artillery.GetMunitions(Setup.AttackerAlliance),
            Artillery.GetMunitions(Setup.DefenderAlliance),
            WinReason);
    }

    public bool IsDefendingInSmoke(SquadState shooter, SquadState target) =>
        Artillery.IsObscuredBySmoke(shooter.Position, target.Position) &&
        (shooter.Side == Setup.DefenderAlliance || (shooter.IsInTrench && !target.IsInTrench));

    private SquadState? FindNearestEnemy(SquadState s)
    {
        SquadState? best = null;
        float minDistSq = float.MaxValue;
        for (int i = 0; i < Squads.Count; i++)
        {
            var e = Squads[i];
            if (e.Side == s.Side || !e.IsAlive) continue;
            float dx = s.Position.X - e.Position.X;
            float dz = s.Position.Z - e.Position.Z;
            float distSq = dx * dx + dz * dz;
            if (distSq >= minDistSq) continue;
            if (distSq > 196f && IsDefendingInSmoke(s, e)) continue;
            minDistSq = distSq;
            best = e;
        }
        return best;
    }

    private static Vec2 ClampToField(Vec2 p) =>
        new(Math.Clamp(p.X, -FieldHalfWidth, FieldHalfWidth), Math.Clamp(p.Z, -FieldHalfDepth, FieldHalfDepth));
}

public sealed class AiTacticalMemory
{
    private readonly Dictionary<Alliance, float> _lastPrepFire = new();
    private readonly Dictionary<Alliance, int> _initialCounts = new();
    private readonly Dictionary<Alliance, AiSidePlanState> _plans = new();

    public AiSidePlanState GetPlan(Alliance side)
    {
        if (!_plans.TryGetValue(side, out var p))
            _plans[side] = p = new AiSidePlanState();
        return p;
    }

    public void RecordInitialCount(Alliance side, int count)
    {
        if (!_initialCounts.ContainsKey(side)) _initialCounts[side] = count;
    }

    public int GetInitialCount(Alliance side) => _initialCounts.GetValueOrDefault(side);

    public void MarkPrepFired(Alliance side, float time) => _lastPrepFire[side] = time;

    public bool HasRecentPrep(Alliance side, float now, float window = 24f) =>
        _lastPrepFire.TryGetValue(side, out float t) && (now - t) <= window;
}
