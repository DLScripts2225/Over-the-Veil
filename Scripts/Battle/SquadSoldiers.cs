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
        BuildShapes(count);
        _placedYaw = MathF.Atan2(squad.FormationFacing.X, squad.FormationFacing.Z);
        Locomotion = new SoldierLocomotion(squad.Id, count, squad.Position.X, squad.Position.Z,
            MathF.Atan2(squad.Facing.X, squad.Facing.Z), _line);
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
            bool fresh = _trenchSlots is null || _trenchId != segment.Id;
            if (fresh)
            {
                var line = FormationLayout.FindFireLineFor(segment, sim.Layout.FireLines);
                _trenchSlots = FormationLayout.BuildTrenchSlotsOnLine(Locomotion.Capacity, _seed, segment, line, _variants);
                _trenchId = segment.Id;
            }
            Locomotion.UpdateWorldTargets(_trenchSlots!, fresh);
            return;
        }
        if (_trenchSlots is not null) _needsNewPlaces = true;
        _trenchSlots = null;
        _trenchId = null;
        PlaceOnTheMarch();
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
        if (blend <= 0f) _holdBack = 0f;
        else if (Squad.Waypoints.Count > 0) _holdBack = MathF.Max(0f, march.HalfLength - SquadMarch.RouteLeft(Squad));

        for (int i = 0; i < _column.Length; i++)
        {
            ref readonly var line = ref _line[i];
            float x = Squad.Position.X + cos * line.X + sin * line.Z;
            float z = Squad.Position.Z - sin * line.X + cos * line.Z;
            if (blend > 0f)
            {
                ref readonly var file = ref _column[i];
                float along = file.Z - _holdBack;
                var on = march.PointOnPath(Squad, along);
                var dir = (march.PointOnPath(Squad, along + 0.7f) - march.PointOnPath(Squad, along - 0.7f)).Normalized();
                x += (on.X + dir.Z * file.X - x) * blend;
                z += (on.Z - dir.X * file.X - z) * blend;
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

        var free = FormationLayout.BuildColumn(men, _seed, _variants).ToList();
        _column = new SoldierSlot[men];
        for (int i = 0; i < men; i++) _column[i] = free[i];
        static float Cost(in SoldierSlot a, in SoldierSlot b) => (a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z);
        bool changed = true;
        for (int pass = 0; pass < 12 && changed; pass++)
        {
            changed = false;
            for (int a = 0; a < men; a++)
                for (int b = a + 1; b < men; b++)
                    if (Cost(_line[a], _column[b]) + Cost(_line[b], _column[a]) + 1e-3f < Cost(_line[a], _column[a]) + Cost(_line[b], _column[b]))
                    {
                        (_column[a], _column[b]) = (_column[b], _column[a]);
                        changed = true;
                    }
        }
        Squad.March.SetColumnSize(men);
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
