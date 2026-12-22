using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public class TreeTests
{
    private static (BattleSim Sim, SquadState Mine, SquadState Enemy) Forest(BattleRulesConfig? rules = null)
    {
        var sim = new BattleSim(new BattleSetup(
            "wood", "Wood", Alliance.Entente, Alliance.CentralPowers,
            new BattleRegimentSpec[] { new("fr_poilu", 28) }, new BattleRegimentSpec[] { new("de_infanterie", 28) }, null,
            PlayerSide: Alliance.Entente, TerrainType: "forest", AttackerMunitions: 0, DefenderMunitions: 0,
            DefenderFortLevel: 0, DefenderEntrenched: false, BattleSeed: 1916, Rules: rules));
        sim.AiOverride = (_, _) => { };
        return (sim, sim.Squads.First(s => s.Side == Alliance.Entente), sim.Squads.First(s => s.Side == Alliance.CentralPowers));
    }

    private static BattleTree Inner(BattleSim sim) => sim.Trees.First(t =>
        MathF.Abs(t.Position.Z) < 8f && sim.IsInWoods(t.Position) && !sim.IsInAnyCrater(t.Position.X, t.Position.Z));

    [Fact]
    public void SameBattle_PlantsTheSameTrees()
    {
        var a = Forest().Sim.Trees.Select(t => (t.Position, t.Variant, t.Height)).ToList();
        var b = Forest().Sim.Trees.Select(t => (t.Position, t.Variant, t.Height)).ToList();
        Assert.True(a.Count > 80);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Shell_FellsOnlyNearbyTrees_AwayFromTheBlast_Once()
    {
        var sim = Forest().Sim;
        var tree = Inner(sim);
        var felled = new List<BattleTree>();
        sim.TreeFelled += felled.Add;

        var blast = tree.Position + new Vec2(-1f, 0f);
        sim.RegisterDynamicCrater(blast.X, blast.Z, 2f, 0.3f);
        Assert.Contains(tree, felled);
        Assert.True(tree.FallDirection.X > 0.99f);
        Assert.All(sim.Trees, t => Assert.Equal(t.Position.DistanceTo(blast) <= 3f, t.IsFelled));

        int before = felled.Count;
        sim.RegisterDynamicCrater(blast.X, blast.Z, 2f, 0.3f);
        Assert.Equal(before, felled.Count);
    }

    [Fact]
    public void ShellingAWood_RemovesItsCover()
    {
        var sim = Forest().Sim;
        var at = Inner(sim).Position;
        for (float x = -6f; x <= 6f; x += 3f)
            for (float z = -6f; z <= 6f; z += 3f)
                sim.RegisterDynamicCrater(at.X + x, at.Z + z, 2f, 0.3f);
        Assert.False(sim.IsInWoods(at));
    }

    [Theory]
    [InlineData("gb_markiv", true)]
    [InlineData("fr_poilu", false)]
    public void OnlyJuggernauts_PushTreesOver(string unit, bool pushes)
    {
        var sim = new BattleSim(new BattleSetup(
            "wood", "Wood", Alliance.Entente, Alliance.CentralPowers,
            new BattleRegimentSpec[] { new(unit, UnitRoster.Get(unit).ModelCount) }, new BattleRegimentSpec[] { new("de_infanterie", 28) }, null,
            PlayerSide: Alliance.Entente, TerrainType: "forest", AttackerMunitions: 0, DefenderMunitions: 0,
            DefenderFortLevel: 0, DefenderEntrenched: false, BattleSeed: 1916));
        sim.AiOverride = (_, _) => { };
        var mine = sim.Squads.First(s => s.Side == Alliance.Entente);
        var tree = Inner(sim);
        mine.Position = tree.Position + new Vec2(0f, -5f);
        sim.IssueMove(mine.Id, tree.Position + new Vec2(0f, 5f));
        for (int i = 0; i < 200; i++) sim.StepFixed(BattleClock.FixedTick);
        Assert.Equal(pushes, tree.IsFelled);
    }

    [Fact]
    public void NearestWoods_FindsCover_OnlyWhileItStands()
    {
        var sim = Forest().Sim;
        var spot = sim.NearestWoods(new Vec2(-12f, 0f), 12f);
        Assert.True(spot is { } p && sim.IsInWoods(p));
        foreach (var t in sim.Trees.ToList()) sim.RegisterDynamicCrater(t.Position.X, t.Position.Z, 1.5f, 0.3f);
        Assert.Null(sim.NearestWoods(new Vec2(-12f, 0f), 12f));
    }

    [Fact]
    public void StandingWoods_ReduceRifleDamage()
    {
        float LossWith(float mult)
        {
            var (sim, mine, enemy) = Forest(new BattleRulesConfig(WoodsRifleDamageMult: mult));
            var at = Inner(sim).Position;
            float start = mine.TotalHp;
            for (int i = 0; i < 60; i++)
            {
                mine.Position = at;
                enemy.Position = at + new Vec2(0f, 12f);
                sim.StepFixed(BattleClock.FixedTick);
            }
            Assert.True(mine.IsInWoods);
            return start - mine.TotalHp;
        }

        float open = LossWith(1f), woods = LossWith(0.85f);
        Assert.True(open > 0f);
        Assert.InRange(woods / open, 0.80f, 0.90f);
    }
}
