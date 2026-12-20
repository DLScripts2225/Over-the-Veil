namespace OverTheVeil.Battle;

using OverTheVeil.Core;

/// <summary>A soldier as he should be drawn between two fixed steps.</summary>
public readonly record struct DrawnSoldier(float X, float Y, float Z, float Heading, float StridePhase, float StepLength);

/// <summary>
/// Moves every infantry squad's soldiers once per simulation tick, so they behave the same at any frame rate.
/// Pure C#: the battle screen draws the result and the tests measure it.
/// </summary>
public sealed class SoldierMotion
{
    private readonly SoldierSpatialGrid _grid = new();
    private readonly List<SquadSoldiers> _squads = new();

    public void Add(SquadSoldiers squad) => _squads.Add(squad);

    public void Tick(BattleSim sim)
    {
        _grid.Clear();
        foreach (var s in _squads) s.Locomotion.RegisterInGrid(_grid);
        foreach (var s in _squads) s.Tick(sim, _grid);
    }
}

/// <summary>Chooses where each man of one squad should stand and walks him there. Visual only.</summary>
public sealed class SquadSoldiers
{
    public SquadState Squad { get; }
    public SoldierLocomotion Locomotion { get; }
    public bool InColumn => Locomotion.CurrentMode == FormationMode.NarrowColumn;

    /// <summary>Men who fell or stood up since the view last cleared these lists.</summary>
    public List<int> Died { get; } = new();
    public List<int> Revived { get; } = new();

    private readonly Func<float, float, float> _height;
    private readonly uint _seed;
    private readonly int _variants;
    private readonly SoldierSlot[] _open;
    private readonly SoldierSlot[] _column;
    private WorldSoldierSlot[]? _trenchSlots;
    private string? _trenchId;
    private float _engagedTimer;

    public SquadSoldiers(BattleSim sim, SquadState squad, Func<float, float, float> height, int variantCount = 2)
    {
        Squad = squad;
        _height = height;
        _variants = variantCount;
        _seed = FormationLayout.Seed(squad.Id);
        int count = squad.Def.ModelCount;
        _open = FormationLayout.Build(count, _seed, variantCount);
        _column = FormationLayout.BuildColumn(count, _seed, variantCount);
        Locomotion = new SoldierLocomotion(squad.Id, count, squad.Position.X, squad.Position.Z,
            MathF.Atan2(squad.Facing.X, squad.Facing.Z), _open);
        Locomotion.SyncAliveCount(squad.AliveModels, squad.Facing.X, squad.Facing.Z);
        ChoosePlaces(sim);
        Locomotion.CloseRanks();
        Locomotion.SnapToPlaces(height);
    }

    public void Tick(BattleSim sim, SoldierSpatialGrid grid)
    {
        Locomotion.SyncAliveCount(Math.Min(Squad.AliveModels, Locomotion.Capacity), Squad.Facing.X, Squad.Facing.Z, Died, Revived);
        ChoosePlaces(sim);
        FaceTheEnemy(sim);

        bool moving = Squad.CurrentSpeed > 0.15f && !Squad.IsInTrench;
        bool crouched = Squad.CurrentCover != CoverState.Open || (Squad.Suppression >= 45f && !Squad.Def.Has(UnitTrait.Unbreakable));
        bool aiming = Squad.FireFlashTimer > 0f && !Squad.LastFireWasMelee;
        float maxSpeed = MathF.Max(1.8f, MathF.Max(Squad.Def.Speed, Squad.CurrentSpeed) * 1.35f);
        Locomotion.Step(BattleClock.FixedTick, maxSpeed, moving, crouched, aiming, grid, _height);
    }

    public DrawnSoldier PoseOf(int i, float alpha)
    {
        ref readonly var m = ref Locomotion.Soldiers[i];
        float turn = MathF.Atan2(MathF.Sin(m.Heading - m.PrevHeading), MathF.Cos(m.Heading - m.PrevHeading));
        return new DrawnSoldier(
            m.PrevX + (m.WorldX - m.PrevX) * alpha,
            m.PrevY + (m.VisualY - m.PrevY) * alpha,
            m.PrevZ + (m.WorldZ - m.PrevZ) * alpha,
            m.PrevHeading + turn * alpha,
            m.PrevStridePhase + (m.StridePhase - m.PrevStridePhase) * alpha,
            m.PrevStepLength + (m.StepLength - m.PrevStepLength) * alpha);
    }

    private void ChoosePlaces(BattleSim sim)
    {
        if (Squad.IsInTrench && sim.Trenches.Find(t => t.Id == Squad.GarrisonTrenchId) is { } segment)
        {
            if (_trenchSlots is null || _trenchId != segment.Id)
            {
                var line = FormationLayout.FindFireLineFor(segment, sim.Layout.FireLines);
                _trenchSlots = FormationLayout.BuildTrenchSlotsOnLine(Locomotion.Capacity, _seed, segment, line, _variants);
                _trenchId = segment.Id;
            }
            Locomotion.UpdateWorldTargets(_trenchSlots);
            return;
        }
        _trenchSlots = null;
        _trenchId = null;
        bool narrow = BattlePathfinder.IsInNarrowCorridor(Squad.Position, sim.Layout);
        Locomotion.UpdateLocalTargets(narrow ? FormationMode.NarrowColumn : FormationMode.OpenLine,
            Squad.Position.X, Squad.Position.Z, MathF.Atan2(Squad.Facing.X, Squad.Facing.Z), narrow ? _column : _open);
    }

    /// <summary>Men who have stopped turn toward whoever the squad is fighting. Small shifts are ignored so nobody fidgets.</summary>
    private void FaceTheEnemy(BattleSim sim)
    {
        _engagedTimer = Squad.FireFlashTimer > 0f ? 4f : _engagedTimer - BattleClock.FixedTick;
        var enemy = _engagedTimer > 0f && Squad.LastFireTargetId is { } id ? sim.GetSquad(id) : null;
        if (enemy is null)
        {
            Locomotion.FaceYaw = null;
            return;
        }
        var to = enemy.Position - Squad.Position;
        if (to.LengthSq < 1f) return;
        float yaw = MathF.Atan2(to.X, to.Z);
        if (Locomotion.FaceYaw is { } old && MathF.Abs(MathF.Atan2(MathF.Sin(yaw - old), MathF.Cos(yaw - old))) < 0.35f) return;
        Locomotion.FaceYaw = yaw;
    }
}
