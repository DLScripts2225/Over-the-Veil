using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>Realistic 3D WWI War-Room relief tabletop map with historical Western Front cartography.</summary>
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
        BuildEnvironment();
        BuildWarTableAndReliefMap();
        AddChild(_dynamicRoot);

        _camera = new Camera3D { Fov = 42f };
        AddChild(_camera);
        UpdateCamera();
    }

    private void BuildEnvironment()
    {
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0.05f, 0.045f, 0.04f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.42f, 0.37f, 0.30f),
                AmbientLightEnergy = 0.75f,
                TonemapMode = Godot.Environment.ToneMapper.Aces,
            }
        });

        // Warm overhead war-room lamp
        AddChild(new DirectionalLight3D
        {
            LightColor = new Color(1.0f, 0.89f, 0.72f),
            LightEnergy = 1.55f,
            ShadowEnabled = true,
            RotationDegrees = new Vector3(-52f, 28f, 0f),
        });

        // Subtle cool rim fill from window
        AddChild(new DirectionalLight3D
        {
            LightColor = new Color(0.55f, 0.68f, 0.85f),
            LightEnergy = 0.35f,
            RotationDegrees = new Vector3(-30f, -145f, 0f),
        });
    }

    private void BuildWarTableAndReliefMap()
    {
        // Dark walnut war table frame
        var woodMat = MakeMat(new Color(0.14f, 0.09f, 0.06f), roughness: 0.55f);
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(35.5f, 0.85f, 23.5f) },
            MaterialOverride = woodMat,
            Position = new Vector3(0f, -0.52f, 0f),
        });

        // Brass corner trim accents
        var brassMat = MakeMat(new Color(0.68f, 0.54f, 0.25f), roughness: 0.35f, metallic: 0.82f);
        foreach (float sx in new[] { -16.2f, 16.2f })
            foreach (float sz in new[] { -10.2f, 10.2f })
                AddChild(new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(1.4f, 0.14f, 1.4f) },
                    MaterialOverride = brassMat,
                    Position = new Vector3(sx, -0.04f, sz),
                });

        // 3D displaced relief map mesh with historical cartographic texture
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int nx = 96, nz = 60;
        float w = CampaignMapTexture.MapWidth, d = CampaignMapTexture.MapDepth;

        Vector3 V(int ix, int iz)
        {
            float u = (float)ix / nx, v = (float)iz / nz;
            float x = (u - 0.5f) * w, z = (v - 0.5f) * d;
            return new Vector3(x, CampaignMapTexture.SampleHeight(x, z), z);
        }

        for (int iz = 0; iz < nz; iz++)
        {
            for (int ix = 0; ix < nx; ix++)
            {
                Vector2 uv00 = new((float)ix / nx, (float)iz / nz);
                Vector2 uv10 = new((float)(ix + 1) / nx, (float)iz / nz);
                Vector2 uv01 = new((float)ix / nx, (float)(iz + 1) / nz);
                Vector2 uv11 = new((float)(ix + 1) / nx, (float)(iz + 1) / nz);

                Vector3 p00 = V(ix, iz), p10 = V(ix + 1, iz), p01 = V(ix, iz + 1), p11 = V(ix + 1, iz + 1);
                st.SetUV(uv00); st.AddVertex(p00);
                st.SetUV(uv10); st.AddVertex(p10);
                st.SetUV(uv11); st.AddVertex(p11);

                st.SetUV(uv00); st.AddVertex(p00);
                st.SetUV(uv11); st.AddVertex(p11);
                st.SetUV(uv01); st.AddVertex(p01);
            }
        }
        st.GenerateNormals();

        var mapTex = TryLoadMapImage("Assets/Maps/western_front_1916.png")
                     ?? TryLoadMapImage("Assets/Maps/western_front_1916.jpg")
                     ?? CampaignMapTexture.BuildAlbedoTexture(1024, 640);
        var mapMat = new StandardMaterial3D
        {
            AlbedoTexture = mapTex,
            Roughness = 0.82f,
            Metallic = 0.04f,
        };
        AddChild(new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = mapMat });
    }

    private static ImageTexture? TryLoadMapImage(string relPath)
    {
        string abs = ProjectSettings.GlobalizePath("res://" + relPath);
        if (!System.IO.File.Exists(abs)) return null;
        var img = new Image();
        if (img.Load(abs) != Error.Ok) return null;
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    public void Refresh(CampaignSim sim, string? selectedArmyId)
    {
        _sectors = sim.Sectors.All;
        foreach (Node child in _dynamicRoot.GetChildren())
            child.QueueFree();

        var selectedArmy = selectedArmyId is not null ? sim.ArmyById(selectedArmyId) : null;
        var roadMat = MakeMat(new Color(0.24f, 0.19f, 0.14f), roughness: 0.7f);
        var brassMat = MakeMat(new Color(0.72f, 0.58f, 0.28f), roughness: 0.35f, metallic: 0.8f);

        // Military rail/road links conforming to relief height
        foreach (var (a, b) in sim.Sectors.Edges())
        {
            const int steps = 8;
            for (int i = 0; i < steps; i++)
            {
                if (i % 2 == 1) continue; // dashed cartographic rail line
                float t0 = (float)i / steps, t1 = (float)(i + 0.75f) / steps;
                float x0 = Mathf.Lerp(a.Position.X, b.Position.X, t0), z0 = Mathf.Lerp(a.Position.Z, b.Position.Z, t0);
                float x1 = Mathf.Lerp(a.Position.X, b.Position.X, t1), z1 = Mathf.Lerp(a.Position.Z, b.Position.Z, t1);
                var p0 = new Vector3(x0, CampaignMapTexture.SampleHeight(x0, z0) + 0.04f, z0);
                var p1 = new Vector3(x1, CampaignMapTexture.SampleHeight(x1, z1) + 0.04f, z1);
                var mid = (p0 + p1) * 0.5f;
                var seg = new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(0.11f, 0.03f, p0.DistanceTo(p1)) },
                    MaterialOverride = roadMat,
                    Position = mid,
                };
                seg.LookAtFromPosition(mid, p1, Vector3.Up);
                _dynamicRoot.AddChild(seg);
            }
        }

        // Historical fortified sector markers
        foreach (var s in sim.Sectors.All)
        {
            bool reachable = selectedArmy is not null
                && selectedArmy.MovementPoints > 0
                && sim.Sectors.AreConnected(selectedArmy.SectorId, s.Id);

            float y = CampaignMapTexture.SampleHeight(s.Position.X, s.Position.Z);
            var pos = new Vector3(s.Position.X, y + 0.05f, s.Position.Z);

            Color factionCol = s.Owner == Alliance.Entente
                ? new Color(0.24f, 0.42f, 0.64f)
                : new Color(0.56f, 0.22f, 0.20f);
            if (reachable) factionCol = factionCol.Lightened(0.22f);

            // Outer brass medallion ring
            _dynamicRoot.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 1.12f, BottomRadius = 1.24f, Height = 0.10f, RadialSegments = 20 },
                MaterialOverride = brassMat,
                Position = pos,
            });
            // Inner enamel faction plate
            _dynamicRoot.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.96f, BottomRadius = 0.98f, Height = 0.13f, RadialSegments = 20 },
                MaterialOverride = MakeMat(factionCol, roughness: 0.45f),
                Position = pos + new Vector3(0f, 0.02f, 0f),
            });
            // Miniature stone bastion turret
            _dynamicRoot.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.45f, 0.22f, 0.45f) },
                MaterialOverride = MakeMat(new Color(0.62f, 0.58f, 0.50f), roughness: 0.85f),
                Position = pos + new Vector3(0f, 0.15f, 0f),
            });

            if (reachable)
            {
                _dynamicRoot.AddChild(new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = 1.28f, OuterRadius = 1.40f },
                    MaterialOverride = MakeMat(new Color(0.95f, 0.82f, 0.30f), emit: true),
                    Position = pos + new Vector3(0f, 0.05f, 0f),
                });
            }

            _dynamicRoot.AddChild(new Label3D
            {
                Text = $"{s.Name}\n+{s.ReqIncome}R  +{s.AetherIncome}Ae",
                Position = pos + new Vector3(0f, 0.55f, 1.45f),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 26,
                PixelSize = 0.011f,
                Modulate = UiKit.Parchment,
                OutlineSize = 8,
            });
        }

        // Miniature war-room army figurines & standards
        foreach (var army in sim.Armies)
        {
            var sec = sim.Sectors.Get(army.SectorId);
            float y = CampaignMapTexture.SampleHeight(sec.Position.X, sec.Position.Z);
            var pos = new Vector3(sec.Position.X, y + 0.16f, sec.Position.Z);
            var primary = UiKit.ToColor(NationInfo.PrimaryColor(army.PrimaryNation));
            var accent = UiKit.ToColor(NationInfo.AccentColor(army.PrimaryNation));

            // Carved wooden plinth
            _dynamicRoot.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.58f, BottomRadius = 0.68f, Height = 0.18f, RadialSegments = 16 },
                MaterialOverride = MakeMat(new Color(0.18f, 0.12f, 0.08f), roughness: 0.5f),
                Position = pos + new Vector3(0f, 0.09f, 0f),
            });
            // Miniature soldier figurine (coat + head + helmet)
            _dynamicRoot.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.28f, Height = 0.72f, RadialSegments = 10 },
                MaterialOverride = MakeMat(primary, roughness: 0.55f),
                Position = pos + new Vector3(-0.14f, 0.54f, 0f),
            });
            _dynamicRoot.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.16f, Height = 0.32f, RadialSegments = 10, Rings = 6 },
                MaterialOverride = MakeMat(new Color(0.82f, 0.68f, 0.56f), roughness: 0.7f),
                Position = pos + new Vector3(-0.14f, 1.02f, 0f),
            });
            _dynamicRoot.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.24f, Height = 0.10f, RadialSegments = 12 },
                MaterialOverride = MakeMat(primary.Darkened(0.25f), roughness: 0.4f, metallic: 0.5f),
                Position = pos + new Vector3(-0.14f, 1.14f, 0f),
            });
            // Brass flagpole + nation pennant
            _dynamicRoot.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.035f, Height = 1.65f, RadialSegments = 8 },
                MaterialOverride = brassMat,
                Position = pos + new Vector3(0.24f, 0.95f, 0f),
            });
            _dynamicRoot.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.75f, 0.42f, 0.04f) },
                MaterialOverride = MakeMat(primary, roughness: 0.6f),
                Position = pos + new Vector3(0.60f, 1.50f, 0f),
            });
            _dynamicRoot.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.24f, 0.43f, 0.05f) },
                MaterialOverride = MakeMat(accent, emit: true),
                Position = pos + new Vector3(0.60f, 1.50f, 0f),
            });

            if (army.Id == selectedArmyId)
            {
                _dynamicRoot.AddChild(new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = 0.72f, OuterRadius = 0.84f },
                    MaterialOverride = MakeMat(new Color(1f, 0.88f, 0.30f), emit: true),
                    Position = pos + new Vector3(0f, 0.06f, 0f),
                });
            }

            _dynamicRoot.AddChild(new Label3D
            {
                Text = $"{army.Name} ({army.Regiments.Count} reg)",
                Position = pos + new Vector3(0f, 2.15f, 0f),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 26,
                PixelSize = 0.011f,
                Modulate = accent.Lightened(0.3f),
                OutlineSize = 8,
            });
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

    private void UpdateCamera()
    {
        _camera.Position = _focus + new Vector3(0f, _zoom * 0.88f, _zoom * 0.72f);
        _camera.LookAt(_focus, Vector3.Up);
    }

    private static StandardMaterial3D MakeMat(Color color, bool emit = false, float roughness = 0.75f, float metallic = 0f) => new()
    {
        AlbedoColor = color,
        Roughness = roughness,
        Metallic = metallic,
        EmissionEnabled = emit,
        Emission = emit ? color : Colors.Black,
        EmissionEnergyMultiplier = emit ? 0.65f : 0f,
    };
}
