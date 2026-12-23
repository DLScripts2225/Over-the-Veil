using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public class OrderPlannerTests
{
    private static BattleSim Open(string[] mine, int fort = 0, int seed = 1916)
    {
        var sim = new BattleSim(new BattleSetup(
            "orders", "Orders", Alliance.Entente, Alliance.CentralPowers,
            mine.Select(u => new BattleRegimentSpec(u, UnitRoster.Get(u).ModelCount)).ToArray(),
            new BattleRegimentSpec[] { new("de_infanterie", 28) }, null,
            PlayerSide: Alliance.Entente, TerrainType: "plains", AttackerMunitions: 0, DefenderMunitions: 0,
            DefenderFortLevel: fort, DefenderEntrenched: false, BattleSeed: seed));
        sim.AiOverride = (_, _) => { };
        return sim;
    }

    private static List<string> Mine(BattleSim sim) => sim.Squads.Where(s => s.Side == Alliance.Entente).Select(s => s.Id).ToList();

    private static void Run(BattleSim sim, float seconds)
    {
        for (float t = 0f; t < seconds; t += BattleClock.FixedTick) sim.StepFixed(BattleClock.FixedTick);
    }

    /// <summary>A point of open ground without trench, hole, wall or objective nearby.</summary>
    private static Vec2 OpenGround(BattleSim sim)
    {
        for (float z = -9f; z <= 9f; z += 1f)
            for (float x = -25f; x <= 25f; x += 1f)
            {
                var at = new Vec2(x, z);
                if (OrderPlanner.TrenchAt(sim, at) is null && SectorSpots.ObjectiveAt(sim, at) is null && ShellHole.At(sim, at, 1f) is null
                    && !sim.IsInWoods(at) && !sim.IsByWalls(at) && sim.EstimateCover(sim.Squads[0], at).Place == "Lying low") return at;
            }
        throw new InvalidOperationException("no open ground");
    }

    private static TerrainField.Crater Hole(BattleSim sim) => TerrainField.Craters.First(c =>
        c.Radius >= 2f && MathF.Abs(c.Z) < 12f && MathF.Abs(c.X) < 28f
        && ShellHole.At(sim, new Vec2(c.X, c.Z)) is { } h && h.X == c.X && h.Z == c.Z && OrderPlanner.TrenchAt(sim, new Vec2(c.X, c.Z)) is null);

    [Fact]
    public void RouteLine_StartsAtTheSquad_AndEndsAtTheGoal_InEveryDirection()
    {
        static float Hills(float x, float z) => MathF.Sin(x * 0.3f) + z * 0.1f;
        for (int degrees = 0; degrees < 360; degrees += 15)
        {
            var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180f);
            var from = new Vec2(3f, -4f);
            var corner = from + new Vec2(cos, sin) * 9f;
            var goal = corner + new Vec2(sin, -cos) * 7f;
            var pieces = new List<RoutePiece>();
            OrderRoute.Trace(from, new[] { new Vec2(99f, 99f), corner }, 1, goal, Hills, 1.2f, 0f, pieces);

            var at = (X: from.X, Y: Hills(from.X, from.Z), Z: from.Z);
            foreach (var p in pieces)
            {
                Assert.Equal(at.X, p.X - p.AlongX / 2f, 3);
                Assert.Equal(at.Y, p.Y - p.AlongY / 2f, 3);
                Assert.Equal(at.Z, p.Z - p.AlongZ / 2f, 3);
                at = (p.X + p.AlongX / 2f, p.Y + p.AlongY / 2f, p.Z + p.AlongZ / 2f);
            }
            Assert.Equal(goal.X, at.X, 2);
            Assert.Equal(goal.Z, at.Z, 2);
        }
    }

    [Fact]
    public void Group_IsCentredOnTheClick_AndPlanningReservesNothing()
    {
        var sim = Open(new[] { "fr_poilu", "fr_poilu", "fr_poilu" });
        var squads = Mine(sim).Select(id => sim.GetSquad(id)!).ToList();
        var at = OpenGround(sim);
        var first = sim.SlotPlanner.PlanGroup(squads, at, new Vec2(0f, 1f), sim);
        var second = sim.SlotPlanner.PlanGroup(squads, at, new Vec2(0f, 1f), sim);
        Assert.Equal(first, second);
        Assert.InRange(first.Average(p => p.X), at.X - 2f, at.X + 2f);
        Assert.InRange(first.Average(p => p.Z), at.Z - 2f, at.Z + 2f);
        for (int a = 0; a < 3; a++)
            for (int b = a + 1; b < 3; b++) Assert.True(first[a].DistanceTo(first[b]) > 2f);
    }

    [Fact]
    public void Group_MakesRoomForASquadAlreadySentThere_WithoutGoingFar()
    {
        var sim = Open(new[] { "fr_poilu", "fr_poilu", "fr_poilu" });
        var ids = Mine(sim);
        var at = OpenGround(sim);
        OrderPlanner.Issue(sim, OrderPlanner.Plan(sim, Alliance.Entente, ids.Take(1), at, null));
        var others = ids.Skip(1).Select(id => sim.GetSquad(id)!).ToList();
        var spots = sim.SlotPlanner.PlanGroup(others, at, new Vec2(0f, 1f), sim);
        Assert.All(spots, p => Assert.InRange(p.DistanceTo(at), 2f, 16f));
    }

    [Fact]
    public void Preview_AndOrder_SendSquadsToTheSamePlaces()
    {
        var sim = Open(new[] { "fr_poilu", "fr_poilu" });
        var plan = OrderPlanner.Plan(sim, Alliance.Entente, Mine(sim), OpenGround(sim), null);
        Assert.Equal(OrderIntent.Move, plan.Intent);
        OrderPlanner.Issue(sim, plan);
        foreach (var spot in plan.Spots) Assert.True(sim.GetSquad(spot.SquadId)!.TargetPos.DistanceTo(spot.At) < 0.6f);
    }

    [Fact]
    public void SquadSentBesideAShellHole_SettlesInIt_WithTheCoverPromised()
    {
        var sim = Open(new[] { "fr_poilu" });
        var hole = Hole(sim);
        var middle = new Vec2(hole.X, hole.Z);
        var spot = Assert.Single(OrderPlanner.Plan(sim, Alliance.Entente, Mine(sim), middle + new Vec2(hole.Radius * 0.6f, 0f), null).Spots);
        Assert.True(spot.At.DistanceTo(middle) < hole.Radius * 0.7f);
        Assert.Equal("In a shell hole", spot.Cover.Place);
        Assert.True(spot.Cover.RiflePercent >= 45);
        Assert.Equal(50, spot.Cover.ShellPercent);

        var squad = sim.GetSquad(spot.SquadId)!;
        squad.Position = spot.At;
        Run(sim, 3f);
        var (rifle, shell) = BattleSim.HarmMults(squad, sim.Rules);
        Assert.Equal(spot.Cover, new CoverEstimate(SquadText.Place(squad), BattleSim.Percent(rifle), BattleSim.Percent(shell)));
    }

    [Fact]
    public void OpenGround_PromisesOnlyLyingLow()
    {
        var sim = Open(new[] { "fr_poilu" });
        var cover = sim.EstimateCover(sim.GetSquad(Mine(sim)[0])!, OpenGround(sim));
        Assert.Equal(new CoverEstimate("Lying low", 20, 15), cover);
    }

    [Fact]
    public void Trench_IsNamedAndManned_AndBeatsAShellHole()
    {
        var sim = Open(new[] { "fr_poilu" });
        var trench = sim.Trenches.First(t => t.Side == Alliance.Entente && !t.IsPillbox && !t.IsHasty && t.OccupantSquadId is null);
        float z = FormationLayout.FindFireLineFor(trench, sim.Layout.FireLines)?.CenterZ(trench.Center.X) ?? trench.Center.Z;
        var plan = OrderPlanner.Plan(sim, Alliance.Entente, Mine(sim), new Vec2(trench.Center.X, z), null);
        Assert.Equal(OrderIntent.Garrison, plan.Intent);
        var spot = Assert.Single(plan.Spots);
        Assert.Equal(trench.Id, spot.TrenchId);
        Assert.Equal(65, spot.Cover.RiflePercent);
        OrderPlanner.Issue(sim, plan);
        Assert.Equal(OrderKind.Garrison, sim.GetSquad(spot.SquadId)!.Order);
    }

    [Fact]
    public void Enemy_WinsOverTheGroundItStandsOn_AndShiftOnlyChangesTheGround()
    {
        var sim = Open(new[] { "fr_poilu", "fr_cuirassiers" });
        var enemy = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        var trench = sim.Trenches.First(t => t.Side == Alliance.CentralPowers && !t.IsPillbox && !t.IsHasty);
        float z = FormationLayout.FindFireLineFor(trench, sim.Layout.FireLines)?.CenterZ(trench.Center.X) ?? trench.Center.Z;
        var onTrench = new Vec2(trench.Center.X, z);
        OrderIntent Intent(Vec2 at, string? enemyId, bool shift) => OrderPlanner.Plan(sim, Alliance.Entente, Mine(sim), at, enemyId, shift).Intent;

        Assert.Equal(OrderIntent.Attack, Intent(onTrench, enemy.Id, false));
        Assert.Equal(OrderIntent.Attack, Intent(OpenGround(sim), enemy.Id, true));
        Assert.Equal(OrderIntent.Assault, Intent(onTrench, null, false));
        Assert.Equal(OrderIntent.AttackMove, Intent(onTrench, null, true));
        Assert.Equal(OrderIntent.Move, Intent(OpenGround(sim), null, false));
        Assert.Equal(OrderIntent.AttackMove, Intent(OpenGround(sim), null, true));

        Assert.False(OrderPlanner.IsCharge(OrderIntent.Attack, UnitRoster.Get("fr_poilu")));
        Assert.True(OrderPlanner.IsCharge(OrderIntent.Attack, UnitRoster.Get("ah_golem")));
        Assert.True(OrderPlanner.IsCharge(OrderIntent.Assault, UnitRoster.Get("fr_poilu")));
    }

    [Fact]
    public void AttackMove_HaltsAtGoodRange_AndGoesOnOnceTheEnemyIsGone()
    {
        var sim = Open(new[] { "fr_poilu" });
        var mine = sim.GetSquad(Mine(sim)[0])!;
        var enemy = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        foreach (var s in sim.Squads) { s.GarrisonTrenchId = null; s.IsGarrisoned = false; s.Order = OrderKind.Hold; s.Stance = UnitStance.HoldFire; }
        mine.Position = mine.PrevPosition = new Vec2(0f, -8f);
        enemy.Position = enemy.PrevPosition = enemy.TargetPos = new Vec2(0f, 26f);
        float good = mine.Def.Range * BattleSim.EngageRangeShare;

        mine.Stance = UnitStance.Standard;
        var goal = new Vec2(0f, 8f);
        OrderPlanner.Issue(sim, OrderPlanner.PlanLine(sim, Alliance.Entente, Mine(sim), goal, goal + new Vec2(0f, 5f), attackMove: true));
        Run(sim, 12f);
        Assert.True(mine.IsEngaging && mine.IsStationary);
        Assert.InRange(mine.Position.DistanceTo(enemy.Position), good - 2f, good + 0.5f);

        enemy.Position = enemy.PrevPosition = enemy.TargetPos = new Vec2(50f, 44f);
        Run(sim, 20f);
        Assert.InRange(mine.Position.DistanceTo(goal), 0f, 1f);
        Assert.False(mine.IsEngaging);
        sim.IssueMove(mine.Id, new Vec2(0f, 0f));
        Assert.False(mine.IsAttackMove);
    }

    [Fact]
    public void Guns_DoNotAttack()
    {
        var sim = Open(new[] { "fr_canon75" });
        var guns = sim.Squads.Where(s => s.Side == Alliance.Entente && s.Def.Has(UnitTrait.Artillery)).Select(s => s.Id).ToList();
        var enemy = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        Assert.Equal(OrderIntent.None, OrderPlanner.Plan(sim, Alliance.Entente, guns, enemy.Position, enemy.Id).Intent);
    }

    [Fact]
    public void DraggedLine_KeepsSquadsInOrder_FacingTheDrag()
    {
        var sim = Open(new[] { "fr_poilu", "fr_poilu", "fr_poilu" });
        var plan = OrderPlanner.PlanLine(sim, Alliance.Entente, Mine(sim), new Vec2(0f, -5f), new Vec2(0f, 13f));
        Assert.Equal(1f, plan.Facing!.Value.Z, 3);
        var byGoal = plan.Spots.OrderBy(s => s.At.X).Select(s => sim.GetSquad(s.SquadId)!.Position.X).ToList();
        Assert.Equal(byGoal.OrderBy(x => x), byGoal);
        Assert.Equal(6f, plan.Spots.Max(s => s.At.X) - plan.Spots.Average(s => s.At.X), 2);
    }

    [Theory]
    [InlineData(1.6f)]
    [InlineData(2.6f)]
    [InlineData(4.5f)]
    public void MenInAShellHole_LieAndKneelRoundTheRim_WithoutStandingInEachOther(float radius)
    {
        var (places, down) = ShellHole.Places(new TerrainField.Crater(5f, 6f, radius, radius * 0.3f), new Vec2(0f, 1f), 28, 7u);
        Assert.Equal(28, places.Length);
        Assert.Equal(28, down.Length);
        Assert.All(down, d => Assert.InRange(d, 1f, 2f));
        Assert.Contains(down, d => d == ShellHole.Prone);
        Assert.Contains(down, d => d == ShellHole.Kneeling);
        for (int a = 0; a < 28; a++)
            for (int b = a + 1; b < 28; b++)
                Assert.True(MathF.Sqrt(MathF.Pow(places[a].X - places[b].X, 2f) + MathF.Pow(places[a].Z - places[b].Z, 2f)) > 0.5f, $"{a} and {b}");
        Assert.True(places[0].Z > 6f); // the first man is on the side of the enemy
    }
}
