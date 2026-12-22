using OverTheVeil.Battle;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public class TerrainFieldTests
{
    /// <summary>These check the default field, whatever battle another test left behind.</summary>
    public TerrainFieldTests() => TerrainField.ResetDefault();

    [Fact]
    public void TrenchLinesAreContinuousZigzagWithinBounds()
    {
        foreach (var line in TrenchLines.All)
        {
            Assert.NotEmpty(line.Segments);
            Assert.Equal(-TrenchLines.HalfLength, line.Segments[0].AX, 3);
            Assert.Equal(TrenchLines.HalfLength, line.Segments[^1].BX, 3);
            for (int i = 1; i < line.Segments.Count; i++)
            {
                Assert.Equal(line.Segments[i - 1].BX, line.Segments[i].AX, 4);
                Assert.Equal(line.Segments[i - 1].BZ, line.Segments[i].AZ, 4);
            }
            Assert.All(line.Segments, s => Assert.InRange(MathF.Abs(s.AZ - line.BaseZ), 0f, TrenchLines.Amplitude + 1e-3f));
        }
    }

    [Fact]
    public void GarrisonPointsSitInsideTheTrench()
    {
        // BattleSim garrisons at x = -22, 0, 22: these must be mid-bay, i.e. on the trench floor.
        foreach (var line in TrenchLines.All)
            foreach (float x in new[] { -22f, 0f, 22f })
            {
                float cz = line.CenterZ(x);
                var (dist, _) = line.Query(x, cz);
                Assert.True(dist < 0.01f);
                float floor = TerrainField.SampleHeight(x, cz);
                float lip = TerrainField.SampleHeight(x, cz + line.FrontDir * (TrenchLines.TopHalfWidth + 0.75f));
                Assert.True(lip - floor > TrenchLines.Depth * 0.8f, $"trench at z={line.BaseZ} x={x} too shallow: {lip - floor}");
            }
    }

    [Fact]
    public void SplatWeightsAreNormalisedAndCratersAreWet()
    {
        var c = TerrainField.Craters[0];
        TerrainField.Sample(c.X, c.Z, out var inCrater);
        TerrainField.Sample(0f, 60f, out var rear);
        foreach (var s in new[] { inCrater, rear })
            Assert.Equal(1f, s.Wet + s.Earth + s.Grass, 3);
        Assert.True(inCrater.Wet > inCrater.Grass);
        Assert.True(inCrater.Puddle > 0.5f);
        Assert.True(TerrainField.SampleHeight(c.X, c.Z) < TerrainField.SampleHeight(c.X + c.Radius * 1.15f, c.Z));
    }

    [Fact]
    public void UphillSlopeReducesMovementSpeed()
    {
        Assert.Equal(1f, TerrainMovement.SlopeSpeedMultiplier(0f), 4);
        Assert.True(TerrainMovement.SlopeSpeedMultiplier(0.35f) < 0.75f);

        // Find a real uphill slope on the battlefield (hills rise past |z| > 34)
        float uphill = TerrainMovement.MovementSpeedMultiplier(0f, 40f, 0f, 1f);
        float downhill = TerrainMovement.MovementSpeedMultiplier(0f, 40f, 0f, -1f);
        Assert.True(uphill < downhill, $"Expected uphill ({uphill}) < downhill ({downhill})");
    }

    [Fact]
    public void TrenchCrossingReducesMovementSpeed()
    {
        var line = TrenchLines.All[0];
        float cz = line.CenterZ(0f);
        Assert.True(TerrainMovement.IsCrossingTrench(0f, cz));
        float regular = TerrainMovement.TrenchSpeedMultiplier(0f, cz, trenchRaider: false, heavyCrusher: false);
        float raider = TerrainMovement.TrenchSpeedMultiplier(0f, cz, trenchRaider: true, heavyCrusher: false);
        Assert.True(regular < 0.7f);
        Assert.True(raider > regular);
    }

    [Fact]
    public void DynamicCratersSlowMovementAndRespectPoolCap()
    {
        TerrainField.ClearDynamicCraters();
        try
        {
            const float x = 50f, z = 40f;
            Assert.False(TerrainField.IsInCrater(x, z));
            Assert.Equal(1f, TerrainMovement.CraterSpeedMultiplier(x, z, heavyCrusher: false), 4);

            TerrainField.AddDynamicCrater(x, z, 2.0f, 0.5f);
            Assert.True(TerrainField.IsInCrater(x, z));
            Assert.True(TerrainMovement.CraterSpeedMultiplier(x, z, heavyCrusher: false) < 0.8f);

            for (int i = 0; i < TerrainField.MaxDynamicCraters + 25; i++)
                TerrainField.AddDynamicCrater(i * 0.5f, -40f, 1.5f, 0.4f);

            Assert.Equal(TerrainField.MaxDynamicCraters, TerrainField.DynamicCraterCount);
        }
        finally
        {
            TerrainField.ClearDynamicCraters();
        }
    }
}
