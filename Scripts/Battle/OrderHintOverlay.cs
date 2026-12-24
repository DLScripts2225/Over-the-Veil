using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>
/// Says what a right-click would do before it is given: the cover each squad would have at its new place, and the order
/// in words beside the cursor. The markers on the ground are drawn by <see cref="OrderMarks"/>.
/// </summary>
public partial class OrderHintOverlay : Control
{
    private readonly BattleSim _sim;
    private readonly RtsCamera _camera;
    private readonly Font _font = WarRoomTheme.Serif(bold: false), _bold = WarRoomTheme.Serif(bold: true);
    private readonly Vector2[] _shield = new Vector2[7];
    private (string Title, string Detail)? _note;
    private OrderPlan _plan = OrderPlan.Nothing;
    private Vector2 _cursor;

    public OrderHintOverlay(BattleSim sim, RtsCamera camera)
    {
        (_sim, _camera) = (sim, camera);
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Display(OrderPlan plan, Vector2 cursor)
    {
        if (plan.Intent == OrderIntent.None && _plan.Intent == OrderIntent.None && _note is null) return;
        (_plan, _cursor, _note) = (plan, cursor, null);
        QueueRedraw();
    }

    /// <summary>Words beside the cursor while something else than an order is being aimed. Holds for this frame.</summary>
    public void Note(string title, string detail, Vector2 cursor)
    {
        (_plan, _cursor, _note) = (OrderPlan.Nothing, cursor, (title, detail));
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_note is { } note) DrawLabel(note.Title, note.Detail);
        if (_plan.Intent == OrderIntent.None) return;
        if (_plan.Intent != OrderIntent.Attack)
            foreach (var spot in _plan.Spots) DrawSpot(spot);
        var (title, detail) = Words();
        DrawLabel(title, detail);
    }

    /// <summary>Red in the open, amber for light cover, green for good cover.</summary>
    private static Color CoverColour(int percent) => percent >= 40 ? UiParts.Good : percent >= 10 ? UiParts.Fair : UiParts.Bad;

    private void DrawSpot(PlannedSpot spot)
    {
        if (_plan.Intent == OrderIntent.Assault || _sim.GetSquad(spot.SquadId) is not { } squad || !OnScreen(spot.At, 0.4f, out var centre)) return;
        var colour = CoverColour(spot.Cover.RiflePercent);
        if (OrderPlanner.IsCoverSpot(_sim, squad.Def, spot)) DrawShield(centre + new Vector2(0f, -18f));
        string text = $"{spot.Cover.RiflePercent}% cover";
        float width = _bold.GetStringSize(text, HorizontalAlignment.Left, -1f, 14).X;
        var at = centre + new Vector2(-width * 0.5f, 5f);
        DrawStringOutline(_bold, at, text, HorizontalAlignment.Left, -1f, 14, 6, new Color(0.04f, 0.04f, 0.05f, 0.9f));
        DrawString(_bold, at, text, HorizontalAlignment.Left, -1f, 14, colour.Lightened(0.25f));
        if (_sim.FlankedFrom(squad, spot.At) is not { } enemy) return;
        string flank = $"Flanks {enemy.Name}";
        at += new Vector2((width - _bold.GetStringSize(flank, HorizontalAlignment.Left, -1f, 13).X) * 0.5f, 16f);
        DrawStringOutline(_bold, at, flank, HorizontalAlignment.Left, -1f, 13, 6, new Color(0.04f, 0.04f, 0.05f, 0.9f));
        DrawString(_bold, at, flank, HorizontalAlignment.Left, -1f, 13, WarRoomTheme.BrassBright);
    }

    /// <summary>A small brass shield over places where the squad would be entrenched.</summary>
    private void DrawShield(Vector2 at)
    {
        (_shield[0], _shield[1], _shield[2]) = (at + new Vector2(-7f, -8f), at + new Vector2(7f, -8f), at + new Vector2(7f, 0f));
        (_shield[3], _shield[4], _shield[5]) = (at + new Vector2(4f, 6f), at + new Vector2(0f, 9f), at + new Vector2(-4f, 6f));
        _shield[6] = at + new Vector2(-7f, 0f);
        DrawColoredPolygon(_shield, new Color(OrderStyle.AntiqueBrass, 0.9f));
        DrawPolyline(_shield, new Color(0.10f, 0.08f, 0.05f, 0.9f), 1.5f, true);
        DrawLine(_shield[6], _shield[0], new Color(0.10f, 0.08f, 0.05f, 0.9f), 1.5f, true);
    }

    private bool OnScreen(Vec2 at, float lift, out Vector2 point)
    {
        var world = new Vector3(at.X, TerrainTextures.SampleHeight(at.X, at.Z) + lift, at.Z);
        bool ahead = !_camera.Camera.IsPositionBehind(world);
        point = ahead ? _camera.Camera.UnprojectPosition(world) : default;
        return ahead;
    }

    private (string Title, string Detail) Words()
    {
        var spots = _plan.Spots;
        string who = spots.Count == 1 ? "" : $" with {spots.Count} squads";
        if (_plan.Intent == OrderIntent.Attack)
        {
            int charging = spots.Count(s => _sim.GetSquad(s.SquadId) is { } q && OrderPlanner.IsCharge(OrderIntent.Attack, q.Def));
            string verb = charging == 0 ? "Fire on" : charging == spots.Count ? "Charge" : "Attack";
            return ($"{verb} {_sim.GetSquad(_plan.EnemyId!)?.Name}{who}", AngleDetail());
        }
        if (_plan.Intent == OrderIntent.AttackMove) return ($"Advance and engage{who}", "Halts to fight whoever comes in range");
        if (_plan.Intent == OrderIntent.Assault) return ($"Storm this trench{who}", "No cover on the way");

        string title = spots.Count > 1 ? $"{(_plan.Intent == OrderIntent.Garrison ? "Man the trenches" : "Move")}{who}"
            : $"Move: {char.ToLowerInvariant(spots[0].Cover.Place[0])}{spots[0].Cover.Place[1..]}";
        string rifles = Range(spots.Min(s => s.Cover.RiflePercent), spots.Max(s => s.Cover.RiflePercent));
        string shells = Range(spots.Min(s => s.Cover.ShellPercent), spots.Max(s => s.Cover.ShellPercent));
        return (title, $"Cover: {rifles} from rifles, {shells} from shells");
    }

    /// <summary>The side a squad already in range would hit the enemy from; those further off may still come from anywhere.</summary>
    private string AngleDetail()
    {
        if (_sim.GetSquad(_plan.EnemyId!) is not { } enemy) return "";
        foreach (var spot in _plan.Spots)
            if (_sim.GetSquad(spot.SquadId) is { } s && s.Position.DistanceTo(enemy.Position) <= s.Def.Range
                && _sim.AngleWords(enemy, s.Position) is { Length: > 0 } words) return words;
        return "";
    }

    private static string Range(int low, int high) => low == high ? $"{low}%" : $"{low} to {high}%";

    private void DrawLabel(string title, string detail)
    {
        float width = _bold.GetStringSize(title, HorizontalAlignment.Left, -1f, 14).X;
        if (detail.Length > 0) width = MathF.Max(width, _font.GetStringSize(detail, HorizontalAlignment.Left, -1f, 12).X);
        var size = new Vector2(width + 16f, detail.Length > 0 ? 40f : 24f);
        var at = _cursor + new Vector2(20f, 22f);
        if (at.X + size.X > Size.X - 6f) at.X = _cursor.X - size.X - 14f;
        if (at.Y + size.Y > Size.Y - 6f) at.Y = _cursor.Y - size.Y - 14f;
        var box = new Rect2(at, size);
        DrawRect(box, new Color(0.06f, 0.07f, 0.09f, 0.9f), true);
        DrawRect(box, WarRoomTheme.Brass, false, 1f);
        DrawString(_bold, at + new Vector2(8f, 17f), title, HorizontalAlignment.Left, -1f, 14, UiKit.Parchment);
        if (detail.Length > 0) DrawString(_font, at + new Vector2(8f, 33f), detail, HorizontalAlignment.Left, -1f, 12, WarRoomTheme.BrassBright);
    }
}
