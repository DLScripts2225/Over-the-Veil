using OverTheVeil.Battle;
using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public sealed class BattleOverhaulTests
{
    private static BattleSim MakeBattleSim(int entMunitions = 150, int cpMunitions = 150, bool startPaused = false, BattleRulesConfig? rules = null)
    {
        var setup = new BattleSetup(
            "verdun",
            "Verdun",
            Alliance.Entente,
            Alliance.CentralPowers,
            new BattleRegimentSpec[]
            {
                new("fr_poilu", 28),
                new("fr_canon75", 4),
            },
            new BattleRegimentSpec[]
            {
                new("de_infanterie", 28),
                new("ah_skoda", 4),
            },
            null,
            PlayerSide: Alliance.Entente,
            TerrainType: "plains",
            AttackerMunitions: entMunitions,
            DefenderMunitions: cpMunitions,
            Rules: rules);
        return new BattleSim(setup, startPaused);
    }

    [Fact]
    public void Campaign_WinOddsAndCancelAttackOrder_WorkCleanly()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        var ent1 = sim.ArmyById("ent_1")!;
        var cp1 = sim.ArmyById("cp_1")!;
        var originBefore = ent1.WorldPos;

        var oddsOpen = sim.EstimateCombatOdds(ent1, cp1, cityId: null);
        var oddsFort = sim.EstimateCombatOdds(ent1, cp1, cityId: "metz"); // fortified city

        Assert.InRange(oddsOpen.WinChancePercent, 5, 95);
        Assert.True(oddsFort.WinChancePercent <= oddsOpen.WinChancePercent,
            $"Fortified defender ({oddsFort.WinChancePercent}%) should be harder than open ({oddsOpen.WinChancePercent}%)");

        // Trigger clash at cp_1's position, then call off the attack via RetreatPendingClash
        var outcome = sim.CompleteFreeRoamMove(ent1, cp1.WorldPos, "metz", originBefore);
        Assert.Equal(MoveOutcome.BattlePending, outcome);
        Assert.NotNull(sim.PendingClash);

        int modelsBefore = ent1.TotalModels;
        sim.RetreatPendingClash();

        Assert.Null(sim.PendingClash);
        Assert.Equal(originBefore, ent1.WorldPos);
        Assert.Equal(modelsBefore, ent1.TotalModels);
    }

    [Fact]
    public void Artillery_MinRangeRejectsCloseFire_AndResupplyCrewUnlocksReload()
    {
        var sim = MakeBattleSim(120, 120);
        sim.AiOverride = (_, _) => { };
        var gun = sim.Squads.First(s => s.Side == Alliance.Entente && s.Def.Has(UnitTrait.Artillery));
        var spec = ArtillerySystem.SpecFor(gun.Def);

        // Inside MinRange: rejected, no munitions spent, no barrage started
        var tooClose = gun.Position + new Vec2(0f, spec.MinRange - 4f);
        Assert.True(sim.Artillery.IsTooClose(sim, gun.Id, tooClose));
        Assert.False(sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.PointBombardment, tooClose, tooClose));
        Assert.Equal(120, sim.Artillery.GetMunitions(Alliance.Entente));
        Assert.Equal(ArtilleryBatteryState.Ready, sim.Artillery.GetBatteryState(gun.Id));

        // Switch ordnance to Smoke, then fire a valid target outside MinRange
        sim.Artillery.SetLoadedOrdnance(gun.Id, ArtilleryOrdnance.Smoke);
        Assert.Equal(ArtilleryOrdnance.Smoke, sim.Artillery.GetLoadedOrdnance(gun.Id));
        var validTarget = new Vec2(0f, 15f);
        Assert.True(sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.PointBombardment, validTarget, validTarget));
        Assert.Single(sim.Artillery.SmokeClouds);

        // Battery is now locked awaiting autonomous supply crew from the rear depot
        Assert.Equal(ArtilleryBatteryState.AwaitingResupply, sim.Artillery.GetBatteryState(gun.Id));
        Assert.Single(sim.Artillery.SupplyCrews);
        Assert.False(sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.PointBombardment, validTarget, validTarget));

        bool reloadedEventFired = false;
        sim.Artillery.BatteryReloaded += id => { if (id == gun.Id) reloadedEventFired = true; };

        for (int i = 0; i < 300 && !reloadedEventFired; i++)
            sim.Step(0.05f);

        Assert.True(reloadedEventFired);
        Assert.Equal(ArtilleryBatteryState.Ready, sim.Artillery.GetBatteryState(gun.Id));
        Assert.True(sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.PointBombardment, validTarget, validTarget));
    }

    [Fact]
    public void Cover_TrenchAndCraterReduceArtilleryDamageAndSuppression()
    {
        var sim = MakeBattleSim();
        var (trenchDmg, trenchSup) = BattleSim.ArtilleryCoverMultipliers(CoverState.Trench, directHit: false);
        var (craterDmg, craterSup) = BattleSim.ArtilleryCoverMultipliers(CoverState.Crater, directHit: false);
        var (openDmg, openSup) = BattleSim.ArtilleryCoverMultipliers(CoverState.Open, directHit: false);

        Assert.Equal(1.0f, openDmg);
        Assert.Equal(1.0f, openSup);
        Assert.InRange(craterDmg, 0.45f, 0.55f);
        Assert.InRange(craterSup, 0.60f, 0.70f);
        Assert.InRange(trenchDmg, 0.25f, 0.35f);
        Assert.InRange(trenchSup, 0.45f, 0.55f);

        var poilu = sim.Squads.First(s => s.Side == Alliance.Entente && !s.Def.Has(UnitTrait.Artillery));
        var trench = sim.Trenches.First(t => t.Side == Alliance.Entente);
        sim.IssueGarrison(poilu.Id, trench.Id);
        poilu.Position = trench.Center;
        Assert.Equal(CoverState.Trench, BattleSim.EvaluateCover(poilu));

        // Leave trench and move into a shell crater
        var crater = TerrainField.Craters[0];
        sim.IssueMove(poilu.Id, new Vec2(crater.X, crater.Z));
        poilu.Position = new Vec2(crater.X, crater.Z);
        Assert.Equal(CoverState.Crater, BattleSim.EvaluateCover(poilu));
    }

    [Fact]
    public void SmarterAi_HoldsTrenchesOnFrame1_AndReservesDeployForBothSides()
    {
        var sim = MakeBattleSim(150, 150, startPaused: true, rules: new BattleRulesConfig(AllowSyntheticReserves: true));

        // Player can deploy a reserve even while paused
        var playerReserve = sim.Reserves.First(r => r.Side == Alliance.Entente);
        var deployedPlayer = sim.TryDeployReserve(Alliance.Entente, playerReserve.Id);
        Assert.NotNull(deployedPlayer);
        Assert.True(playerReserve.Deployed);
        Assert.True(sim.GetReserveCooldown(Alliance.Entente) > 0f);

        // Unpause and run 1 step: AI infantry should garrison friendly trenches, NOT charge No Man's Land on frame 1
        sim.IsPaused = false;
        sim.Step(0.05f);
        var aiInf = sim.Squads.First(s => s.Side == Alliance.CentralPowers && !s.Def.Has(UnitTrait.Artillery));
        Assert.Equal(OrderKind.Garrison, aiInf.Order);
        Assert.All(sim.Reserves.Where(r => r.Side == Alliance.CentralPowers), r => Assert.False(r.Deployed));

        // Advance past 8s with a friendly trench threatened so AI deploys 1 reserve (not all at once)
        var entSq = sim.Squads.First(s => s.Side == Alliance.Entente && !s.Def.Has(UnitTrait.Artillery));
        var targetSector = sim.Objectives.First(o => o.Kind == ObjectiveKind.FrontSector);
        for (int i = 0; i < 200; i++)
        {
            entSq.Position = targetSector.Position;
            entSq.Morale = entSq.Def.Morale;
            entSq.IsRouted = false;
            sim.Step(0.05f);
        }

        int aiDeployed = sim.Reserves.Count(r => r.Side == Alliance.CentralPowers && r.Deployed);
        int aiTotal = sim.Reserves.Count(r => r.Side == Alliance.CentralPowers);
        Assert.InRange(aiDeployed, 1, aiTotal - 1);
    }
}
