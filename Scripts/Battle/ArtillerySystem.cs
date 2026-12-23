namespace OverTheVeil.Battle;

using OverTheVeil.Core;

public enum ArtilleryFireMode { None, PointBombardment, CreepingBarrage, SmokeBarrage }

public enum ArtilleryOrdnance { HighExplosive, Smoke }

public enum ArtilleryBatteryState { Ready, Firing, AwaitingResupply, Reloading }

public enum SupplyCrewPhase { ToBattery, Unloading, Returning }

public sealed class BatteryRuntimeState
{
    public string SquadId { get; }
    public Alliance Side { get; }
    public ArtilleryOrdnance LoadedOrdnance { get; set; } = ArtilleryOrdnance.HighExplosive;
    public ArtilleryBatteryState State { get; set; } = ArtilleryBatteryState.Ready;
    public int SalvosRemaining { get; set; } = 1;
    public float ReloadProgress { get; set; } = 1f;
    public float UnloadDuration { get; set; }
    // Ranging memory: HE salvos already fired at RegisteredAim from RegisteredGunPos.
    public int SalvosOnTarget { get; set; }
    public Vec2 RegisteredAim { get; set; }
    public Vec2 RegisteredGunPos { get; set; }

    public BatteryRuntimeState(string squadId, Alliance side, float unloadDuration)
    {
        SquadId = squadId;
        Side = side;
        UnloadDuration = unloadDuration;
    }
}

public sealed class ArtillerySupplyCrew
{
    public string Id { get; }
    public Alliance Side { get; }
    public string TargetBatteryId { get; }
    public Vec2 DepotPos { get; }
    public Vec2 Position { get; set; }
    public Vec2 Facing { get; set; } = new(0f, 1f);
    public SupplyCrewPhase Phase { get; set; } = SupplyCrewPhase.ToBattery;
    public float UnloadTimer { get; set; }
    public float UnloadDuration { get; }
    public float MoveSpeed { get; } = 7.5f;

    public ArtillerySupplyCrew(string id, Alliance side, string targetBatteryId, Vec2 depotPos, float unloadDuration)
    {
        Id = id;
        Side = side;
        TargetBatteryId = targetBatteryId;
        DepotPos = depotPos;
        Position = depotPos;
        UnloadDuration = unloadDuration;
    }
}

public sealed record ArtilleryBatterySpec(
    string BatteryClass,
    float MaxRange,
    float MinRange,
    float DispersionRadius,
    float ReloadTime,
    int MunitionsPerSalvo,
    int ShellCount,
    float ExplosionRadius,
    float Damage,
    float Suppression,
    bool CanDestroyTrench,
    float RangeStretch = 1.4f,  // shell pattern depth along the line of fire
    float WidthStretch = 0.85f, // shell pattern width across it
    float BracketRate = 1f);    // how fast the crew zeroes in

public sealed class ActiveBarrage
{
    public string BatterySquadId { get; }
    public Alliance Side { get; }
    public ArtilleryFireMode Mode { get; }
    public Vec2 StartPos { get; }
    public Vec2 EndPos { get; }
    public ArtilleryBatterySpec Spec { get; }
    public int TotalLifts { get; }
    public int CurrentLift { get; set; }
    public float LiftTimer { get; set; }
    public float RangingError { get; init; } // fixed for the whole barrage
    public bool IsFinished => CurrentLift >= TotalLifts;

    public ActiveBarrage(
        string batterySquadId, Alliance side, ArtilleryFireMode mode,
        Vec2 startPos, Vec2 endPos, ArtilleryBatterySpec spec, int totalLifts)
    {
        BatterySquadId = batterySquadId;
        Side = side;
        Mode = mode;
        StartPos = startPos;
        EndPos = endPos;
        Spec = spec;
        TotalLifts = Math.Max(1, totalLifts);
    }

    public Vec2 CurrentTargetCenter()
    {
        if (TotalLifts <= 1) return StartPos;
        float t = (float)CurrentLift / (TotalLifts - 1);
        return new Vec2(
            StartPos.X + (EndPos.X - StartPos.X) * t,
            StartPos.Z + (EndPos.Z - StartPos.Z) * t);
    }
}

public sealed class SmokeCloud
{
    public Vec2 Center { get; }
    public float Radius { get; }
    public float Remaining { get; set; }
    public Alliance? Owner { get; }

    public SmokeCloud(Vec2 center, float radius, float duration, Alliance? owner = null)
    {
        Center = center;
        Radius = radius;
        Remaining = duration;
        Owner = owner;
    }
}

public sealed class PendingArtilleryImpact
{
    public Vec2 ImpactPos { get; }
    public ArtilleryBatterySpec Spec { get; }
    public Alliance Side { get; }
    public bool IsSmoke { get; }
    public float Remaining { get; set; }

    public PendingArtilleryImpact(Vec2 impactPos, ArtilleryBatterySpec spec, Alliance side, bool isSmoke, float flightTime)
    {
        ImpactPos = impactPos;
        Spec = spec;
        Side = side;
        IsSmoke = isSmoke;
        Remaining = flightTime;
    }
}

public sealed record PendingArtilleryOrder(string BatterySquadId, ArtilleryFireMode Mode, Vec2 StartPos, Vec2 EndPos);

/// <summary>
/// Pure-C# direct artillery fire control: Point Bombardment, Creeping/Rolling Barrage,
/// Smoke Barrage, Munitions pool consumption, reload cooldowns, and friendly danger-zone detection.
/// </summary>
public sealed class ArtillerySystem
{
    public const float LiftIntervalSeconds = 2.4f;
    public const float SmokeDurationSeconds = 16.0f;
    public const float SmokeRadiusScale = 1.15f;
    public const float AiDangerScale = 0.75f; // the AI accepts a small risk at the edge of a wide pattern

    private readonly Dictionary<Alliance, int> _munitions = new();
    private readonly Dictionary<string, float> _reloadTimers = new();
    private readonly Dictionary<string, BatteryRuntimeState> _batteryStates = new();
    private readonly Random _rng = new(1916);
    private int _nextCrewSeq = 1;

    public List<ActiveBarrage> ActiveBarrages { get; } = new();
    public List<PendingArtilleryImpact> PendingImpacts { get; } = new();
    public List<PendingArtilleryOrder> QueuedOrders { get; } = new();
    public List<SmokeCloud> SmokeClouds { get; } = new();
    public List<ArtillerySupplyCrew> SupplyCrews { get; } = new();

    public event Action<Vec2, Vec2, float, bool>? ShellFired;
    public event Action<Vec2, float, float, bool>? ImpactTelegraphed;
    public event Action<Vec2, float, float>? SmokeDeployed;
    public event Action<string>? BatteryReloaded;
    public event Action<ArtillerySupplyCrew>? SupplyCrewDispatched;

    public ArtilleryEra Era { get; }

    public ArtillerySystem(int attackerMunitions, int defenderMunitions, Alliance attacker, Alliance defender, int warYear = WarCalendar.StartYear)
    {
        Era = ArtilleryDispersion.EraFor(warYear);
        _munitions[attacker] = Math.Max(0, attackerMunitions);
        _munitions[defender] = Math.Max(0, defenderMunitions);
    }

    public static Vec2 GetAmmoDepotPos(Alliance side) =>
        new(0f, side == Alliance.Entente ? -43f : 43f);

    public int GetMunitions(Alliance side) => _munitions.GetValueOrDefault(side);

    public BatteryRuntimeState GetOrCreateBatteryState(string squadId, Alliance side, ArtilleryBatterySpec spec)
    {
        if (!_batteryStates.TryGetValue(squadId, out var st))
        {
            st = new BatteryRuntimeState(squadId, side, Math.Max(2.0f, spec.ReloadTime * 0.55f));
            _batteryStates[squadId] = st;
        }
        return st;
    }

    public ArtilleryBatteryState GetBatteryState(string squadId) =>
        _batteryStates.TryGetValue(squadId, out var st) ? st.State : ArtilleryBatteryState.Ready;

    public ArtilleryOrdnance GetLoadedOrdnance(string squadId) =>
        _batteryStates.TryGetValue(squadId, out var st) ? st.LoadedOrdnance : ArtilleryOrdnance.HighExplosive;

    public void SetLoadedOrdnance(string squadId, ArtilleryOrdnance ordnance, Alliance? side = null)
    {
        if (_batteryStates.TryGetValue(squadId, out var st))
            st.LoadedOrdnance = ordnance;
        else
            _batteryStates[squadId] = new BatteryRuntimeState(squadId, side ?? Alliance.Entente, 3.0f) { LoadedOrdnance = ordnance };
    }

    public float GetResupplyProgress(string squadId) =>
        _batteryStates.TryGetValue(squadId, out var st) ? st.ReloadProgress : 1f;

    public float GetReloadRemaining(string squadId)
    {
        if (_batteryStates.TryGetValue(squadId, out var st))
        {
            if (st.State == ArtilleryBatteryState.Ready) return 0f;
            return Math.Max(0.1f, _reloadTimers.GetValueOrDefault(squadId));
        }
        return _reloadTimers.TryGetValue(squadId, out float cd) ? Math.Max(0f, cd) : 0f;
    }

    public bool IsTooClose(BattleSim sim, string batterySquadId, Vec2 targetPos)
    {
        var sq = sim.GetSquad(batterySquadId);
        if (sq is null) return false;
        var spec = SpecFor(sq.Def);
        return sq.Position.DistanceTo(targetPos) < spec.MinRange;
    }

    public static ArtilleryBatterySpec SpecFor(UnitDefinition def)
    {
        if (def.Id == "ah_skoda" || def.Has(UnitTrait.FortressBreaker))
            return new("Heavy Howitzer", 115f, 18f, 6.2f, 6.5f, 15, 4, 6.0f, 165f, 52f, true, BracketRate: 0.7f);
        if (def.Id == "de_minenwerfer" || def.Has(UnitTrait.HighArcBombard))
            return new("Trench Mortar", 78f, 14f, 5.0f, 4.8f, 14, 4, 3.8f, 115f, 45f, true, RangeStretch: 1.2f);
        return new("Light Field Gun", 98f, 16f, 4.4f, 3.6f, 10, 5, 3.8f, 120f, 42f, false, BracketRate: 2f);
    }

    public static float SmokeRadiusFor(ArtilleryBatterySpec spec) => spec.DispersionRadius * SmokeRadiusScale;

    /// <summary>HE salvos this battery has already fired at this spot; 0 for a new target or after moving the guns.</summary>
    public int SalvosOnTarget(SquadState battery, Vec2 aim) =>
        _batteryStates.TryGetValue(battery.Id, out var st) && st.SalvosOnTarget > 0
            && st.RegisteredAim.DistanceTo(aim) <= ArtilleryDispersion.SameTargetRadius
            && st.RegisteredGunPos.DistanceTo(battery.Position) <= ArtilleryDispersion.BatteryMoveTolerance
            ? st.SalvosOnTarget : 0;

    /// <summary>1 on a new target, 0 once zeroed in.</summary>
    public float RangingErrorFor(SquadState battery, Vec2 aim) =>
        ArtilleryDispersion.RangingError(SpecFor(battery.Def), Era, SalvosOnTarget(battery, aim));

    /// <summary>Shell pattern of the next HE salvo. The aiming reticle uses this too, so it always matches the real scatter.</summary>
    public ShellSpread SpreadFor(SquadState battery, Vec2 aim) => SpreadFor(battery, aim, RangingErrorFor(battery, aim));

    /// <summary>As above with a fixed ranging error, for the later lifts of one barrage.</summary>
    public ShellSpread SpreadFor(SquadState battery, Vec2 aim, float rangingError) =>
        ArtilleryDispersion.SpreadFor(SpecFor(battery.Def), Era, rangingError, battery.Position, aim);

    private void RegisterSalvo(SquadState battery, BatteryRuntimeState state, Vec2 aim)
    {
        int previous = SalvosOnTarget(battery, aim);
        if (previous == 0)
        {
            // Keep the first aim point, so small corrections cannot walk the registration across the map.
            state.RegisteredAim = aim;
            state.RegisteredGunPos = battery.Position;
        }
        state.SalvosOnTarget = previous + 1;
    }

    public bool TryOrderFire(
        BattleSim sim,
        string batterySquadId,
        ArtilleryFireMode mode,
        Vec2 startPos,
        Vec2 endPos)
    {
        if (mode == ArtilleryFireMode.None) return false;
        var sq = sim.GetSquad(batterySquadId);
        if (sq is null || !sq.IsCombatEffective || !sq.Def.Has(UnitTrait.Artillery)) return false;

        var spec = SpecFor(sq.Def);
        var state = GetOrCreateBatteryState(batterySquadId, sq.Side, spec);
        if (state.State != ArtilleryBatteryState.Ready || state.SalvosRemaining <= 0) return false;

        float dist = sq.Position.DistanceTo(startPos);
        if (dist < spec.MinRange || dist > spec.MaxRange) return false;
        if (mode is ArtilleryFireMode.CreepingBarrage or ArtilleryFireMode.SmokeBarrage)
        {
            float endDist = sq.Position.DistanceTo(endPos);
            if (endDist < spec.MinRange || endDist > spec.MaxRange) return false;
        }

        int cost = mode switch
        {
            ArtilleryFireMode.CreepingBarrage => spec.MunitionsPerSalvo * 2,
            ArtilleryFireMode.SmokeBarrage => (int)MathF.Ceiling(spec.MunitionsPerSalvo * 1.5f),
            _ => spec.MunitionsPerSalvo,
        };
        if (GetMunitions(sq.Side) < cost) return false;

        if (sim.IsPaused)
        {
            QueuedOrders.RemoveAll(q => q.BatterySquadId == batterySquadId);
            QueuedOrders.Add(new PendingArtilleryOrder(batterySquadId, mode, startPos, endPos));
            return true;
        }

        return ExecuteOrderFire(sim, sq, state, spec, mode, startPos, endPos, cost);
    }

    private bool ExecuteOrderFire(
        BattleSim sim,
        SquadState sq,
        BatteryRuntimeState state,
        ArtilleryBatterySpec spec,
        ArtilleryFireMode mode,
        Vec2 startPos,
        Vec2 endPos,
        int cost)
    {
        if (GetMunitions(sq.Side) < cost) return false;
        _munitions[sq.Side] -= cost;
        state.SalvosRemaining = 0;
        state.State = ArtilleryBatteryState.Firing;
        state.ReloadProgress = 0f;
        _reloadTimers[sq.Id] = spec.ReloadTime;

        var effectiveMode = mode;
        if (mode == ArtilleryFireMode.PointBombardment && state.LoadedOrdnance == ArtilleryOrdnance.Smoke)
            effectiveMode = ArtilleryFireMode.SmokeBarrage;

        int lifts = mode == ArtilleryFireMode.PointBombardment ? 1 : 5;
        var barrage = new ActiveBarrage(sq.Id, sq.Side, effectiveMode, startPos, endPos, spec, lifts)
        {
            LiftTimer = 0f,
            RangingError = RangingErrorFor(sq, startPos),
        };
        if (effectiveMode != ArtilleryFireMode.SmokeBarrage) RegisterSalvo(sq, state, startPos);
        ActiveBarrages.Add(barrage);
        sim.ExposeBattery(sq);
        FireLift(sim, sq, barrage);
        barrage.CurrentLift++;
        barrage.LiftTimer = LiftIntervalSeconds;

        if (barrage.IsFinished)
        {
            ActiveBarrages.Remove(barrage);
            BeginResupply(sq, state, spec);
        }
        return true;
    }

    private void BeginResupply(SquadState battery, BatteryRuntimeState state, ArtilleryBatterySpec spec)
    {
        state.State = ArtilleryBatteryState.AwaitingResupply;
        state.ReloadProgress = 0f;
        var depot = GetAmmoDepotPos(battery.Side);
        float travelTime = depot.DistanceTo(battery.Position) / 7.5f;
        _reloadTimers[battery.Id] = travelTime + state.UnloadDuration;

        var crew = new ArtillerySupplyCrew($"crew_{_nextCrewSeq++}", battery.Side, battery.Id, depot, state.UnloadDuration);
        var dir = battery.Position - depot;
        if (dir.Length > 0.01f) crew.Facing = dir.Normalized();
        SupplyCrews.Add(crew);
        SupplyCrewDispatched?.Invoke(crew);
    }

    public void Step(BattleSim sim, float dt)
    {
        if (QueuedOrders.Count > 0)
        {
            var pending = QueuedOrders.ToList();
            QueuedOrders.Clear();
            foreach (var q in pending)
                TryOrderFire(sim, q.BatterySquadId, q.Mode, q.StartPos, q.EndPos);
        }

        for (int i = PendingImpacts.Count - 1; i >= 0; i--)
        {
            var p = PendingImpacts[i];
            p.Remaining -= dt;
            if (p.Remaining <= 0f)
            {
                PendingImpacts.RemoveAt(i);
                ResolveShellImpact(sim, p);
            }
        }

        for (int i = SmokeClouds.Count - 1; i >= 0; i--)
        {
            SmokeClouds[i].Remaining -= dt;
            if (SmokeClouds[i].Remaining <= 0f) SmokeClouds.RemoveAt(i);
        }

        for (int i = ActiveBarrages.Count - 1; i >= 0; i--)
        {
            var b = ActiveBarrages[i];
            if (b.IsFinished) { ActiveBarrages.RemoveAt(i); continue; }

            var sq = sim.GetSquad(b.BatterySquadId);
            if (sq is null || !sq.IsCombatEffective) { ActiveBarrages.RemoveAt(i); continue; }

            b.LiftTimer -= dt;
            if (b.LiftTimer <= 0f)
            {
                FireLift(sim, sq, b);
                b.CurrentLift++;
                b.LiftTimer = LiftIntervalSeconds;
                if (b.IsFinished)
                {
                    ActiveBarrages.RemoveAt(i);
                    var st = GetOrCreateBatteryState(sq.Id, sq.Side, b.Spec);
                    BeginResupply(sq, st, b.Spec);
                }
            }
        }

        StepSupplyCrews(sim, dt);
        SyncBatteryStatusTags(sim);
    }

    private void StepSupplyCrews(BattleSim sim, float dt)
    {
        for (int i = SupplyCrews.Count - 1; i >= 0; i--)
        {
            var crew = SupplyCrews[i];
            var battery = sim.GetSquad(crew.TargetBatteryId);

            if (crew.Phase == SupplyCrewPhase.ToBattery)
            {
                if (battery is null || !battery.IsAlive)
                {
                    crew.Phase = SupplyCrewPhase.Returning;
                    continue;
                }
                Vec2 diff = battery.Position - crew.Position;
                float dist = diff.Length;
                if (dist <= 1.6f)
                {
                    crew.Phase = SupplyCrewPhase.Unloading;
                    crew.UnloadTimer = crew.UnloadDuration;
                    if (_batteryStates.TryGetValue(battery.Id, out var st))
                        st.State = ArtilleryBatteryState.Reloading;
                }
                else
                {
                    var dir = diff * (1f / dist);
                    crew.Facing = dir;
                    crew.Position += dir * Math.Min(dist, crew.MoveSpeed * dt);
                    if (_batteryStates.TryGetValue(battery.Id, out var st))
                    {
                        float totalTrip = Math.Max(1f, crew.DepotPos.DistanceTo(battery.Position));
                        float marchFrac = Math.Clamp(1f - dist / totalTrip, 0f, 1f);
                        st.ReloadProgress = marchFrac * 0.65f;
                        _reloadTimers[battery.Id] = dist / crew.MoveSpeed + crew.UnloadDuration;
                    }
                }
            }
            else if (crew.Phase == SupplyCrewPhase.Unloading)
            {
                if (battery is null || !battery.IsAlive)
                {
                    crew.Phase = SupplyCrewPhase.Returning;
                    continue;
                }
                crew.UnloadTimer = Math.Max(0f, crew.UnloadTimer - dt);
                if (_batteryStates.TryGetValue(battery.Id, out var st))
                {
                    float unloadFrac = 1f - crew.UnloadTimer / Math.Max(0.1f, crew.UnloadDuration);
                    st.ReloadProgress = 0.65f + 0.35f * Math.Clamp(unloadFrac, 0f, 1f);
                    _reloadTimers[battery.Id] = crew.UnloadTimer;
                }
                if (crew.UnloadTimer <= 0f)
                {
                    if (_batteryStates.TryGetValue(battery.Id, out var stDone))
                    {
                        stDone.SalvosRemaining = 1;
                        stDone.State = ArtilleryBatteryState.Ready;
                        stDone.ReloadProgress = 1f;
                    }
                    _reloadTimers[battery.Id] = 0f;
                    BatteryReloaded?.Invoke(battery.Id);
                    crew.Phase = SupplyCrewPhase.Returning;
                }
            }
            else // Returning
            {
                Vec2 diff = crew.DepotPos - crew.Position;
                float dist = diff.Length;
                if (dist <= 1.6f)
                {
                    SupplyCrews.RemoveAt(i);
                }
                else
                {
                    var dir = diff * (1f / dist);
                    crew.Facing = dir;
                    crew.Position += dir * Math.Min(dist, crew.MoveSpeed * dt);
                }
            }
        }
    }

    public void SyncBatteryStatusTags(BattleSim sim)
    {
        foreach (var sq in sim.Squads)
        {
            if (!sq.Def.Has(UnitTrait.Artillery)) continue;
            var spec = SpecFor(sq.Def);
            var st = GetOrCreateBatteryState(sq.Id, sq.Side, spec);
            string ord = st.LoadedOrdnance == ArtilleryOrdnance.Smoke ? "SMOKE" : "HE";
            string stateLabel = st.State switch
            {
                ArtilleryBatteryState.Ready => "READY",
                ArtilleryBatteryState.Firing => "FIRING",
                ArtilleryBatteryState.AwaitingResupply => $"RESUPPLY {st.ReloadProgress * 100f:0}%",
                ArtilleryBatteryState.Reloading => $"RELOADING {st.ReloadProgress * 100f:0}%",
                _ => "READY",
            };
            sq.ArtilleryStatusTag = $"[{ord}] {stateLabel}";
        }
    }

    private void FireLift(BattleSim sim, SquadState battery, ActiveBarrage b)
    {
        var center = b.CurrentTargetCenter();
        bool isSmoke = b.Mode == ArtilleryFireMode.SmokeBarrage;

        if (isSmoke)
        {
            var cloud = new SmokeCloud(center, SmokeRadiusFor(b.Spec), SmokeDurationSeconds, b.Side);
            SmokeClouds.Add(cloud);
            SmokeDeployed?.Invoke(center, cloud.Radius, SmokeDurationSeconds);
        }

        int shells = b.Mode == ArtilleryFireMode.PointBombardment ? b.Spec.ShellCount : Math.Max(2, b.Spec.ShellCount - 1);
        var spread = isSmoke
            ? new ShellSpread(b.Spec.DispersionRadius, b.Spec.DispersionRadius, new Vec2(0f, 1f))
            : SpreadFor(battery, center, b.RangingError);
        for (int s = 0; s < shells; s++)
        {
            var impact = center + spread.Sample(_rng.NextDouble(), _rng.NextDouble());

            float dist = battery.Position.DistanceTo(impact);
            float flightTime = Math.Clamp(0.95f + dist * 0.008f, 1.05f, 1.55f);
            ShellFired?.Invoke(battery.Position, impact, b.Spec.ExplosionRadius * 0.45f, isSmoke);
            if (isSmoke) continue;

            ImpactTelegraphed?.Invoke(impact, b.Spec.ExplosionRadius, flightTime, false);
            PendingImpacts.Add(new PendingArtilleryImpact(impact, b.Spec, b.Side, false, flightTime));
        }
    }

    private static void ResolveShellImpact(BattleSim sim, PendingArtilleryImpact p)
    {
        if (p.IsSmoke) return;
        sim.RegisterDynamicCrater(p.ImpactPos.X, p.ImpactPos.Z, Math.Clamp(p.Spec.ExplosionRadius * 0.48f, 1.4f, 2.6f), 0.35f, p.Spec.CanDestroyTrench);
        sim.ShellEmptyTrenches(p.ImpactPos, p.Spec);

        // Apply explosion damage & suppression (hits BOTH sides if friendly troops walk underneath!)
        foreach (var sq in sim.Squads)
        {
            if (!sq.IsAlive) continue;
            float d = sq.Position.DistanceTo(p.ImpactPos);
            if (d > p.Spec.ExplosionRadius * sim.Rules.NearMissRadiusScale) continue;

            var cover = sim.EvaluateCoverFor(sq);
            if (d > p.Spec.ExplosionRadius)
            {
                ApplyNearMiss(sim, sq, p.Spec, d, cover);
                continue;
            }

            float falloff = 1f - 0.55f * (d / p.Spec.ExplosionRadius);
            bool directHit = d < p.Spec.ExplosionRadius * 0.25f;
            var (dmgMult, supMult) = BattleSim.ArtilleryCoverMultipliers(cover, directHit, sim.Rules);
            int lost = sq.ApplyDamage(p.Spec.Damage * falloff * dmgMult * BattleSim.PostureShellMult(sq, sim.Rules));
            sim.OnModelsLost(sq, lost);

            if (sq.HexSurgeTimer <= 0f)
                sq.Suppression = Math.Min(100f, sq.Suppression + p.Spec.Suppression * falloff * supMult);

            if (cover == CoverState.HastyTrench && directHit && p.Spec.Damage >= 40f && sq.IsInTrench)
                sim.DestroyTrench(sq.GarrisonTrenchId);
            else if (sq.IsInTrench && cover is CoverState.Trench or CoverState.HastyTrench && d < p.Spec.ExplosionRadius * 0.7f)
                sim.DamageTrench(sq.GarrisonTrenchId, p.Spec.CanDestroyTrench ? sim.Rules.HeavyShellTrenchDamage : sim.Rules.LightShellTrenchDamage);
        }
    }

    /// <summary>A shell landing just outside its splash radius hurts nobody but still keeps heads down.</summary>
    private static void ApplyNearMiss(BattleSim sim, SquadState sq, ArtilleryBatterySpec spec, float distance, CoverState cover)
    {
        if (sq.HexSurgeTimer > 0f) return;
        var rules = sim.Rules;
        float ringWidth = Math.Max(0.01f, spec.ExplosionRadius * (rules.NearMissRadiusScale - 1f));
        float t = Math.Clamp((distance - spec.ExplosionRadius) / ringWidth, 0f, 1f);
        float strength = rules.NearMissInnerSuppression + (rules.NearMissOuterSuppression - rules.NearMissInnerSuppression) * t;
        var (_, supMult) = BattleSim.ArtilleryCoverMultipliers(cover, directHit: false, rules);
        sq.Suppression = Math.Min(100f, sq.Suppression + spec.Suppression * strength * supMult);
    }

    public void SpawnSmokeCloud(Vec2 center, float radius, float duration, Alliance? owner = null)
    {
        var cloud = new SmokeCloud(center, radius, duration, owner);
        SmokeClouds.Add(cloud);
        SmokeDeployed?.Invoke(center, radius, duration);
    }

    /// <summary>A squad's grenade: the same kind of cloud, shown by SquadSmokeVfx instead of as a barrage.</summary>
    public void AddSquadSmoke(Vec2 center, float radius, float duration, Alliance owner) =>
        SmokeClouds.Add(new SmokeCloud(center, radius, duration, owner));

    public bool IsObscuredBySmoke(Vec2 a, Vec2 b)
    {
        foreach (var c in SmokeClouds)
        {
            if (SegPointDist(a, b, c.Center) <= c.Radius) return true;
        }
        return false;
    }

    public bool IsFriendlyInDangerZone(BattleSim sim, Alliance side)
    {
        foreach (var b in ActiveBarrages)
        {
            if (b.Mode == ArtilleryFireMode.SmokeBarrage) continue;
            if (sim.GetSquad(b.BatterySquadId) is not { } battery) continue;
            var center = b.CurrentTargetCenter();
            var spread = SpreadFor(battery, center, b.RangingError);
            if (sim.Squads.Any(s => s.Side == side && s.IsCombatEffective && spread.Covers(center, s.Position, b.Spec.ExplosionRadius)))
                return true;
        }
        foreach (var p in PendingImpacts)
        {
            if (p.IsSmoke) continue;
            if (sim.Squads.Any(s => s.Side == side && s.IsCombatEffective && s.Position.DistanceTo(p.ImpactPos) <= p.Spec.ExplosionRadius))
                return true;
        }
        foreach (var m in sim.PendingMortarImpacts)
        {
            if (m.Kind != SquadMortarKind.HighExplosive) continue;
            if (sim.Squads.Any(s => s.Side == side && s.IsCombatEffective && s.Position.DistanceTo(m.TargetPos) <= m.Radius))
                return true;
        }
        return false;
    }

    private static float SegPointDist(Vec2 a, Vec2 b, Vec2 p)
    {
        float dx = b.X - a.X, dz = b.Z - a.Z;
        float lenSq = dx * dx + dz * dz;
        if (lenSq < 1e-5f) return a.DistanceTo(p);
        float t = Math.Clamp(((p.X - a.X) * dx + (p.Z - a.Z) * dz) / lenSq, 0f, 1f);
        var q = new Vec2(a.X + t * dx, a.Z + t * dz);
        return q.DistanceTo(p);
    }
}
