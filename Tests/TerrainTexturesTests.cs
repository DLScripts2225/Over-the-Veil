using OverTheVeil.Battle;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public class TerrainTexturesTests
{
    [Fact]
    public void CachedHeights_FollowTheBattlefield_WhenASecondBattleUsesAnotherMap()
    {
        try
        {
            foreach (int seed in new[] { 100, 102 }) // a ridge, then a bog
            {
                TerrainField.ApplyLayout(BattlefieldLayout.Generate(seed, $"sector_{seed}", "plains"));
                AssertCacheMatchesGround();
            }
            TerrainField.ResetDefault();
            AssertCacheMatchesGround();
        }
        finally
        {
            TerrainField.ResetDefault();
        }
    }

    /// <summary>Compared at a corner of the cache's grid, where nothing is interpolated.</summary>
    private static void AssertCacheMatchesGround()
    {
        const float x = (128f / 255f * 2f - 1f) * 70f, z = (128f / 255f * 2f - 1f) * 60f;
        Assert.Equal(TerrainField.SampleHeight(x, z), TerrainTextures.SampleHeight(x, z), 0.01f);
    }
}
