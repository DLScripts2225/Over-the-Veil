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

    [Fact]
    public void VariedMapsAndTerrainAreDeterministicForSameSeed()
    {
        var cfg = new PlaytestConfig("entente_line", "central_line", Runs: 2, MaxSeconds: 400f, Seed: 77,
            Attacker: PlaytestAttacker.Both, MapMode: PlaytestMapMode.Varied, Terrain: "hills", FortLevel: 1);
        var a = PlaytestRunner.Run(cfg);
        var b = PlaytestRunner.Run(cfg);
        Assert.Equal(4, a.Runs.Count);
        Assert.Equal(a.Runs.Select(r => (r.Winner, r.Seconds, r.WinReason, r.FirstRoutSeconds)),
            b.Runs.Select(r => (r.Winner, r.Seconds, r.WinReason, r.FirstRoutSeconds)));
    }

    [Fact]
    public void MatchPowerLandsWithinThreePercentAndNeverTrimsOneModelUnits()
    {
        foreach (var (_, entente, central) in ArmyPresets.BalancePairs)
        {
            var e = ArmyPresets.Parse(entente);
            var c = ArmyPresets.Parse(central);
            var (atk, def) = ArmyPresets.MatchPower(e, c, 1f);
            float ratio = ArmyPresets.Power(atk) / ArmyPresets.Power(def, defending: true);
            Assert.InRange(ratio, 0.97f, 1.03f);
            Assert.All(atk.Concat(def), r => Assert.True(r.ModelCount >= 1));
        }
    }

    [Fact]
    public void DefaultArgsKeepOriginalReportFormat()
    {
        var cfg = new PlaytestConfig("entente", "central", Runs: 1, MaxSeconds: 300f, Seed: 1);
        var summary = PlaytestRunner.Run(cfg);
        string report = summary.Report();
        Assert.Contains("# Playtest: entente vs central", report);
        Assert.Contains("| | Army A (Entente side) | Army B (Central side) |", report);
        Assert.DoesNotContain("Attacker win rate:", report);
    }
}
