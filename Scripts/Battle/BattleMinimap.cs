using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>Interactive tactical minimap showing trenches, objectives, squads, and camera focus.</summary>
public partial class BattleMinimap : Control
{
    private readonly BattleSim _sim;
    private readonly RtsCamera _cam;
    private readonly HashSet<string> _selected;
    private bool _panning;

    public BattleMinimap(BattleSim sim, RtsCamera cam, HashSet<string> selected)
    {
        _sim = sim;
        _cam = cam;
        _selected = selected;
        CustomMinimumSize = new Vector2(190, 150);
    }

    private Vector2 ToMap(Vec2 p) => new(
        (p.X / (BattleSim.FieldHalfWidth * 2f) + 0.5f) * Size.X,
        (p.Z / (BattleSim.FieldHalfDepth * 2f) + 0.5f) * Size.Y);

    private Vec2 ToWorld(Vector2 m) => new(
        (m.X / Math.Max(1f, Size.X) - 0.5f) * BattleSim.FieldHalfWidth * 2f,
        (m.Y / Math.Max(1f, Size.Y) - 0.5f) * BattleSim.FieldHalfDepth * 2f);

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            _panning = mb.Pressed;
            if (mb.Pressed) PanCamera(mb.Position);
            AcceptEvent();
        }
        else if (@event is InputEventMouseMotion mm && _panning)
        {
            PanCamera(mm.Position);
            AcceptEvent();
        }
    }

    private void PanCamera(Vector2 localPos)
    {
        var w = ToWorld(localPos);
        _cam.PanTo(w.X, w.Z);
    }

    public override void _Draw()
    {
        using var timer = PerfProbe.Time(PerfSection.Minimap);
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.08f, 0.08f, 0.09f, 0.90f), true);
        DrawRect(new Rect2(Vector2.Zero, Size), WarRoomTheme.Brass.Darkened(0.20f), false, 1.2f);

        // Procedural trench polylines (curved fire lines + communication/sap trenches)
        foreach (var line in TrenchLines.All)
        {
            Color tc = line.BaseZ < 0f ? new Color(0.24f, 0.46f, 0.72f) : new Color(0.64f, 0.26f, 0.22f);
            foreach (var s in line.Segments)
                DrawLine(ToMap(new Vec2(s.AX, s.AZ)), ToMap(new Vec2(s.BX, s.BZ)), tc, 2f);
        }
        foreach (var aux in TrenchLines.AuxLines)
        {
            var ac = new Color(0.45f, 0.42f, 0.34f, 0.85f);
            foreach (var s in aux.Segments)
                DrawLine(ToMap(new Vec2(s.AX, s.AZ)), ToMap(new Vec2(s.BX, s.BZ)), ac, 1.3f);
        }
        // Highlight hasty forward trenches and destroyed garrison segments
        foreach (var st in _sim.Structures)
        {
            if (st.IsCollapsed) continue;
            float hw = st.Def.Width * 0.5f, hd = st.Def.Depth * 0.5f;
            var box = new[] { (-hw, -hd), (hw, -hd), (hw, hd), (-hw, hd) }.Select(c => ToMap(st.Def.ToWorld(c.Item1, c.Item2))).ToArray();
            DrawColoredPolygon(box, st.Def.Kind == StructureKind.Pillbox ? new Color(0.72f, 0.71f, 0.66f) : new Color(0.50f, 0.36f, 0.29f));
        }
        foreach (var tr in _sim.Trenches)
        {
            if (tr.IsPillbox) continue;
            var a = ToMap(new Vec2(tr.Center.X - tr.HalfWidth, tr.Center.Z));
            var b = ToMap(new Vec2(tr.Center.X + tr.HalfWidth, tr.Center.Z));
            if (tr.IsDestroyed)
                DrawLine(a, b, new Color(0.25f, 0.25f, 0.25f), 2.5f);
            else if (tr.IsHasty)
                DrawLine(a, b, new Color(0.92f, 0.72f, 0.28f), 2.6f);
        }

        // Active hasty trench digging markers
        foreach (var sq in _sim.Squads)
        {
            if (!sq.IsCombatEffective || !sq.IsDiggingHastyTrench) continue;
            var dp = ToMap(sq.DigTargetPos);
            DrawArc(dp, 4.5f, 0f, MathF.Tau, 12, new Color(0.96f, 0.78f, 0.30f), 1.4f);
        }

        // Objectives (3 Front Trench Sectors + rear Command Trench diamond)
        foreach (var obj in _sim.Objectives)
        {
            var p = ToMap(obj.Position);
            Color oc = obj.Controller switch
            {
                Alliance.Entente => new Color(0.35f, 0.65f, 0.95f),
                Alliance.CentralPowers => new Color(0.90f, 0.32f, 0.28f),
                _ => UiKit.Parchment,
            };
            bool active = obj.CaptureState is ObjectiveCaptureState.Contested or ObjectiveCaptureState.Capturing;
            Color outline = active ? new Color(1f, 0.78f, 0.24f) : WarRoomTheme.Brass;
            if (obj.Kind == ObjectiveKind.CommandTrench)
            {
                Vector2[] pts =
                {
                    p + new Vector2(0f, -6f),
                    p + new Vector2(6f, 0f),
                    p + new Vector2(0f, 6f),
                    p + new Vector2(-6f, 0f),
                };
                DrawColoredPolygon(pts, oc);
                DrawPolyline(new[] { pts[0], pts[1], pts[2], pts[3], pts[0] }, outline, 1.5f);
            }
            else
            {
                DrawRect(new Rect2(p - new Vector2(4f, 4f), new Vector2(8f, 8f)), oc, true);
                if (active) DrawRect(new Rect2(p - new Vector2(5.5f, 5.5f), new Vector2(11f, 11f)), outline, false, 1.5f);
            }
        }

        // Squads
        foreach (var sq in _sim.Squads)
        {
            if (!sq.IsAlive) continue;
            var p = ToMap(sq.Position);
            Color sc = sq.Side == Alliance.Entente ? new Color(0.38f, 0.72f, 1.0f) : new Color(0.95f, 0.36f, 0.30f);
            if (_selected.Contains(sq.Id))
                DrawCircle(p, 5.5f, new Color(1f, 0.88f, 0.32f));
            DrawCircle(p, 3.6f, sc);
        }

        // Camera focus reticle
        var camP = ToMap(new Vec2(_cam.Focus.X, _cam.Focus.Z));
        DrawRect(new Rect2(camP - new Vector2(10f, 7f), new Vector2(20f, 14f)), Colors.White, false, 1.2f);
    }
}
