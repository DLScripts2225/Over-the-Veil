using Godot;

namespace OverTheVeil.Battle;

/// <summary>RTS tactical camera: WASD pan, wheel zoom, middle-mouse orbit/tilt.</summary>
public partial class RtsCamera : Node3D
{
    private const float DriftDegreesPerSecond = 1.6f;

    public Camera3D Camera { get; private set; } = null!;

    private Vector3 _focus = Vector3.Zero;
    private float _distance = 52f;
    private float _pitchDeg = 46f;
    private float _yawDeg = 0f;
    private bool _orbiting;

    public override void _Ready()
    {
        Camera = new Camera3D { Fov = 48f, Far = 380f };
        AddChild(Camera);
        ApplyTransform();
    }

    public Vector3 Focus => _focus;

    /// <summary>Circles the field slowly by itself and takes no orders, for the result of a battle.</summary>
    public bool IsDrifting { get; set; }

    public void PanTo(float x, float z)
    {
        _focus.X = Math.Clamp(x, -58f, 58f);
        _focus.Z = Math.Clamp(z, -48f, 48f);
        ApplyTransform();
    }

    public void SetView(Vector3 focus, float distance, float pitchDeg, float yawDeg = 0f)
    {
        _focus = focus;
        _distance = Math.Clamp(distance, 6f, 95f);
        _pitchDeg = Math.Clamp(pitchDeg, 18f, 80f);
        _yawDeg = yawDeg;
        ApplyTransform();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (IsDrifting)
        {
            _yawDeg += DriftDegreesPerSecond * dt;
            ApplyTransform();
            return;
        }
        Vector2 input = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) input.Y -= 1f;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) input.Y += 1f;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) input.X -= 1f;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) input.X += 1f;

        if (input != Vector2.Zero)
        {
            float yaw = Mathf.DegToRad(_yawDeg);
            Vector3 right = new(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
            Vector3 forward = new(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            float speed = Math.Clamp(_distance * 0.65f, 10f, 45f);
            _focus += (right * input.X + forward * input.Y).Normalized() * speed * dt;
            _focus.X = Math.Clamp(_focus.X, -58f, 58f);
            _focus.Z = Math.Clamp(_focus.Z, -48f, 48f);
            ApplyTransform();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsDrifting) return;
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Middle)
                _orbiting = mb.Pressed;
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp)
            {
                _distance = Math.Clamp(_distance - Math.Max(1.5f, _distance * 0.12f), 6f, 95f);
                ApplyTransform();
            }
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown)
            {
                _distance = Math.Clamp(_distance + Math.Max(1.5f, _distance * 0.12f), 6f, 95f);
                ApplyTransform();
            }
        }
        else if (@event is InputEventMouseMotion mm && _orbiting)
        {
            _yawDeg -= mm.Relative.X * 0.35f;
            _pitchDeg = Math.Clamp(_pitchDeg + mm.Relative.Y * 0.3f, 18f, 80f);
            ApplyTransform();
        }
    }

    private void ApplyTransform()
    {
        float pitch = Mathf.DegToRad(_pitchDeg);
        float yaw = Mathf.DegToRad(_yawDeg);
        Vector3 offset = new(
            _distance * Mathf.Cos(pitch) * Mathf.Sin(yaw),
            _distance * Mathf.Sin(pitch),
            _distance * Mathf.Cos(pitch) * Mathf.Cos(yaw));

        Camera.Position = _focus + offset;
        Camera.LookAt(_focus, Vector3.Up);
    }
}
