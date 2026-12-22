using OverTheVeil.Battle;
using OverTheVeil.Core;
using OverTheVeil.Magic;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public sealed class MagicTests
{
    [Fact]
    public void SpellBook_HasTwoSpellsPerNation()
    {
        Assert.Equal(8, SpellBook.All.Count);
        Assert.Equal(4, SpellBook.ForAlliance(Alliance.Entente).Count);
        Assert.Equal(4, SpellBook.ForAlliance(Alliance.CentralPowers).Count);
    }

    [Fact]
    public void AetherPool_LandwehrBonusAndSpend()
    {
        var pool = new AetherPool();
        float start = pool.Get(Alliance.CentralPowers);
        pool.OnModelsLost(Alliance.CentralPowers, 10, hasMassConscription: true);
        Assert.True(pool.Get(Alliance.CentralPowers) > start + 10f);
        Assert.True(pool.TrySpend(Alliance.CentralPowers, 20f));
    }

    [Fact]
    public void BattleSim_TryCastSpell_AppliesEffectAndCooldown()
    {
        var setup = new BattleSetup(
            "verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers,
            new BattleRegimentSpec[] { new("fr_poilu", 28) },
            new BattleRegimentSpec[] { new("de_infanterie", 28) },
            null);
        var sim = new BattleSim(setup);
        var enemy = sim.Squads.First(s => s.Side == Alliance.CentralPowers);

        bool cast = sim.TryCastSpell(Alliance.Entente, "fr_solar_flare", enemy.Position);
        Assert.True(cast);
        Assert.True(enemy.Suppression >= 50f);
        Assert.True(sim.SpellCooldown(Alliance.Entente, "fr_solar_flare") > 0f);
        Assert.False(sim.TryCastSpell(Alliance.Entente, "fr_solar_flare", enemy.Position));
    }
}
