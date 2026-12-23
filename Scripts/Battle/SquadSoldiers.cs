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
        using (PerfProbe.Time(PerfSection.Soldiers_Grid))
        {
            _grid.Clear();
            foreach (var s in _squads) s.Locomotion.RegisterInGrid(_grid);
        }
        foreach (var s in _squads) s.Tick(sim, _grid);
    }
}

/// <summary>Chooses where each man of one squad should stand and walks him there. Visual only.</summary>
public sealed class SquadSoldiers
{
    public SquadState Squad { get; }
    public SoldierLocomotion Locomotion { get; }
    public bool InColumn => Squad.March.InColumn;

    /// <summary>Men who fell or stood up since the view last cleared these lists.</summary>
    public List<int> Died { get; } = new();
    public List<int> Revived { get; } = new();

    private readonly Func<float, float, float> _height;
    private readonly uint _seed;
    private readonly int _variants;
    private SoldierSlot[] _line = Array.Empty<SoldierSlot>();
    private SoldierSlot[] _column = Array.Empty<SoldierSlot>();
    private bool _needsNewPlaces;
    private float _placedYaw;
    private float _holdBack;
    private bool _wasInColumn;
    private WorldSoldierSlot[]? _trenchSlots;
    private string? _trenchId;
    private Vec2 _heldAt;
    private int _holdSide = 1;
    private float _engagedTimer;
    private float? _enemyYaw;
    private TerrainField.Crater? _hole;
    private float _holeYaw;
    private float[]? _holeDown;

    /// <summary>The men are settled around the rim of a shell hole.</summary>
    public bool InShellHole => _hole is not null;

    /// <summary>Everyone on foot or horseback, armoured or not. Only vehicles, guns and the Golem move as one block.</summary>
    public static bool MovesAsMen(UnitDefinition def) =>
        !def.Has(UnitTrait.Artillery) && def.VisualTag is not ("gb_tank" or "ah_golem");

    public SquadSoldiers(BattleSim sim, SquadState squad, Func<float, float, float> height, int variantCount = 2)
    {
        Squad = squad;
        _height = height;
        _variants = variantCount;
        _seed = FormationLayout.Seed(squad.Id);
        int count = squad.Def.ModelCount;
        BuildShapes(count);
        _placedYaw = MathF.Atan2(squad.FormationFacing.X, squad.FormationFacing.Z);
        Locomotion = new SoldierLocomotion(squad.Id, count, squad.Position.X, squad.Position.Z,
            MathF.Atan2(squad.Facing.X, squad.Facing.Z), _line) { AvoidWalls = true };
        Locomotion.SyncAliveCount(squad.AliveModels, squad.Facing.X, squad.Facing.Z);
        Locomotion.CloseRanks();
        ChoosePlaces(sim);
        Locomotion.SnapToPlaces(height);
    }

    public void Tick(BattleSim sim, SoldierSpatialGrid grid)
    {
        Locomotion.SyncAliveCount(Math.Min(Squad.AliveModels, Locomotion.Capacity), Squad.Facing.X, Squad.Facing.Z, Died, Revived);
        ChoosePlaces(sim);
        FaceTheEnemy(sim);
        Locomotion.PlaceDown = InShellHole ? _holeDown : null;
        if (InShellHole) Locomotion.FaceYaw = null; // each man keeps to his part of the rim

        bool moving = Squad.CurrentSpeed > 0.15f && !Squad.IsInTrench;
        bool crouched = Squad.CurrentCover != CoverState.Open || (Squad.Suppression >= 45f && !Squad.Def.Has(UnitTrait.Unbreakable));
        Locomotion.Posture = Squad.BuriedTimer > 0f ? GroundPosture.AllProne
            : !Squad.IsGoneToGround ? GroundPosture.Standing
            : Squad.Stance == UnitStance.DugIn || Squad.IsPinned ? GroundPosture.AllProne : GroundPosture.Mixed;
        bool aiming = Squad.FireFlashTimer > 0f && !Squad.LastFireWasMelee;
        float maxSpeed = MathF.Max(1.8f, MathF.Max(Squad.Def.Speed, Squad.CurrentSpeed) * 1.35f);
        Locomotion.Step(BattleClock.FixedTick, maxSpeed, moving, crouched, aiming, grid, _height);
    }

    /// <summary>False while this man is still under a collapsed pillbox. They come out one by one.</summary>
    public bool IsInSight(int i) => Squad.BuriedTimer <= FormationLayout.Hash01(_seed, i, 13) * BattleSim.DigOutSeconds * 0.5f;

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
        Locomotion.Trail = null;
        Locomotion.PackedTight = false;
        var held = _hole;
        _hole = null;
        if (Squad.BuriedTimer > 0f) return; // under the rubble, where the roof caught them
        if (Squad.IsInTrench && sim.Trenches.Find(t => t.Id == Squad.GarrisonTrenchId) is { } segment)
        {
            bool fresh = _trenchSlots is null || _trenchId != segment.Id;
            if (fresh)
            {
                _trenchSlots = segment.Pillbox is { } box
                    ? PillboxInterior.Places(Locomotion.Capacity, _seed, box.Def, _variants)
                    : FormationLayout.BuildTrenchSlotsOnLine(Locomotion.Capacity, _seed, segment, FormationLayout.FindFireLineFor(segment, sim.Layout.FireLines), _variants);
                _trenchId = segment.Id;
            }
            Locomotion.UpdateWorldTargets(_trenchSlots!, fresh);
            return;
        }
        Locomotion.PackedTight = Squad.March.Blend > 0.5f;
        if (HoldOnTrenchFloor(sim) || HoldShellHole(sim, held)) return;
        Locomotion.Trail = Squad.March;
        if (_trenchSlots is not null) _needsNewPlaces = true;
        _trenchSlots = null;
        _trenchId = null;
        PlaceOnTheMarch();
    }

    /// <summary>
    /// A squad halted on an empty stretch of trench spreads out along its floor. If the trench is still manned, it
    /// lines the lip on its own side instead.
    /// </summary>
    private bool HoldOnTrenchFloor(BattleSim sim)
    {
        _holdSide = Squad.Side == Alliance.Entente ? -1 : 1;
        if (Squad.March.IsTravelling || Squad.IsRouted) return false;
        TrenchLine? on = null;
        foreach (var line in TrenchLines.All)
            if (line.IsOnFloor(Squad.Position.X, Squad.Position.Z, 0.95f)) on = line;
        if (on is null) return false;
        float half = SquadMarch.FloorHalfWidth(Squad.FootprintHalfWidth);
        foreach (var other in sim.Squads)
            if (other.Id != Squad.Id && other.IsAlive && other.IsInTrench && MathF.Abs(other.Position.Z - Squad.Position.Z) < 4f
                && MathF.Abs(other.Position.X - Squad.Position.X) < half + 6f) return false;

        bool fresh = _trenchSlots is null || _trenchId != HeldFloor || _heldAt.DistanceTo(Squad.Position) > 1.5f;
        if (fresh)
        {
            _heldAt = Squad.Position;
            _trenchId = HeldFloor;
            var stretch = new TrenchSegment(HeldFloor, on.FrontDir > 0f ? Alliance.Entente : Alliance.CentralPowers,
                new Vec2(Squad.Position.X, on.CenterZ(Squad.Position.X)), half);
            _trenchSlots = FormationLayout.BuildTrenchSlotsOnLine(Locomotion.Capacity, _seed, stretch, on, _variants);
            float front = Squad.HoldFacing is { } f ? MathF.Atan2(f.X, f.Z) : Squad.Side == Alliance.Entente ? 0f : MathF.PI;
            float turn = front - (on.FrontDir >= 0f ? 0f : MathF.PI);
            for (int i = 0; i < _trenchSlots.Length; i++) _trenchSlots[i] = _trenchSlots[i] with { Yaw = _trenchSlots[i].Yaw + turn };
        }
        Locomotion.UpdateWorldTargets(_trenchSlots!, fresh);
        return true;
    }

    private const string HeldFloor = "held-floor", HeldHole = "held-hole";

    /// <summary>Riflemen halted in a shell hole gather round its rim, and shift round it when they are engaged from another side.</summary>
    private bool HoldShellHole(BattleSim sim, TerrainField.Crater? held)
    {
        if (Squad.March.IsTravelling || Squad.IsRouted || Squad.HasGarrisonOrder || !ShellHole.Suits(Squad.Def)) return false;
        // A new hole beside theirs does not tempt them out of it.
        if (held is { } old && Squad.Position.DistanceTo(new Vec2(old.X, old.Z)) > old.Radius) held = null;
        if ((held ?? ShellHole.At(sim, Squad.Position)) is not { } hole) return false;
        var front = Squad.HoldFacing ?? new Vec2(0f, Squad.Side == Alliance.Entente ? 1f : -1f);
        float yaw = _enemyYaw ?? MathF.Atan2(front.X, front.Z);
        bool fresh = held is null || _trenchId != HeldHole || MathF.Abs(MathF.IEEERemainder(yaw - _holeYaw, MathF.Tau)) > 0.8f;
        if (fresh)
        {
            _holeYaw = yaw;
            _trenchId = HeldHole;
            (_trenchSlots, _holeDown) = ShellHole.Places(hole, new Vec2(MathF.Sin(yaw), MathF.Cos(yaw)), Locomotion.Capacity, _seed);
            for (int i = 0; i < _trenchSlots.Length; i++)
            {
                float x = _trenchSlots[i].X, z = _trenchSlots[i].Z;
                SoldierGround.ClearPlace(new Vec2(hole.X, hole.Z), _holdSide, ref x, ref z);
                _trenchSlots[i] = _trenchSlots[i] with { X = x, Z = z };
            }
        }
        _hole = hole;
        Locomotion.UpdateWorldTargets(_trenchSlots!, fresh);
        return true;
    }

    /// <summary>
    /// Line and column share the same numbered places, so changing between them is a smooth reshaping:
    /// each man's place slides from his spot in the line to a spot on the path the squad is walking.
    /// </summary>
    private void PlaceOnTheMarch()
    {
        if (_column.Length != Locomotion.PlacesInUse) BuildShapes(Locomotion.PlacesInUse);

        var march = Squad.March;
        float blend = march.Blend * march.Blend * (3f - 2f * march.Blend);
        float sin = Squad.FormationFacing.X, cos = Squad.FormationFacing.Z;
        float yaw = MathF.Atan2(sin, cos);
        // Stop with the head of the column at the destination instead of marching past it.
        if (blend <= 0f || march.EndsIn is not null) _holdBack = 0f;
        else if (Squad.Waypoints.Count > 0) _holdBack = MathF.Max(0f, march.HalfLength - SquadMarch.RouteLeft(Squad));

        if (march.InColumn && !_wasInColumn && march.Blend < 0.15f) PairPlaces();
        _wasInColumn = march.InColumn;

        for (int i = 0; i < _column.Length; i++)
        {
            ref readonly var line = ref _line[i];
            float x = Squad.Position.X + cos * line.X + sin * line.Z;
            float z = Squad.Position.Z - sin * line.X + cos * line.Z;
            if (blend < 1f) SoldierGround.ClearPlace(Squad.Position, _holdSide, ref x, ref z);
            if (blend > 0f)
            {
                var (fileX, fileZ) = ColumnPlace(_column[i]);
                x += (fileX - x) * blend;
                z += (fileZ - z) * blend;
            }
            Locomotion.SetPlace(i, x, z, yaw + line.Yaw);
        }

        float turned = MathF.Abs(MathF.Atan2(MathF.Sin(yaw - _placedYaw), MathF.Cos(yaw - _placedYaw)));
        if (_needsNewPlaces || (blend <= 0f && turned > 1.2f)) Locomotion.ReassignSlots(_column.Length);
        if (_needsNewPlaces || blend > 0f || turned > 1.2f) _placedYaw = yaw;
        _needsNewPlaces = false;
    }

    /// <summary>Lays out the line and column for the men still standing and pairs them up by shortest walk.</summary>
    private void BuildShapes(int men)
    {
        _line = FormationLayout.Build(Squad.Def.ModelCount, _seed, _variants)[..men];
        int cols = FormationLayout.Columns(Squad.Def.ModelCount);
        int rear = men / cols * cols, inRear = men - rear;
        for (int i = rear; i < men; i++) // centre an unfilled rear rank
            _line[i] = _line[i] with { X = _line[i].X + (cols - inRear) * 0.5f * FormationLayout.Spacing(Squad.Def.ModelCount) };

        _column = FormationLayout.BuildColumn(men, _seed, _variants);
        Squad.March.SetColumnSize(men);
        PairPlaces();
    }

    /// <summary>Gives each man in the line the column place nearest to him, so the squad files off without crossing over.</summary>
    private void PairPlaces()
    {
        int men = _column.Length;
        float sin = Squad.FormationFacing.X, cos = Squad.FormationFacing.Z;
        var line = new Vec2[men];
        var file = new Vec2[men];
        for (int i = 0; i < men; i++)
        {
            line[i] = new Vec2(Squad.Position.X + cos * _line[i].X + sin * _line[i].Z, Squad.Position.Z - sin * _line[i].X + cos * _line[i].Z);
            var (x, z) = ColumnPlace(_column[i]);
            file[i] = new Vec2(x, z);
        }
        if (Locomotion is not null) // go by where the men really are, once there are any
            foreach (var man in Locomotion.Soldiers)
                if (man.Alive && man.AssignedSlot >= 0 && man.AssignedSlot < men) line[man.AssignedSlot] = new Vec2(man.WorldX, man.WorldZ);
        bool changed = true;
        for (int pass = 0; pass < 12 && changed; pass++)
        {
            changed = false;
            for (int a = 0; a < men; a++)
                for (int b = a + 1; b < men; b++)
                    if ((line[a] - file[b]).LengthSq + (line[b] - file[a]).LengthSq + 1e-3f < (line[a] - file[a]).LengthSq + (line[b] - file[b]).LengthSq)
                    {
                        (_column[a], _column[b]) = (_column[b], _column[a]);
                        (file[a], file[b]) = (file[b], file[a]);
                        changed = true;
                    }
        }
    }

    private (float X, float Z) ColumnPlace(in SoldierSlot file)
    {
        float along = file.Z - _holdBack;
        var on = Squad.March.PointOnPath(Squad, along);
        var dir = (Squad.March.PointOnPath(Squad, along + 0.7f) - Squad.March.PointOnPath(Squad, along - 0.7f)).Normalized();
        float x = on.X + dir.Z * file.X, z = on.Z - dir.X * file.X;
        SoldierGround.KeepBeside(on, ref x, ref z);
        return (x, z);
    }

    /// <summary>Men who have stopped turn toward whoever the squad is fighting. Small shifts are ignored so nobody fidgets.</summary>
    private void FaceTheEnemy(BattleSim sim)
    {
        _engagedTimer = Squad.FireFlashTimer > 0f ? 4f : _engagedTimer - BattleClock.FixedTick;
        var enemy = _engagedTimer > 0f && Squad.LastFireTargetId is { } id ? sim.GetSquad(id) : null;
        if (enemy is null)
        {
            Locomotion.FaceYaw = null;
            if (!InShellHole) _enemyYaw = null; // in a hole they keep watching where the last fight was
            return;
        }
        var to = enemy.Position - Squad.Position;
        if (to.LengthSq < 1f) return;
        float yaw = MathF.Atan2(to.X, to.Z);
        _enemyYaw = yaw;
        if (Locomotion.FaceYaw is { } old && MathF.Abs(MathF.Atan2(MathF.Sin(yaw - old), MathF.Cos(yaw - old))) < 0.35f) return;
        Locomotion.FaceYaw = yaw;
    }
}
