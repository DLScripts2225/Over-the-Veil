using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Per-model scene nodes that a MultiMesh cannot carry: the Prague Golem's core embers (GPUParticles3D)
/// and its subtle violet OmniLight3D. RegimentView moves them with each instance transform.
/// </summary>
public static class UnitAttachments
{
    public static bool Has(UnitDefinition def) => def.VisualTag == "ah_golem";

    /// <summary>Local offset of the attachment inside the model (applied through the instance transform).</summary>
    public static Vector3 LocalOffset(UnitDefinition def) => def.VisualTag == "ah_golem" ? PragueGolemBuilder.CoreLocal : Vector3.Zero;

    public static Node3D Create(UnitDefinition def)
    {
        var root = new Node3D { Name = "GolemCore" };
        root.AddChild(new OmniLight3D
        {
            LightColor = new Color(0.66f, 0.34f, 1f),
            LightEnergy = 0.9f,
            OmniRange = 3.2f,
            OmniAttenuation = 1.6f,
            ShadowEnabled = false,
            Position = new Vector3(0f, 0f, 0.18f), // just in front of the grate so the bars throw no full blackout
        });
        root.AddChild(Embers());
        return root;
    }

    private static GpuParticles3D Embers()
    {
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(1f, 0.62f, 0.3f, 1f));
        ramp.SetColor(1, new Color(0.5f, 0.15f, 1f, 0f));
        ramp.AddPoint(0.35f, new Color(0.78f, 0.35f, 1f, 0.9f));

        var process = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(0.18f, 0.2f, 0.04f),
            Direction = new Vector3(0f, 0.6f, 1f),
            Spread = 35f,
            InitialVelocityMin = 0.15f,
            InitialVelocityMax = 0.45f,
            Gravity = new Vector3(0f, 0.55f, 0f), // heat lift
            DampingMin = 0.3f,
            DampingMax = 0.8f,
            TurbulenceEnabled = true,
            TurbulenceNoiseStrength = 0.6f,
            TurbulenceNoiseScale = 2.5f,
            ScaleMin = 0.4f,
            ScaleMax = 1.0f,
            ColorRamp = new GradientTexture1D { Gradient = ramp },
        };
        var spark = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            VertexColorUseAsAlbedo = true,
            AlbedoColor = new Color(2.2f, 2.2f, 2.2f), // HDR so the sparks catch the glow pass
        };
        return new GpuParticles3D
        {
            Amount = 28,
            Lifetime = 1.8f,
            Preprocess = 1.8f,
            LocalCoords = false,
            ProcessMaterial = process,
            DrawPass1 = new QuadMesh { Size = new Vector2(0.035f, 0.035f), Material = spark },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityAabb = new Aabb(new Vector3(-2f, -1f, -2f), new Vector3(4f, 4f, 4f)),
            Position = new Vector3(0f, 0f, 0.1f),
        };
    }
}
