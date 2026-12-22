using OverTheVeil.Battle;
using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class FortWorksTests
{
    private static (GameState State, CampaignSim Sim) Campaign()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        return (state, new CampaignSim(state));
    }

    private static BattleOutcome HeldWith(CampaignSim sim, float lineLost)
    {
        var atk = sim.ArmyById(sim.PendingClash!.AttackerArmyId)!;
        var def = sim.ArmyById(sim.PendingClash!.DefenderArmyId)!;
        return new BattleOutcome(false, atk.Regiments.Select(r => r.CurrentModels).ToList(),
            def.Regiments.Select(r => r.CurrentModels).ToList(), DefenderWorksDamage: lineLost);
    }

    [Theory]
    [InlineData(1, 0.4f, 1)]
    [InlineData(1, 0.6f, 0)]
    [InlineData(2, 0.2f, 2)]
    [InlineData(2, 0.4f, 1)]
    [InlineData(3, 1.0f, 0)]
    public void Damage_LowersTheLevelTheFortFightsAt(int built, float damage, int left) =>
        Assert.Equal(left, FortWorks.LevelLeft(built, damage));

    [Fact]
    public void AShelledCity_KeepsAWeakerFort_ForTheNextAttack()
    {
        var (_, sim) = Campaign();
        var metz = sim.Provinces.GetCity("metz");
        Assert.Equal(1, metz.FortLevel);
        Assert.Equal(MoveOutcome.BattlePending, sim.TryMoveFreeRoam("ent_1", new SectorPoint(metz.Def.X, metz.Def.Z)));
        Assert.Equal(1, sim.CreateBattleSetup().DefenderFortLevel);

        sim.ApplyBattleOutcome(HeldWith(sim, 0.2f));

        Assert.Equal(0.7f, metz.FortDamage, precision: 3);
        Assert.Equal(1, metz.BuiltFortLevel);
        Assert.Equal(0, metz.FortLevel);
        Assert.Contains("shelled down to level 0", sim.LastLog);
    }

    [Fact]
    public void AutoResolve_OnlyGunsHurtForts_AndMoreAsTheWarGoesOn()
    {
        var guns = new Army("a", "Guns", Alliance.CentralPowers, Nation.Germany, "metz");
        guns.Regiments.Add(new Regiment("de_minenwerfer"));
        var rifles = new Army("b", "Rifles", Alliance.CentralPowers, Nation.Germany, "metz");
        rifles.Regiments.Add(new Regiment("de_infanterie"));

        Assert.Equal(0f, FortWorks.FromAssault(rifles, 1917));
        Assert.True(FortWorks.FromAssault(guns, 1914) > 0.1f);
        Assert.True(FortWorks.FromAssault(guns, 1917) > FortWorks.FromAssault(guns, 1914));
    }

    [Fact]
    public void Repairs_AreSlowForFree_AndFastForMoney()
    {
        var (state, sim) = Campaign();
        var verdun = sim.Provinces.GetCity("verdun");
        FortWorks.Shell(verdun, 0.8f);

        sim.Provinces.AdvanceTurnQueues((_, _) => false);
        Assert.Equal(0.7f, verdun.FortDamage, precision: 3);

        int before = state.GetResources(Alliance.Entente).Treasury;
        int cost = FortWorks.RepairCost(verdun).Treasury;
        Assert.True(cost > 0);
        Assert.True(sim.TryRepairFort("verdun"));
        Assert.Equal(before - cost, state.GetResources(Alliance.Entente).Treasury);
        Assert.False(sim.TryRepairFort("verdun")); // already paid for

        sim.Provinces.AdvanceTurnQueues((_, _) => false);
        sim.Provinces.AdvanceTurnQueues((_, _) => false);
        Assert.Equal(0f, verdun.FortDamage);
        Assert.False(verdun.IsRepairingFort);
        Assert.Equal(1, verdun.FortLevel);
    }

    [Fact]
    public void Repair_IsRefused_ForEnemyAndUndamagedForts()
    {
        var (_, sim) = Campaign();
        Assert.False(sim.TryRepairFort("verdun"));
        FortWorks.Shell(sim.Provinces.GetCity("metz"), 0.8f);
        Assert.False(sim.TryRepairFort("metz"));
    }

    [Fact]
    public void Damage_IsSaved_AndOlderSavesLoadWithSoundForts()
    {
        var (state, sim) = Campaign();
        FortWorks.Shell(sim.Provinces.GetCity("verdun"), 0.6f);
        Assert.True(sim.TryRepairFort("verdun"));
        string json = CampaignPersistence.ToJson(state, sim);

        var loaded = CampaignPersistence.LoadFromJson(json, new GameState()).Provinces.GetCity("verdun");
        Assert.Equal(0.6f, loaded.FortDamage, precision: 3);
        Assert.True(loaded.IsRepairingFort);

        var lines = json.Split('\n').Where(l => !l.Contains("FortDamage") && !l.Contains("IsRepairingFort")).ToList();
        string old = System.Text.RegularExpressions.Regex.Replace(string.Join('\n', lines), @",(\s*[}\]])", "$1");
        var sound = CampaignPersistence.LoadFromJson(old, new GameState()).Provinces.GetCity("verdun");
        Assert.Equal(0f, sound.FortDamage);
        Assert.Equal(1, sound.FortLevel);
    }

    [Fact]
    public void Battle_ReportsTheShareOfTheDefendersLineThatIsGone()
    {
        var men = new[] { new BattleRegimentSpec("fr_poilu", 28) };
        var sim = new BattleSim(new BattleSetup("verdun", "Verdun", Alliance.Entente, Alliance.CentralPowers,
            men, new[] { new BattleRegimentSpec("de_infanterie", 28) }, null, DefenderFortLevel: 1, BattleSeed: 5));
        Assert.Equal(0f, sim.BuildOutcome().DefenderWorksDamage);

        var line = sim.Trenches.Where(t => t.Side == Alliance.CentralPowers).ToList();
        sim.DestroyTrench(line[0].Id);
        Assert.Equal(1f / line.Count, sim.BuildOutcome().DefenderWorksDamage, precision: 3);

        sim.DestroyTrench(sim.Trenches.First(t => t.Side == Alliance.Entente).Id); // the attacker's own trench does not count
        Assert.Equal(1f / line.Count, sim.BuildOutcome().DefenderWorksDamage, precision: 3);
    }
}
