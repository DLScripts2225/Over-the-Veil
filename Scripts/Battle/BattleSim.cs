namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

/// <summary>Pure C# real-time-with-pause tactical trench battle simulation: state, clock and tick order. Other parts are in BattleSim.*.cs.</summary>
public sealed partial class BattleSim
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
        Artillery = new ArtillerySystem(setup.AttackerMunitions, setup.DefenderMunitions, setup.AttackerAlliance, setup.DefenderAlliance, setup.WarYear);
        if (setup.AttackerAetherBonus > 0f) Aether.Add(setup.AttackerAlliance, setup.AttackerAetherBonus);
        if (setup.DefenderAetherBonus > 0f) Aether.Add(setup.DefenderAlliance, setup.DefenderAetherBonus);
        BuildLayout();
        SpawnSide(setup.AttackerAlliance, setup.AttackerRegiments, setup.AttackerFatigue, isDefender: false);
        SpawnSide(setup.DefenderAlliance, setup.DefenderRegiments, setup.DefenderFatigue, isDefender: true);
        SeedReserves(setup.AttackerAlliance, setup.AttackerRegiments, setup.AttackerReserves);
        SeedReserves(setup.DefenderAlliance, setup.DefenderRegiments, setup.DefenderReserves);
        InitializeAssaultMomentum(WithEscorts(setup.AttackerRegiments).Concat(setup.AttackerReserves ?? []));
        Artillery.SyncBatteryStatusTags(this);
        UpdateCoverStates();
    }

    public void SetSpeed(float speed)
    {
        if (speed > 0f) _resumeSpeed = speed;
        SpeedMultiplier = speed;
    }

    public SquadState? GetSquad(string id) => _squadsById.TryGetValue(id, out var sq) ? sq : null;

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
        using (PerfProbe.Time(PerfSection.Sim_Artillery)) Artillery.Step(this, dt);
        UpdateBatteryExposure(dt);
        StepPendingMortars(dt);
        StepSquadSmoke(dt);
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
        using (PerfProbe.Time(PerfSection.Sim_Ai))
        {
            if (AiOverride is not null)
                AiOverride(this, dt); // playtests: both sides commanded externally
            else
            {
                var aiSide = NationInfo.Opponent(Setup.PlayerSide);
                BattleAi.Update(this, aiSide);
            }
        }
        using (PerfProbe.Time(PerfSection.Sim_Movement))
        {
            UpdateMovement(dt);
            foreach (var sq in Squads)
                if (sq.IsAlive) UpdateFormation(sq, dt);
        }
        PushOverTrees();
        CrushWire();
        UpdateHastyDigging(dt);
        using (PerfProbe.Time(PerfSection.Sim_Cover)) UpdateCoverStates();
        UpdateGoneToGround(dt);
        UpdateFlankTimers(dt);
        using (PerfProbe.Time(PerfSection.Sim_Combat)) UpdateCombat(dt);
        UpdateMoraleAndSuppression(dt);
        UpdateTrenchRepair(dt);
        UpdateObjectives(dt);
        CheckVictory(dt);
    }

    private static Vec2 ClampToField(Vec2 p) =>
        new(Math.Clamp(p.X, -FieldHalfWidth, FieldHalfWidth), Math.Clamp(p.Z, -FieldHalfDepth, FieldHalfDepth));
}
