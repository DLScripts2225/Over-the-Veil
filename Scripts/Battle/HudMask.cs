using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// A sheet just before the lens, behind the bottom HUD panel. The panel is nearly solid, so the battle under it would be drawn
/// for nothing; the graphics card skips whatever lies behind this sheet.
/// </summary>
public partial class HudMask : MeshInstance3D
{
    private const float Inset = 10f; // pixels: clear of the panel's ornate frame, and light bleeds a little round the sheet's edge
    private readonly Control _panel;
    private readonly Camera3D _camera;
    private Rect2 _shown;
    private Vector2 _screen;
    private float _fov;

    public HudMask() : this(null!, null!) { }

    public HudMask(Control panel, Camera3D camera)
    {
        _panel = panel;
        _camera = camera;
        Mesh = new QuadMesh { Size = Vector2.One };
        MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/hud_mask.gdshader") };
        Layers = 2; // decals skip it
        CastShadow = ShadowCastingSetting.Off;
        Visible = false;
    }

    public override void _Process(double delta)
    {
        // Gone with the panel, and only for the player's own camera: films and photos bring theirs.
        Visible = _panel.IsVisibleInTree() && _camera.Current;
        if (!Visible) return;
        var rect = _panel.GetGlobalRect().Grow(-Inset);
        var screen = GetViewport().GetVisibleRect().Size;
        if (rect == _shown && screen == _screen && _camera.Fov == _fov) return;
        (_shown, _screen, _fov) = (rect, screen, _camera.Fov);

        float depth = _camera.Near * 1.5f;
        float perPixel = 2f * depth * MathF.Tan(Mathf.DegToRad(_fov) * 0.5f) / screen.Y; // the field of view is the vertical one
        var middle = rect.GetCenter() - screen * 0.5f;
        Position = new Vector3(middle.X * perPixel, -middle.Y * perPixel, -depth);
        Scale = new Vector3(rect.Size.X * perPixel, rect.Size.Y * perPixel, 1f);
    }
}
