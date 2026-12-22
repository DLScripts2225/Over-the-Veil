using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Overcast WWI battlefield atmosphere: AgX filmic tonemapping, procedural overcast sky IBL,
/// conservative SSAO with elevated LightAffect to deepen trenches, exponential height/distance fog,
/// HDR-only glow (>1.0), soft PCF/CSM shadows, subtle vignette, and live quality preset support.
/// </summary>
public static partial class BattleAtmosphere
{
    public static void Build(Node3D parent)
    {
        parent.AddChild(new BattleAtmosphereRig { Name = "BattleAtmosphereRig" });
    }

    private sealed partial class BattleAtmosphereRig : Node3D
    {
        private WorldEnvironment _worldEnv = null!;
        private DirectionalLight3D _sun = null!;
        private FogVolume _groundMist = null!;
        private ScreenVignetteOverlay _vignette = null!;

        public override void _Ready()
        {
            _worldEnv = new WorldEnvironment { Environment = BuildEnvironment(GraphicsSettings.CurrentConfig), Name = "WorldEnvironment" };
            _sun = BuildSun(GraphicsSettings.CurrentConfig);
            _groundMist = BuildGroundMist();
            _vignette = new ScreenVignetteOverlay { Name = "ScreenVignette" };

            AddChild(_worldEnv);
            AddChild(_sun);
            AddChild(_groundMist);
            AddChild(_vignette);

            ApplyPreset(GraphicsSettings.CurrentConfig);
            GraphicsSettings.Changed += ApplyPreset;
        }

        public override void _ExitTree()
        {
            GraphicsSettings.Changed -= ApplyPreset;
        }

        private void ApplyPreset(GraphicsPresetConfig cfg)
        {
            var env = _worldEnv.Environment;
            if (env is not null)
            {
                env.SsaoEnabled = cfg.SsaoEnabled;
                env.SsaoRadius = cfg.SsaoRadius;
                env.SsaoIntensity = cfg.SsaoIntensity;
                env.SsaoLightAffect = cfg.SsaoLightAffect;
                env.SsilEnabled = cfg.SsilEnabled;
                env.SsrEnabled = cfg.SsrEnabled;
                env.VolumetricFogEnabled = cfg.VolumetricFogEnabled;
            }

            _sun.DirectionalShadowMode = cfg.ShadowSplits switch
            {
                <= 1 => DirectionalLight3D.ShadowMode.Orthogonal,
                2 => DirectionalLight3D.ShadowMode.Parallel2Splits,
                _ => DirectionalLight3D.ShadowMode.Parallel4Splits,
            };
            _sun.DirectionalShadowMaxDistance = cfg.ShadowMaxDistance;

            _groundMist.Visible = cfg.VolumetricFogEnabled;
            _vignette.SetStrength(cfg.VignetteStrength);
        }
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
            SkyTopColor = new Color(0.44f, 0.48f, 0.53f),
            SkyHorizonColor = new Color(0.68f, 0.70f, 0.69f),
            SkyCurve = 0.20f,
            SkyCover = clouds,
            SkyCoverModulate = new Color(0.58f, 0.60f, 0.62f, 0.85f),
            GroundBottomColor = new Color(0.24f, 0.22f, 0.20f),
            GroundHorizonColor = new Color(0.58f, 0.57f, 0.54f),
            SunAngleMax = 10f,
            SunCurve = 0.42f,
            EnergyMultiplier = 1.20f,
        };
        return new Sky { SkyMaterial = mat, RadianceSize = Sky.RadianceSizeEnum.Size256 };
    }

    private static Godot.Environment BuildEnvironment(GraphicsPresetConfig cfg) => new()
    {
        BackgroundMode = Godot.Environment.BGMode.Sky,
        Sky = BuildSky(),
        AmbientLightSource = Godot.Environment.AmbientSource.Sky,
        AmbientLightEnergy = 1.35f,
        ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,

        TonemapMode = Godot.Environment.ToneMapper.Agx,
        TonemapExposure = 1.55f,
        TonemapWhite = 6.0f,

        SsaoEnabled = cfg.SsaoEnabled,
        SsaoRadius = cfg.SsaoRadius,
        SsaoIntensity = cfg.SsaoIntensity,
        SsaoPower = 1.65f,
        SsaoDetail = 0.65f,
        SsaoLightAffect = cfg.SsaoLightAffect,

        SsilEnabled = cfg.SsilEnabled,
        SsilRadius = 4.0f,
        SsilIntensity = 0.42f,
        SsilSharpness = 0.98f,

        SsrEnabled = cfg.SsrEnabled,
        SsrMaxSteps = 56,
        SsrFadeIn = 0.15f,
        SsrFadeOut = 2.0f,
        SsrDepthTolerance = 0.25f,

        GlowEnabled = true,
        GlowIntensity = 0.52f,
        GlowStrength = 0.85f,
        GlowBloom = 0.0f,
        GlowHdrThreshold = 1.9f,
        GlowHdrScale = 2.0f,
        GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,

        FogEnabled = true,
        FogMode = Godot.Environment.FogModeEnum.Exponential,
        FogDensity = SmokeVisualConfig.ExponentialFogDensity,
        FogHeight = 1.8f,
        FogHeightDensity = 0.045f,
        FogAerialPerspective = 0.85f,
        FogSkyAffect = 0.0f,

        VolumetricFogEnabled = cfg.VolumetricFogEnabled,
        VolumetricFogDensity = SmokeVisualConfig.VolumetricFogDensity,
        VolumetricFogAlbedo = new Color(0.66f, 0.66f, 0.64f),
        VolumetricFogAnisotropy = 0.35f,
        VolumetricFogLength = 200f,
        VolumetricFogDetailSpread = 2f,
        VolumetricFogAmbientInject = 0.68f,
        VolumetricFogSkyAffect = 0.25f,
        VolumetricFogTemporalReprojectionEnabled = true,

        AdjustmentEnabled = true,
        AdjustmentSaturation = 0.82f,
        AdjustmentContrast = 1.07f,
        AdjustmentBrightness = 1.0f,
    };

    private static DirectionalLight3D BuildSun(GraphicsPresetConfig cfg) => new()
    {
        Name = "OvercastSun",
        LightColor = new Color(0.95f, 0.90f, 0.82f),
        LightEnergy = 1.30f,
        LightSpecular = 0.4f, // keeps the wet ground from flashing white
        LightAngularDistance = 2.6f,
        LightVolumetricFogEnergy = 0.58f,
        RotationDegrees = new Vector3(-18f, 38f, 0f),
        ShadowEnabled = true,
        ShadowBlur = 2.4f,
        ShadowBias = 0.03f,
        ShadowNormalBias = 1.25f,
        DirectionalShadowMode = cfg.ShadowSplits switch
        {
            <= 1 => DirectionalLight3D.ShadowMode.Orthogonal,
            2 => DirectionalLight3D.ShadowMode.Parallel2Splits,
            _ => DirectionalLight3D.ShadowMode.Parallel4Splits,
        },
        DirectionalShadowSplit1 = 0.06f,
        DirectionalShadowSplit2 = 0.16f,
        DirectionalShadowSplit3 = 0.42f,
        DirectionalShadowBlendSplits = true,
        DirectionalShadowMaxDistance = cfg.ShadowMaxDistance,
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
