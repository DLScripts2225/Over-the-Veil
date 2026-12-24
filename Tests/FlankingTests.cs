using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public class FlankingTests
{
    private const float Tick = BattleClock.FixedTick;

    /// <summary>The French attack one manned German trench; nobody acts on their own.</summary>
    private static (BattleSim Sim, SquadState[] Mine, SquadState Garrison) Open(int squads = 2, BattleRulesConfig? rules = null)
    {
        var sim = new BattleSim(new BattleSetup(
            "flank", "Flank", Alliance.Entente, Alliance.CentralPowers,
            Enumerable.Repeat(new BattleRegimentSpec("fr_poilu", 28), squads).ToArray(),
            new BattleRegimentSpec[] { new("de_infanterie", 28) }, null,
            PlayerSide: Alliance.Entente, TerrainType: "plains", AttackerMunitions: 0, DefenderMunitions: 0, BattleSeed: 1916, Rules: rules));
        sim.AiOverride = (_, _) => { };
        var garrison = sim.Squads.Single(s => s.Side == Alliance.CentralPowers);
        Assert.True(garrison.IsInTrench);
        return (sim, sim.Squads.Where(s => s.Side == Alliance.Entente).ToArray(), garrison);
    }

    private static void Put(SquadState s, Vec2 at) => s.Position = s.PrevPosition = s.TargetPos = at;
    private static Vec2 InFront(SquadState g) => g.Position + new Vec2(0f, -14f);
    private static Vec2 Beside(SquadState g) => g.Position + new Vec2(14f, 0f);
    private static void Run(BattleSim sim, float seconds) { for (float t = 0f; t < seconds; t += Tick) sim.StepFixed(Tick); }

    [Fact]
    public void ALoneAttackerIsFaced_ButATrenchUnderFireFromTheFrontCannotTurn()
    {
        var (sim, mine, garrison) = Open(1);
        Put(mine[0], Beside(garrison));
        Run(sim, 4f);
        Assert.Equal(FireAngle.Front, BattleSim.AngleOf(garrison, mine[0].Position));

        (sim, mine, garrison) = Open();
        Put(mine[0], InFront(garrison));
        Put(mine[1], new Vec2(50f, -40f));
        Run(sim, 1f);
        Put(mine[1], Beside(garrison));
        garrison.TargetSquadId = mine[1].Id;
        Run(sim, 2f);
        Assert.Equal(FireAngle.Flank, BattleSim.AngleOf(garrison, mine[1].Position));
        Assert.True(garrison.IsFlanked);
        Assert.Equal(mine[1].Id, garrison.FlankedById);
        Assert.Equal("Hit from the side", SquadText.Status(garrison));
    }

    [Fact]
    public void PinAndFlank_BreaksATrenchMuchSoonerThanTwoSquadsInFront()
    {
        float Lasts(bool flank)
        {
            var (sim, mine, garrison) = Open();
            Put(mine[0], InFront(garrison));
            Put(mine[1], flank ? Beside(garrison) : InFront(garrison) + new Vec2(8f, 0f));
            while (garrison.IsCombatEffective && sim.ElapsedTime < 240f) Run(sim, 1f);
            return sim.ElapsedTime;
        }
        float front = Lasts(false), side = Lasts(true);
        Assert.True(side < front * 0.5f, $"front {front:0} s, flank {side:0} s");
    }

    [Fact]
    public void FireAlongATrench_MeetsLessCover_EvenWhenItIsFaced()
    {
        float Lost(float share)
        {
            var (sim, mine, garrison) = Open(1, new BattleRulesConfig(EnfiladeCoverShare: share));
            Put(mine[0], Beside(garrison));
            Run(sim, 4f);
            float before = garrison.TotalHp;
            Run(sim, 4f);
            return before - garrison.TotalHp;
        }
        Assert.True(Lost(0.5f) > Lost(1f) * 1.5f);
    }

    [Fact]
    public void APillboxHasNoFlank()
    {
        var (_, mine, garrison) = Open(1);
        garrison.CurrentCover = CoverState.Pillbox;
        Assert.Equal(FireAngle.Front, BattleSim.AngleOf(garrison, garrison.Position + new Vec2(0f, 10f)));
        Assert.False(BattleSim.IsAlongTrench(garrison, Beside(garrison)));
        Assert.NotNull(mine);
    }

    [Fact]
    public void ThePreviewNamesTheEnemyWhoWouldBeFlanked()
    {
        var (sim, mine, garrison) = Open(1);
        Assert.Same(garrison, sim.FlankedFrom(mine[0], Beside(garrison)));
        Assert.Null(sim.FlankedFrom(mine[0], InFront(garrison)));
        Assert.Null(sim.FlankedFrom(mine[0], garrison.Position + new Vec2(45f, 0f)));
        Assert.StartsWith("From the side", sim.AngleWords(garrison, Beside(garrison)));
        Assert.StartsWith("From behind", sim.AngleWords(garrison, garrison.Position + new Vec2(0f, 9f)));
        Assert.Equal("", sim.AngleWords(garrison, InFront(garrison)));
    }

    [Fact]
    public void TheAttackingAiSendsOneSquadOfAGroupRoundTheSide()
    {
        var setup = new BattleSetup("flank_ai", "Flank", Alliance.Entente, Alliance.CentralPowers,
            Enumerable.Repeat(new BattleRegimentSpec("fr_poilu", 28), 6).ToArray(),
            Enumerable.Repeat(new BattleRegimentSpec("de_infanterie", 28), 3).ToArray(), null,
            PlayerSide: Alliance.CentralPowers, TerrainType: "plains", AttackerMunitions: 0, DefenderMunitions: 0, BattleSeed: 1916);
        var sim = new BattleSim(setup);
        Run(sim, 9f);
        var plan = sim.AiMemory.GetPlan(Alliance.Entente).Assignments.Values;
        var flankers = plan.Where(a => a.Role == AiSquadRole.Flank || a.ResumeRole == AiSquadRole.Flank).ToList();
        Assert.Equal(2, flankers.Count);
        foreach (var a in flankers.Where(a => a.FlankTargetId is not null))
        {
            var garrison = sim.GetSquad(a.FlankTargetId!)!;
            Assert.InRange(MathF.Abs(a.ReservedSpot.X - garrison.Position.X), 6f, 14.5f);
        }
        Assert.Contains(flankers, a => a.FlankTargetId is not null);
    }

    [Fact]
    public void AFreeDefenderGoesForTheFlanker()
    {
        var (sim, mine, garrison) = Open(1);
        garrison.FlankedTimer = 1f;
        garrison.FlankedById = mine[0].Id;
        Put(mine[0], Beside(garrison));
        Assert.Same(mine[0], AiFlanking.EnemyOnAFlank(sim, garrison, 30f));
        Assert.False(AiFlanking.TryGuardFlank(sim, garrison)); // it is in the trench itself
    }
}
