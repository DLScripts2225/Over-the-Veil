using OverTheVeil.Battle;
using OverTheVeil.Campaign;
using OverTheVeil.Core;
using OverTheVeil.Magic;
using Xunit;

namespace OverTheVeil.Tests;

/// <summary>The battle AI picks spells by what they are worth; and the unit rules that came with the balance pass.</summary>
[Collection("TerrainStaticState")]
public sealed class SpellJudgeTests
{
    private static BattleSim Make(string[] entente, string[] central, BattleFatigueTier attackerFatigue = BattleFatigueTier.Fresh)
    {
        static BattleRegimentSpec[] Full(string[] ids) => ids.Select(id => new BattleRegimentSpec(id, UnitRoster.Get(id).ModelCount)).ToArray();
        var sim = new BattleSim(new BattleSetup("verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers, Full(entente), Full(central), null,
            BattleSeed: 1916, AttackerFatigue: attackerFatigue));
        sim.AiOverride = (_, _) => { };
        return sim;
    }

    [Fact]
    public void HarmfulSpells_GoWhereTheyHitMost()
    {
        var sim = Make(new[] { "fr_poilu" }, new[] { "de_infanterie", "de_infanterie", "de_infanterie" });
        var foes = sim.Squads.Where(s => s.Side == Alliance.CentralPowers).ToList();
        foes[0].Position = new Vec2(-30f, 20f);
        foes[1].Position = new Vec2(20f, 20f);
        foes[2].Position = new Vec2(24f, 20f);

        var spot = SpellJudge.BestSpot(sim, Alliance.Entente, SpellBook.Get("gb_arc_tempest"));
        Assert.NotNull(spot);
        Assert.True(spot.Value.Center.X > 0f, "The tempest should strike the two squads standing together.");
    }

    [Fact]
    public void NothingWorthCasting_KeepsTheAether()
    {
        // Fresh men far from any enemy need no ward, no mist and no raising.
        var sim = Make(new[] { "fr_poilu" }, new[] { "ah_landwehr" });
        sim.Squads[0].Position = new Vec2(0f, -60f);
        sim.Squads[1].Position = new Vec2(0f, 60f);
        foreach (var id in new[] { "fr_aegis_sigil", "gb_spectral_mist" })
            Assert.Null(SpellJudge.BestSpot(sim, Alliance.Entente, SpellBook.Get(id)));
        foreach (var id in new[] { "de_iron_hex_surge", "ah_raise_muddead" })
            Assert.Null(SpellJudge.BestSpot(sim, Alliance.CentralPowers, SpellBook.Get(id)));
    }

    [Fact]
    public void AFullPool_IsSpentOnSmallEffectsToo()
    {
        var sim = Make(new[] { "fr_poilu" }, new[] { "ah_landwehr" });
        var remnant = sim.Squads[1];
        remnant.AliveModels = 1;
        remnant.CurrentModelHp = remnant.Def.HpPerModel;
        remnant.Position = new Vec2(0f, 60f);
        sim.Squads[0].Position = new Vec2(0f, -60f);

        Assert.Null(SpellJudge.Best(sim, Alliance.Entente));
        sim.Aether.Add(Alliance.Entente, 100f);
        Assert.NotNull(SpellJudge.Best(sim, Alliance.Entente));
    }

    [Fact]
    public void Golem_BarsItsSector_UntilHalfItsHealthIsGone()
    {
        var sim = Make(new[] { "gb_markiv" }, new[] { "ah_golem" });
        var tank = sim.Squads[0];
        var golem = sim.Squads[1];
        Assert.True(golem.BarsGround);
        Assert.False(golem.Def.CanHoldGround); // it still cannot take a sector
        Assert.False(tank.BarsGround);
        golem.ApplyDamage(golem.Def.TotalHp * 0.6f);
        Assert.True(golem.IsAlive);
        Assert.False(golem.BarsGround);
    }

    [Fact]
    public void TiredMen_DoLessHarm()
    {
        float Harm(BattleFatigueTier tier)
        {
            var sim = Make(new[] { "fr_poilu" }, new[] { "de_infanterie" }, tier);
            sim.Squads[0].Position = new Vec2(0f, 0f);
            sim.Squads[1].Position = new Vec2(0f, 2f);
            float before = sim.Squads[1].TotalHp;
            sim.Step(0.05f);
            return before - sim.Squads[1].TotalHp;
        }
        Assert.True(Harm(BattleFatigueTier.Exhausted) < Harm(BattleFatigueTier.Winded));
        Assert.True(Harm(BattleFatigueTier.Winded) < Harm(BattleFatigueTier.Fresh));
    }

    [Fact]
    public void Vickers_AreWorthMoreInDefence_AndRevenantsInAttack()
    {
        var guns = new Regiment("gb_vickers");
        var dead = new Regiment("ah_muddead");
        Assert.True(guns.StrengthIn(1914, defending: true) > guns.StrengthIn(1914));
        Assert.True(dead.StrengthIn(1914, defending: true) < dead.StrengthIn(1914));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ABattery_BringsAnEscortThatHoldsGround_ButIsNoRegiment(bool gunsAttack)
    {
        var guns = new BattleRegimentSpec[] { new("de_minenwerfer", 5), new("de_infanterie", 28) };
        var foe = new BattleRegimentSpec[] { new("fr_poilu", 28) };
        var (atk, def) = gunsAttack ? (Alliance.CentralPowers, Alliance.Entente) : (Alliance.Entente, Alliance.CentralPowers);
        var sim = new BattleSim(new BattleSetup("s", "S", atk, def, gunsAttack ? guns : foe, gunsAttack ? foe : guns, null));

        var escort = Assert.Single(sim.Squads, s => s.IsEscort);
        Assert.Equal("de_infanterie", escort.Def.Id);
        Assert.Equal(10, escort.AliveModels);
        Assert.True(escort.Def.CanHoldGround);
        var outcome = sim.BuildOutcome();
        Assert.Equal(gunsAttack ? 2 : 1, outcome.AttackerSurvivingModels.Count);
        Assert.Equal(gunsAttack ? 1 : 2, outcome.DefenderSurvivingModels.Count);
        Assert.Null(BattleSim.EscortFor(foe[0], sim.Rules));
    }

    [Fact]
    public void Guns_CountForLessWhenTheirArmyDefends()
    {
        var army = new[] { new Regiment("fr_poilu"), new Regiment("fr_canon75") };
        Assert.True(Army.CombinedStrength(army, 1914, defending: true) < Army.CombinedStrength(army, 1914));
        var infantry = new[] { new Regiment("fr_poilu") };
        Assert.Equal(Army.CombinedStrength(infantry, 1914), Army.CombinedStrength(infantry, 1914, defending: true));
    }
}
