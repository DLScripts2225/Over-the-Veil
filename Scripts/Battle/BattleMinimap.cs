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
        // Highlight destroyed garrison segments
        foreach (var tr in _sim.Trenches)
        {
            if (!tr.IsDestroyed) continue;
            var a = ToMap(new Vec2(tr.Center.X - tr.HalfWidth, tr.Center.Z));
            var b = ToMap(new Vec2(tr.Center.X + tr.HalfWidth, tr.Center.Z));
            DrawLine(a, b, new Color(0.25f, 0.25f, 0.25f), 2.5f);
        }

        // Objectives
        foreach (var obj in _sim.Objectives)
        {
            var p = ToMap(obj.Position);
            Color oc = obj.Controller switch
            {
                Alliance.Entente => new Color(0.35f, 0.65f, 0.95f),
                Alliance.CentralPowers => new Color(0.90f, 0.32f, 0.28f),
                _ => UiKit.Parchment,
            };
            DrawRect(new Rect2(p - new Vector2(3.5f, 3.5f), new Vector2(7f, 7f)), oc, true);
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
