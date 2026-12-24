namespace OverTheVeil.Battle;

using OverTheVeil.Core;

public readonly record struct Vec2(float X, float Z)
{
    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Z + b.Z);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Z - b.Z);
    public static Vec2 operator *(Vec2 a, float s) => new(a.X * s, a.Z * s);
    public float LengthSq => X * X + Z * Z;
    public float Length => MathF.Sqrt(LengthSq);
    public Vec2 Normalized() => Length > 1e-5f ? new(X / Length, Z / Length) : new(0f, 1f);
    public float DistanceTo(Vec2 o) => (this - o).Length;
}

public enum OrderKind { Hold, Move, Attack, Garrison, Assault }

public enum UnitStance { Standard, HoldFire, DugIn, Charge, FallBack }

public enum SquadMortarKind { None, HighExplosive, Smoke }

public enum CoverState { Open, Crater, HastyTrench, Trench, Pillbox, BreachedPillbox }

public sealed record QueuedMortarOrder(SquadMortarKind Kind, Vec2 TargetPos);

public sealed record PendingMortarImpact(
    Vec2 TargetPos,
    SquadMortarKind Kind,
    float Remaining,
    float Radius);

public sealed record PendingSpellOrder(Alliance Side, string SpellId, Vec2 Center);

public readonly record struct DynamicCraterEntry(float X, float Z, float Radius, float Depth);

public sealed class ReserveEntry
{
    public string Id { get; }
    public Alliance Side { get; }
    public string UnitId { get; }
    public int ModelCount { get; }
    public bool Deployed { get; set; }

    /// <summary>The squad this entry became, once it was called up.</summary>
    public SquadState? Squad { get; set; }

    /// <summary>Men still alive, in the rear or on the field.</summary>
    public int MenLeft => Squad?.AliveModels ?? ModelCount;

    public ReserveEntry(string id, Alliance side, string unitId, int modelCount)
    {
        Id = id;
        Side = side;
        UnitId = unitId;
        ModelCount = modelCount;
    }
}

public sealed class TrenchSegment
{
    public string Id { get; }
    public Alliance Side { get; }
    public Vec2 Center { get; }
    public float HalfWidth { get; }
    public bool IsHasty { get; }
    public string? OccupantSquadId { get; set; }
    public bool IsDestroyed { get; set; }
    /// <summary>1 = sound, 0 = blown in. Shells wear a trench down instead of erasing it in one hit.</summary>
    public float Integrity { get; set; } = 1f;
    /// <summary>The strongpoint this position is inside, if it is not a trench at all.</summary>
    public BattleStructure? Pillbox { get; init; }
    public bool IsPillbox => Pillbox is not null;

    /// <summary>Any infantry can line a trench, but only men on foot who can shoot are of use behind a slit.</summary>
    public bool Suits(UnitDefinition def) => !IsPillbox || (def.CanGarrison && def.HasRanged && !def.Has(UnitTrait.Cavalry));

    public TrenchSegment(string id, Alliance side, Vec2 center, float halfWidth = 6.5f, bool isHasty = false)
    {
        Id = id;
        Side = side;
        Center = center;
        HalfWidth = halfWidth;
        IsHasty = isHasty;
    }
}

public enum ObjectiveKind { FrontSector, CommandTrench }

public enum ObjectiveCaptureState { Held, Capturing, Contested, Reclaiming }

public sealed class BattleObjective
{
    public string Id { get; }
    public string Name { get; }
    public Vec2 Position { get; }
    public ObjectiveKind Kind { get; }
    public Alliance? Controller { get; set; }
    public float CaptureProgress { get; set; } // 0 (Defender held) .. 1 (Attacker captured)
    public ObjectiveCaptureState CaptureState { get; set; } = ObjectiveCaptureState.Held;
    public bool BreakthroughRefundClaimed { get; set; }
    public int AttackersInZone { get; set; }
    public int DefendersInZone { get; set; }

    public BattleObjective(
        string id,
        string name,
        Vec2 position,
        ObjectiveKind kind = ObjectiveKind.FrontSector,
        Alliance? initialController = null)
    {
        Id = id;
        Name = name;
        Position = position;
        Kind = kind;
        Controller = initialController;
    }
}

public sealed class SquadState
{
    public string Id { get; }
    public int SpecIndex { get; }
    public Alliance Side { get; }
    public UnitDefinition Def { get; }

    public Vec2 Position { get; set; }
    public Vec2 PrevPosition { get; set; }
    public Vec2 Facing { get; set; }
    public Vec2 PrevFacing { get; set; }
    public float CurrentSpeed { get; set; }
    public Vec2 Velocity { get; set; }
    public Vec2 TargetPos { get; set; }
    public OrderKind Order { get; set; } = OrderKind.Hold;
    public UnitStance Stance { get; set; } = UnitStance.Standard;
    public string? TargetSquadId { get; set; }
    public string? GarrisonTrenchId { get; set; }
    public bool IsGarrisoned { get; set; }
    public bool HasGarrisonOrder => GarrisonTrenchId is not null;
    public float FootprintHalfWidth { get; }
    public float FootprintHalfDepth { get; }
    public List<Vec2> Waypoints { get; } = new();
    public int WaypointIndex { get; set; }
    /// <summary>Where the squad has walked and which narrow places lie ahead; decides line or column.</summary>
    public SquadMarch March { get; } = new();
    /// <summary>Direction the line is dressed on. Follows travel smoothly, then returns to the front when halted. Visual and spacing only: flanking uses <see cref="Facing"/>.</summary>
    public Vec2 FormationFacing { get; set; }
    /// <summary>Line direction to take up after the current move, when the player dragged one out.</summary>
    public Vec2? HoldFacing { get; set; }

    public int StartingModels { get; }

    /// <summary>Riflemen who came with a battery (see BattleSim.GunCover), not a regiment of the army.</summary>
    public bool IsEscort { get; set; }
    public string Name => IsEscort ? "Gun Escort" : Def.Name;
    public int FullStrength => IsEscort ? StartingModels : Def.ModelCount;
    public int AliveModels { get; set; }
    public float CurrentModelHp { get; set; }
    public float Morale { get; set; }
    public float Suppression { get; set; } // 0..100
    public bool IsRouted { get; set; }
    public float FireFlashTimer { get; set; }
    public string? LastFireTargetId { get; set; }
    public bool LastFireWasMelee { get; set; }
    public float AegisTimer { get; set; }
    public float ConcealedTimer { get; set; }
    public float HexSurgeTimer { get; set; }
    public float CorrodedTimer { get; set; }
    public float BlindedTimer { get; set; }
    /// <summary>Counts down while the survivors of a collapsed pillbox dig themselves out: no moving, no firing.</summary>
    public float BuriedTimer { get; set; }
    public int HeMortarAmmo { get; set; }
    public int SmokeMortarAmmo { get; set; }
    public float MortarCooldown { get; set; }
    public QueuedMortarOrder? PendingMortar { get; set; }

    /// <summary>Smoke grenades left; only the attacker's infantry has any (BattleSim.SquadSmoke).</summary>
    public int SmokeCharges { get; set; }
    public float SmokeCooldown { get; set; }
    /// <summary>Where the squad is about to throw smoke, once it is close enough or the pause ends.</summary>
    public Vec2? PendingSmoke { get; set; }
    /// <summary>Set while the squad walks up to throw smoke.</summary>
    public OrderToResume? ResumeAfterSmoke { get; set; }
    /// <summary>On a move, halts to fight enemies it meets (BattleSim.AttackMove).</summary>
    public bool IsAttackMove { get; set; }
    /// <summary>Halted on an attack-move to fire.</summary>
    public bool IsEngaging { get; set; }

    public bool IsDiggingHastyTrench { get; set; }
    public Vec2 DigTargetPos { get; set; }
    public float DigElapsed { get; set; }
    public float DigDuration { get; set; }
    public float DigProgress => IsDiggingHastyTrench && DigDuration > 0f ? Math.Clamp(DigElapsed / DigDuration, 0f, 1f) : 0f;
    public bool CanDigHastyTrench => !Def.Has(UnitTrait.Artillery) && !Def.Has(UnitTrait.Armored) && !Def.Has(UnitTrait.ColossusTerror);

    public bool HasFrontlineMortar => !Def.Has(UnitTrait.Artillery) && !Def.Has(UnitTrait.Armored) && !Def.Has(UnitTrait.ColossusTerror);

    public bool IsAlive => AliveModels > 0;
    public bool IsCombatEffective => IsAlive && !IsRouted;
    /// <summary>Counts when a sector is defended. The Golem cannot win ground, but it bars the way until it has lost half its health.</summary>
    public bool BarsGround => Def.CanHoldGround || (Def.Has(UnitTrait.ColossusTerror) && TotalHp >= Def.TotalHp * 0.5f);
    public bool IsPinned => Suppression >= 85f && HexSurgeTimer <= 0f;
    public bool IsInTrench => GarrisonTrenchId is not null && IsGarrisoned;
    public bool IsStationary => Order == OrderKind.Hold || IsEngaging || (Order == OrderKind.Garrison && IsGarrisoned);
    /// <summary>Guns standing still are in a sandbagged pit; on the move they have no cover.</summary>
    public bool IsInGunPit => Def.Has(UnitTrait.Artillery) && IsCombatEffective && IsStationary && CurrentSpeed < 0.15f;
    public bool FlankAssigned { get; set; }
    /// <summary>Runs while enemies fire at the squad from its front (BattleSim.Flanking).</summary>
    public float FrontFireTimer { get; set; }
    /// <summary>Runs while the squad is hit from the side or rear, by the enemy named below.</summary>
    public float FlankedTimer { get; set; }
    public string? FlankedById { get; set; }
    public bool IsHitFromRear { get; set; }
    public bool IsFlanked => FlankedTimer > 0f && IsAlive;
    /// <summary>Halted outside a trench long enough to lie down or kneel (BattleSim.GoToGround).</summary>
    public bool IsGoneToGround { get; set; }
    public float HaltedSeconds { get; set; }
    /// <summary>Among standing trees (BattleSim.Trees).</summary>
    public bool IsInWoods { get; set; }
    /// <summary>Close to a wall or building that still stands (BattleSim.Structures).</summary>
    public bool IsByWalls { get; set; }
    /// <summary>Seconds since the squad last fired or was fired at in earnest.</summary>
    public float QuietSeconds { get; set; }
    /// <summary>Shoring up its own trench (BattleSim.TrenchRepair).</summary>
    public bool IsRepairing { get; set; }
    /// <summary>What is left of the trench it holds, 1 when sound or when it holds none.</summary>
    public float TrenchCondition { get; set; } = 1f;
    public bool IsConcealed => ConcealedTimer > 0f || (Def.Has(UnitTrait.ShroudStep) && Suppression < 35f);
    public CoverState CurrentCover { get; set; } = CoverState.Open;
    public string ArtilleryStatusTag { get; set; } = "";

    public SquadState(string id, int specIndex, Alliance side, UnitDefinition def, int models, Vec2 pos, Vec2 facing)
    {
        Id = id;
        SpecIndex = specIndex;
        Side = side;
        Def = def;
        AliveModels = Math.Clamp(models, 0, def.ModelCount);
        StartingModels = Math.Max(1, AliveModels);
        CurrentModelHp = def.HpPerModel;
        Morale = def.IsUnbreakable ? 100f : def.Morale;
        Position = pos;
        PrevPosition = pos;
        TargetPos = pos;
        Facing = facing;
        PrevFacing = facing;
        bool isLarge = def.Has(UnitTrait.Armored) || def.Has(UnitTrait.Artillery) || def.Has(UnitTrait.ColossusTerror);
        var fp = FormationLayout.ComputeFootprint(def.ModelCount, FormationLayout.Seed(id), isLarge);
        FootprintHalfWidth = fp.HalfWidth;
        FootprintHalfDepth = fp.HalfDepth;
        FormationFacing = facing;
        March.SetColumnSize(AliveModels);
        if (HasFrontlineMortar)
        {
            HeMortarAmmo = 3;
            SmokeMortarAmmo = 3;
        }
    }

    public float TotalHp => AliveModels <= 0 ? 0f : (AliveModels - 1) * Def.HpPerModel + CurrentModelHp;

    public int ApplyDamage(float dmg)
    {
        if (dmg <= 0f || AliveModels <= 0) return 0;
        int before = AliveModels;
        float remaining = dmg;
        while (remaining > 0f && AliveModels > 0)
        {
            if (remaining < CurrentModelHp)
            {
                CurrentModelHp -= remaining;
                remaining = 0f;
            }
            else
            {
                remaining -= CurrentModelHp;
                AliveModels--;
                CurrentModelHp = AliveModels > 0 ? Def.HpPerModel : 0f;
            }
        }
        return before - AliveModels;
    }

    public void HealModels(int count)
    {
        if (count <= 0) return;
        AliveModels = Math.Max(AliveModels, Math.Min(StartingModels, AliveModels + count));
        if (AliveModels > 0 && CurrentModelHp <= 0f) CurrentModelHp = Def.HpPerModel;
    }
}

public sealed class ActiveSpellZone
{
    public string SpellId { get; }
    public Alliance Caster { get; }
    public Vec2 Center { get; }
    public float Radius { get; }
    public float Remaining { get; set; }

    public ActiveSpellZone(string spellId, Alliance caster, Vec2 center, float radius, float duration)
    {
        SpellId = spellId;
        Caster = caster;
        Center = center;
        Radius = radius;
        Remaining = duration;
    }
}
