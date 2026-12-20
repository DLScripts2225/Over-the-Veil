using Godot;

namespace OverTheVeil.Campaign;

/// <summary>
/// Smooth WASD/edge pan, Q/E yaw rotation, scroll-wheel zoom with dynamic pitch curve
/// (angled 3D tactical view when close, steep top-down strategic view when zoomed out),
/// and continuous shader blend factor for seamless map crossfades.
/// </summary>
public partial class CampaignCameraController : Node3D
{
    public const float MinZoom = 18f;
    public const float MaxZoom = 104f;

    public Camera3D Camera { get; private set; } = null!;
    public Vector3 Focus => _focus;
    public float Zoom => _zoom;
    public float YawDeg => _yawDeg;

    /// <summary>0 = low-altitude 3D tactical view, 1 = high-altitude strategic political map.</summary>
    public float StrategicBlend { get; private set; }
    public bool InputEnabled { get; set; } = true;

    public event Action<float>? BlendChanged;

    private Vector3 _focus = new(-4.5f, 0f, -1.5f);
    private Vector3 _targetFocus = new(-4.5f, 0f, -1.5f);
    private float _zoom = 56f;
    private float _targetZoom = 56f;
    private float _yawDeg = 0f;
    private float _targetYawDeg = 0f;
    private bool _middleOrbit;

    public override void _Ready()
    {
        Camera = new Camera3D { Fov = 30f, Far = 320f };
        AddChild(Camera);
        ApplyImmediate();
    }

    public void FocusOn(Vector3 target, float? zoom = null)
    {
        _targetFocus = ClampFocus(target);
        if (zoom.HasValue) _targetZoom = Math.Clamp(zoom.Value, MinZoom, MaxZoom);
    }

    public void PanTo(float x, float z) => FocusOn(new Vector3(x, 0f, z));

    public void SetView(Vector3 focus, float zoom)
    {
        _focus = _targetFocus = ClampFocus(focus);
        _zoom = _targetZoom = Math.Clamp(zoom, MinZoom, MaxZoom);
        ApplyImmediate();
    }

    public override void _Process(double delta)
    {
        if (!InputEnabled) return;
        float dt = (float)delta;
        Vector2 pan = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) pan.Y -= 1f;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) pan.Y += 1f;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) pan.X -= 1f;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) pan.X += 1f;

        // Subtle screen-edge pan only when window is focused, cursor is inside window, and not hovering UI
        var vp = GetViewport();
        if (vp is not null && DisplayServer.WindowIsFocused() && vp.GuiGetHoveredControl() is null)
        {
            var m = vp.GetMousePosition();
            var sz = vp.GetVisibleRect().Size;
            const float margin = 10f;
            if (m.X > 1f && m.Y > 1f && m.X < sz.X - 1f && m.Y < sz.Y - 1f)
            {
                if (m.X < margin) pan.X -= 1f;
                else if (m.X > sz.X - margin) pan.X += 1f;
                if (m.Y < margin) pan.Y -= 1f;
                else if (m.Y > sz.Y - margin) pan.Y += 1f;
            }
        }

        if (pan != Vector2.Zero)
        {
            float yawRad = Mathf.DegToRad(_yawDeg);
            Vector3 right = new(Mathf.Cos(yawRad), 0f, -Mathf.Sin(yawRad));
            Vector3 fwd = new(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
            float speed = Math.Clamp(_zoom * 0.72f, 12f, 52f);
            _targetFocus = ClampFocus(_targetFocus + (right * pan.X + fwd * pan.Y).Normalized() * speed * dt);
        }

        float rot = 0f;
        if (Input.IsKeyPressed(Key.Q)) rot += 1f;
        if (Input.IsKeyPressed(Key.E)) rot -= 1f;
        if (rot != 0f) _targetYawDeg += rot * 65f * dt;

        float k = Math.Clamp(dt * 10f, 0f, 1f);
        _focus = _focus.Lerp(_targetFocus, k);
        _zoom = Mathf.Lerp(_zoom, _targetZoom, k);
        _yawDeg = Mathf.Lerp(_yawDeg, _targetYawDeg, k);
        ApplyImmediate();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!InputEnabled) return;
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Middle)
                _middleOrbit = mb.Pressed;
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp)
                _targetZoom = Math.Clamp(_targetZoom - Math.Max(2.2f, _targetZoom * 0.14f), MinZoom, MaxZoom);
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown)
                _targetZoom = Math.Clamp(_targetZoom + Math.Max(2.2f, _targetZoom * 0.14f), MinZoom, MaxZoom);
        }
        else if (@event is InputEventMouseMotion mm && _middleOrbit)
        {
            _targetYawDeg -= mm.Relative.X * 0.35f;
        }
    }

    private void ApplyImmediate()
    {
        float norm = Math.Clamp((_zoom - MinZoom) / (MaxZoom - MinZoom), 0f, 1f);
        float pitchDeg = Mathf.Lerp(38f, 78f, Mathf.SmoothStep(0f, 1f, norm));
        float pitch = Mathf.DegToRad(pitchDeg);
        float yaw = Mathf.DegToRad(_yawDeg);

        Vector3 offset = new(
            _zoom * Mathf.Cos(pitch) * Mathf.Sin(yaw),
            _zoom * Mathf.Sin(pitch),
            _zoom * Mathf.Cos(pitch) * Mathf.Cos(yaw));

        Camera.Position = _focus + offset;
        Camera.LookAt(_focus, Vector3.Up);

        float nextBlend = Mathf.SmoothStep(0.36f, 0.78f, norm);
        if (MathF.Abs(nextBlend - StrategicBlend) > 0.002f)
        {
            StrategicBlend = nextBlend;
            BlendChanged?.Invoke(StrategicBlend);
        }
    }

    private static Vector3 ClampFocus(Vector3 p) => new(
        Math.Clamp(p.X, -EuropeMapData.HalfW + 6f, EuropeMapData.HalfW - 6f),
        0f,
        Math.Clamp(p.Z, -EuropeMapData.HalfD + 4f, EuropeMapData.HalfD - 4f));
}
