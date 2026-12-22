using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public class WireTests
{
    private static (BattleSim Sim, SquadState Mine) Open(string unit = "fr_poilu")
    {
        var sim = new BattleSim(new BattleSetup(
            "wire", "Wire", Alliance.Entente, Alliance.CentralPowers,
            new BattleRegimentSpec[] { new(unit, UnitRoster.Get(unit).ModelCount) }, new BattleRegimentSpec[] { new("de_infanterie", 28) }, null,
            PlayerSide: Alliance.Entente, TerrainType: "plains", AttackerMunitions: 0, DefenderMunitions: 0,
            DefenderFortLevel: 0, DefenderEntrenched: false, BattleSeed: 1916));
        sim.AiOverride = (_, _) => { };
        return (sim, sim.Squads.First(s => s.Side == Alliance.Entente));
    }

    /// <summary>The stretch of the enemy's forward wire that is furthest from any gap.</summary>
    private static WireSection Solid(BattleSim sim) => sim.Wire.Where(w => w.Position.Z is > 0f and < 18f && MathF.Abs(w.Position.X) < 38f)
        .MaxBy(w => sim.Layout.WireGaps.Where(g => MathF.Abs(g.Z - w.Position.Z) < 5f).Min(g => MathF.Abs(g.X - w.Position.X)))!;

    [Fact]
    public void TwoShells_CutAStretch_AndOpenAGap()
    {
        var sim = Open().Sim;
        var wire = Solid(sim);
        int gaps = sim.Layout.WireGaps.Length;
        sim.RegisterDynamicCrater(wire.Position.X, wire.Position.Z, 1.8f, 0.3f);
        Assert.False(wire.IsCut);
        Assert.True(sim.Layout.IsInWire(wire.Position.X, wire.Position.Z));
        sim.RegisterDynamicCrater(wire.Position.X, wire.Position.Z, 1.8f, 0.3f);
        Assert.True(wire.IsCut);
        Assert.False(sim.Layout.IsInWire(wire.Position.X, wire.Position.Z));
        Assert.Equal(gaps + 1, sim.Layout.WireGaps.Length);
    }

    [Fact]
    public void MarchingSquad_TakesTheNewGap()
    {
        var (sim, mine) = Open();
        var wire = Solid(sim);
        float x = wire.Position.X;
        mine.Position = mine.PrevPosition = new Vec2(x, wire.Position.Z - 13f);
        sim.IssueMove(mine.Id, new Vec2(x, wire.Position.Z + 3.2f));
        for (int i = 0; i < 10; i++) sim.StepFixed(BattleClock.FixedTick);
        float before = SquadMarch.RouteLeft(mine);
        for (int i = 0; i < 2; i++) sim.RegisterDynamicCrater(x, wire.Position.Z, 1.8f, 0.3f);
        Assert.True(SquadMarch.RouteLeft(mine) <= before + 0.5f);
        Assert.Contains(mine.March.Passages, p => MathF.Abs(p.GateX - x) < 0.1f);
        for (int i = 0; i < 900; i++)
        {
            mine.Suppression = 0f;
            mine.Morale = mine.Def.Morale;
            sim.StepFixed(BattleClock.FixedTick);
            Assert.False(sim.Layout.IsInWire(mine.Position.X, mine.Position.Z));
        }
        Assert.True(mine.Position.Z > wire.Position.Z + 1f);
    }

    [Theory]
    [InlineData("gb_markiv", true)]
    [InlineData("de_ironhex", false)]
    public void OnlyJuggernauts_FlattenWire(string unit, bool flattens)
    {
        var (sim, mine) = Open(unit);
        var wire = Solid(sim);
        mine.Position = mine.PrevPosition = new Vec2(wire.Position.X, wire.Position.Z - 5f);
        sim.IssueMove(mine.Id, new Vec2(wire.Position.X, wire.Position.Z + 2.5f));
        for (int i = 0; i < 400; i++) sim.StepFixed(BattleClock.FixedTick);
        Assert.Equal(flattens, wire.IsCut);
    }

    [Fact]
    public void CuttingEverything_KeepsRouteKeysApart()
    {
        var (sim, mine) = Open();
        foreach (var w in sim.Wire)
            for (int i = 0; i < 2; i++) sim.RegisterDynamicCrater(w.Position.X, w.Position.Z, 1.5f, 0.3f);
        Assert.All(sim.Wire, w => Assert.True(w.IsCut));
        foreach (var line in sim.Layout.FireLines)
            for (float x = -TrenchLines.HalfLength; x <= TrenchLines.HalfLength; x += 0.5f)
                Assert.False(sim.Layout.IsInWire(x, sim.Layout.WireZ(line, x)), $"wire nobody can cut at {x:F1}, belt {sim.Layout.WireZ(line, x):F2}; gaps {sim.Layout.WireGaps.Length}: "
                    + string.Join(", ", sim.Layout.WireGaps.Where(g => MathF.Abs(g.X - x) < 6f && MathF.Abs(g.Z - sim.Layout.WireZ(line, x)) < 9f)));
        Assert.True(sim.Layout.WireGaps.Length <= 100);
        sim.IssueMove(mine.Id, new Vec2(0f, 30f));
        Assert.NotEmpty(mine.Waypoints);
    }
}
