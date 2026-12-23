using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

public sealed class CampaignAiTests
{
    private static CampaignSim NewCampaign(Alliance player = Alliance.Entente)
    {
        var state = new GameState();
        state.StartNewCampaign(player);
        return new CampaignSim(state);
    }

    private static SectorPoint At(string cityId)
    {
        var c = EuropeMapData.GetCity(cityId);
        return new SectorPoint(c.X, c.Z);
    }

    private static void Place(Army army, string cityId)
    {
        army.WorldPos = At(cityId);
        army.SectorId = cityId;
        army.GarrisonedCityId = cityId;
    }

    [Fact]
    public void ArmyLeavingOwnCity_AssaultsEnemyCity_NotItsOwn()
    {
        var sim = NewCampaign();
        var bef = sim.ArmyById("ent_2")!; // in London, within Zone of Control range of Dover
        var german = sim.ArmyById("cp_1")!;
        sim.Provinces.GetCity("dover").OwnerFaction = CampaignFaction.Germany;
        Place(german, "dover");

        // The AI turn reports the city nearest to where the army stopped, here its own London.
        Assert.Equal(MoveOutcome.BattlePending, sim.CompleteFreeRoamMove(bef, bef.WorldPos, "london", bef.WorldPos));
        Assert.Equal("dover", sim.PendingClash!.SectorId);
        Assert.True(sim.PendingClash.IsCityAssault);

        sim.ApplyBattleOutcome(new BattleOutcome(
            AttackerWon: true,
            AttackerSurvivingModels: bef.Regiments.Select(r => r.CurrentModels).ToList(),
            DefenderSurvivingModels: german.Regiments.Select(_ => 1).ToList()));

        Assert.Equal(Alliance.Entente, sim.Provinces.GetCity("dover").OwnerAlliance);
        Assert.Equal("dover", bef.SectorId);
    }

    [Fact]
    public void EnemyBesideAttackersOwnCity_IsFieldBattle()
    {
        var sim = NewCampaign();
        var bef = sim.ArmyById("ent_2")!;
        var german = sim.ArmyById("cp_1")!;
        Place(german, "london");

        Assert.Equal(MoveOutcome.BattlePending, sim.CompleteFreeRoamMove(bef, bef.WorldPos, "london", bef.WorldPos));
        Assert.False(sim.PendingClash!.IsCityAssault);
    }

    [Fact]
    public void OnlyNearestFieldArmy_AnswersCapitalThreat()
    {
        var sim = NewCampaign();
        var paris = EuropeMapData.GetCity("paris");
        Assert.True(CampaignAiOdds.IsNearestFieldArmy(sim.ArmyById("ent_1")!, sim.Armies, paris));
        Assert.False(CampaignAiOdds.IsNearestFieldArmy(sim.ArmyById("ent_2")!, sim.Armies, paris));
    }

    [Fact]
    public void WinChance_CountsFortifications_AndMatchesOddsCard()
    {
        var sim = NewCampaign();
        var french = sim.ArmyById("ent_1")!;
        var german = sim.ArmyById("cp_1")!;
        var metz = sim.Provinces.GetCity("metz");
        Assert.Equal(sim.EstimateCombatOdds(french, german, "metz").WinChancePercent, CampaignAiOdds.WinChance(french, german, metz));

        var essen = sim.Provinces.GetCity("essen");
        int open = CampaignAiOdds.WinChance(french, null, essen);
        essen.Buildings.RemoveAll(b => b.Type == BuildingType.Fortifications);
        essen.Buildings.Add(new BuildingInstance(BuildingType.Fortifications, 3));
        Assert.True(CampaignAiOdds.WinChance(french, null, essen) < open);
    }

    [Theory]
    [InlineData("fr_canon75")]
    [InlineData("de_minenwerfer")]
    [InlineData("ah_skoda")]
    public void GunRating_RisesFrom1916_WhileInfantryStaysTheSame(string gunId)
    {
        var gun = new Regiment(gunId);
        Assert.Equal(gun.Strength, gun.StrengthIn(1914));
        Assert.Equal(gun.Strength, gun.StrengthIn(1915));
        Assert.True(gun.StrengthIn(1916) > gun.StrengthIn(1915));
        Assert.True(gun.StrengthIn(1917) > gun.StrengthIn(1916));
        Assert.Equal(gun.StrengthIn(1917), gun.StrengthIn(1920));

        var infantry = new Regiment("fr_poilu");
        Assert.Equal(infantry.StrengthIn(1914), infantry.StrengthIn(1918));
    }

    [Fact]
    public void ThinnedRegiment_KeepsMoreRatingThanItsShareOfMen()
    {
        float full = new Regiment("gb_tommy").Strength;
        float half = new Regiment("gb_tommy", 14).Strength;
        float remnant = new Regiment("gb_tommy", 1).Strength;
        Assert.InRange(half / full, 0.65f, 0.85f);
        Assert.InRange(remnant / full, 0.001f, 0.3f);
        Assert.Equal(0f, new Regiment("gb_tommy", 0).Strength);
    }

    [Fact]
    public void FourRegimentsAtHalfStrength_RateLikeThreeFullOnes()
    {
        // Playtests: four half-strength line regiments win about half their battles against three full ones.
        var thinned = Enumerable.Range(0, 4).Select(_ => new Regiment("de_infanterie", 14));
        var full = Enumerable.Range(0, 3).Select(_ => new Regiment("de_infanterie"));
        float ratio = Army.CombinedStrength(thinned, 1914) / Army.CombinedStrength(full, 1914);
        Assert.InRange(ratio, 0.9f, 1.1f);
    }

    [Fact]
    public void ExtraGuns_CountLittle_AndTheStrongestCountsInFull()
    {
        var infantry = new Regiment("de_infanterie");
        var weak = new Regiment("de_minenwerfer");
        var strong = new Regiment("ah_skoda");
        float expected = infantry.StrengthIn(1918) + strong.StrengthIn(1918) + weak.StrengthIn(1918) * Army.ExtraGunShare;

        Assert.Equal(expected, Army.CombinedStrength(new[] { infantry, weak, strong }, 1918), 2);
        Assert.Equal(expected, Army.CombinedStrength(new[] { strong, infantry, weak }, 1918), 2); // order does not matter
        Assert.Equal(infantry.StrengthIn(1918) + weak.StrengthIn(1918), Army.CombinedStrength(new[] { infantry, weak }, 1918), 2);
    }

    [Fact]
    public void OddsCardAndAi_UseTheCampaignYear()
    {
        var state = new GameState();
        state.StartNewCampaign(Alliance.Entente);
        var sim = new CampaignSim(state);
        var french = sim.ArmyById("ent_1")!;
        var german = sim.ArmyById("cp_1")!;
        french.Regiments.Clear();
        // About even against one regiment and the garrison of Metz.
        french.Regiments.AddRange(Enumerable.Range(0, 5).Select(_ => new Regiment("fr_poilu")).Append(new Regiment("fr_canon75")));
        german.Regiments.Clear();
        german.Regiments.Add(new Regiment("de_infanterie"));
        var metz = sim.Provinces.GetCity("metz");

        int early = sim.EstimateCombatOdds(french, german, "metz").WinChancePercent;
        while (WarCalendar.FromTurn(state.Turn).WarYear < 1918) state.AdvanceTurn();
        int late = sim.EstimateCombatOdds(french, german, "metz").WinChancePercent;

        Assert.True(late > early, $"1914 {early}%, 1918 {late}%");
        Assert.Equal(late, CampaignAiOdds.WinChance(french, german, metz, 1918));
    }

    [Fact]
    public void AiRefusesHopelessBlocker()
    {
        var sim = NewCampaign();
        var french = sim.ArmyById("ent_1")!;
        var german = sim.ArmyById("cp_1")!;
        Assert.True(CampaignAiOdds.ShouldFightBlocker(french, german.WorldPos, new[] { french }, sim.Provinces));

        foreach (var r in french.Regiments) r.CurrentModels = 1;
        Assert.False(CampaignAiOdds.ShouldFightBlocker(french, german.WorldPos, sim.Armies, sim.Provinces));
    }

    [Fact]
    public void GarrisonSize_MatchesCityPanel()
    {
        var sim = NewCampaign();
        foreach (var city in sim.Provinces.Cities)
            Assert.Equal(city.EstimatedGarrisonRegiments, CampaignSim.BuildGarrisonArmy(city).Regiments.Count);
    }

    [Fact]
    public void DamagedRegiment_RebuildsOverThreeTurns()
    {
        var sim = NewCampaign();
        var bef = sim.ArmyById("ent_2")!;
        var reg = bef.Regiments[0];
        int full = reg.Definition.ModelCount;
        reg.CurrentModels = 1;
        for (int turn = 1; turn <= 3; turn++)
        {
            Assert.True(sim.TryReinforceRegiment("ent_2", 0));
            Assert.False(sim.TryReinforceRegiment("ent_2", 0));
            Assert.Equal(turn == 3, reg.CurrentModels == full);
            sim.EndTurn();
            int before = reg.CurrentModels;
            if (sim.PendingClash is not null) sim.ResolvePendingAuto();
            reg.CurrentModels = before; // ignore losses if the AI attacked London
        }
    }
}
