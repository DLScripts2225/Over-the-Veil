using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class GraphicsQualityTests
{
    [Fact]
    public void AllPresets_ExistAndScaleMonotonically()
    {
        var low = GraphicsPresets.Get(GraphicsQuality.Low);
        var med = GraphicsPresets.Get(GraphicsQuality.Medium);
        var high = GraphicsPresets.Get(GraphicsQuality.High);
        var ultra = GraphicsPresets.Get(GraphicsQuality.Ultra);

        Assert.False(low.SsaoEnabled);
        Assert.False(low.VolumetricFogEnabled);
        Assert.True(med.SsaoEnabled);
        Assert.False(med.VolumetricFogEnabled);
        Assert.True(high.SsaoEnabled);
        Assert.True(high.VolumetricFogEnabled);
        Assert.True(ultra.SsaoEnabled);
        Assert.True(ultra.VolumetricFogEnabled);

        Assert.True(low.DirectionalShadowSize < med.DirectionalShadowSize);
        Assert.True(med.DirectionalShadowSize < high.DirectionalShadowSize);
        Assert.True(high.DirectionalShadowSize < ultra.DirectionalShadowSize);

        Assert.True(low.ParticleBudgetScale < med.ParticleBudgetScale);
        Assert.True(med.ParticleBudgetScale < high.ParticleBudgetScale);
        Assert.True(high.ParticleBudgetScale < ultra.ParticleBudgetScale);
    }

    [Fact]
    public void ScaleParticleCount_RespectsMinFloor()
    {
        var low = GraphicsPresets.Get(GraphicsQuality.Low);
        var ultra = GraphicsPresets.Get(GraphicsQuality.Ultra);

        Assert.Equal(4, GraphicsPresets.ScaleParticleCount(2, low, minCount: 4));
        Assert.True(GraphicsPresets.ScaleParticleCount(40, low) < GraphicsPresets.ScaleParticleCount(40, ultra));
    }

    [Fact]
    public void Next_CyclesThroughAllLevelsAndWrapsToLow()
    {
        var q = GraphicsQuality.Low;
        q = GraphicsPresets.Next(q);
        Assert.Equal(GraphicsQuality.Medium, q);
        q = GraphicsPresets.Next(q);
        Assert.Equal(GraphicsQuality.High, q);
        q = GraphicsPresets.Next(q);
        Assert.Equal(GraphicsQuality.Ultra, q);
        q = GraphicsPresets.Next(q);
        Assert.Equal(GraphicsQuality.Low, q);
    }
}
