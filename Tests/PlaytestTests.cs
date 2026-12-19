using OverTheVeil.Battle.Playtest;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public class PlaytestTests
{
    [Fact]
    public void ParsesPresetsAndCustomArmies()
    {
        Assert.Equal(5, ArmyPresets.Parse("france").Count);
        var custom = ArmyPresets.Parse("fr_poilu*2, fr_templars:8, gb_markiv");
        Assert.Equal(4, custom.Count);
        Assert.Equal(8, custom[2].ModelCount);
        Assert.Throws<ArgumentException>(() => ArmyPresets.Parse("not_a_unit"));
    }

    [Fact]
    public void BattlesFinishAndAreDeterministic()
    {
        var cfg = new PlaytestConfig("entente", "central", PlaytestStrategy.AllOutAssault, PlaytestStrategy.Doctrine, Runs: 2, MaxSeconds: 600f);
        var first = PlaytestRunner.Run(cfg);
        var again = PlaytestRunner.Run(cfg);
        Assert.Equal(2, first.Runs.Count);
        Assert.Equal(first.Runs.Select(r => (r.Winner, r.Seconds)), again.Runs.Select(r => (r.Winner, r.Seconds)));
        Assert.All(first.Runs, r => Assert.InRange(r.StrengthA, 0f, 1f));
        Assert.Contains("Win rate", first.Report());
    }

    [Fact]
    public void BothSidesAreCommanded()
    {
        var cfg = new PlaytestConfig("entente", "central", PlaytestStrategy.AllOutAssault, PlaytestStrategy.AllOutAssault, Runs: 1);
        var sim = PlaytestRunner.CreateSim(cfg, ArmyPresets.Parse(cfg.ArmyA), ArmyPresets.Parse(cfg.ArmyB), 0);
        for (int i = 0; i < 40; i++) sim.Step(PlaytestRunner.StepSeconds);
        Assert.Contains(sim.Squads, s => s.Side == OverTheVeil.Core.Alliance.Entente && s.Order == OverTheVeil.Battle.OrderKind.Attack);
        Assert.Contains(sim.Squads, s => s.Side == OverTheVeil.Core.Alliance.CentralPowers && s.Order == OverTheVeil.Battle.OrderKind.Attack);
    }
}
