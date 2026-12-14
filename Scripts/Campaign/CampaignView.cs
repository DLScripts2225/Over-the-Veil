using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>Procedural 3D war-room tabletop map for the Western Front campaign.</summary>
public partial class CampaignView : Node3D
{
    private Camera3D _camera = null!;
    private readonly Node3D _dynamicRoot = new();
    private Vector3 _focus = new(0f, 0f, 0f);
    private float _zoom = 20f;

    public event Action<string>? SectorClicked;
    private IReadOnlyList<Sector> _sectors = Array.Empty<Sector>();

    public override void _Ready()
    {
        BuildEnvironment();
        BuildTable();
        AddChild(_dynamicRoot);

        _camera = new Camera3D { Fov = 45f };
        AddChild(_camera);
        UpdateCamera();
    }

    private void BuildEnvironment()
    {
        var env = new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0.06f, 0.06f, 0.07f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.45f, 0.42f, 0.38f),
                AmbientLightEnergy = 0.9f,
            }
        };
        AddChild(env);

        var sun = new DirectionalLight3D
        {
            LightColor = new Color(1.0f, 0.92f, 0.78f),
            LightEnergy = 1.4f,
            ShadowEnabled = true,
            RotationDegrees = new Vector3(-55f, 30f, 0f),
        };
        AddChild(sun);
    }

    private void BuildTable()
    {
        var tableMat = MakeMat(new Color(0.16f, 0.11f, 0.08f));
        var table = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(36f, 0.6f, 24f) },
            MaterialOverride = tableMat,
            Position = new Vector3(0f, -0.35f, 0f),
        };
        AddChild(table);

        var mapMat = MakeMat(new Color(0.24f, 0.21f, 0.16f));
        var map = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(31f, 0.05f, 20f) },
            MaterialOverride = mapMat,
            Position = new Vector3(0f, -0.03f, 0f),
        };
        AddChild(map);
    }

    public void Refresh(CampaignSim sim, string? selectedArmyId)
    {
        _sectors = sim.Sectors.All;
        foreach (Node child in _dynamicRoot.GetChildren())
            child.QueueFree();

        var selectedArmy = selectedArmyId is not null ? sim.ArmyById(selectedArmyId) : null;

        // Connection lines
        var lineMat = MakeMat(new Color(0.55f, 0.45f, 0.26f));
        foreach (var (a, b) in sim.Sectors.Edges())
        {
            var p1 = new Vector3(a.Position.X, 0.01f, a.Position.Z);
            var p2 = new Vector3(b.Position.X, 0.01f, b.Position.Z);
            var mid = (p1 + p2) * 0.5f;
            float len = p1.DistanceTo(p2);
            var strip = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.14f, 0.02f, len) },
                MaterialOverride = lineMat,
                Position = mid,
            };
            strip.LookAtFromPosition(mid, p2, Vector3.Up);
            _dynamicRoot.AddChild(strip);
        }

        // Sector discs
        foreach (var s in sim.Sectors.All)
        {
            bool reachable = selectedArmy is not null
                && selectedArmy.MovementPoints > 0
                && sim.Sectors.AreConnected(selectedArmy.SectorId, s.Id);

            Color discColor = s.Owner == Alliance.Entente
                ? new Color(0.26f, 0.42f, 0.62f)
                : new Color(0.50f, 0.25f, 0.24f);
            if (reachable) discColor = discColor.Lightened(0.28f);

            var pos = new Vector3(s.Position.X, 0.04f, s.Position.Z);
            var disc = new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 1.25f, BottomRadius = 1.35f, Height = 0.12f },
                MaterialOverride = MakeMat(discColor),
                Position = pos,
            };
            _dynamicRoot.AddChild(disc);

            if (reachable)
            {
                var ring = new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = 1.38f, OuterRadius = 1.52f },
                    MaterialOverride = MakeMat(new Color(0.95f, 0.85f, 0.35f), emit: true),
                    Position = new Vector3(pos.X, 0.08f, pos.Z),
                };
                _dynamicRoot.AddChild(ring);
            }

            var label = new Label3D
            {
                Text = $"{s.Name}\n+{s.ReqIncome}R / +{s.AetherIncome}Ae",
                Position = new Vector3(pos.X, 0.16f, pos.Z + 1.65f),
                RotationDegrees = new Vector3(-55f, 0f, 0f),
                FontSize = 36,
                PixelSize = 0.01f,
                Modulate = UiKit.Parchment,
                OutlineSize = 6,
            };
            _dynamicRoot.AddChild(label);
        }

        // Army tokens
        foreach (var army in sim.Armies)
        {
            var sec = sim.Sectors.Get(army.SectorId);
            var pos = new Vector3(sec.Position.X, 0.35f, sec.Position.Z);
            var primary = UiKit.ToColor(NationInfo.PrimaryColor(army.PrimaryNation));
            var accent = UiKit.ToColor(NationInfo.AccentColor(army.PrimaryNation));

            var token = new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.55f, BottomRadius = 0.68f, Height = 0.55f },
                MaterialOverride = MakeMat(primary),
                Position = pos,
            };
            _dynamicRoot.AddChild(token);

            var crest = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.42f, 0.55f, 0.16f) },
                MaterialOverride = MakeMat(accent, emit: true),
                Position = pos + new Vector3(0f, 0.45f, 0f),
            };
            _dynamicRoot.AddChild(crest);

            if (army.Id == selectedArmyId)
            {
                var sel = new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = 0.78f, OuterRadius = 0.92f },
                    MaterialOverride = MakeMat(new Color(1f, 0.9f, 0.35f), emit: true),
                    Position = new Vector3(pos.X, 0.14f, pos.Z),
                };
                _dynamicRoot.AddChild(sel);
            }

            var tag = new Label3D
            {
                Text = $"{army.Name}\n({army.Regiments.Count} reg / {army.TotalModels})",
                Position = pos + new Vector3(0f, 1.1f, 0f),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 34,
                PixelSize = 0.01f,
                Modulate = accent.Lightened(0.25f),
                OutlineSize = 6,
            };
            _dynamicRoot.AddChild(tag);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        Vector3 move = Vector3.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) move.Z -= 1f;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) move.Z += 1f;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) move.X -= 1f;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) move.X += 1f;

        if (move != Vector3.Zero)
        {
            _focus += move.Normalized() * (14f * dt);
            _focus.X = Math.Clamp(_focus.X, -14f, 14f);
            _focus.Z = Math.Clamp(_focus.Z, -10f, 10f);
            UpdateCamera();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.Pressed)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp)
            {
                _zoom = Math.Clamp(_zoom - 1.5f, 10f, 32f);
                UpdateCamera();
            }
            else if (mb.ButtonIndex == MouseButton.WheelDown)
            {
                _zoom = Math.Clamp(_zoom + 1.5f, 10f, 32f);
                UpdateCamera();
            }
            else if (mb.ButtonIndex == MouseButton.Left)
            {
                TryPickSector(mb.Position);
            }
        }
    }

    private void TryPickSector(Vector2 screenPos)
    {
        var origin = _camera.ProjectRayOrigin(screenPos);
        var dir = _camera.ProjectRayNormal(screenPos);
        var hit = new Plane(Vector3.Up, 0f).IntersectsRay(origin, dir);
        if (hit is null) return;

        var p = hit.Value;
        Sector? best = null;
        float bestDist = 1.9f;
        foreach (var s in _sectors)
        {
            float d = MathF.Sqrt((p.X - s.Position.X) * (p.X - s.Position.X) + (p.Z - s.Position.Z) * (p.Z - s.Position.Z));
            if (d < bestDist)
            {
                bestDist = d;
                best = s;
            }
        }
        if (best is not null) SectorClicked?.Invoke(best.Id);
    }

    private void UpdateCamera()
    {
        _camera.Position = _focus + new Vector3(0f, _zoom * 0.85f, _zoom * 0.72f);
        _camera.LookAt(_focus, Vector3.Up);
    }

    private static StandardMaterial3D MakeMat(Color color, bool emit = false) => new()
    {
        AlbedoColor = color,
        Roughness = 0.75f,
        EmissionEnabled = emit,
        Emission = emit ? color : Colors.Black,
        EmissionEnergyMultiplier = emit ? 0.65f : 0f,
    };
}
