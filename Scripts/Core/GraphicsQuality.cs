namespace OverTheVeil.Core;

public enum GraphicsQuality
{
    Low = 0,
    Medium = 1,
    High = 2,
    Ultra = 3,
}

/// <summary>Pure-C# rendering quality preset knobs shared by battle atmosphere, particles, and UI.</summary>
public readonly record struct GraphicsPresetConfig(
    GraphicsQuality Quality,
    bool SsaoEnabled,
    float SsaoRadius,
    float SsaoIntensity,
    float SsaoLightAffect,
    bool SsilEnabled,
    bool SsrEnabled,
    bool VolumetricFogEnabled,
    int DirectionalShadowSize,
    int ShadowSplits,
    float ShadowMaxDistance,
    float ParticleBudgetScale,
    float VignetteStrength,
    int MsaaLevel);

public static class GraphicsPresets
{
    public static GraphicsPresetConfig Get(GraphicsQuality quality) => quality switch
    {
        GraphicsQuality.Low => new(
            Quality: GraphicsQuality.Low,
            SsaoEnabled: false,
            SsaoRadius: 0.8f,
            SsaoIntensity: 1.0f,
            SsaoLightAffect: 0.25f,
            SsilEnabled: false,
            SsrEnabled: false,
            VolumetricFogEnabled: false,
            DirectionalShadowSize: 1024,
            ShadowSplits: 1,
            ShadowMaxDistance: 95f,
            ParticleBudgetScale: 0.35f,
            VignetteStrength: 0.20f,
            MsaaLevel: 0),

        GraphicsQuality.Medium => new(
            Quality: GraphicsQuality.Medium,
            SsaoEnabled: true,
            SsaoRadius: 1.0f,
            SsaoIntensity: 1.6f,
            SsaoLightAffect: 0.32f,
            SsilEnabled: false,
            SsrEnabled: false,
            VolumetricFogEnabled: false,
            DirectionalShadowSize: 2048,
            ShadowSplits: 2,
            ShadowMaxDistance: 130f,
            ParticleBudgetScale: 0.65f,
            VignetteStrength: 0.25f,
            MsaaLevel: 1),

        GraphicsQuality.Ultra => new(
            Quality: GraphicsQuality.Ultra,
            SsaoEnabled: true,
            SsaoRadius: 1.25f,
            SsaoIntensity: 2.2f,
            SsaoLightAffect: 0.42f,
            SsilEnabled: true,
            SsrEnabled: true,
            VolumetricFogEnabled: true,
            DirectionalShadowSize: 8192,
            ShadowSplits: 4,
            ShadowMaxDistance: 190f,
            ParticleBudgetScale: 1.35f,
            VignetteStrength: 0.30f,
            MsaaLevel: 2),

        _ => new(
            Quality: GraphicsQuality.High,
            SsaoEnabled: true,
            SsaoRadius: 1.15f,
            SsaoIntensity: 2.0f,
            SsaoLightAffect: 0.38f,
            SsilEnabled: true,
            SsrEnabled: true,
            VolumetricFogEnabled: true,
            DirectionalShadowSize: 4096,
            ShadowSplits: 4,
            ShadowMaxDistance: 165f,
            ParticleBudgetScale: 1.0f,
            VignetteStrength: 0.28f,
            MsaaLevel: 2),
    };

    public static GraphicsQuality Next(GraphicsQuality quality) => quality switch
    {
        GraphicsQuality.Low => GraphicsQuality.Medium,
        GraphicsQuality.Medium => GraphicsQuality.High,
        GraphicsQuality.High => GraphicsQuality.Ultra,
        _ => GraphicsQuality.Low,
    };

    public static int ScaleParticleCount(int baseCount, GraphicsPresetConfig cfg, int minCount = 4) =>
        Math.Max(minCount, (int)MathF.Round(baseCount * cfg.ParticleBudgetScale));
}
