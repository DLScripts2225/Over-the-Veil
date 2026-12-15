using System.Text.Json;
using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class AssetPipelineTests
{
    [Fact]
    public void AnimationMap_ResolvesCanonicalAndMixamoAliases()
    {
        var mixamo = new[] { "Rifle Idle", "Rifle Run", "Firing Rifle", "Dying" };
        Assert.Equal("Rifle Idle", UnitAnimationMap.ResolveClip(mixamo, UnitAnimState.Idle));
        Assert.Equal("Rifle Run", UnitAnimationMap.ResolveClip(mixamo, UnitAnimState.Walk));
        Assert.Equal("Firing Rifle", UnitAnimationMap.ResolveClip(mixamo, UnitAnimState.Fire));
        Assert.Equal("Dying", UnitAnimationMap.ResolveClip(mixamo, UnitAnimState.Death));
        Assert.Equal("Firing Rifle", UnitAnimationMap.ResolveClip(mixamo, UnitAnimState.Melee)); // Melee -> Fire fallback
        Assert.Equal("Rifle Idle", UnitAnimationMap.ResolveClip(mixamo, UnitAnimState.Crouch));  // Crouch -> Idle fallback

        var noDeath = new[] { "idle", "walk" };
        Assert.Null(UnitAnimationMap.ResolveClip(noDeath, UnitAnimState.Death));
    }

    [Fact]
    public void AnimationMap_DetermineState_PrioritizesCorrectly()
    {
        Assert.Equal(UnitAnimState.Death, UnitAnimationMap.DetermineState(true, true, true, true, true));
        Assert.Equal(UnitAnimState.Melee, UnitAnimationMap.DetermineState(false, true, true, true, false));
        Assert.Equal(UnitAnimState.Fire, UnitAnimationMap.DetermineState(false, true, true, false, false));
        Assert.Equal(UnitAnimState.Walk, UnitAnimationMap.DetermineState(false, true, false, false, false));
        Assert.Equal(UnitAnimState.Crouch, UnitAnimationMap.DetermineState(false, false, false, false, true));
        Assert.Equal(UnitAnimState.Idle, UnitAnimationMap.DetermineState(false, false, false, false, false));
    }

    [Fact]
    public void AssetManifest_CoversAllTwentyUnitRosterVisualTags()
    {
        string dir = AppContext.BaseDirectory;
        string? manifestPath = null;
        for (int i = 0; i < 6; i++)
        {
            string candidate = Path.Combine(dir, "Tools", "AssetPipeline", "asset_manifest.json");
            if (File.Exists(candidate)) { manifestPath = candidate; break; }
            dir = Directory.GetParent(dir)?.FullName ?? dir;
        }
        Assert.NotNull(manifestPath);

        using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath!));
        var tags = doc.RootElement.GetProperty("units")
            .EnumerateArray()
            .Select(e => e.GetProperty("visualTag").GetString())
            .ToHashSet();

        Assert.Equal(20, UnitRoster.All.Count);
        foreach (var u in UnitRoster.All)
            Assert.Contains(u.VisualTag, tags);
    }
}
