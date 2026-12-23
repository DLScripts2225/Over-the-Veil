using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Draws the orders of the player's squads, and the one a right-click would give: a line along the way they will walk
/// and a marker on the ground that tells move, cover, attack-move, fire and charge apart by shape and colour.
/// </summary>
public partial class OrderMarks : Node3D
{
    private const int MaxPieces = 4000;
    private const float PieceLength = 1.2f, Lift = 0.3f;
    private readonly List<RoutePiece> _pieces = new();
    private readonly HashSet<string> _marked = new();
    private readonly OrderPreview _preview = new();
    private OrderReticles _reticles = null!;
    private MultiMesh _lines = null!;
    private int _lineCount;

    public override void _Ready()
    {
        AddChild(_reticles = new OrderReticles { Name = "Reticles" });
        _lines = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = new BoxMesh { Size = new Vector3(1f, 0.025f, 1f) },
            InstanceCount = MaxPieces,
            VisibleInstanceCount = 0,
        };
        AddChild(new MultiMeshInstance3D
        {
            Name = "Lines",
            Multimesh = _lines,
            Layers = 2,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            },
        });
    }

    /// <param name="preview">What a right-click would do now; nothing while something else is being aimed.</param>
    public void Sync(BattleSim sim, Alliance side, IReadOnlySet<string> selected, OrderPlan preview, float alpha)
    {
        _lineCount = 0;
        _marked.Clear();
        _reticles.Begin();
        if (preview.Intent == OrderIntent.None) _preview.Clear();
        else ShowPreview(sim, side, preview);
        foreach (var s in sim.Squads)
            if (s.Side == side && s.IsCombatEffective) ShowOrder(sim, s, selected.Contains(s.Id), alpha);
        _reticles.End();
        _lines.VisibleInstanceCount = _lineCount;
    }

    private static Vec2 FrontOf(Alliance side) => new(0f, side == Alliance.Entente ? 1f : -1f);

    private void ShowPreview(BattleSim sim, Alliance side, OrderPlan plan)
    {
        foreach (var spot in plan.Spots)
        {
            if (sim.GetSquad(spot.SquadId) is not { } s) continue;
            var mark = OrderPlanner.MarkOf(sim, plan.Intent, s.Def, spot);
            if (_preview.RouteOf(sim, plan, spot) is { } route)
                Line(s.Position, route, 0, route.Count > 0 ? route[^1] : spot.At, mark, 0.09f, 0.6f);
            if (plan.Intent == OrderIntent.Attack) continue;
            Mark(sim, s, spot, mark, plan.Facing ?? FrontOf(side), 0.95f, full: true);
            _reticles.Men(_preview.MenAt(sim, plan, spot));
        }
        if (plan.Intent == OrderIntent.Attack && plan.EnemyId is { } id && sim.GetSquad(id) is { } enemy)
            MarkTarget(enemy, enemy.Position, plan.Spots.All(p => sim.GetSquad(p.SquadId) is { Def.HasRanged: false }), 1f);
    }

    private void ShowOrder(BattleSim sim, SquadState s, bool selected, float alpha)
    {
        var intent = OrderPlanner.IntentOf(s);
        var from = s.PrevPosition + (s.Position - s.PrevPosition) * alpha;
        float width = selected ? 0.11f : 0.055f, strength = selected ? 0.85f : 0.4f;
        if (s.TargetSquadId is not null && (intent == OrderIntent.Attack || (selected && s.IsInTrench && s.Def.HasRanged))
            && sim.GetSquad(s.TargetSquadId) is { IsAlive: true } enemy)
        {
            bool charge = OrderPlanner.IsCharge(OrderIntent.Attack, s.Def);
            var at = enemy.PrevPosition + (enemy.Position - enemy.PrevPosition) * alpha;
            bool firesFromTrench = intent != OrderIntent.Attack;
            Line(from, firesFromTrench ? Array.Empty<Vec2>() : s.Waypoints, s.WaypointIndex, at, charge ? OrderMark.Charge : OrderMark.Focus, width, strength);
            MarkTarget(enemy, at, charge, strength);
        }
        else if (intent is not (OrderIntent.None or OrderIntent.Attack) && s.Position.DistanceTo(s.TargetPos) > 0.6f)
        {
            var spot = new PlannedSpot(s.Id, s.TargetPos, intent == OrderIntent.Garrison ? s.GarrisonTrenchId : null, default);
            var mark = OrderPlanner.MarkOf(sim, intent, s.Def, spot);
            Line(from, s.Waypoints, s.WaypointIndex, s.TargetPos, mark, width, strength);
            Mark(sim, s, spot, mark, s.HoldFacing ?? FrontOf(s.Side), strength, selected);
        }
        if (s.PendingSmoke is { } smoke)
            _reticles.Place(OrderStyle.SmokeDisc(), new Color(OrderStyle.Parchment, 0.6f), smoke, FrontOf(s.Side), sim.Rules.SquadSmokeRadius, sim.Rules.SquadSmokeRadius);
    }

    /// <param name="full">As large as the squad, with its field of fire; otherwise a small sign for a squad not selected.</param>
    private void Mark(BattleSim sim, SquadState s, PlannedSpot spot, OrderMark mark, Vec2 facing, float strength, bool full)
    {
        float width = s.FootprintHalfWidth + 0.5f, depth = MathF.Max(s.FootprintHalfDepth + 0.5f, width * 0.6f);
        if (mark == OrderMark.Charge) width = depth = Math.Clamp(width, 1.5f, 2.6f);
        else if (mark == OrderMark.Cover && spot.TrenchId is not null)
            (width, depth) = ((sim.Trenches.FirstOrDefault(t => t.Id == spot.TrenchId)?.HalfWidth ?? width) + 0.4f, 2f);
        else if (mark == OrderMark.Cover && ShellHole.At(sim, spot.At) is { } hole) width = depth = hole.Radius + 0.4f;
        if (!full) (width, depth) = (1f, 1f);
        _reticles.Mark(mark, spot.At, facing, width, depth, strength);
        if (full && mark == OrderMark.Stage && s.Def.HasRanged)
            _reticles.Place(OrderStyle.FiringArc(), new Color(OrderStyle.Amber, strength * 0.6f), spot.At, facing, s.Def.Range, s.Def.Range);
    }

    /// <summary>One mark under an enemy, however many squads are sent at it.</summary>
    private void MarkTarget(SquadState enemy, Vec2 at, bool charge, float strength)
    {
        if (!_marked.Add(enemy.Id)) return;
        float size = Math.Clamp(enemy.FootprintHalfWidth * 0.75f, 1.8f, 3f);
        _reticles.Mark(charge ? OrderMark.Charge : OrderMark.Focus, at, FrontOf(enemy.Side), size, size, strength);
    }

    /// <summary>Solid for a move, dashed for fire on a squad, long heavy strokes for a charge.</summary>
    private void Line(Vec2 from, IReadOnlyList<Vec2> waypoints, int next, Vec2 goal, OrderMark mark, float width, float strength)
    {
        _pieces.Clear();
        OrderRoute.Trace(from, waypoints, next, goal, TerrainTextures.SampleHeight, PieceLength, Lift, _pieces);
        var colour = new Color(OrderStyle.Colour(mark), strength);
        if (mark == OrderMark.Charge) width *= 1.5f;
        for (int i = 0; i < _pieces.Count && _lineCount < MaxPieces; i++)
        {
            if (mark == OrderMark.Focus && i % 2 == 1 || mark == OrderMark.Charge && i % 4 == 3) continue;
            var p = _pieces[i];
            var along = new Vector3(p.AlongX, p.AlongY, p.AlongZ);
            var across = Vector3.Up.Cross(along).Normalized() * width;
            _lines.SetInstanceTransform(_lineCount, new Transform3D(new Basis(across, Vector3.Up, along), new Vector3(p.X, p.Y, p.Z)));
            _lines.SetInstanceColor(_lineCount++, colour);
        }
    }
}
