using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Overcast Verdun atmosphere: ACES filmic grade, SSAO + subtle SSIL + SSR (puddles), glow that only
/// catches HDR emitters (Aether cores, muzzle flashes), thin volumetric haze, drifting ground mist
/// FogVolume, and a low, cloud-filtered sun with soft 4-split PSSM shadows.
/// </summary>
public static class BattleAtmosphere
{
    public static void Build(Node3D parent)
    {
        parent.AddChild(new WorldEnvironment { Environment = BuildEnvironment(), Name = "WorldEnvironment" });
        parent.AddChild(BuildSun());
        parent.AddChild(BuildGroundMist());
    }

    private static Sky BuildSky()
    {
        var clouds = new NoiseTexture2D
        {
            Width = 1024, Height = 512, Seamless = true,
            Noise = new FastNoiseLite
            {
                NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = 0.006f,
                FractalOctaves = 5, FractalGain = 0.55f, Seed = 1916,
            },
        };
        var mat = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.52f, 0.55f, 0.58f),
            SkyHorizonColor = new Color(0.76f, 0.75f, 0.71f),
            SkyCurve = 0.18f,
            SkyCover = clouds,
            SkyCoverModulate = new Color(0.62f, 0.62f, 0.62f, 0.8f),
            GroundBottomColor = new Color(0.30f, 0.28f, 0.26f),
            GroundHorizonColor = new Color(0.66f, 0.64f, 0.60f),
            SunAngleMax = 8f,
            SunCurve = 0.4f,
            EnergyMultiplier = 1.25f,
        };
        return new Sky { SkyMaterial = mat, RadianceSize = Sky.RadianceSizeEnum.Size256 };
    }

    private static Godot.Environment BuildEnvironment() => new()
    {
        BackgroundMode = Godot.Environment.BGMode.Sky,
        Sky = BuildSky(),
        AmbientLightSource = Godot.Environment.AmbientSource.Sky,
        AmbientLightEnergy = 0.85f,
        ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,

        TonemapMode = Godot.Environment.ToneMapper.Aces,
        TonemapExposure = 1.05f,
        TonemapWhite = 6f,

        SsaoEnabled = true,
        SsaoRadius = 1.2f,
        SsaoIntensity = 2.2f,
        SsaoPower = 1.6f,
        SsaoDetail = 0.6f,
        SsaoLightAffect = 0.15f,

        SsilEnabled = true,
        SsilRadius = 4.0f,
        SsilIntensity = 0.45f,
        SsilSharpness = 0.98f,

        SsrEnabled = true,
        SsrMaxSteps = 56,
        SsrFadeIn = 0.15f,
        SsrFadeOut = 2.0f,
        SsrDepthTolerance = 0.25f,

        GlowEnabled = true,
        GlowIntensity = 0.55f,
        GlowStrength = 0.90f,
        GlowBloom = 0.0f,
        GlowHdrThreshold = 1.35f,
        GlowHdrScale = 2.0f,
        GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,

        // Distance haze takes the overcast sky colour (aerial perspective) instead of a flat brown tint.
        FogEnabled = true,
        FogMode = Godot.Environment.FogModeEnum.Exponential,
        FogDensity = SmokeVisualConfig.ExponentialFogDensity,
        FogAerialPerspective = 1.0f,
        FogSkyAffect = 0.0f,
        VolumetricFogEnabled = true,
        VolumetricFogDensity = SmokeVisualConfig.VolumetricFogDensity,
        VolumetricFogAlbedo = new Color(0.70f, 0.69f, 0.66f),
        VolumetricFogAnisotropy = 0.35f,
        VolumetricFogLength = 200f,
        VolumetricFogDetailSpread = 2f,
        VolumetricFogAmbientInject = 0.7f,
        VolumetricFogSkyAffect = 0.25f,
        VolumetricFogTemporalReprojectionEnabled = true,

        AdjustmentEnabled = true,
        AdjustmentSaturation = 0.8f,
        AdjustmentContrast = 1.06f,
        AdjustmentBrightness = 1.0f,
    };

    private static DirectionalLight3D BuildSun() => new()
    {
        Name = "OvercastSun",
        LightColor = new Color(0.96f, 0.90f, 0.80f),
        LightEnergy = 1.15f,
        LightAngularDistance = 2.5f,         // wide penumbra: sun diffused through cloud
        LightVolumetricFogEnergy = 0.6f,
        RotationDegrees = new Vector3(-17f, 38f, 0f),
        ShadowEnabled = true,
        ShadowBlur = 2.2f,
        ShadowBias = 0.04f,
        ShadowNormalBias = 1.4f,
        DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
        DirectionalShadowSplit1 = 0.06f,
        DirectionalShadowSplit2 = 0.16f,
        DirectionalShadowSplit3 = 0.42f,
        DirectionalShadowBlendSplits = true,
        DirectionalShadowMaxDistance = 170f,
    };

    private static FogVolume BuildGroundMist()
    {
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/ground_mist.gdshader") };
        mat.SetShaderParameter("density", SmokeVisualConfig.GroundMistDensity);
        return new FogVolume
        {
            Name = "GroundMist",
            Size = new Vector3(190f, 7f, 160f),
            Shape = RenderingServer.FogVolumeShape.Box,
            Position = new Vector3(0f, 1.6f, 0f),
            Material = mat,
        };
    }
}
