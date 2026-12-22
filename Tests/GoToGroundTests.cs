using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public class GoToGroundTests
{
    private static (BattleSim Sim, SquadState Mine, SquadState Enemy) Open(string unit = "fr_poilu", BattleRulesConfig? rules = null)
    {
        var sim = new BattleSim(new BattleSetup(
            "ground", "Ground", Alliance.Entente, Alliance.CentralPowers,
            new BattleRegimentSpec[] { new(unit, UnitRoster.Get(unit).ModelCount) }, new BattleRegimentSpec[] { new("de_infanterie", 28) }, null,
            PlayerSide: Alliance.Entente, TerrainType: "plains", AttackerMunitions: 0, DefenderMunitions: 0,
            DefenderFortLevel: 0, DefenderEntrenched: false, BattleSeed: 1916, Rules: rules));
        sim.AiOverride = (_, _) => { };
        return (sim, sim.Squads.First(s => s.Side == Alliance.Entente), sim.Squads.First(s => s.Side == Alliance.CentralPowers));
    }

    private static void Run(BattleSim sim, float seconds)
    {
        for (float t = 0f; t < seconds; t += BattleClock.FixedTick) sim.StepFixed(BattleClock.FixedTick);
    }

    [Fact]
    public void HaltedInfantry_GoesToGround_AndGetsUpToMove()
    {
        var (sim, mine, _) = Open();
        Run(sim, 0.5f);
        Assert.False(mine.IsGoneToGround);
        Run(sim, 2f);
        Assert.True(mine.IsGoneToGround);

        sim.IssueMove(mine.Id, mine.Position + new Vec2(12f, 0f));
        Run(sim, 0.5f);
        Assert.False(mine.IsGoneToGround);
    }

    [Theory]
    [InlineData("gb_markiv")]
    [InlineData("fr_canon75")]
    [InlineData("fr_cuirassiers")]
    public void TanksGunsAndHorsemen_StayUp(string unit)
    {
        var (sim, mine, _) = Open(unit);
        Run(sim, 3f);
        Assert.False(mine.IsGoneToGround);
    }

    [Fact]
    public void GoneToGround_TakesLessRifleDamage()
    {
        float LossWith(float mult)
        {
            var (sim, mine, enemy) = Open(rules: new BattleRulesConfig(GroundRifleDamageMult: mult));
            Run(sim, 2f);
            mine.Position = new Vec2(0f, -12f);
            enemy.Position = new Vec2(0f, 4f);
            Assert.Equal(CoverState.Open, sim.EvaluateCoverFor(mine));
            float before = mine.TotalHp;
            Run(sim, 3f);
            Assert.True(mine.IsGoneToGround);
            return before - mine.TotalHp;
        }
        float standing = LossWith(1f), down = LossWith(0.8f);
        Assert.True(standing > 0f);
        Assert.InRange(down / standing, 0.7f, 0.9f);
    }
}
