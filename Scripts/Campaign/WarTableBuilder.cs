using Godot;

namespace OverTheVeil.Campaign;

/// <summary>
/// The war-room around the map: dark lacquered mahogany table with moulded rim and brass corner caps,
/// a few desk props, and a warm overhead lamp (SpotLight3D, soft shadows) in an otherwise dark room.
/// </summary>
public static class WarTableBuilder
{
    public static void Build(Node3D parent)
    {
        parent.AddChild(new WorldEnvironment { Environment = BuildEnvironment(), Name = "WarRoomEnvironment" });
        BuildLights(parent);
        BuildTable(parent);
        BuildProps(parent);
    }

    private static Godot.Environment BuildEnvironment() => new()
    {
        BackgroundMode = Godot.Environment.BGMode.Color,
        BackgroundColor = new Color(0.025f, 0.02f, 0.018f),
        AmbientLightSource = Godot.Environment.AmbientSource.Color,
        AmbientLightColor = new Color(0.45f, 0.38f, 0.30f),
        AmbientLightEnergy = 0.22f,
        TonemapMode = Godot.Environment.ToneMapper.Aces,
        TonemapExposure = 1.1f,
        SsaoEnabled = true,
        SsaoRadius = 0.8f,
        SsaoIntensity = 1.6f,
        GlowEnabled = true,
        GlowIntensity = 0.4f,
        GlowBloom = 0.0f,
        GlowHdrThreshold = 1.3f,
        AdjustmentEnabled = true,
        AdjustmentSaturation = 0.9f,
    };

    private static void BuildLights(Node3D parent)
    {
        // Hanging lamp over the table: warm, soft-edged pool of light with soft shadows.
        var lamp = new SpotLight3D
        {
            Name = "OverheadLamp",
            LightColor = new Color(1.0f, 0.82f, 0.58f),
            LightEnergy = 9f,
            LightSize = 0.9f,           // physical bulb size -> soft penumbra (PCSS)
            SpotRange = 48f,
            SpotAttenuation = 0.6f,
            SpotAngle = 44f,
            SpotAngleAttenuation = 1.8f,
            ShadowEnabled = true,
            ShadowBlur = 1.2f,
            ShadowBias = 0.03f,
            Position = new Vector3(0.5f, 24f, 3f),
            RotationDegrees = new Vector3(-90f, 0f, 0f),
        };
        parent.AddChild(lamp);

        // Faint cool spill from a window, unshadowed, to keep the far side from going black.
        parent.AddChild(new DirectionalLight3D
        {
            LightColor = new Color(0.55f, 0.66f, 0.85f),
            LightEnergy = 0.12f,
            RotationDegrees = new Vector3(-30f, -145f, 0f),
        });
    }

    public static StandardMaterial3D Mahogany()
    {
        var g = new Gradient();
        g.SetColor(0, new Color(0.10f, 0.035f, 0.02f));
        g.SetColor(1, new Color(0.30f, 0.11f, 0.06f));
        return new StandardMaterial3D
        {
            AlbedoTexture = new NoiseTexture2D
            {
                Width = 512, Height = 512, Seamless = true, GenerateMipmaps = true, ColorRamp = g,
                Noise = new FastNoiseLite
                {
                    NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = 0.02f, FractalOctaves = 4,
                    DomainWarpEnabled = true, DomainWarpAmplitude = 18f, Seed = 1912,
                },
            },
            Uv1Triplanar = true,
            Uv1WorldTriplanar = true,
            Uv1Scale = new Vector3(0.04f, 0.6f, 0.6f), // stretched along X: long grain
            Roughness = 0.42f,
            ClearcoatEnabled = true,
            Clearcoat = 0.7f,
            ClearcoatRoughness = 0.18f,
        };
    }

    public static StandardMaterial3D Brass(float roughness = 0.32f) => new()
    {
        AlbedoColor = new Color(0.78f, 0.60f, 0.30f),
        Metallic = 0.92f,
        Roughness = roughness,
    };

    private static void BuildTable(Node3D parent)
    {
        var wood = Mahogany();
        float top = ReliefMapBuilder.TableTop;
        void Box(Vector3 size, Vector3 pos, Material mat) =>
            parent.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = mat, Position = pos });

        Box(new Vector3(37f, 0.85f, 25f), new Vector3(0f, top - 0.425f, 0f), wood);
        // Raised moulded rim
        Box(new Vector3(38.2f, 0.32f, 0.7f), new Vector3(0f, top + 0.06f, -12.85f), wood);
        Box(new Vector3(38.2f, 0.32f, 0.7f), new Vector3(0f, top + 0.06f, 12.85f), wood);
        Box(new Vector3(0.7f, 0.32f, 25f), new Vector3(-18.75f, top + 0.06f, 0f), wood);
        Box(new Vector3(0.7f, 0.32f, 25f), new Vector3(18.75f, top + 0.06f, 0f), wood);
        // Apron below the top
        Box(new Vector3(36f, 1.6f, 24f), new Vector3(0f, top - 1.65f, 0f), wood);

        var brass = Brass();
        foreach (float sx in new[] { -18.75f, 18.75f })
            foreach (float sz in new[] { -12.85f, 12.85f })
                Box(new Vector3(0.82f, 0.36f, 0.82f), new Vector3(sx, top + 0.07f, sz), brass);
    }

    private static void BuildProps(Node3D parent)
    {
        float top = ReliefMapBuilder.TableTop;
        var brass = Brass(0.28f);

        // Inkwell: dark glass with a brass collar.
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.04f, 0.05f, 0.06f), Roughness = 0.05f, Metallic = 0.1f };
        parent.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.35f, BottomRadius = 0.5f, Height = 0.6f }, MaterialOverride = glass, Position = new Vector3(17.2f, top + 0.3f, -11.4f) });
        parent.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.24f, Height = 0.12f }, MaterialOverride = brass, Position = new Vector3(17.2f, top + 0.66f, -11.4f) });

        // Magnifying glass resting on the map margin.
        var mag = new Node3D { Position = new Vector3(-16.9f, top + 0.08f, 11.3f), RotationDegrees = new Vector3(0f, 35f, 0f) };
        parent.AddChild(mag);
        mag.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.62f, OuterRadius = 0.72f, Rings = 32 }, MaterialOverride = brass });
        mag.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.64f, BottomRadius = 0.64f, Height = 0.03f, RadialSegments = 32 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.95f, 1f, 0.12f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.02f, Metallic = 0.2f },
        });
        mag.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.1f, Height = 1.3f }, MaterialOverride = Mahogany(), Position = new Vector3(1.35f, 0.02f, 0f), RotationDegrees = new Vector3(0f, 0f, 90f) });

        // Stack of dispatches.
        var paper = new StandardMaterial3D { AlbedoColor = new Color(0.80f, 0.74f, 0.60f), Roughness = 0.9f };
        for (int i = 0; i < 4; i++)
            parent.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(2.1f, 0.03f, 2.8f) },
                MaterialOverride = paper,
                Position = new Vector3(-16.9f + i * 0.04f, top + 0.015f + i * 0.03f, -10.6f),
                RotationDegrees = new Vector3(0f, -8f + i * 5f, 0f),
            });
    }
}
