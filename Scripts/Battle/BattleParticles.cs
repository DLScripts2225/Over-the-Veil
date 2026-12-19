using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Subtle GPU particle dressing: low drifting battle smoke, a few smouldering debris columns, and faint
/// Aether embers riding the wind. Also exposes the smoke/ember draw passes so spell VFX share the look.
/// </summary>
public static class BattleParticles
{
    public static void Build(Node3D parent)
    {
        parent.AddChild(DriftingSmoke());
        var rng = new Random(1240);
        var cfg = GraphicsSettings.CurrentConfig;
        int craterCols = Math.Max(1, GraphicsPresets.ScaleParticleCount(SmokeVisualConfig.CraterColumnCount, cfg, minCount: 1));
        for (int i = 0; i < craterCols; i++)
        {
            var c = TerrainField.Craters[rng.Next(TerrainField.Craters.Length)];
            parent.AddChild(SmokeColumn(new Vector3(c.X, TerrainField.SampleHeight(c.X, c.Z) + 0.2f, c.Z)));
        }
        parent.AddChild(AmbientEmbers());
    }

    public static QuadMesh SmokeQuad(Color tint) => new()
    {
        Size = Vector2.One,
        Material = new StandardMaterial3D
        {
            AlbedoTexture = DecalTextures.SmokePuff(),
            AlbedoColor = tint,
            VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            BillboardKeepScale = true,
            ProximityFadeEnabled = true,
            ProximityFadeDistance = 1.5f,
            Roughness = 1f,
        },
    };

    /// <summary>Additive, HDR-bright speck: values above the glow threshold give a faint bloom.</summary>
    public static QuadMesh EmberQuad(Color color, float energy, float size = 0.07f) => new()
    {
        Size = new Vector2(size, size),
        Material = new StandardMaterial3D
        {
            AlbedoTexture = DecalTextures.Ember(),
            AlbedoColor = new Color(color.R * energy, color.G * energy, color.B * energy),
            VertexColorUseAsAlbedo = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            BillboardKeepScale = true,
        },
    };

    public static GradientTexture1D FadeRamp(float peakAlpha)
    {
        var g = new Gradient();
        g.SetColor(0, new Color(1f, 1f, 1f, 0f));
        g.SetColor(1, new Color(1f, 1f, 1f, 0f));
        g.AddPoint(0.2f, new Color(1f, 1f, 1f, peakAlpha));
        g.AddPoint(0.7f, new Color(1f, 1f, 1f, peakAlpha * 0.7f));
        return new GradientTexture1D { Gradient = g };
    }

    public static CurveTexture GrowCurve(float start, float end)
    {
        var c = new Curve { MinValue = 0f, MaxValue = MathF.Max(start, end) };
        c.AddPoint(new Vector2(0f, start));
        c.AddPoint(new Vector2(1f, end));
        return new CurveTexture { Curve = c };
    }

    private static GpuParticles3D DriftingSmoke() => new()
    {
        Name = "DriftingSmoke",
        Amount = GraphicsPresets.ScaleParticleCount(SmokeVisualConfig.DriftingSmokeAmount, GraphicsSettings.CurrentConfig),
        Lifetime = 18f,
        Preprocess = 18f,
        DrawOrder = GpuParticles3D.DrawOrderEnum.ViewDepth,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        Position = new Vector3(-6f, 0.8f, 0f),
        VisibilityAabb = new Aabb(new Vector3(-90f, -4f, -40f), new Vector3(180f, 20f, 80f)),
        DrawPass1 = SmokeQuad(new Color(0.62f, 0.60f, 0.56f)),
        ProcessMaterial = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(55f, 0.5f, 20f),
            Direction = new Vector3(1f, 0.05f, 0.3f),
            Spread = 15f,
            InitialVelocityMin = 0.4f,
            InitialVelocityMax = 0.9f,
            Gravity = new Vector3(0.04f, 0.015f, 0f),
            ScaleMin = SmokeVisualConfig.DriftingSmokeScaleMin,
            ScaleMax = SmokeVisualConfig.DriftingSmokeScaleMax,
            ScaleCurve = GrowCurve(0.6f, 1.3f),
            AngleMin = -180f,
            AngleMax = 180f,
            ColorRamp = FadeRamp(SmokeVisualConfig.DriftingSmokePeakAlpha),
            TurbulenceEnabled = true,
            TurbulenceNoiseStrength = 0.4f,
            TurbulenceNoiseScale = 9f,
        },
    };

    public static GpuParticles3D SmokeColumn(Vector3 pos, float peakAlpha = SmokeVisualConfig.CraterColumnPeakAlpha) => new()
    {
        Name = "SmokeColumn",
        Amount = GraphicsPresets.ScaleParticleCount(SmokeVisualConfig.CraterColumnAmount, GraphicsSettings.CurrentConfig),
        Lifetime = 10f,
        Preprocess = 10f,
        DrawOrder = GpuParticles3D.DrawOrderEnum.ViewDepth,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        Position = pos,
        VisibilityAabb = new Aabb(new Vector3(-10f, -1f, -10f), new Vector3(30f, 22f, 20f)),
        DrawPass1 = SmokeQuad(new Color(0.30f, 0.29f, 0.28f)),
        ProcessMaterial = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 0.5f,
            Direction = Vector3.Up,
            Spread = 12f,
            InitialVelocityMin = 0.9f,
            InitialVelocityMax = 1.6f,
            Gravity = new Vector3(0.35f, 0.1f, 0.12f),
            DampingMin = 0.1f,
            DampingMax = 0.2f,
            ScaleMin = 1.0f,
            ScaleMax = 1.6f,
            ScaleCurve = GrowCurve(0.8f, SmokeVisualConfig.CraterColumnGrowEnd),
            AngleMin = -180f,
            AngleMax = 180f,
            ColorRamp = FadeRamp(peakAlpha),
        },
    };

    private static GpuParticles3D AmbientEmbers() => new()
    {
        Name = "AetherMotes",
        Amount = GraphicsPresets.ScaleParticleCount(36, GraphicsSettings.CurrentConfig, minCount: 8),
        Lifetime = 9f,
        Preprocess = 9f,
        Position = new Vector3(0f, 0.6f, 0f),
        VisibilityAabb = new Aabb(new Vector3(-80f, -3f, -40f), new Vector3(160f, 14f, 80f)),
        DrawPass1 = EmberQuad(new Color(0.62f, 0.5f, 1f), 1.6f, 0.06f),
        ProcessMaterial = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(50f, 0.6f, 14f),
            Direction = new Vector3(1f, 0.3f, 0.2f),
            Spread = 40f,
            InitialVelocityMin = 0.2f,
            InitialVelocityMax = 0.5f,
            Gravity = new Vector3(0.05f, 0.06f, 0f),
            ColorRamp = FadeRamp(0.8f),
            TurbulenceEnabled = true,
            TurbulenceNoiseStrength = 1.2f,
            TurbulenceNoiseScale = 4f,
        },
    };
}
