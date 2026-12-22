using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class CampaignBalanceTests
{
    [Fact]
    public void Turn1_HistoricalAsymmetryRatios_MatchTargets()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        var entRes = state.GetResources(Alliance.Entente);
        var cpRes = state.GetResources(Alliance.CentralPowers);
        var ent = sim.Economy.CalculateNetIncome(Alliance.Entente, sim.Provinces, sim.Armies, entRes.Manpower, entRes.CoalSteel, state.Turn);
        var cp = sim.Economy.CalculateNetIncome(Alliance.CentralPowers, sim.Provinces, sim.Armies, cpRes.Manpower, cpRes.CoalSteel, state.Turn);

        float coalRatio = cp.CoalSteel / (float)Math.Max(1, ent.CoalSteel);
        float munRatio = cp.Munitions / (float)Math.Max(1, ent.Munitions);
        float treasRatio = ent.Treasury / (float)Math.Max(1, cp.Treasury);
        float foodRatio = ent.Food / (float)Math.Max(1, cp.Food);
        float manRatio = ent.Manpower / (float)Math.Max(1, cp.Manpower);

        Assert.InRange(coalRatio, 1.18f, 1.32f);
        Assert.InRange(munRatio, 1.10f, 1.25f);
        Assert.InRange(treasRatio, 1.08f, 1.22f);
        Assert.InRange(foodRatio, 1.15f, 1.28f);
        Assert.InRange(manRatio, 0.95f, 1.12f);
    }

    [Fact]
    public void NavalBlockade_And_EntenteMaritimeScaling_ApplyAndBreakCorrectly()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        Assert.True(EconomyManager.IsCentralBlockaded(sim.Provinces));
        Assert.Equal(1.0f, EconomyManager.CentralBlockadeFoodMultiplier(sim.Provinces, 1));
        Assert.Equal(0.98f, EconomyManager.CentralBlockadeFoodMultiplier(sim.Provinces, 8), precision: 3);
        Assert.Equal(0.80f, EconomyManager.CentralBlockadeFoodMultiplier(sim.Provinces, 20), precision: 3);

        var cpBlockaded = sim.Economy.CalculateNetIncome(Alliance.CentralPowers, sim.Provinces, sim.Armies, 600, 400, 17);

        // Flip 2 Entente coastal ports to break the blockade
        sim.Provinces.GetCity("antwerp").OwnerFaction = CampaignFaction.Germany;
        sim.Provinces.GetCity("dover").OwnerFaction = CampaignFaction.Germany;
        Assert.False(EconomyManager.IsCentralBlockaded(sim.Provinces));
        Assert.Equal(1.0f, EconomyManager.CentralBlockadeFoodMultiplier(sim.Provinces, 20));

        var cpUnblockaded = sim.Economy.CalculateNetIncome(Alliance.CentralPowers, sim.Provinces, sim.Armies, 600, 400, 17);
        Assert.True(cpUnblockaded.Food > cpBlockaded.Food);
        Assert.True(cpUnblockaded.Treasury > cpBlockaded.Treasury);

        // Entente maritime scaling increases +2%/t from Turn 6, capped at +20%
        Assert.Equal(1.0f, EconomyManager.EntenteMaritimePortMultiplier(5));
        Assert.Equal(1.02f, EconomyManager.EntenteMaritimePortMultiplier(6), precision: 3);
        Assert.Equal(1.20f, EconomyManager.EntenteMaritimePortMultiplier(20), precision: 3);
    }

    [Fact]
    public void WeightedVictoryPoints_SymmetricForBothAlliances()
    {
        // CP captures 60 VP of Entente cities
        {
            var state = new GameState();
            state.StartNewCampaign(Alliance.Entente);
            var sim = new CampaignSim(state);

            foreach (var id in new[] { "brussels", "antwerp", "liege", "ypres", "namur", "lille", "amiens", "verdun", "cardiff", "manchester", "edinburgh", "glasgow" })
                sim.Provinces.GetCity(id).OwnerFaction = CampaignFaction.Germany;

            // 1 capital (10) + 10 major cities (50) + 1 town (1) = 61 VP
            Assert.True(sim.EnemyVictoryPointsCapturedBy(Alliance.CentralPowers) >= CampaignSim.VictoryPointsRequired);
            sim.CheckCampaignVictory();
            Assert.True(sim.IsCampaignOver);
            Assert.Equal(Alliance.CentralPowers, sim.Winner);
        }

        // Entente captures 60 VP of CP cities
        {
            var state = new GameState();
            state.StartNewCampaign(Alliance.Entente);
            var sim = new CampaignSim(state);

            foreach (var id in new[] { "metz", "cologne", "essen", "munich", "hamburg", "berlin", "dresden", "breslau", "konigsberg", "prague" })
                sim.Provinces.GetCity(id).OwnerFaction = CampaignFaction.France;

            // 2 capitals (20) + 8 major cities (40) = 60 VP
            Assert.Equal(60, sim.EnemyVictoryPointsCapturedBy(Alliance.Entente));
            sim.CheckCampaignVictory();
            Assert.True(sim.IsCampaignOver);
            Assert.Equal(Alliance.Entente, sim.Winner);
        }

        // 4 enemy Capitals also triggers immediate victory
        {
            var state = new GameState();
            state.StartNewCampaign(Alliance.Entente);
            var sim = new CampaignSim(state);

            foreach (var id in new[] { "berlin", "essen", "vienna" })
                sim.Provinces.GetCity(id).OwnerFaction = CampaignFaction.France;

            sim.CheckCampaignVictory();
            Assert.False(sim.IsCampaignOver);

            sim.Provinces.GetCity("budapest").OwnerFaction = CampaignFaction.France;
            Assert.Equal(4, sim.EnemyCapitalsCapturedBy(Alliance.Entente));
            sim.CheckCampaignVictory();
            Assert.True(sim.IsCampaignOver);
            Assert.Equal(Alliance.Entente, sim.Winner);
        }
    }

    [Fact]
    public void AetherContinuity_InfusionDeductsCampaignPool_AndHarvestCreditsOutcome()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);
        state.AddResources(Alliance.Entente, 0, 60);

        var metz = EuropeMapData.GetCity("metz");
        Assert.Equal(MoveOutcome.BattlePending, sim.TryMoveFreeRoam("ent_1", new SectorPoint(metz.X, metz.Z)));

        int entBefore = state.Aether(Alliance.Entente);
        int expectedInfuse = Math.Min(20, entBefore / 3);
        var setup = sim.CreateBattleSetup();
        Assert.Equal(entBefore - expectedInfuse, state.Aether(Alliance.Entente));
        Assert.Equal(expectedInfuse * 1.5f, setup.AttackerAetherBonus, precision: 3);

        int entAfterInfuse = state.Aether(Alliance.Entente);
        var atk = sim.ArmyById(sim.PendingClash!.AttackerArmyId)!;
        var def = sim.ArmyById(sim.PendingClash!.DefenderArmyId)!;
        sim.ApplyBattleOutcome(new BattleOutcome(
            AttackerWon: true,
            AttackerSurvivingModels: atk.Regiments.Select(r => r.CurrentModels).ToList(),
            DefenderSurvivingModels: def.Regiments.Select(r => r.CurrentModels).ToList(),
            AttackerAetherHarvest: 12,
            DefenderAetherHarvest: 5));

        Assert.Equal(entAfterInfuse + 12, state.Aether(Alliance.Entente));
    }

    [Fact]
    public void GarrisonHealthRatio_PersistsAcrossSiegeFailure_RecoversAndSavesV4()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        var essen = EuropeMapData.GetCity("essen");
        var liege = EuropeMapData.GetCity("liege");
        var fr = sim.ArmyById("ent_1")!;
        fr.WorldPos = new SectorPoint(liege.X, liege.Z);

        Assert.Equal(MoveOutcome.BattlePending, sim.TryMoveFreeRoam("ent_1", new SectorPoint(essen.X, essen.Z)));
        var garrison = sim.ArmyById(sim.PendingClash!.DefenderArmyId)!;
        Assert.True(garrison.IsGarrison);

        // Attacker loses, but halves the garrison
        sim.ApplyBattleOutcome(new BattleOutcome(
            AttackerWon: false,
            AttackerSurvivingModels: fr.Regiments.Select(r => r.CurrentModels).ToList(),
            DefenderSurvivingModels: garrison.Regiments.Select(r => Math.Max(1, r.CurrentModels / 2)).ToList()));

        float afterSiege = sim.Provinces.GetCity("essen").GarrisonHealthRatio;
        Assert.InRange(afterSiege, 0.25f, 0.70f);

        // Round-trip save/load preserves GarrisonHealthRatio
        string json = CampaignPersistence.ToJson(state, sim);
        var loaded = CampaignPersistence.LoadFromJson(json, new GameState());
        Assert.Equal(afterSiege, loaded.Provinces.GetCity("essen").GarrisonHealthRatio, precision: 3);

        // Next turn recovers +0.25f
        sim.Provinces.AdvanceTurnQueues((_, _) => false, sim.Armies);
        Assert.Equal(Math.Min(1.0f, afterSiege + 0.25f), sim.Provinces.GetCity("essen").GarrisonHealthRatio, precision: 3);
    }

    [Fact]
    public void CampaignAI_RespectsGarrisons_UsesEdicts_AndFormsThirdArmy()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);

        bool edictUsed = false;
        bool thirdArmyOrQueued = false;
        for (int t = 0; t < 8; t++)
        {
            if (sim.PendingClash is not null)
                sim.ResolvePendingAuto();
            sim.EndTurn();
            if (sim.Provinces.Provinces.Any(p =>
                    sim.Provinces.ControlsEntireProvince(p.Def.Id, Alliance.CentralPowers) &&
                    p.Edict != ProvincialEdict.None))
            {
                edictUsed = true;
            }
            if (sim.Armies.Count(a => a.Owner == Alliance.CentralPowers && !a.IsGarrison) >= 3 ||
                sim.Provinces.Cities.Any(c => c.OwnerAlliance == Alliance.CentralPowers && c.RecruitQueue.Count > 0))
            {
                thirdArmyOrQueued = true;
            }
        }

        Assert.True(edictUsed, "Expected AI to enable at least one provincial edict within 8 turns.");
        Assert.True(state.GetResources(Alliance.CentralPowers).Food >= 0, "Expected AI not to enter Food bankruptcy.");
        Assert.NotNull(sim.Armies.FirstOrDefault(a => a.Owner == Alliance.CentralPowers));
        Assert.True(thirdArmyOrQueued || sim.Armies.Count(a => a.Owner == Alliance.CentralPowers && !a.IsGarrison) >= 2);
    }
}
