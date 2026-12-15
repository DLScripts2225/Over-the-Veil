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

public enum OrderKind { Hold, Move, Attack, Garrison }

public sealed class TrenchSegment
{
    public string Id { get; }
    public Alliance Side { get; }
    public Vec2 Center { get; }
    public float HalfWidth { get; }
    public string? OccupantSquadId { get; set; }
    public bool IsDestroyed { get; set; }

    public TrenchSegment(string id, Alliance side, Vec2 center, float halfWidth = 6.5f)
    {
        Id = id;
        Side = side;
        Center = center;
        HalfWidth = halfWidth;
    }
}

public sealed class BattleObjective
{
    public string Id { get; }
    public string Name { get; }
    public Vec2 Position { get; }
    public Alliance? Controller { get; set; }
    public float CaptureProgress { get; set; } // -1 (CentralPowers) .. +1 (Entente)

    public BattleObjective(string id, string name, Vec2 position)
    {
        Id = id;
        Name = name;
        Position = position;
    }
}

public sealed class SquadState
{
    public string Id { get; }
    public int SpecIndex { get; }
    public Alliance Side { get; }
    public UnitDefinition Def { get; }

    public Vec2 Position { get; set; }
    public Vec2 Facing { get; set; }
    public Vec2 TargetPos { get; set; }
    public OrderKind Order { get; set; } = OrderKind.Hold;
    public string? TargetSquadId { get; set; }
    public string? GarrisonTrenchId { get; set; }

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

    public bool IsAlive => AliveModels > 0;
    public bool IsCombatEffective => IsAlive && !IsRouted;
    public bool IsInTrench => GarrisonTrenchId is not null;
    public bool IsStationary => Order == OrderKind.Hold || (Order == OrderKind.Garrison && Position.DistanceTo(TargetPos) <= 0.4f);
    public bool FlankAssigned { get; set; }
    public bool IsConcealed => ConcealedTimer > 0f || (Def.Has(UnitTrait.ShroudStep) && Suppression < 35f);

    public SquadState(string id, int specIndex, Alliance side, UnitDefinition def, int models, Vec2 pos, Vec2 facing)
    {
        Id = id;
        SpecIndex = specIndex;
        Side = side;
        Def = def;
        AliveModels = Math.Clamp(models, 0, def.ModelCount);
        CurrentModelHp = def.HpPerModel;
        Morale = def.IsUnbreakable ? 100f : def.Morale;
        Position = pos;
        TargetPos = pos;
        Facing = facing;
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
        AliveModels = Math.Min(Def.ModelCount, AliveModels + count);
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
