using OverTheVeil.Battle;
using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public sealed class AsymmetricBattleTests
{
    private static BattleSim MakeSim(
        Alliance attacker = Alliance.Entente,
        Alliance defender = Alliance.CentralPowers,
        Alliance player = Alliance.Entente,
        BattleRulesConfig? rules = null)
    {
        var atkUnits = attacker == Alliance.Entente
            ? new BattleRegimentSpec[] { new("fr_poilu", 28), new("gb_tommy", 28), new("fr_chasseurs", 20), new("fr_canon75", 4) }
            : new BattleRegimentSpec[] { new("de_infanterie", 28), new("de_sturm", 20), new("ah_landwehr", 28), new("ah_skoda", 4) };
        var defUnits = defender == Alliance.Entente
            ? new BattleRegimentSpec[] { new("fr_poilu", 28), new("gb_tommy", 28), new("fr_chasseurs", 20), new("fr_canon75", 4) }
            : new BattleRegimentSpec[] { new("de_infanterie", 28), new("de_sturm", 20), new("ah_landwehr", 28), new("ah_skoda", 4) };

        var setup = new BattleSetup(
            "verdun", "Verdun", attacker, defender, atkUnits, defUnits, null,
            PlayerSide: player, Rules: rules);
        return new BattleSim(setup);
    }

    [Fact]
    public void InitiatorRoleAssignment_PlayerAndAiInitiators_SetRolesAndCancelPermissions()
    {
        var state = new GameState();
        var camp = new CampaignSim(state);
        var playerArmy = camp.Armies.First(a => a.Owner == state.PlayerAlliance);
        var enemyArmy = camp.Armies.First(a => a.Owner != state.PlayerAlliance);

        // Player initiates -> Player attacks, can cancel
        var metz = EuropeMapData.GetCity("metz");
        camp.CompleteFreeRoamMove(playerArmy, new SectorPoint(metz.X, metz.Z), "metz", playerArmy.WorldPos);
        Assert.NotNull(camp.PendingClash);
        Assert.True(camp.CanCancelPendingClash);
        var setupAtk = camp.CreateBattleSetup();
        Assert.Equal(BattleRole.Attacker, setupAtk.PlayerRole);
        Assert.Equal(BattleRole.Defender, setupAtk.AiRole);
        Assert.Equal(playerArmy.Name, setupAtk.AttackerName);
        camp.RetreatPendingClash();
        Assert.Null(camp.PendingClash);

        // AI initiates -> AI attacks, Player defends, cannot cancel
        var origin = enemyArmy.WorldPos;
        camp.CompleteFreeRoamMove(enemyArmy, playerArmy.WorldPos, null, origin);
        Assert.NotNull(camp.PendingClash);
        Assert.False(camp.CanCancelPendingClash);
        var setupDef = camp.CreateBattleSetup();
        Assert.Equal(BattleRole.Defender, setupDef.PlayerRole);
        Assert.Equal(BattleRole.Attacker, setupDef.AiRole);
        camp.RetreatPendingClash();
        Assert.NotNull(camp.PendingClash); // Guarded!
    }

    [Fact]
    public void AsymmetricLayout_HasThreeFrontSectorsAndCommandTrench_DefendersStartFortified()
    {
        var sim = MakeSim();
        Assert.Equal(3, sim.Objectives.Count(o => o.Kind == ObjectiveKind.FrontSector));
        Assert.Equal(1, sim.Objectives.Count(o => o.Kind == ObjectiveKind.CommandTrench));
        Assert.All(sim.Objectives, o => Assert.Equal(sim.Setup.DefenderAlliance, o.Controller));
        Assert.Empty(sim.Reserves); // Fixed-Army default: no synthetic phantom reserves

        var defInf = sim.Squads.Where(s => s.Side == sim.Setup.DefenderAlliance && !s.Def.Has(UnitTrait.Artillery)).ToList();
        Assert.All(defInf, s =>
        {
            Assert.True(s.IsInTrench);
            Assert.Equal(CoverState.Trench, s.CurrentCover);
        });
    }

    [Fact]
    public void ContestedCapture_RespectsDuration_PausesWhenContested_ExcludesRoutingDefenders()
    {
        var rules = new BattleRulesConfig(FrontSectorCaptureSeconds: 10f);
        var sim = MakeSim(rules: rules);
        sim.AiOverride = (_, _) => { };

        var sector = sim.Objectives.First(o => o.Kind == ObjectiveKind.FrontSector);
        var atk = sim.Squads.First(s => s.Side == sim.Setup.AttackerAlliance && !s.Def.Has(UnitTrait.Artillery));
        var def = sim.Squads.First(s => s.Side == sim.Setup.DefenderAlliance && !s.Def.Has(UnitTrait.Artillery));
        foreach (var s in sim.Squads) { s.Position = new Vec2(-45f, s.Side == Alliance.Entente ? -38f : 38f); s.GarrisonTrenchId = null; s.Order = OrderKind.Hold; }

        atk.Position = sector.Position;
        for (int i = 0; i < 80; i++) sim.Step(0.05f); // 4s of 10s
        Assert.InRange(sector.CaptureProgress, 0.35f, 0.45f);
        Assert.Equal(ObjectiveCaptureState.Capturing, sector.CaptureState);

        // Equal defender presence -> contested, progress paused without resetting
        float beforeContest = sector.CaptureProgress;
        def.Position = sector.Position;
        for (int i = 0; i < 40; i++) sim.Step(0.05f);
        Assert.Equal(ObjectiveCaptureState.Contested, sector.CaptureState);
        Assert.Equal(beforeContest, sector.CaptureProgress, precision: 3);

        // Routing defender no longer contests the sector
        def.IsRouted = true;
        def.Morale = 0f;
        for (int i = 0; i < 20; i++) sim.Step(0.05f);
        Assert.True(sector.CaptureProgress > beforeContest + 0.05f);
    }

    [Fact]
    public void BreakthroughRefund_Restores15PercentOncePerFrontSector()
    {
        var rules = new BattleRulesConfig(FrontSectorCaptureSeconds: 10f, BreakthroughRefundRatio: 0.15f);
        var sim = MakeSim(rules: rules);
        sim.AiOverride = (_, _) => { };

        var sector = sim.Objectives.First(o => o.Kind == ObjectiveKind.FrontSector);
        var atk = sim.Squads.First(s => s.Side == sim.Setup.AttackerAlliance && !s.Def.Has(UnitTrait.Artillery));
        var def = sim.Squads.First(s => s.Side == sim.Setup.DefenderAlliance && !s.Def.Has(UnitTrait.Artillery));
        foreach (var s in sim.Squads) { s.Position = new Vec2(-45f, s.Side == Alliance.Entente ? -38f : 38f); s.GarrisonTrenchId = null; s.Order = OrderKind.Hold; s.Stance = UnitStance.HoldFire; }

        // Drain 30% of attacker momentum via casualties
        int lost = atk.ApplyDamage(atk.Def.HpPerModel * 10);
        sim.OnModelsLost(atk, lost);
        float beforeCapture = sim.AssaultMomentum;
        int refundEvents = 0;
        sim.BreakthroughRefundTriggered += (_, _) => refundEvents++;

        // Capture sector -> triggers +15% refund
        atk.Position = sector.Position;
        for (int i = 0; i < 220; i++) sim.Step(0.05f);
        Assert.Equal(sim.Setup.AttackerAlliance, sector.Controller);
        Assert.Equal(1, refundEvents);
        float expected = Math.Min(sim.StartingAssaultMomentum, beforeCapture + sim.StartingAssaultMomentum * 0.15f);
        Assert.Equal(expected, sim.AssaultMomentum, precision: 2);

        // Defender reclaims sector, then attacker recaptures -> NO second refund
        atk.Position = new Vec2(-45f, -38f);
        def.Position = sector.Position;
        for (int i = 0; i < 220; i++) sim.Step(0.05f);
        Assert.Equal(sim.Setup.DefenderAlliance, sector.Controller);

        def.Position = new Vec2(-45f, 38f);
        atk.Position = sector.Position;
        for (int i = 0; i < 220; i++) sim.Step(0.05f);
        Assert.Equal(sim.Setup.AttackerAlliance, sector.Controller);
        Assert.Equal(1, refundEvents);
    }

    [Fact]
    public void VictoryConditions_CommandTrench_ZeroMomentum_And15MinuteTimer()
    {
        // 1. Command Trench capture wins immediately for attacker
        var cmdSim = MakeSim(rules: new BattleRulesConfig(CommandTrenchCaptureSeconds: 10f));
        cmdSim.AiOverride = (_, _) => { };
        var cmdObj = cmdSim.Objectives.First(o => o.Kind == ObjectiveKind.CommandTrench);
        foreach (var s in cmdSim.Squads) { s.Position = new Vec2(-45f, s.Side == Alliance.Entente ? -38f : 38f); s.GarrisonTrenchId = null; }
        cmdSim.Squads.First(s => s.Side == cmdSim.Setup.AttackerAlliance).Position = cmdObj.Position;
        for (int i = 0; i < 240 && !cmdSim.IsFinished; i++) cmdSim.Step(0.05f);
        Assert.True(cmdSim.IsFinished);
        Assert.Equal(cmdSim.Setup.AttackerAlliance, cmdSim.Winner);
        Assert.Equal("Command Trench Captured", cmdSim.WinReason);

        // 2. Assault Momentum reaching 0 wins for defender
        var momSim = MakeSim(rules: new BattleRulesConfig(CasualtyDrainMultiplier: 5f));
        momSim.AiOverride = (_, _) => { };
        var atkSq = momSim.Squads.First(s => s.Side == momSim.Setup.AttackerAlliance);
        int modelsLost = atkSq.ApplyDamage(atkSq.TotalHp);
        momSim.OnModelsLost(atkSq, modelsLost);
        momSim.Step(0.05f);
        Assert.True(momSim.IsFinished);
        Assert.Equal(momSim.Setup.DefenderAlliance, momSim.Winner);
        Assert.Equal("Assault Momentum Exhausted", momSim.WinReason);

        // 3. Stalemate timer expiry wins for defender
        var timeSim = MakeSim(rules: new BattleRulesConfig(StalemateTimerSeconds: 1f));
        timeSim.AiOverride = (_, _) => { };
        for (int i = 0; i < 30 && !timeSim.IsFinished; i++) timeSim.Step(0.05f);
        Assert.True(timeSim.IsFinished);
        Assert.Equal(timeSim.Setup.DefenderAlliance, timeSim.Winner);
        Assert.Equal("Time Expired — Line Held", timeSim.WinReason);
    }

    [Fact]
    public void RoleDrivenAi_DefenderHoldsTrenches_AttackerPushesFrontSectors()
    {
        // Defender AI (Central Powers) holds its trenches
        var defSim = MakeSim(attacker: Alliance.Entente, defender: Alliance.CentralPowers, player: Alliance.Entente);
        for (int i = 0; i < 160; i++) defSim.Step(0.05f); // 8 seconds
        var defInf = defSim.Squads.Where(s => s.Side == Alliance.CentralPowers && !s.Def.Has(UnitTrait.Artillery)).ToList();
        Assert.All(defInf, s => Assert.True(s.Position.Z > 10f, $"Expected defender to stay in trench zone, got Z={s.Position.Z}"));

        // Attacker AI (Central Powers) advances purposefully toward Entente front sectors
        var atkSim = MakeSim(attacker: Alliance.CentralPowers, defender: Alliance.Entente, player: Alliance.Entente);
        float startZ = atkSim.Squads.Where(s => s.Side == Alliance.CentralPowers && !s.Def.Has(UnitTrait.Artillery)).Average(s => s.Position.Z);
        for (int i = 0; i < 200; i++) atkSim.Step(0.05f); // 10 seconds
        float afterZ = atkSim.Squads.Where(s => s.Side == Alliance.CentralPowers && !s.Def.Has(UnitTrait.Artillery)).Average(s => s.Position.Z);
        Assert.True(afterZ < startZ - 3f, $"Expected attacking AI to advance from Z={startZ} toward Entente trenches, got Z={afterZ}");
    }

    [Fact]
    public void CampaignResolution_AttackerVictoryCapturesCity_DefenderVictoryPushesAttackerBack()
    {
        // Attacker wins city assault -> captures city
        var state = new GameState();
        var camp = new CampaignSim(state);
        var atk = camp.Armies.First(a => a.Owner == Alliance.Entente);
        var origin = atk.WorldPos;
        var cologne = EuropeMapData.GetCity("cologne");
        camp.CompleteFreeRoamMove(atk, new SectorPoint(cologne.X, cologne.Z), "cologne", origin);
        Assert.NotNull(camp.PendingClash);
        var def = camp.ArmyById(camp.PendingClash!.DefenderArmyId)!;
        camp.ApplyBattleOutcome(new BattleOutcome(
            true,
            atk.Regiments.Select(r => r.CurrentModels).ToList(),
            def.Regiments.Select(_ => 0).ToList(),
            WinReason: "Command Trench Captured"));
        Assert.Equal(Alliance.Entente, camp.Provinces.GetCity("cologne").OwnerAlliance);

        // Defender wins city assault -> city held, attacker pushed back to origin
        var reims = EuropeMapData.GetCity("reims");
        var cpAtk = camp.Armies.First(a => a.Owner == Alliance.CentralPowers);
        var cpOrigin = cpAtk.WorldPos;
        camp.CompleteFreeRoamMove(cpAtk, new SectorPoint(reims.X, reims.Z), "reims", cpOrigin);
        var reimsDef = camp.ArmyById(camp.PendingClash!.DefenderArmyId)!;
        camp.ApplyBattleOutcome(new BattleOutcome(
            false,
            cpAtk.Regiments.Select(r => r.CurrentModels).ToList(),
            reimsDef.Regiments.Select(r => r.CurrentModels).ToList(),
            WinReason: "Assault Momentum Exhausted"));
        Assert.Equal(Alliance.Entente, camp.Provinces.GetCity("reims").OwnerAlliance);
        Assert.True(cpAtk.WorldPos.DistanceTo(cpOrigin) < 0.1f);
    }

    [Fact]
    public void HastyTrench_DigCompletion_SpawnsLighterCoverTrenchAndConsumesCharge()
    {
        var rules = new BattleRulesConfig(HastyTrenchMaxUses: 3, HastyTrenchDigSeconds: 12f);
        var sim = MakeSim(attacker: Alliance.Entente, defender: Alliance.CentralPowers, player: Alliance.Entente, rules: rules);
        sim.AiOverride = (_, _) => { };

        var atkSq = sim.Squads.First(s => s.Side == Alliance.Entente && s.CanDigHastyTrench);
        Assert.True(sim.TryResolveHastyTrenchSpot(new Vec2(0f, -2f), out var digSpot, out var spotErr), spotErr);
        atkSq.Position = digSpot;

        TrenchSegment? built = null;
        sim.HastyTrenchConstructed += tr => built = tr;

        Assert.True(sim.TryOrderDigHastyTrench(atkSq.Id, digSpot, out var digErr), digErr);
        Assert.True(atkSq.IsDiggingHastyTrench);
        Assert.Equal(2, sim.HastyTrenchesAvailableToOrder);
        Assert.Equal(3, sim.HastyTrenchesRemaining); // only consumed on completion
        Assert.Equal(CoverState.Open, sim.EvaluateCoverFor(atkSq));

        // Ensure digging squad does not fire ranged shots while digging
        var defTarget = sim.Squads.First(s => s.Side == Alliance.CentralPowers && !s.Def.Has(UnitTrait.Artillery));
        defTarget.Position = digSpot + new Vec2(0f, 12f);
        atkSq.TargetSquadId = defTarget.Id;
        sim.Step(0.1f);
        Assert.Equal(0f, atkSq.FireFlashTimer);
        defTarget.Position = new Vec2(45f, 38f); // nobody finishes a trench under rifles at 12 m

        // Step to completion
        for (int i = 0; i < 250 && atkSq.IsDiggingHastyTrench; i++)
            sim.Step(0.05f);

        Assert.False(atkSq.IsDiggingHastyTrench);
        Assert.NotNull(built);
        Assert.True(built!.IsHasty);
        Assert.Equal(CoverState.HastyTrench, sim.EvaluateCoverFor(atkSq));
        Assert.Equal(2, sim.HastyTrenchesRemaining);
        Assert.Equal(1, sim.HastyTrenchesUsed);
    }

    [Fact]
    public void HastyTrench_CancelOnMoveAndMaxUsesCap()
    {
        var rules = new BattleRulesConfig(HastyTrenchMaxUses: 2, HastyTrenchDigSeconds: 12f);
        var sim = MakeSim(attacker: Alliance.Entente, defender: Alliance.CentralPowers, player: Alliance.Entente, rules: rules);
        sim.AiOverride = (_, _) => { };

        var atkSquads = sim.Squads.Where(s => s.Side == Alliance.Entente && s.CanDigHastyTrench).ToList();
        var defSq = sim.Squads.First(s => s.Side == Alliance.CentralPowers && s.CanDigHastyTrench);

        // Defender cannot dig hasty trenches
        Assert.False(sim.TryOrderDigHastyTrench(defSq.Id, new Vec2(0f, 0f), out _));

        // Cancel on move frees the reserved charge
        Assert.True(sim.TryOrderDigHastyTrench(atkSquads[0].Id, new Vec2(-16f, -2f), out _));
        Assert.Equal(1, sim.HastyTrenchesAvailableToOrder);
        sim.IssueMove(atkSquads[0].Id, new Vec2(-16f, -10f));
        Assert.False(atkSquads[0].IsDiggingHastyTrench);
        Assert.Equal(2, sim.HastyTrenchesAvailableToOrder);

        // Cap at HastyTrenchMaxUses
        Assert.True(sim.TryOrderDigHastyTrench(atkSquads[0].Id, new Vec2(-18f, -2f), out _));
        Assert.True(sim.TryOrderDigHastyTrench(atkSquads[1].Id, new Vec2(18f, -2f), out _));
        Assert.Equal(0, sim.HastyTrenchesAvailableToOrder);
        Assert.False(sim.TryOrderDigHastyTrench(atkSquads[2].Id, new Vec2(0f, -2f), out _));
    }

    [Fact]
    public void HastyTrench_CoverBalance_StrongVsRiflesWeakVsArtillery()
    {
        var rules = new BattleRulesConfig(HastyTrenchRifleDamageMult: 0.50f, HastyTrenchArtilleryDamageMult: 0.80f);
        var (permDmg, _) = BattleSim.ArtilleryCoverMultipliers(CoverState.Trench, directHit: false, rules);
        var (hastyDmg, _) = BattleSim.ArtilleryCoverMultipliers(CoverState.HastyTrench, directHit: false, rules);
        var (craterDmg, _) = BattleSim.ArtilleryCoverMultipliers(CoverState.Crater, directHit: false, rules);
        var (hastyDirect, _) = BattleSim.ArtilleryCoverMultipliers(CoverState.HastyTrench, directHit: true, rules);

        // Artillery hits hasty trenches far harder than permanent trenches
        Assert.Equal(0.30f, permDmg, 2);
        Assert.Equal(0.80f, hastyDmg, 2);
        Assert.Equal(0.50f, craterDmg, 2);
        Assert.True(hastyDirect > 0.90f);

        // Rifle cover sits between permanent trench (0.35x) and crater (0.68x)
        Assert.InRange(rules.HastyTrenchRifleDamageMult, 0.40f, 0.60f);
    }

    [Fact]
    public void HastyTrench_AttackingAiUsesHastyTrenchesInNoMansLand()
    {
        var rules = new BattleRulesConfig(HastyTrenchMaxUses: 3, HastyTrenchDigSeconds: 12f, GunEscortShare: 0f); // one squad under test
        var sim = MakeSim(attacker: Alliance.CentralPowers, defender: Alliance.Entente, player: Alliance.Entente, rules: rules);

        // Position an attacking infantry squad inside No Man's Land under moderate suppression
        var atkSq = sim.Squads.First(s => s.Side == Alliance.CentralPowers && s.CanDigHastyTrench);
        Assert.True(sim.TryResolveHastyTrenchSpot(new Vec2(0f, 3f), out var spot, out var err), err);
        atkSq.Position = spot;
        atkSq.Suppression = 38f;

        // Advance past 10s so Attacking AI is allowed to dig hasty forward trenches
        for (int i = 0; i < 220 && sim.ActiveHastyDigsCount == 0 && sim.HastyTrenchesUsed == 0; i++)
            sim.Step(0.05f);

        Assert.True(sim.ActiveHastyDigsCount > 0 || sim.HastyTrenchesUsed > 0,
            "Expected Attacking AI to initiate a hasty forward trench under fire in No Man's Land.");
        Assert.True(sim.HastyTrenchesUsed + sim.ActiveHastyDigsCount <= rules.HastyTrenchMaxUses);
    }
}
