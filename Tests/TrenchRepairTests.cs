using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public class TrenchRepairTests
{
    private static readonly ArtilleryBatterySpec Heavy = ArtillerySystem.SpecFor(UnitRoster.Get("ah_skoda"));
    private static readonly ArtilleryBatterySpec Light = ArtillerySystem.SpecFor(UnitRoster.Get("fr_canon75"));

    private static (BattleSim Sim, SquadState Men, TrenchSegment Trench) Held(string defender = "de_infanterie", float integrity = 0.5f)
    {
        var sim = new BattleSim(new BattleSetup("t", "T", Alliance.Entente, Alliance.CentralPowers,
            [new("fr_poilu", 28)], [new(defender, UnitRoster.Get(defender).ModelCount)], null,
            AttackerMunitions: 0, DefenderMunitions: 0, BattleSeed: 1916, TerrainType: "plains"));
        sim.AiOverride = (_, _) => { };
        var men = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        var trench = sim.Trenches.Where(t => t.Side == Alliance.CentralPowers && !t.IsPillbox)
            .MaxBy(t => MathF.Abs(t.Center.Z))!;
        sim.IssueGarrison(men.Id, trench.Id);
        for (int i = 0; i < 2400 && !men.IsInTrench; i++) sim.StepFixed(0.05f);
        Assert.True(men.IsInTrench);
        trench.Integrity = integrity;
        return (sim, men, trench);
    }

    private static void Run(BattleSim sim, float seconds)
    {
        for (float t = 0f; t < seconds; t += 0.05f) sim.StepFixed(0.05f);
    }

    [Fact]
    public void EmptyTrench_IsWornDownAndBlownIn_AsOftenAsAHeldOne()
    {
        var (sim, _, held) = Held(integrity: 1f);
        var empty = sim.Trenches.First(t => t.Side == Alliance.CentralPowers && !t.IsPillbox && t != held && t.OccupantSquadId is null);
        sim.ShellEmptyTrenches(empty.Center, Light);
        Assert.Equal(1f - sim.Rules.LightShellTrenchDamage, empty.Integrity, 3);
        sim.ShellEmptyTrenches(empty.Center + new Vec2(0f, Light.ExplosionRadius), Light);
        Assert.Equal(1f - sim.Rules.LightShellTrenchDamage, empty.Integrity, 3);

        empty.Integrity = 1f;
        for (int i = 0; i < 3; i++) sim.ShellEmptyTrenches(empty.Center, Heavy);
        Assert.False(empty.IsDestroyed);
        sim.ShellEmptyTrenches(empty.Center, Heavy);
        Assert.True(empty.IsDestroyed);

        sim.ShellEmptyTrenches(held.Center, Heavy); // its garrison's own shell damage covers it
        Assert.Equal(1f, held.Integrity);
    }

    [Fact]
    public void Garrison_RepairsInPeace_AndNotUnderFire()
    {
        var (sim, men, trench) = Held();
        Run(sim, 30f);
        Assert.True(men.IsRepairing);
        Assert.InRange(trench.Integrity, 0.70f, 0.81f);
        Assert.StartsWith("Repairing trench", SquadText.Status(men));

        men.Suppression = 80f;
        sim.StepFixed(0.05f);
        float underFire = trench.Integrity;
        Assert.False(men.IsRepairing);
        Run(sim, 5f);
        Assert.Equal(underFire, trench.Integrity);

        Run(sim, 60f);
        Assert.Equal(1f, trench.Integrity);
        Assert.False(men.IsRepairing);
    }

    [Fact]
    public void Engineers_WorkTwiceAsFast_AndNobodyMendsABlownInTrench()
    {
        var (line, _, lineTrench) = Held();
        Run(line, 20f);
        var (iron, _, ironTrench) = Held("de_ironhex");
        Run(iron, 20f);
        Assert.InRange((ironTrench.Integrity - 0.5f) / (lineTrench.Integrity - 0.5f), 1.8f, 2.2f);

        iron.DestroyTrench(ironTrench.Id);
        Run(iron, 20f);
        Assert.True(ironTrench.IsDestroyed);
    }

    [Theory]
    [InlineData("gb_sappers", true)]
    [InlineData("de_ironhex", true)]
    [InlineData("fr_poilu", true)]
    [InlineData("gb_markiv", false)]
    [InlineData("fr_cuirassiers", false)]
    [InlineData("fr_canon75", false)]
    [InlineData("ah_golem", false)]
    public void OnlyMenOnFootDig(string unit, bool digs) => Assert.Equal(digs, BattleSim.CanRepairTrench(UnitRoster.Get(unit)));
}
