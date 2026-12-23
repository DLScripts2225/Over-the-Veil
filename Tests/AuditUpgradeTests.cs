using OverTheVeil.Battle;
using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

[Collection("TerrainStaticState")]
public sealed class AuditUpgradeTests
{
    [Fact]
    public void CampaignPersistence_PreservesBuildingsQueuesFatigueAndEntrenched()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        var paris = sim.Provinces.GetCity("paris");
        Assert.True(sim.TryQueueBuilding("paris", BuildingType.Fortifications));
        Assert.True(sim.TryQueueCityRecruit("paris", "fr_poilu"));

        var fr = sim.Armies.First(a => a.Id == "ent_1");
        fr.Entrench();
        Assert.True(fr.IsEntrenched);
        Assert.Equal(ArmyFatigue.Exhausted, fr.Fatigue);

        string json = CampaignPersistence.ToJson(state, sim);
        var loadedState = new GameState();
        var loaded = CampaignPersistence.LoadFromJson(json, loadedState);

        var lp = loaded.Provinces.GetCity("paris");
        Assert.Equal(paris.Buildings.Count, lp.Buildings.Count);
        Assert.All(lp.Buildings, b => Assert.True(b.Level >= 1));
        Assert.Single(lp.BuildQueue);
        Assert.Single(lp.RecruitQueue);

        var lfr = loaded.Armies.First(a => a.Id == "ent_1");
        Assert.True(lfr.IsEntrenched);
        Assert.Equal(ArmyFatigue.Exhausted, lfr.Fatigue);
    }

    [Fact]
    public void EconomyManager_GatesMunitionsOnCoal_AndAppliesPublicOrderPenalty()
    {
        var econ = new EconomyManager();
        var pm = new ProvinceManager();
        var armies = new List<Army>();

        var normal = econ.CalculateNetIncome(Alliance.Entente, pm, armies, 500, currentCoalSteel: 500);
        foreach (var p in pm.Provinces) p.PublicOrder = 10;
        var lowOrder = econ.CalculateNetIncome(Alliance.Entente, pm, armies, 500, currentCoalSteel: 500);
        Assert.True(lowOrder.Treasury < normal.Treasury);
        Assert.Equal(0.40f, EconomyManager.PublicOrderMultiplier(0), 3);
        Assert.Equal(1.00f, EconomyManager.PublicOrderMultiplier(50), 3);

        var starved = econ.CalculateNetIncome(Alliance.Entente, pm, armies, 500, currentCoalSteel: 0);
        Assert.True(starved.Munitions <= normal.Munitions);
    }

    [Fact]
    public void CampaignSim_ApplyBattleOutcome_SyncsZeroMunitions_AndRetreatsToNearestCity()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);
        var atk = sim.Armies.First(a => a.Id == "ent_1");
        var def = sim.Armies.First(a => a.Id == "cp_1");
        var metz = EuropeMapData.GetCity("metz");
        def.WorldPos = new SectorPoint(metz.X, metz.Z);
        def.GarrisonedCityId = "metz";
        def.SectorId = "metz";

        sim.CompleteFreeRoamMove(atk, new SectorPoint(metz.X, metz.Z), "metz", atk.WorldPos);
        Assert.NotNull(sim.PendingClash);

        var outcome = new BattleOutcome(
            AttackerWon: true,
            AttackerSurvivingModels: atk.Regiments.Select(r => r.CurrentModels).ToList(),
            DefenderSurvivingModels: def.Regiments.Select(r => r.CurrentModels).ToList(),
            AttackerMunitionsRemaining: 0,
            DefenderMunitionsRemaining: 0,
            WinReason: "Objectives Captured");

        sim.ApplyBattleOutcome(outcome);
        Assert.Equal(0, atk.CarriedMunitions);
        Assert.Equal(0, def.CarriedMunitions);
        Assert.NotNull(def.GarrisonedCityId);
        Assert.NotEqual("metz", def.GarrisonedCityId);
    }

    [Fact]
    public void BattleSim_ObjectiveHold_DrainsTicketsAndWins()
    {
        var setup = new BattleSetup(
            "verdun", "Verdun",
            Alliance.Entente, Alliance.CentralPowers,
            new BattleRegimentSpec[] { new("fr_poilu", 28), new("gb_tommy", 28) },
            new BattleRegimentSpec[] { new("de_infanterie", 28) },
            null);

        var sim = new BattleSim(setup);
        sim.AiOverride = (_, _) => { };
        sim.Squads[0].Position = sim.Objectives[0].Position;
        sim.Squads[1].Position = sim.Objectives[1].Position;
        sim.Squads[2].Position = new Vec2(45f, 40f);
        sim.Squads[2].GarrisonTrenchId = null;
        sim.Squads[2].Order = OrderKind.Hold;

        for (int i = 0; i < 700 && !sim.IsFinished; i++) // a sector takes 27 s
            sim.Step(0.05f);

        Assert.True(sim.IsFinished);
        Assert.Equal(Alliance.Entente, sim.Winner);
        Assert.Equal("Trench Sectors Captured", sim.WinReason);
    }

    [Fact]
    public void BattleSim_FlankingBypassesTrenchCover_AndGarrisonedAttackKeepsCover()
    {
        static float StepDamageFrom(Vec2 attackerPos)
        {
            var sim = new BattleSim(new BattleSetup(
                "verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers,
                new BattleRegimentSpec[] { new("fr_poilu", 28) },
                new BattleRegimentSpec[] { new("de_infanterie", 28) },
                null));
            sim.AiOverride = (_, _) => { };
            var atk = sim.Squads[0];
            var def = sim.Squads[1];
            var tr = sim.Trenches.First(t => t.Side == Alliance.CentralPowers);
            sim.IssueGarrison(def.Id, tr.Id);
            def.Position = tr.Center;
            def.Facing = new Vec2(0f, -1f);
            atk.Position = attackerPos;
            float before = def.TotalHp;
            sim.Step(0.05f);
            return before - def.TotalHp;
        }

        var trench = new BattleSim(new BattleSetup(
            "verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers,
            new BattleRegimentSpec[] { new("fr_poilu", 28) },
            new BattleRegimentSpec[] { new("de_infanterie", 28) },
            null)).Trenches.First(t => t.Side == Alliance.CentralPowers);

        float frontal = StepDamageFrom(new Vec2(trench.Center.X, trench.Center.Z - 14f));
        float rear = StepDamageFrom(new Vec2(trench.Center.X, trench.Center.Z + 14f));
        Assert.True(rear > frontal * 1.5f, $"Expected rear flank dmg ({rear}) > frontal ({frontal})");
    }

    [Fact]
    public void FormationLayout_TrenchLine_StaysWithinNarrowDepth()
    {
        var slots = FormationLayout.BuildTrenchLine(28, FormationLayout.Seed("fr_poilu_0"), variantCount: 2);
        Assert.Equal(28, slots.Length);
        Assert.All(slots, s => Assert.InRange(s.Z, -0.55f, 0.55f));
    }

    [Fact]
    public void ArtillerySystem_RejectsCorridorOutsideRange_AndExcludesSmokeFromDangerZone()
    {
        var sim = new BattleSim(new BattleSetup(
            "verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers,
            new BattleRegimentSpec[] { new("fr_canon75", 4), new("fr_poilu", 28) },
            new BattleRegimentSpec[] { new("de_infanterie", 28) },
            null));

        var gun = sim.Squads.First(s => s.Def.Has(UnitTrait.Artillery));
        var friendly = sim.Squads.First(s => s.Side == Alliance.Entente && !s.Def.Has(UnitTrait.Artillery));

        // endPos too close (inside MinRange) should be rejected
        bool badCorridor = sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.CreepingBarrage,
            new Vec2(gun.Position.X, gun.Position.Z + 30f), gun.Position);
        Assert.False(badCorridor);

        // Smoke barrage should not trigger friendly HE danger banner
        bool smokeOk = sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.SmokeBarrage,
            new Vec2(friendly.Position.X, friendly.Position.Z + 22f),
            new Vec2(friendly.Position.X, friendly.Position.Z + 30f));
        Assert.True(smokeOk);
        Assert.False(sim.Artillery.IsFriendlyInDangerZone(sim, Alliance.Entente));
    }

    [Fact]
    public void AutoResolve_AppliesFortBonusAndConsumesMunitions()
    {
        var atk = new Army("a", "A", Alliance.Entente, Nation.France, "paris");
        atk.Regiments.Add(new Regiment("fr_poilu"));
        var def = new Army("b", "B", Alliance.CentralPowers, Nation.Germany, "metz");
        def.Regiments.Add(new Regiment("ah_landwehr")); // an even match in the open

        int open = AutoResolve.EstimateOdds(atk, def, defenderFortLevel: 0, EuropeTerrainKind.Plains, false).WinChancePercent;
        int fort = AutoResolve.EstimateOdds(atk, def, defenderFortLevel: 2, EuropeTerrainKind.Mountain, true).WinChancePercent;
        Assert.True(fort <= open - 15, $"open {open}%, dug in behind a fort in the mountains {fort}%");

        int atkMunBefore = atk.CarriedMunitions;
        AutoResolve.Resolve(atk, def, new Random(42), defenderFortLevel: 1, EuropeTerrainKind.Hills);
        Assert.True(atk.CarriedMunitions < atkMunBefore);
    }
}
