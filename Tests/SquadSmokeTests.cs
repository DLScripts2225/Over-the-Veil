using OverTheVeil.Battle;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public class SquadSmokeTests
{
    private static BattleSim Open(params string[] mine)
    {
        var sim = new BattleSim(new BattleSetup(
            "smoke", "Smoke", Alliance.Entente, Alliance.CentralPowers,
            mine.Select(u => new BattleRegimentSpec(u, UnitRoster.Get(u).ModelCount)).ToArray(),
            new BattleRegimentSpec[] { new("de_infanterie", 28) }, null,
            PlayerSide: Alliance.Entente, TerrainType: "plains", AttackerMunitions: 0, DefenderMunitions: 0, BattleSeed: 1916,
            Rules: new BattleRulesConfig(SquadSmokeCharges: 2))); // two, so that the cooldown can be tested too
        sim.AiOverride = (_, _) => { };
        return sim;
    }

    private static SquadState Put(SquadState s, Vec2 at)
    {
        s.Position = s.PrevPosition = s.TargetPos = at;
        return s;
    }

    private static SquadState Mine(BattleSim sim) => sim.Squads.First(s => s.Side == Alliance.Entente);
    private static SquadState Enemy(BattleSim sim) => sim.Squads.First(s => s.Side == Alliance.CentralPowers);

    /// <summary>Lets the enemy hold its fire far away, so that nothing disturbs the squad under test.</summary>
    private static BattleSim Quiet(params string[] mine)
    {
        var sim = Open(mine);
        foreach (var e in sim.Squads.Where(s => s.Side == Alliance.CentralPowers)) { Put(e, new Vec2(50f, 44f)); e.Stance = UnitStance.HoldFire; }
        return sim;
    }

    private static void Run(BattleSim sim, float seconds)
    {
        for (float t = 0f; t < seconds; t += BattleClock.FixedTick) sim.StepFixed(BattleClock.FixedTick);
    }

    [Fact]
    public void OnlyTheAttackersOrdinaryInfantryCarriesSmoke()
    {
        var sim = Open("fr_poilu", "gb_vickers", "fr_canon75", "gb_markiv", "fr_templars");
        int Charges(string unit) => sim.Squads.First(s => s.Side == Alliance.Entente && s.Def.Id == unit && !s.IsEscort).SmokeCharges;
        Assert.Equal(2, Charges("fr_poilu"));
        Assert.Equal(2, Charges("gb_vickers"));
        Assert.Equal(0, Charges("fr_canon75"));
        Assert.Equal(0, Charges("gb_markiv"));
        Assert.Equal(0, Charges("fr_templars"));
        Assert.False(BattleSim.CarriesSmoke(UnitRoster.Get("ah_golem")));

        var defender = Enemy(sim);
        Assert.Equal(0, defender.SmokeCharges);
        Assert.False(sim.OrderThrowSmoke(defender.Id, defender.Position));
    }

    [Fact]
    public void Throw_LandsAfterItsFlight_AndCostsAChargeAndACooldown()
    {
        var sim = Quiet("fr_poilu");
        var s = Put(Mine(sim), new Vec2(0f, 0f));
        var target = new Vec2(0f, 15f);
        Assert.True(sim.OrderThrowSmoke(s.Id, target));
        Assert.Equal(1, s.SmokeCharges);
        Assert.Equal(OrderKind.Hold, s.Order);
        Assert.Empty(sim.Artillery.SmokeClouds);

        Run(sim, 1f);
        Assert.Empty(sim.Artillery.SmokeClouds);
        Run(sim, 0.4f);
        var cloud = Assert.Single(sim.Artillery.SmokeClouds);
        Assert.Equal((target, sim.Rules.SquadSmokeRadius, (Alliance?)Alliance.Entente), (cloud.Center, cloud.Radius, cloud.Owner));
        Assert.True(cloud.Radius < 9.5f && cloud.Remaining < 18f); // a mortar's smoke stays the better one

        Assert.False(sim.OrderThrowSmoke(s.Id, target)); // still cooling down
        Run(sim, sim.Rules.SquadSmokeDuration + 0.5f);
        Assert.Empty(sim.Artillery.SmokeClouds);
        Run(sim, sim.Rules.SquadSmokeCooldown);
        Assert.True(sim.OrderThrowSmoke(s.Id, target));
        Run(sim, sim.Rules.SquadSmokeCooldown + 0.5f);
        Assert.False(sim.OrderThrowSmoke(s.Id, target)); // none left
    }

    [Fact]
    public void Throw_OutOfReachIsRefused_AndALittleTooFarIsWalked()
    {
        var sim = Quiet("fr_poilu");
        var s = Put(Mine(sim), new Vec2(0f, -8f));
        Assert.False(sim.OrderThrowSmoke(s.Id, new Vec2(0f, -8f + sim.Rules.SquadSmokeRange + sim.Rules.SquadSmokeWalk + 1f)));
        Assert.Equal(2, s.SmokeCharges);

        var goal = new Vec2(-20f, -8f);
        sim.IssueMove(s.Id, goal, attackMove: true);
        var target = new Vec2(0f, -8f + sim.Rules.SquadSmokeRange + 4f);
        Assert.True(sim.OrderThrowSmoke(s.Id, target));
        Assert.Equal(2, s.SmokeCharges);
        for (int i = 0; i < 40 && s.SmokeCharges == 2; i++) Run(sim, 0.25f);
        Assert.Equal(1, s.SmokeCharges);
        Assert.True(s.IsAttackMove && s.Order == OrderKind.Move); // back to what it was doing
        Assert.True(s.TargetPos.DistanceTo(goal) < 0.1f);
    }

    [Fact]
    public void NewOrder_CallsOffTheWalk()
    {
        var sim = Quiet("fr_poilu");
        var s = Put(Mine(sim), new Vec2(0f, -8f));
        Assert.True(sim.OrderThrowSmoke(s.Id, new Vec2(0f, 18f)));
        Run(sim, 0.2f);
        Assert.NotNull(s.ResumeAfterSmoke);
        sim.IssueMove(s.Id, new Vec2(-15f, -8f));
        Run(sim, 8f);
        Assert.Equal(2, s.SmokeCharges);
        Assert.Null(s.PendingSmoke);
    }

    [Fact]
    public void OrderGivenWhilePaused_IsThrownWhenTheBattleGoesOn()
    {
        var sim = Quiet("fr_poilu");
        var s = Put(Mine(sim), new Vec2(0f, 0f));
        sim.IsPaused = true;
        Assert.True(sim.OrderThrowSmoke(s.Id, new Vec2(0f, 12f)));
        Assert.Equal(2, s.SmokeCharges);
        sim.IsPaused = false;
        Run(sim, 0.1f);
        Assert.Equal(1, s.SmokeCharges);
    }

    [Fact]
    public void NearestReadySquadThrows()
    {
        var sim = Quiet("fr_poilu", "fr_poilu");
        var squads = sim.Squads.Where(s => s.Side == Alliance.Entente).ToList();
        Put(squads[0], new Vec2(0f, 0f));
        Put(squads[1], new Vec2(0f, 8f));
        var target = new Vec2(0f, 18f);
        var ids = squads.Select(s => s.Id).ToList();
        Assert.Same(squads[1], sim.SmokeThrowerFor(ids, target));
        sim.OrderThrowSmoke(squads[1].Id, target);
        Assert.Same(squads[0], sim.SmokeThrowerFor(ids, target));
    }

    [Fact]
    public void Cloud_BlindsTheDefendersFire_AndBarelyTheAttackers()
    {
        float Harm(bool smoke, bool defenderFires)
        {
            var sim = Open("fr_poilu");
            var s = Put(Mine(sim), new Vec2(0f, -6f));
            var e = Put(Enemy(sim), new Vec2(0f, 6f));
            foreach (var x in sim.Squads) { x.GarrisonTrenchId = null; x.IsGarrisoned = false; x.Order = OrderKind.Hold; }
            (defenderFires ? s : e).Stance = UnitStance.HoldFire;
            if (smoke)
            {
                sim.OrderThrowSmoke(s.Id, new Vec2(0f, 2f));
                (s.Stance, e.Stance) = (UnitStance.HoldFire, UnitStance.HoldFire);
                Run(sim, 1.3f);
                (defenderFires ? e : s).Stance = UnitStance.Standard;
                Assert.Equal(defenderFires, sim.IsDefendingInSmoke(defenderFires ? e : s, defenderFires ? s : e));
            }
            var target = defenderFires ? s : e;
            float before = target.TotalHp;
            Run(sim, 0.5f);
            return before - target.TotalHp;
        }
        float defender = Harm(true, true) / Harm(false, true), attacker = Harm(true, false) / Harm(false, false);
        Assert.InRange(defender, 0.05f, 0.35f);
        Assert.InRange(attacker, 0.6f, 1f);
    }

    [Fact]
    public void AttackingAi_ScreensASuppressedTrench_Once()
    {
        var sim = Open("fr_poilu", "fr_poilu");
        var trench = Enemy(sim);
        Assert.True(trench.IsInTrench);
        var squads = sim.Squads.Where(s => s.Side == Alliance.Entente).ToList();
        for (int i = 0; i < 2; i++) Put(squads[i], trench.Position + new Vec2(i * 3f, -14f));
        trench.Suppression = 0f;
        Assert.False(AiSquadSmoke.TryScreenAssault(sim, squads[0]));
        trench.Suppression = 60f;
        Assert.True(AiSquadSmoke.TryScreenAssault(sim, squads[0]));
        Assert.False(AiSquadSmoke.TryScreenAssault(sim, squads[1])); // the first canister is still in the air
        Assert.Equal(1, squads[0].SmokeCharges);
    }
}
