using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>
/// Seamless-zoom 1914 European campaign view: blends high-altitude painted political map
/// with low-altitude sculpted 3D terrain, multi-building city clusters, railroads,
/// pulsing Aether frontline mist, and grounded army miniatures on brass base rings.
/// </summary>
public partial class CampaignView : Node3D
{
    public EuropeTerrainBuilder Terrain { get; private set; } = null!;
    public CampaignCameraController CameraController { get; private set; } = null!;

    private readonly Node3D _citiesRoot = new() { Name = "Cities" };
    private readonly Node3D _armiesRoot = new() { Name = "Armies" };
    private readonly Node3D _overlayRoot = new() { Name = "Overlays" };
    private CampaignRailAndFrontBuilder _railFronts = null!;

    private readonly List<(string CityId, Node3D Root, Node3D Model, Label3D Label, SettlementTier Tier)> _cityVisuals = new();
    private readonly Dictionary<string, ArmyMarker> _armies = new();
    private readonly MapLabels _labels = new();
    private readonly CanvasLayer _plates = new() { Name = "ArmyPlates", Layer = -1 }; // over the map, under every panel
    private readonly Dictionary<string, CampaignFaction> _lastOwners = new();

    public bool InputBlocked { get; set; }

    public event Action<string>? CityClicked;
    public event Action<string>? ArmyClicked;
    public event Action? EmptyTerrainClicked;
    public event Action<string>? ArmyRightClicked;
    public event Action<string>? CityRightClicked;
    public event Action<Vector3>? TerrainRightClicked;
    public event Action<Vector3>? TerrainHovered;

    private CampaignSim? _lastSim;
    private string? _lastSelectedArmyId;

    public override void _Ready()
    {
        ProcessPriority = 10; // plates follow the camera and marching armies, so they are placed after both have moved
        AddChild(_plates);
        SetupLighting();

        Terrain = new EuropeTerrainBuilder { Name = "EuropeTerrain" };
        var initialOwners = EuropeMapData.Cities.ToDictionary(c => c.Id, c => c.DefaultFaction);
        Terrain.Build(initialOwners);
        AddChild(Terrain);

        AddChild(_citiesRoot);
        AddChild(_overlayRoot);
        AddChild(_armiesRoot);

        _railFronts = new CampaignRailAndFrontBuilder { Name = "RailAndFronts" };
        _overlayRoot.AddChild(_railFronts);
        _railFronts.BuildRailroads(Terrain.SampleMeshHeight);

        CameraController = new CampaignCameraController { Name = "CampaignCamera" };
        CameraController.BlendChanged += OnBlendChanged;
        AddChild(CameraController);
        OnBlendChanged(CameraController.StrategicBlend);
    }

    public Node3D OverlayRoot => _overlayRoot;

    private void SetupLighting()
    {
        var q = GraphicsSettings.CurrentConfig;

        // Warm golden-hour directional key light (low 26° NW-W angle casts soft elongated mountain shadows)
        var sun = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-26f, 44f, 0f),
            LightEnergy = 1.72f,
            LightColor = new Color(1.0f, 0.89f, 0.72f),
            ShadowEnabled = q.ShadowSplits > 0,
            ShadowBias = 0.03f,
            ShadowNormalBias = 1.0f,
            DirectionalShadowMode = q.ShadowSplits >= 4
                ? DirectionalLight3D.ShadowMode.Parallel4Splits
                : (q.ShadowSplits >= 2 ? DirectionalLight3D.ShadowMode.Parallel2Splits : DirectionalLight3D.ShadowMode.Orthogonal),
            DirectionalShadowMaxDistance = MathF.Max(150f, q.ShadowMaxDistance),
        };
        AddChild(sun);

        // Cool atmospheric sky fill so elongated shadows stay rich and legible
        var fill = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-30f, -135f, 0f),
            LightEnergy = 0.34f,
            LightColor = new Color(0.58f, 0.72f, 0.92f),
            ShadowEnabled = false,
        };
        AddChild(fill);

        // The army figures get light of their own from the viewer's side, or dark uniforms read as black
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-38f, 8f, 0f),
            LightEnergy = 0.7f,
            LightColor = new Color(1.0f, 0.96f, 0.88f),
            LightCullMask = ArmyMarker.FigureLayer,
            ShadowEnabled = false,
        });

        // Atmospheric sky IBL so gold plinths, oceans, and rivers catch warm/cool reflections
        var skyMat = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.20f, 0.29f, 0.42f),
            SkyHorizonColor = new Color(0.44f, 0.50f, 0.58f),
            GroundBottomColor = new Color(0.14f, 0.14f, 0.13f),
            GroundHorizonColor = new Color(0.38f, 0.38f, 0.36f),
            SunAngleMax = 28f,
        };
        var sky = new Sky { SkyMaterial = skyMat };

        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            AmbientLightSkyContribution = 0.85f,
            AmbientLightEnergy = 0.62f,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapExposure = 1.02f,
            SsaoEnabled = q.SsaoEnabled,
            SsaoRadius = 1.2f,
            SsaoIntensity = 1.35f,
            SsaoLightAffect = 0.30f,
            GlowEnabled = true,
            GlowHdrThreshold = 1.20f,
            GlowIntensity = 0.45f,
            GlowStrength = 0.85f,
            AdjustmentEnabled = true,
            AdjustmentContrast = 1.14f,
            AdjustmentSaturation = 1.12f,
        };
        AddChild(new WorldEnvironment { Environment = env });
    }

    private void OnBlendChanged(float blend)
    {
        Terrain.SetStrategicBlend(blend);
        float clusterScale = Mathf.Lerp(1.0f, 0.96f, Mathf.SmoothStep(0.30f, 0.95f, blend));
        float labelBoost = Mathf.Lerp(1.0f, 1.32f, Mathf.SmoothStep(0.35f, 0.85f, blend));
        foreach (var (_, _, model, label, tier) in _cityVisuals)
        {
            model.Scale = Vector3.One * clusterScale;
            model.Visible = true;
            int baseSize = tier switch
            {
                SettlementTier.Capital => 30,
                SettlementTier.MajorCity => 23,
                _ => 18,
            };
            label.FontSize = (int)MathF.Round(baseSize * labelBoost);
        }
        foreach (var marker in _armies.Values) marker.Plate.SetCompact(blend > 0.45f);
    }

    public void SetArmyMarching(string armyId, bool marching)
    {
        if (!marching && _armies.TryGetValue(armyId, out var marker)) marker.Halt();
    }

    public void UpdateArmyVisualPos(string armyId, Vector3 worldPos)
    {
        if (_armies.TryGetValue(armyId, out var marker)) marker.MarchTo(worldPos);
    }

    public void Refresh(CampaignSim sim, string? selectedArmyId)
    {
        _lastSim = sim;
        _lastSelectedArmyId = selectedArmyId;

        foreach (Node c in _citiesRoot.GetChildren()) c.QueueFree();
        foreach (Node c in _armiesRoot.GetChildren()) c.QueueFree();
        foreach (Node c in _plates.GetChildren()) c.QueueFree();
        _cityVisuals.Clear();
        _armies.Clear();
        _labels.Clear();

        var cityOwners = sim.Provinces.Cities.ToDictionary(c => c.Def.Id, c => c.OwnerFaction);
        bool ownersChanged = _lastOwners.Count != cityOwners.Count;
        if (!ownersChanged)
        {
            foreach (var kv in cityOwners)
            {
                if (!_lastOwners.TryGetValue(kv.Key, out var prev) || prev != kv.Value)
                {
                    ownersChanged = true;
                    break;
                }
            }
        }
        if (ownersChanged)
        {
            _lastOwners.Clear();
            foreach (var kv in cityOwners) _lastOwners[kv.Key] = kv.Value;
            Terrain.RefreshPoliticalOverlay(cityOwners);
        }

        foreach (var city in EuropeMapData.Cities)
        {
            float plinthR = city.Tier switch
            {
                SettlementTier.Capital => 0.72f,
                SettlementTier.MajorCity => 0.56f,
                _ => 0.42f,
            };
            float minY = Terrain.SampleMeshHeight(city.X, city.Z);
            float maxY = minY;
            for (int i = 0; i < 8; i++)
            {
                float ang = i * (MathF.Tau / 8f);
                float sy = Terrain.SampleMeshHeight(city.X + MathF.Cos(ang) * plinthR, city.Z + MathF.Sin(ang) * plinthR);
                if (sy < minY) minY = sy;
                if (sy > maxY) maxY = sy;
            }
            float skirtDepth = MathF.Max(0.14f, (maxY - minY) + 0.14f);

            var root = new Node3D { Position = new Vector3(city.X, maxY + 0.035f, city.Z), Name = $"City_{city.Id}" };
            _citiesRoot.AddChild(root);

            var faction = cityOwners[city.Id];
            var fort = sim.Provinces.GetCity(city.Id);
            var model = CampaignCityClusters.BuildCity(city, faction, skirtDepth, ruined: fort.FortLevel < fort.BuiltFortLevel);
            root.AddChild(model);

            var label = new Label3D
            {
                Text = city.Tier == SettlementTier.Capital ? $"★ {city.Name}" : city.Name,
                Font = WarRoomTheme.Serif(city.Tier == SettlementTier.Capital),
                Position = new Vector3(0f, 0.10f, plinthR + 0.30f),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = city.Tier switch
                {
                    SettlementTier.Capital => 30,
                    SettlementTier.MajorCity => 23,
                    _ => 18,
                },
                PixelSize = 0.013f,
                Modulate = city.Tier switch
                {
                    SettlementTier.Capital => new Color(1.0f, 0.94f, 0.76f),
                    SettlementTier.MajorCity => new Color(0.96f, 0.93f, 0.85f),
                    _ => new Color(0.88f, 0.85f, 0.77f),
                },
                OutlineModulate = new Color(0.04f, 0.03f, 0.02f, 0.98f),
                OutlineSize = city.Tier switch
                {
                    SettlementTier.Capital => 11,
                    SettlementTier.MajorCity => 9,
                    _ => 8,
                },
            };
            root.AddChild(label);
            _cityVisuals.Add((city.Id, root, model, label, city.Tier));
            _labels.AddCity(city.Id, label, rank: city.Tier switch { SettlementTier.Capital => 0, SettlementTier.MajorCity => 2, _ => 3 });
        }

        var selectedArmy = selectedArmyId is not null ? sim.ArmyById(selectedArmyId) : null;
        var zocMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.92f, 0.26f, 0.22f, 0.55f),
            EmissionEnabled = true,
            Emission = new Color(0.95f, 0.22f, 0.18f),
            EmissionEnergyMultiplier = 0.65f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        var zocMesh = new TorusMesh { InnerRadius = CampaignSim.ZoneOfControlRadius - 0.08f, OuterRadius = CampaignSim.ZoneOfControlRadius + 0.04f, Rings = 36 };

        foreach (var army in sim.Armies)
        {
            var (ax, az) = ResolveArmyCoords(sim, army);
            float y = Terrain.SampleMeshHeight(ax, az);
            var marker = ArmyMarker.Create(army, army.Id == selectedArmyId, army.Owner == sim.PlayerAlliance, sim.WarYear);
            marker.Position = new Vector3(ax, y + 0.035f, az);
            _armiesRoot.AddChild(marker);
            _armies[army.Id] = marker;
            _plates.AddChild(marker.Plate);
            _labels.AddArmy(marker, rank: army.Id == selectedArmyId ? 0 : 1);

            if (selectedArmy is not null && army.Owner != selectedArmy.Owner)
            {
                marker.AddChild(new MeshInstance3D
                {
                    Mesh = zocMesh,
                    MaterialOverride = zocMat,
                    Position = new Vector3(0f, 0.06f, 0f),
                });
            }

        }

        _railFronts.RefreshFronts(sim, Terrain.SampleMeshHeight);
        OnBlendChanged(CameraController.StrategicBlend);
    }

    private static (float X, float Z) ResolveArmyCoords(CampaignSim sim, Army army) =>
        (army.WorldPos.X, army.WorldPos.Z);

    public override void _Process(double delta)
    {
        _labels.Arrange(CameraController.Camera);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (InputBlocked) return;
        if (GetViewport()?.GuiGetHoveredControl() is not null) return;

        if (@event is InputEventMouseMotion mm)
        {
            var hit = RayTerrain(mm.Position);
            if (hit.HasValue) TerrainHovered?.Invoke(hit.Value);
        }
        else if (@event is InputEventMouseButton mb && mb.Pressed)
        {
            var hit = RayTerrain(mb.Position);
            if (mb.ButtonIndex == MouseButton.Left)
                HandleLeftPick(mb.Position, hit);
            else if (mb.ButtonIndex == MouseButton.Right)
                HandleRightPick(mb.Position, hit);
        }
    }

    private void HandleLeftPick(Vector2 screenPos, Vector3? groundHit)
    {
        // 1. City label screen-space hit (so garrisoned armies never make city badges unclickable)
        string? hitCityLabel = _labels.Pick(screenPos, army: false);
        if (hitCityLabel is not null)
        {
            CityClicked?.Invoke(hitCityLabel);
            return;
        }

        // 2. Army hit (pawn screen-space, army label screen-space, or ground proximity)
        var hitArmy = PickArmy(screenPos, groundHit);
        if (hitArmy is not null)
        {
            ArmyClicked?.Invoke(hitArmy.Id);
            return;
        }

        // 3. City model/ring ground hit
        var hitCity = PickCityGround(groundHit);
        if (hitCity is not null)
        {
            CityClicked?.Invoke(hitCity.Id);
            return;
        }

        // 4. Empty terrain
        EmptyTerrainClicked?.Invoke();
    }

    private void HandleRightPick(Vector2 screenPos, Vector3? groundHit)
    {
        var hitArmy = PickArmy(screenPos, groundHit);
        if (hitArmy is not null)
        {
            ArmyRightClicked?.Invoke(hitArmy.Id);
            return;
        }

        string? hitCityId = _labels.Pick(screenPos, army: false) ?? PickCityGround(groundHit)?.Id;
        if (hitCityId is not null)
        {
            CityRightClicked?.Invoke(hitCityId);
            return;
        }

        if (groundHit.HasValue)
            TerrainRightClicked?.Invoke(groundHit.Value);
    }

    private Army? PickArmy(Vector2 screenPos, Vector3? groundHit)
    {
        if (_lastSim is null) return null;
        var cam = CameraController.Camera;
        string? labelled = _labels.Pick(screenPos, army: true);
        Army? bestArmy = null;
        float bestScore = float.MaxValue;

        foreach (var army in _lastSim.Armies)
        {
            var (ax, az) = ResolveArmyCoords(_lastSim, army);
            if (!_armies.TryGetValue(army.Id, out var marker)) continue;
            var pawnWp = marker.PickPoint;
            if (!cam.IsPositionBehind(pawnWp))
            {
                float pxDist = cam.UnprojectPosition(pawnWp).DistanceTo(screenPos);
                if (pxDist <= 26f && pxDist < bestScore)
                {
                    bestScore = pxDist;
                    bestArmy = army;
                }
            }

            if (army.Id == labelled) return army;

            if (groundHit.HasValue)
            {
                var p = groundHit.Value;
                float gDist = MathF.Sqrt((p.X - ax) * (p.X - ax) + (p.Z - az) * (p.Z - az));
                if (gDist <= 1.25f)
                {
                    float scaled = 30f + gDist * 20f;
                    if (scaled < bestScore)
                    {
                        bestScore = scaled;
                        bestArmy = army;
                    }
                }
            }
        }

        return bestArmy;
    }

    private static CityDef? PickCityGround(Vector3? groundHit)
    {
        if (!groundHit.HasValue) return null;
        var p = groundHit.Value;
        CityDef? bestCity = null;
        float bestCityDist = 1.65f;
        foreach (var c in EuropeMapData.Cities)
        {
            float d = MathF.Sqrt((p.X - c.X) * (p.X - c.X) + (p.Z - c.Z) * (p.Z - c.Z));
            if (d < bestCityDist) { bestCityDist = d; bestCity = c; }
        }
        return bestCity;
    }

    public Vector3? RayTerrain(Vector2 screenPos)
    {
        var origin = CameraController.Camera.ProjectRayOrigin(screenPos);
        var dir = CameraController.Camera.ProjectRayNormal(screenPos);
        if (dir.Y >= -0.02f) return null;

        // Coarse-to-fine heightfield raymarch for accurate clicking on Alps/Vosges peaks
        float prevT = 0f;
        float prevDiff = origin.Y - MapRelief.HeightAt(origin.X, origin.Z);
        const float maxT = 140f;
        const float stepT = 1.4f;
        for (float t = stepT; t <= maxT; t += stepT)
        {
            var p = origin + dir * t;
            float diff = p.Y - MapRelief.HeightAt(p.X, p.Z);
            if (diff <= 0f)
            {
                float lo = prevT, hi = t;
                for (int i = 0; i < 6; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    var mp = origin + dir * mid;
                    if (mp.Y - MapRelief.HeightAt(mp.X, mp.Z) > 0f) lo = mid;
                    else hi = mid;
                }
                var hit = origin + dir * ((lo + hi) * 0.5f);
                hit.Y = MapRelief.HeightAt(hit.X, hit.Z);
                return hit;
            }
            prevT = t;
            prevDiff = diff;
        }

        var fallback = new Plane(Vector3.Up, 0.2f).IntersectsRay(origin, dir);
        if (fallback is null) return null;
        var fp = fallback.Value;
        fp.Y = MapRelief.HeightAt(fp.X, fp.Z);
        return fp;
    }

    public void SetCameraView(Vector3 focus, float zoom) => CameraController.SetView(focus, zoom);
}
