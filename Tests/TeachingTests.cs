using OverTheVeil.Battle;
using OverTheVeil.Campaign;
using OverTheVeil.Core;
using OverTheVeil.Magic;
using Xunit;

namespace OverTheVeil.Tests;

/// <summary>What the game tells a new player: the goal of the war, the guide to a first battle, and what a battle costs.</summary>
public class TeachingTests
{
    private static BattleSim Battle(bool playerAttacks)
    {
        BattleRegimentSpec[] french = { new("fr_poilu", 28), new("fr_poilu", 28), new("fr_chasseurs", 20) };
        BattleRegimentSpec[] german = { new("de_infanterie", 28), new("de_infanterie", 28), new("de_infanterie", 28) };
        var sim = playerAttacks
            ? new BattleSim(new BattleSetup("metz", "Metz", Alliance.Entente, Alliance.CentralPowers, french, german, null), startPaused: true)
            : new BattleSim(new BattleSetup("verdun", "Verdun", Alliance.CentralPowers, Alliance.Entente, german, french, null), startPaused: true);
        sim.AiOverride = (_, _) => { };
        return sim;
    }

    private static CampaignSim WaitingBattle(out GameState state)
    {
        state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);
        var metz = EuropeMapData.GetCity("metz");
        Assert.Equal(MoveOutcome.BattlePending, sim.TryMoveFreeRoam("ent_1", new SectorPoint(metz.X, metz.Z)));
        return sim;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Coach_WaitsForEachStep_WhilePaused(bool playerAttacks)
    {
        var sim = Battle(playerAttacks);
        var coach = new BattleCoach(sim);
        coach.Update(0);
        Assert.Equal(CoachStep.Select, coach.Step);

        coach.Update(1);
        coach.Update(0); // letting go again does not undo it
        Assert.Equal(CoachStep.Move, coach.Step);

        var squad = sim.Squads.First(s => s.Side == Alliance.Entente);
        string? held = squad.GarrisonTrenchId;
        sim.IssueMove(squad.Id, squad.Position + new Vec2(3f, 0f));
        coach.Update(1);
        Assert.Equal(CoachStep.TakeCover, coach.Step);

        // Going back into the trench it came from counts too.
        sim.IssueGarrison(squad.Id, held ?? sim.Trenches.First(t => t.Side == Alliance.Entente && t.Suits(squad.Def)).Id);
        coach.Update(1);
        Assert.Equal(CoachStep.CastSpell, coach.Step);

        Assert.True(sim.TryCastSpell(Alliance.Entente, "fr_solar_flare", new Vec2(0f, 10f)));
        coach.Update(1);
        Assert.Equal(CoachStep.Sector, coach.Step);
    }

    [Fact]
    public void Coach_IsNotFooledByTheEnemyOrTheStartingLine()
    {
        var sim = Battle(playerAttacks: false); // the player's men start in their trenches
        var coach = new BattleCoach(sim);
        var enemy = sim.Squads.First(s => s.Side == Alliance.CentralPowers);
        sim.IssueMove(enemy.Id, new Vec2(0f, 5f));
        sim.TryCastSpell(Alliance.CentralPowers, "ah_dread_toll", new Vec2(0f, -10f));
        coach.Update(1);
        Assert.Equal(CoachStep.Move, coach.Step);
    }

    [Fact]
    public void Coach_AttackerFinishesByTakingASector_AndEarlierWorkCounts()
    {
        var sim = Battle(playerAttacks: true);
        var coach = new BattleCoach(sim);
        sim.Objectives[0].Controller = Alliance.Entente;
        coach.Update(0);
        Assert.Equal(CoachStep.Select, coach.Step);

        var squad = sim.Squads.First(s => s.Side == Alliance.Entente);
        sim.IssueMove(squad.Id, squad.Position + new Vec2(3f, 0f));
        coach.Update(1);
        sim.IssueGarrison(squad.Id, sim.Trenches.First(t => t.Side == Alliance.Entente && t.Suits(squad.Def)).Id);
        sim.TryCastSpell(Alliance.Entente, "fr_solar_flare", new Vec2(0f, 10f));
        coach.Update(1);
        Assert.Equal(CoachStep.Finished, coach.Step);
    }

    [Fact]
    public void Coach_DefenderFinishesOnlyWhenTheEnemyIsOutOfASectorAgain()
    {
        var sim = Battle(playerAttacks: false);
        var coach = new BattleCoach(sim);
        var squad = sim.Squads.First(s => s.Side == Alliance.Entente);
        string home = squad.GarrisonTrenchId!;
        sim.IssueMove(squad.Id, squad.Position + new Vec2(3f, 0f));
        coach.Update(1);
        sim.IssueGarrison(squad.Id, home);
        sim.TryCastSpell(Alliance.Entente, "fr_solar_flare", new Vec2(0f, 10f));
        coach.Update(1);
        Assert.Equal(CoachStep.Sector, coach.Step); // an untouched sector is no achievement

        sim.Objectives[0].AttackersInZone = 2;
        coach.Update(1);
        Assert.Equal(CoachStep.Sector, coach.Step);
        sim.Objectives[0].Controller = Alliance.CentralPowers; // lost, and the enemy walks on
        sim.Objectives[0].AttackersInZone = 0;
        coach.Update(1);
        Assert.Equal(CoachStep.Sector, coach.Step);
        sim.Objectives[0].Controller = Alliance.Entente;
        coach.Update(1);
        Assert.Equal(CoachStep.Finished, coach.Step);
    }

    [Fact]
    public void Coach_TellsTheRealCaptureTime()
    {
        var sim = Battle(playerAttacks: true);
        var coach = new BattleCoach(sim);
        foreach (var o in sim.Objectives.Take(1)) o.Controller = null;
        var squad = sim.Squads.First(s => s.Side == Alliance.Entente);
        sim.IssueMove(squad.Id, squad.Position + new Vec2(3f, 0f));
        coach.Update(1);
        sim.IssueGarrison(squad.Id, sim.Trenches.First(t => t.Side == Alliance.Entente && t.Suits(squad.Def)).Id);
        sim.TryCastSpell(Alliance.Entente, "fr_solar_flare", new Vec2(0f, 10f));
        coach.Update(1);
        Assert.Contains($"{new BattleRulesConfig().FrontSectorCaptureSeconds:0} seconds", coach.Text);
    }

    [Fact]
    public void TakingCommand_CostsWhatTheWindowSays_OrNothing()
    {
        var sim = WaitingBattle(out var state);
        var (cost, gain) = sim.PlayerAetherForBattle();
        int before = state.Aether(Alliance.Entente);
        Assert.InRange(cost, 1, CampaignSim.MaxAetherForBattle);
        var setup = sim.CreateBattleSetup();
        Assert.Equal(before - cost, state.Aether(Alliance.Entente));
        Assert.Equal(gain, setup.AttackerAetherBonus);
        Assert.Equal(AetherPool.Starting + gain, new BattleSim(setup).Aether.Get(Alliance.Entente));

        var frugal = WaitingBattle(out var saved);
        Assert.Equal(0f, frugal.CreateBattleSetup(spendAether: false).AttackerAetherBonus);
        Assert.Equal(before, saved.Aether(Alliance.Entente));
    }

    [Fact]
    public void VictoryPoints_AreShownOnlyWhereTheyCanBeWon()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);
        var berlin = sim.Provinces.GetCity("berlin");
        Assert.Equal(10, sim.PointsToGain(berlin));
        Assert.Equal(0, sim.PointsToGain(sim.Provinces.GetCity("paris")));

        int before = sim.EnemyVictoryPointsCapturedBy(Alliance.Entente);
        berlin.OwnerFaction = CampaignFaction.France;
        Assert.Equal(before + 10, sim.EnemyVictoryPointsCapturedBy(Alliance.Entente));
        Assert.Equal(0, sim.PointsToGain(berlin));
        Assert.Contains("You: 10 points and 1 of 4 capitals", sim.DescribeVictoryRace());

        // Winning back a lost city gives no points of our own, so it shows none.
        sim.Provinces.GetCity("verdun").OwnerFaction = CampaignFaction.Germany;
        Assert.Equal(0, sim.PointsToGain(sim.Provinces.GetCity("verdun")));
        Assert.Contains($"{CampaignSim.VictoryPointsRequired} victory points", CampaignSim.VictoryRule);
    }
}
