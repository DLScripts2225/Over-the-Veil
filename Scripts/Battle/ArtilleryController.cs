using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>
/// Direct artillery battery controller: range arc, Point Bombardment reticle + dispersion ring,
/// Creeping/Smoke Barrage linear corridor drag preview, HUD battery cards, smoke cloud VFX,
/// and friendly danger-zone warning.
/// </summary>
public partial class ArtilleryController : Node3D
{
    private BattleSim _sim = null!;
    private CombatVfx _vfx = null!;
    private Alliance _playerSide;

    public string? SelectedBatteryId { get; private set; }
    public ArtilleryFireMode ArmedMode { get; private set; } = ArtilleryFireMode.None;

    private bool _draggingCorridor;
    private Vec2 _corridorStart;
    private Vec2 _corridorEnd;

    private MeshInstance3D _rangeArc = null!;
    private MeshInstance3D _minRangeArc = null!;
    private MeshInstance3D _reticleRing = null!;
    private Label3D _tooCloseLabel = null!;
    private Node3D _corridorRoot = null!;
    private Node3D _smokeRoot = null!;
    private Node3D _supplyRoot = null!;
    private readonly List<(Node3D Group, StandardMaterial3D Mat, float BaseAlpha, Vec2 Center, float Remaining, float Max)> _smokeVisuals = new();
    private readonly List<(MeshInstance3D Ring, StandardMaterial3D Mat, float Remaining, float Max)> _telegraphRings = new();
    private readonly Dictionary<string, Node3D> _crewVisuals = new();
    private TorusMesh _telegraphMesh = null!;

    public void Initialize(BattleSim sim, CombatVfx vfx, Alliance playerSide)
    {
        _sim = sim;
        _vfx = vfx;
        _playerSide = playerSide;

        _sim.Artillery.ShellFired += OnShellFired;
        _sim.Artillery.SmokeDeployed += OnSmokeDeployed;
        _sim.Artillery.ImpactTelegraphed += OnImpactTelegraphed;
        _sim.ImpactTelegraphed += OnImpactTelegraphed;
        _telegraphMesh = new TorusMesh { InnerRadius = 0.86f, OuterRadius = 1.0f, Rings = 28 };

        _rangeArc = new MeshInstance3D
        {
            Visible = false,
            Layers = 2,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(1.0f, 0.78f, 0.30f, 0.65f),
                EmissionEnabled = true,
                Emission = new Color(1.0f, 0.72f, 0.22f),
                EmissionEnergyMultiplier = 0.6f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            },
        };
        AddChild(_rangeArc);

        _minRangeArc = new MeshInstance3D
        {
            Visible = false,
            Layers = 2,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.95f, 0.22f, 0.18f, 0.70f),
                EmissionEnabled = true,
                Emission = new Color(0.95f, 0.18f, 0.14f),
                EmissionEnergyMultiplier = 0.75f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            },
        };
        AddChild(_minRangeArc);

        _reticleRing = new MeshInstance3D
        {
            Visible = false,
            Layers = 2,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(1.0f, 0.32f, 0.20f, 0.75f),
                EmissionEnabled = true,
                Emission = new Color(1.0f, 0.28f, 0.16f),
                EmissionEnergyMultiplier = 0.9f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            },
        };
        AddChild(_reticleRing);

        _tooCloseLabel = new Label3D
        {
            Visible = false,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Font = WarRoomTheme.Serif(bold: true),
            FontSize = 24,
            PixelSize = 0.013f,
            Text = "TOO CLOSE — MIN RANGE",
            Modulate = new Color(1.0f, 0.28f, 0.22f),
            OutlineModulate = new Color(0.06f, 0.04f, 0.04f, 0.95f),
            OutlineSize = 8,
        };
        AddChild(_tooCloseLabel);

        _corridorRoot = new Node3D { Name = "BarrageCorridor" };
        _smokeRoot = new Node3D { Name = "SmokeClouds" };
        _supplyRoot = new Node3D { Name = "AmmoDepotsAndCrews" };
        AddChild(_corridorRoot);
        AddChild(_smokeRoot);
        AddChild(_supplyRoot);

        BuildAmmoDepot(Alliance.Entente);
        BuildAmmoDepot(Alliance.CentralPowers);
    }

    private void BuildAmmoDepot(Alliance side)
    {
        var pos = ArtillerySystem.GetAmmoDepotPos(side);
        float gy = TerrainTextures.SampleHeight(pos.X, pos.Z);
        var depot = new Node3D { Name = $"AmmoDepot_{side}", Position = new Vector3(pos.X, gy, pos.Z) };
        _supplyRoot.AddChild(depot);

        var crateMat = new StandardMaterial3D { AlbedoColor = new Color(0.35f, 0.28f, 0.18f), Roughness = 0.85f };
        var sandMat = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.48f, 0.34f), Roughness = 0.92f };
        var flagMat = new StandardMaterial3D
        {
            AlbedoColor = side == Alliance.Entente ? new Color(0.24f, 0.45f, 0.72f) : new Color(0.68f, 0.22f, 0.20f),
            Roughness = 0.7f,
        };

        // Sandbag bay + stacked munition crates + depot banner
        depot.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(3.6f, 0.55f, 0.65f) }, MaterialOverride = sandMat, Position = new Vector3(0f, 0.27f, side == Alliance.Entente ? 1.4f : -1.4f) });
        depot.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.1f, 0.65f, 0.8f) }, MaterialOverride = crateMat, Position = new Vector3(-0.7f, 0.32f, 0f) });
        depot.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.9f, 0.55f, 0.7f) }, MaterialOverride = crateMat, Position = new Vector3(0.65f, 0.27f, 0.1f) });
        depot.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.05f, Height = 2.4f }, MaterialOverride = crateMat, Position = new Vector3(1.4f, 1.2f, 0f) });
        depot.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.8f, 0.45f, 0.05f) }, MaterialOverride = flagMat, Position = new Vector3(1.8f, 2.1f, 0f) });
        depot.AddChild(new Label3D
        {
            Text = "AMMO DEPOT",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Font = WarRoomTheme.Serif(bold: true),
            FontSize = 20,
            PixelSize = 0.011f,
            Position = new Vector3(0f, 2.75f, 0f),
            Modulate = new Color(0.92f, 0.84f, 0.62f),
            OutlineSize = 6,
        });
    }

    public void SelectBattery(string? squadId, ArtilleryFireMode mode = ArtilleryFireMode.PointBombardment)
    {
        SelectedBatteryId = squadId;
        ArmedMode = squadId is null ? ArtilleryFireMode.None : mode;
        _draggingCorridor = false;
        ClearCorridorPreview();
        UpdateRangeArc();
    }

    public void CancelMode()
    {
        ArmedMode = ArtilleryFireMode.None;
        _draggingCorridor = false;
        _reticleRing.Visible = false;
        _tooCloseLabel.Visible = false;
        ClearCorridorPreview();
    }

    public bool HandleMouseButton(InputEventMouseButton mb, Camera3D camera)
    {
        if (ArmedMode == ArtilleryFireMode.None || SelectedBatteryId is null) return false;
        if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
        {
            CancelMode();
            return true;
        }
        if (mb.ButtonIndex != MouseButton.Left) return false;

        var hit = TerrainRaycaster.RayGround(camera, mb.Position);
        if (!hit.HasValue) return false;

        if (ArmedMode == ArtilleryFireMode.PointBombardment && mb.Pressed)
        {
            if (_sim.Artillery.TryOrderFire(_sim, SelectedBatteryId, ArmedMode, hit.Value, hit.Value))
                CancelMode();
            return true;
        }

        if (ArmedMode is ArtilleryFireMode.CreepingBarrage or ArtilleryFireMode.SmokeBarrage)
        {
            if (mb.Pressed)
            {
                _draggingCorridor = true;
                _corridorStart = hit.Value;
                _corridorEnd = hit.Value;
                UpdateCorridorPreview();
                return true;
            }
            if (_draggingCorridor)
            {
                _draggingCorridor = false;
                _corridorEnd = hit.Value;
                if (_corridorStart.DistanceTo(_corridorEnd) < 2f)
                    _corridorEnd = _corridorStart + new Vec2(0f, _playerSide == Alliance.Entente ? 18f : -18f);
                if (_sim.Artillery.TryOrderFire(_sim, SelectedBatteryId, ArmedMode, _corridorStart, _corridorEnd))
                    CancelMode();
                else
                    ClearCorridorPreview();
                return true;
            }
        }
        return false;
    }

    public void HandleMouseMotion(InputEventMouseMotion mm, Camera3D camera)
    {
        if (ArmedMode == ArtilleryFireMode.None || SelectedBatteryId is null)
        {
            _reticleRing.Visible = false;
            _tooCloseLabel.Visible = false;
            return;
        }
        var sq = _sim.GetSquad(SelectedBatteryId);
        if (sq is null || !sq.IsCombatEffective) { CancelMode(); return; }

        var hit = TerrainRaycaster.RayGround(camera, mm.Position);
        if (!hit.HasValue)
        {
            _reticleRing.Visible = false;
            _tooCloseLabel.Visible = false;
            return;
        }

        var spec = ArtillerySystem.SpecFor(sq.Def);
        float dist = sq.Position.DistanceTo(hit.Value);
        bool tooClose = dist < spec.MinRange;
        bool inRange = !tooClose && dist <= spec.MaxRange;
        float gy = TerrainTextures.SampleHeight(hit.Value.X, hit.Value.Z);
        _reticleRing.Mesh = new TorusMesh { InnerRadius = spec.DispersionRadius - 0.25f, OuterRadius = spec.DispersionRadius, Rings = 36 };
        _reticleRing.Position = new Vector3(hit.Value.X, gy + 0.25f, hit.Value.Z);
        _reticleRing.Visible = true;
        _tooCloseLabel.Visible = tooClose;
        if (tooClose)
            _tooCloseLabel.Position = new Vector3(hit.Value.X, gy + 1.65f, hit.Value.Z);

        if (_reticleRing.MaterialOverride is StandardMaterial3D mat)
        {
            mat.AlbedoColor = tooClose
                ? new Color(1.0f, 0.16f, 0.14f, 0.90f)
                : (inRange ? new Color(1.0f, 0.35f, 0.20f, 0.8f) : new Color(0.55f, 0.55f, 0.55f, 0.5f));
            mat.Emission = tooClose
                ? new Color(1.0f, 0.14f, 0.12f)
                : (inRange ? new Color(1.0f, 0.28f, 0.16f) : new Color(0.3f, 0.3f, 0.3f));
        }

        if (_draggingCorridor)
        {
            _corridorEnd = hit.Value;
            UpdateCorridorPreview();
        }
    }

    private void UpdateRangeArc()
    {
        if (SelectedBatteryId is null)
        {
            _rangeArc.Visible = false;
            _minRangeArc.Visible = false;
            return;
        }
        var sq = _sim.GetSquad(SelectedBatteryId);
        if (sq is null || !sq.IsCombatEffective)
        {
            _rangeArc.Visible = false;
            _minRangeArc.Visible = false;
            return;
        }

        var spec = ArtillerySystem.SpecFor(sq.Def);
        float gy = TerrainTextures.SampleHeight(sq.Position.X, sq.Position.Z);
        _rangeArc.Mesh = new TorusMesh { InnerRadius = spec.MaxRange - 0.35f, OuterRadius = spec.MaxRange, Rings = 64 };
        _rangeArc.Position = new Vector3(sq.Position.X, gy + 0.2f, sq.Position.Z);
        _rangeArc.Visible = true;

        _minRangeArc.Mesh = new TorusMesh { InnerRadius = spec.MinRange - 0.25f, OuterRadius = spec.MinRange, Rings = 48 };
        _minRangeArc.Position = new Vector3(sq.Position.X, gy + 0.22f, sq.Position.Z);
        _minRangeArc.Visible = true;
    }

    private void UpdateCorridorPreview()
    {
        ClearCorridorPreview();
        float dist = _corridorStart.DistanceTo(_corridorEnd);
        if (dist < 0.5f) return;

        bool smoke = ArmedMode == ArtilleryFireMode.SmokeBarrage;
        var mat = new StandardMaterial3D
        {
            AlbedoColor = smoke ? new Color(0.75f, 0.82f, 0.88f, 0.7f) : new Color(1.0f, 0.40f, 0.18f, 0.75f),
            EmissionEnabled = true,
            Emission = smoke ? new Color(0.65f, 0.75f, 0.85f) : new Color(1.0f, 0.32f, 0.12f),
            EmissionEnergyMultiplier = 0.8f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };

        for (int i = 0; i < 5; i++)
        {
            float t = i / 4f;
            float x = Mathf.Lerp(_corridorStart.X, _corridorEnd.X, t);
            float z = Mathf.Lerp(_corridorStart.Z, _corridorEnd.Z, t);
            float y = TerrainTextures.SampleHeight(x, z);
            _corridorRoot.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 2.6f, OuterRadius = 3.0f, Rings = 28 },
                MaterialOverride = mat,
                Position = new Vector3(x, y + 0.25f, z),
            });
        }
    }

    private void ClearCorridorPreview()
    {
        foreach (Node c in _corridorRoot.GetChildren()) c.QueueFree();
    }

    private void OnShellFired(Vec2 origin, Vec2 impact, float craterRadius, bool isSmoke)
    {
        var muzzle = new Vector3(origin.X, TerrainTextures.SampleHeight(origin.X, origin.Z) + 1.15f, origin.Z);
        var end = new Vector3(impact.X, TerrainTextures.SampleHeight(impact.X, impact.Z) + 0.15f, impact.Z);
        _vfx.SpawnManualArtilleryShell(muzzle, end, craterRadius, isSmoke);
    }

    private void OnSmokeDeployed(Vec2 center, float radius, float duration)
    {
        // Cap concurrent smoke plume visuals so overlapping barrages never stack into opaque grey walls
        while (_smokeVisuals.Count >= SmokeVisualConfig.MaxActiveSmokePlumes)
        {
            var oldest = _smokeVisuals[0];
            oldest.Remaining = Math.Min(oldest.Remaining, SmokeVisualConfig.BarrageFadeOutSeconds * 0.45f);
            _smokeVisuals[0] = oldest;
            foreach (Node child in oldest.Group.GetChildren())
                if (child is GpuParticles3D op) op.Emitting = false;
            if (_smokeVisuals.Count > SmokeVisualConfig.MaxActiveSmokePlumes)
            {
                oldest.Group.QueueFree();
                _smokeVisuals.RemoveAt(0);
            }
            else
            {
                break;
            }
        }

        // Attenuate density when spawning near existing active plumes
        int nearby = 0;
        foreach (var existing in _smokeVisuals)
        {
            if (existing.Center.DistanceTo(center) <= SmokeVisualConfig.OverlapRadius)
                nearby++;
        }
        float overlapScale = nearby > 0 ? MathF.Pow(SmokeVisualConfig.OverlapAlphaAttenuation, nearby) : 1f;
        float visualDuration = Math.Max(3.2f, duration * SmokeVisualConfig.BarrageVisualDurationScale);
        float baseAlpha = SmokeVisualConfig.BarrageAlbedoAlpha * overlapScale;
        int amount = Math.Max(10, (int)MathF.Round(SmokeVisualConfig.BarrageParticleAmount * Math.Clamp(overlapScale, 0.45f, 1f)));

        float gy = TerrainTextures.SampleHeight(center.X, center.Z);
        var group = new Node3D { Position = new Vector3(center.X, gy + 0.28f, center.Z) };
        var mat = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = radius * SmokeVisualConfig.BarrageEmissionRadiusScale,
            Direction = new Vector3(0.18f, 0.85f, 0.08f),
            Spread = 36f,
            InitialVelocityMin = SmokeVisualConfig.BarrageVelocityMin,
            InitialVelocityMax = SmokeVisualConfig.BarrageVelocityMax,
            Gravity = new Vector3(0.22f, SmokeVisualConfig.BarrageUpwardGravity, 0f),
            ScaleMin = SmokeVisualConfig.BarrageScaleMin,
            ScaleMax = SmokeVisualConfig.BarrageScaleMax,
            AngleMin = -180f,
            AngleMax = 180f,
            ColorRamp = BattleParticles.FadeRamp(SmokeVisualConfig.BarragePeakAlpha * overlapScale),
            TurbulenceEnabled = true,
            TurbulenceNoiseStrength = 0.45f,
        };
        var quadMat = new StandardMaterial3D
        {
            AlbedoTexture = DecalTextures.SmokePuff(),
            AlbedoColor = new Color(0.82f, 0.83f, 0.82f, baseAlpha),
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            BillboardKeepScale = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            ProximityFadeEnabled = true,
            ProximityFadeDistance = SmokeVisualConfig.BarrageProximityFadeDistance,
            VertexColorUseAsAlbedo = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerVertex,
            Roughness = 1f,
            NoDepthTest = false,
        };
        var smoke = new GpuParticles3D
        {
            Amount = amount,
            Lifetime = Math.Clamp(visualDuration * 0.42f, 2.0f, 4.2f),
            Explosiveness = 0.16f,
            DrawOrder = GpuParticles3D.DrawOrderEnum.ViewDepth,
            Layers = 2,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ProcessMaterial = mat,
            DrawPass1 = new QuadMesh
            {
                Size = Vector2.One * Math.Clamp(
                    radius * SmokeVisualConfig.BarrageQuadRadiusScale,
                    SmokeVisualConfig.BarrageQuadMinSize,
                    SmokeVisualConfig.BarrageQuadMaxSize),
                Material = quadMat,
            },
        };
        group.AddChild(smoke);
        _smokeRoot.AddChild(group);
        _smokeVisuals.Add((group, quadMat, baseAlpha, center, visualDuration, visualDuration));
    }

    private void OnImpactTelegraphed(Vec2 pos, float radius, float flightTime, bool isSmoke)
    {
        if (isSmoke) return;
        float gy = TerrainTextures.SampleHeight(pos.X, pos.Z) + 0.22f;
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.24f, 0.16f, 0.65f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.22f, 0.14f),
            EmissionEnergyMultiplier = 1.1f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        var ring = new MeshInstance3D
        {
            Mesh = _telegraphMesh,
            MaterialOverride = mat,
            Layers = 2,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(pos.X, gy, pos.Z),
            Scale = new Vector3(radius, 1f, radius),
        };
        _corridorRoot.AddChild(ring);
        _telegraphRings.Add((ring, mat, flightTime, Math.Max(0.1f, flightTime)));
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta * Math.Max(0f, _sim.SpeedMultiplier);
        for (int i = _telegraphRings.Count - 1; i >= 0; i--)
        {
            var tr = _telegraphRings[i];
            tr.Remaining -= dt;
            if (tr.Remaining <= 0f)
            {
                tr.Ring.QueueFree();
                _telegraphRings.RemoveAt(i);
                continue;
            }
            float progress = 1f - tr.Remaining / tr.Max;
            float pulse = 0.65f + 0.35f * MathF.Sin(progress * MathF.Tau * 3f);
            tr.Mat.AlbedoColor = new Color(1.0f, 0.24f, 0.16f, (0.30f + 0.55f * progress) * pulse);
            _telegraphRings[i] = tr;
        }
        if (_sim.Artillery.SupplyCrews.Count > 0 || _crewVisuals.Count > 0)
            SyncSupplyCrewVisuals();
        for (int i = _smokeVisuals.Count - 1; i >= 0; i--)
        {
            var item = _smokeVisuals[i];
            item.Remaining -= dt;
            if (item.Remaining <= 0f)
            {
                item.Group.QueueFree();
                _smokeVisuals.RemoveAt(i);
                continue;
            }
            _smokeVisuals[i] = item;

            float fadeWindow = Math.Min(SmokeVisualConfig.BarrageFadeOutSeconds, item.Max * 0.65f);
            if (item.Remaining < fadeWindow)
            {
                foreach (Node child in item.Group.GetChildren())
                    if (child is GpuParticles3D p) p.Emitting = false;

                float t = Math.Clamp(item.Remaining / Math.Max(0.1f, fadeWindow), 0f, 1f);
                float smooth = t * t; // smooth quadratic dissipation
                var c = item.Mat.AlbedoColor;
                item.Mat.AlbedoColor = new Color(c.R, c.G, c.B, item.BaseAlpha * smooth);
            }
        }
    }

    private void SyncSupplyCrewVisuals()
    {
        var activeIds = new HashSet<string>(_sim.Artillery.SupplyCrews.Select(c => c.Id));
        foreach (var stale in _crewVisuals.Keys.Where(id => !activeIds.Contains(id)).ToList())
        {
            _crewVisuals[stale].QueueFree();
            _crewVisuals.Remove(stale);
        }

        float t = Time.GetTicksMsec() / 1000f;
        foreach (var crew in _sim.Artillery.SupplyCrews)
        {
            if (!_crewVisuals.TryGetValue(crew.Id, out var node))
            {
                node = CreateSupplyCrewMesh(crew.Side);
                _supplyRoot.AddChild(node);
                _crewVisuals[crew.Id] = node;
            }
            float gy = TerrainTextures.SampleHeight(crew.Position.X, crew.Position.Z);
            float bob = crew.Phase == SupplyCrewPhase.Unloading ? 0f : MathF.Abs(MathF.Sin(t * 9f)) * 0.08f;
            node.Position = new Vector3(crew.Position.X, gy + bob, crew.Position.Z);
            node.Rotation = new Vector3(0f, Mathf.Atan2(crew.Facing.X, crew.Facing.Z), 0f);
        }
    }

    private static Node3D CreateSupplyCrewMesh(Alliance side)
    {
        var root = new Node3D();
        var unitId = side == Alliance.Entente ? "fr_poilu" : "de_infanterie";
        var soldierDef = UnitRoster.Get(unitId);
        var soldierMesh = UnitMeshBuilder.GetMesh(soldierDef);
        var crateMat = new StandardMaterial3D { AlbedoColor = new Color(0.42f, 0.32f, 0.20f), Roughness = 0.85f };

        // Two proportioned WWI carrier soldiers (Layer 2) + ammo crate handcart
        foreach (float xOff in new[] { -0.45f, 0.45f })
        {
            root.AddChild(new MeshInstance3D
            {
                Mesh = soldierMesh,
                Layers = 2,
                Position = new Vector3(xOff, 0f, -0.35f),
            });
        }
        root.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.75f, 0.45f, 0.95f) },
            MaterialOverride = crateMat,
            Layers = 2,
            Position = new Vector3(0f, 0.36f, 0.35f),
        });
        return root;
    }
}
