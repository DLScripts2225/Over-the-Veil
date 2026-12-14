using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>Physical 1914-18 war-room tabletop: relief map on a mahogany table, brass/pewter miniatures, wool-string fronts.</summary>
public partial class CampaignView : Node3D
{
    private Camera3D _camera = null!;
    private readonly Node3D _dynamicRoot = new();
    private Vector3 _focus = new(0.5f, 0f, 0.5f);
    private float _zoom = 21f;

    public event Action<string>? SectorClicked;
    private IReadOnlyList<Sector> _sectors = Array.Empty<Sector>();

    public override void _Ready()
    {
        WarTableBuilder.Build(this);
        AddChild(ReliefMapBuilder.Build());
        AddChild(_dynamicRoot);

        _camera = new Camera3D { Fov = 42f };
        AddChild(_camera);
        UpdateCamera();
    }

    private static readonly HashSet<string> RailHubs = new() { "picardy", "marne", "champagne", "rhineland" };
    private static readonly Color EntenteEnamel = new(0.20f, 0.30f, 0.52f);
    private static readonly Color CentralEnamel = new(0.48f, 0.14f, 0.12f);

    public void Refresh(CampaignSim sim, string? selectedArmyId)
    {
        _sectors = sim.Sectors.All;
        foreach (Node child in _dynamicRoot.GetChildren())
            child.QueueFree();

        var selectedArmy = selectedArmyId is not null ? sim.ArmyById(selectedArmyId) : null;
        FrontlineStrings.Build(_dynamicRoot, sim.Sectors);

        foreach (var s in sim.Sectors.All)
        {
            bool reachable = selectedArmy is not null
                && selectedArmy.MovementPoints > 0
                && sim.Sectors.AreConnected(selectedArmy.SectorId, s.Id);
            var pos = Ground(s.Position.X, s.Position.Z);

            var enamel = s.Owner == Alliance.Entente ? EntenteEnamel : CentralEnamel;
            var piece = new Node3D { Position = pos, Name = $"Sector_{s.Id}" };
            _dynamicRoot.AddChild(piece);
            piece.AddChild(new MeshInstance3D { Mesh = TabletopPieces.BrassRing() });
            piece.AddChild(new MeshInstance3D
            {
                Mesh = TabletopPieces.EnamelInset(),
                MaterialOverride = new StandardMaterial3D { AlbedoColor = enamel, Roughness = 0.25f, ClearcoatEnabled = true, Clearcoat = 0.8f },
                Position = new Vector3(0f, 0.06f, 0f),
            });
            bool hasArmy = sim.ArmyAtSector(s.Id) is not null;
            var model = new MeshInstance3D
            {
                Mesh = RailHubs.Contains(s.Id) ? TabletopPieces.RailHub() : TabletopPieces.Fort(),
                Position = hasArmy ? new Vector3(-0.62f, 0.11f, -0.55f) : new Vector3(0f, 0.11f, 0f),
                Scale = Vector3.One * (hasArmy ? 0.6f : 1f),
                RotationDegrees = new Vector3(0f, s.Position.X * 23f, 0f),
            };
            piece.AddChild(model);

            if (reachable)
            {
                // A second, polished brass bezel lifts the ring: reachable this turn.
                piece.AddChild(new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = 1.26f, OuterRadius = 1.36f, Rings = 48 },
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor = WarRoomTheme.BrassBright, Metallic = 0.95f, Roughness = 0.15f,
                        EmissionEnabled = true, Emission = new Color(1f, 0.75f, 0.35f), EmissionEnergyMultiplier = 0.35f,
                    },
                    Position = new Vector3(0f, 0.05f, 0f),
                });
            }

            piece.AddChild(new Label3D
            {
                Text = $"{s.Name}\n+{s.ReqIncome} Req  +{s.AetherIncome} Ae",
                Font = WarRoomTheme.Serif(),
                Position = new Vector3(0f, 0.45f, 1.55f),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 28,
                PixelSize = 0.0105f,
                Modulate = new Color(0.94f, 0.88f, 0.72f),
                OutlineModulate = new Color(0.12f, 0.08f, 0.05f, 0.9f),
                OutlineSize = 9,
            });
        }

        foreach (var army in sim.Armies)
        {
            var sec = sim.Sectors.Get(army.SectorId);
            var piece = new Node3D { Position = Ground(sec.Position.X, sec.Position.Z) + new Vector3(0f, 0.11f, 0f), Name = $"Army_{army.Id}" };
            _dynamicRoot.AddChild(piece);
            var primary = UiKit.ToColor(NationInfo.PrimaryColor(army.PrimaryNation));
            bool isEntente = army.Owner == Alliance.Entente;
            bool hasGuns = army.Regiments.Any(r => r.Definition.VisualTag.Contains("mortar") || r.Definition.VisualTag.Contains("gun"));
            float facing = isEntente ? 40f : 220f;

            // Brass for the Entente, pewter for the Central Powers: readable at a glance under the lamp.
            piece.AddChild(new MeshInstance3D { Mesh = TabletopPieces.Infantry(brass: isEntente), Position = new Vector3(0.1f, 0f, 0.1f), RotationDegrees = new Vector3(0f, facing, 0f) });
            piece.AddChild(new MeshInstance3D { Mesh = TabletopPieces.Infantry(brass: isEntente), Position = new Vector3(-0.32f, 0f, 0.38f), RotationDegrees = new Vector3(0f, facing + 12f, 0f), Scale = Vector3.One * 0.92f });
            if (hasGuns)
                piece.AddChild(new MeshInstance3D { Mesh = TabletopPieces.FieldGun(), Position = new Vector3(0.45f, 0f, -0.35f), RotationDegrees = new Vector3(0f, facing - 90f, 0f) });

            var banner = TabletopPieces.Banner(primary, isEntente ? EntenteEnamel : CentralEnamel, army.Id.Length * 1.3f);
            banner.Position = new Vector3(0.55f, 0f, 0.45f);
            piece.AddChild(banner);

            if (army.Id == selectedArmyId)
            {
                piece.AddChild(new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = 0.7f, OuterRadius = 0.78f, Rings = 40 },
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor = WarRoomTheme.BrassBright, Metallic = 0.95f, Roughness = 0.12f,
                        EmissionEnabled = true, Emission = new Color(1f, 0.8f, 0.4f), EmissionEnergyMultiplier = 0.5f,
                    },
                    Position = new Vector3(0f, 0.02f, 0f),
                });
            }

            piece.AddChild(new Label3D
            {
                Text = $"{army.Name}  ({army.Regiments.Count} reg)",
                Font = WarRoomTheme.Serif(bold: true),
                Position = new Vector3(0f, 2.0f, 0f),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 26,
                PixelSize = 0.0105f,
                Modulate = isEntente ? new Color(0.80f, 0.86f, 1f) : new Color(1f, 0.80f, 0.74f),
                OutlineModulate = new Color(0.08f, 0.06f, 0.05f, 0.9f),
                OutlineSize = 9,
            });
        }
    }

    /// <summary>Rest point for a round piece: highest relief under its footprint, so it never sinks into a slope.</summary>
    private static Vector3 Ground(float x, float z)
    {
        float h = CampaignMapTexture.SampleHeight(x, z);
        for (int i = 0; i < 12; i++)
        {
            float a = i * MathF.Tau / 12f;
            foreach (float r in new[] { 0.6f, 1.25f })
                h = MathF.Max(h, CampaignMapTexture.SampleHeight(x + MathF.Cos(a) * r, z + MathF.Sin(a) * r));
        }
        return new Vector3(x, h, z);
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
            if (mb.ButtonIndex == MouseButton.WheelUp) { _zoom = Math.Clamp(_zoom - 1.5f, 10f, 32f); UpdateCamera(); }
            else if (mb.ButtonIndex == MouseButton.WheelDown) { _zoom = Math.Clamp(_zoom + 1.5f, 10f, 32f); UpdateCamera(); }
            else if (mb.ButtonIndex == MouseButton.Left) TryPickSector(mb.Position);
        }
    }

    private void TryPickSector(Vector2 screenPos)
    {
        var hit = new Plane(Vector3.Up, 0.1f).IntersectsRay(_camera.ProjectRayOrigin(screenPos), _camera.ProjectRayNormal(screenPos));
        if (hit is null) return;
        var p = hit.Value;
        Sector? best = null;
        float bestDist = 1.9f;
        foreach (var s in _sectors)
        {
            float d = MathF.Sqrt((p.X - s.Position.X) * (p.X - s.Position.X) + (p.Z - s.Position.Z) * (p.Z - s.Position.Z));
            if (d < bestDist) { bestDist = d; best = s; }
        }
        if (best is not null) SectorClicked?.Invoke(best.Id);
    }

    public void SetCameraView(Vector3 focus, float zoom)
    {
        _focus = focus;
        _zoom = zoom;
        UpdateCamera();
    }

    private void UpdateCamera()
    {
        _camera.Position = _focus + new Vector3(0f, _zoom * 0.88f, _zoom * 0.72f);
        _camera.LookAt(_focus, Vector3.Up);
    }
}
