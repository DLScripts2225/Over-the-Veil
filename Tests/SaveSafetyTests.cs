using System.Text.RegularExpressions;
using OverTheVeil.Campaign;
using OverTheVeil.Core;
using Xunit;

namespace OverTheVeil.Tests;

/// <summary>A save made at any moment can be loaded and played on, and no save is lost by accident.</summary>
public sealed class SaveSafetyTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "otv_saves_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private static (GameState State, CampaignSim Sim) NewCampaign(Alliance player = Alliance.Entente)
    {
        var state = new GameState();
        state.StartNewCampaign(player);
        return (state, new CampaignSim(state));
    }

    private static (GameState State, CampaignSim Sim) Reload(GameState state, CampaignSim sim) => Load(CampaignPersistence.ToJson(state, sim));

    private static (GameState State, CampaignSim Sim) Load(string json)
    {
        var loaded = new GameState();
        return (loaded, CampaignPersistence.LoadFromJson(json, loaded));
    }

    private static SectorPoint At(string cityId) => new(EuropeMapData.GetCity(cityId).X, EuropeMapData.GetCity(cityId).Z);

    private static void Besiege(CampaignSim sim, string armyId, string cityId)
    {
        Assert.Equal(MoveOutcome.BattlePending, sim.CompleteFreeRoamMove(sim.ArmyById(armyId)!, At(cityId), cityId));
        Assert.True(sim.ArmyById(sim.PendingClash!.DefenderArmyId)!.IsGarrison);
    }

    [Theory]
    [InlineData(Alliance.Entente, "ent_1", "essen")]
    [InlineData(Alliance.Entente, "cp_1", "paris")] // the enemy's assault on the player's garrison
    public void WaitingAssaultOnAGarrison_CanBeFoughtAfterLoading(Alliance player, string attacker, string cityId)
    {
        var (state, sim) = NewCampaign(player);
        sim.Provinces.GetCity(cityId).GarrisonHealthRatio = 0.6f;
        Besiege(sim, attacker, cityId);
        var garrison = sim.ArmyById(sim.PendingClash!.DefenderArmyId)!;

        var (_, loaded) = Reload(state, sim);
        var back = loaded.ArmyById(loaded.PendingClash!.DefenderArmyId)!;
        Assert.Equal(garrison.Regiments.Select(r => (r.UnitId, r.CurrentModels)), back.Regiments.Select(r => (r.UnitId, r.CurrentModels)));
        Assert.Equal(sim.EstimatePendingOdds(), loaded.EstimatePendingOdds());
        Assert.NotEmpty(loaded.CreateBattleSetup().DefenderRegiments);
        loaded.ResolvePendingAuto();
        Assert.Null(loaded.PendingClash);
        Assert.DoesNotContain(loaded.Armies, a => a.IsGarrison);
    }

    [Fact]
    public void WaitingBattleWithoutADefender_IsCalledOffAndTheAttackerGoesBack()
    {
        var (state, sim) = NewCampaign();
        var origin = sim.ArmyById("ent_1")!.WorldPos;
        Besiege(sim, "ent_1", "essen");
        string json = CampaignPersistence.ToJson(state, sim).Replace("garrison_essen", "army_gone");

        var (_, loaded) = Load(json);
        Assert.Null(loaded.PendingClash);
        Assert.Equal(origin, loaded.ArmyById("ent_1")!.WorldPos);
        loaded.EndTurn();
    }

    [Fact]
    public void OnceATurnLimits_SurviveLoading_AndEndWithTheTurn()
    {
        var (state, sim) = NewCampaign();
        state.AddBundle(Alliance.Entente, new ResourceBundle(5000, 5000, 5000, 5000, 5000, 5000));
        var army = sim.ArmyById("ent_1")!;
        army.Regiments[0].CurrentModels = 5;
        Assert.True(sim.TryReinforceRegiment("ent_1", 0));
        Assert.True(sim.TryRecruit("ent_1", "fr_poilu"));

        var (loadedState, loaded) = Reload(state, sim);
        Assert.False(loaded.TryRecruit("ent_1", "fr_poilu"));
        Assert.False(loaded.TryReinforceRegiment("ent_1", 0));

        loaded.EndTurn();
        var (_, next) = Reload(loadedState, loaded);
        Assert.False(next.HasRecruitedThisTurn(next.ArmyById("ent_1")!));
    }

    [Fact]
    public void SavesFromBeforeTheNewFields_StillLoad()
    {
        var (state, sim) = NewCampaign();
        Assert.True(sim.TryRecruit("ent_1", "fr_poilu"));
        string old = Regex.Replace(CampaignPersistence.ToJson(state, sim), ",\\s*\"(Reinforced|Recruited)\": (true|false)", "");
        Assert.DoesNotContain("Recruited\"", old);

        var (_, loaded) = Load(old);
        Assert.Equal(sim.Armies.Count, loaded.Armies.Count);
        Assert.False(loaded.HasRecruitedThisTurn(loaded.ArmyById("ent_1")!));
    }

    [Fact]
    public void CapturedCity_LosesTheOrdersOfItsOldOwner()
    {
        var (state, sim) = NewCampaign();
        var essen = sim.Provinces.GetCity("essen");
        essen.RecruitQueue.Add(new RecruitQueueItem("de_sturm", 1));
        essen.BuildQueue.Add(new BuildQueueItem(BuildingType.Barracks, 2));
        Besiege(sim, "ent_1", "essen");

        // A save from before the fix can hold such a city after its capture.
        string captured = CampaignPersistence.ToJson(state, sim);
        var (_, old) = Load(Regex.Replace(captured, "(\"Id\": \"essen\",\\s*\"OwnerFaction\": )\\d+", $"${{1}}{(int)CampaignFaction.France}"));
        Assert.Equal(CampaignFaction.France, old.Provinces.GetCity("essen").OwnerFaction);
        Assert.Empty(old.Provinces.GetCity("essen").RecruitQueue);

        var garrison = sim.ArmyById(sim.PendingClash!.DefenderArmyId)!;
        sim.ApplyBattleOutcome(new BattleOutcome(true,
            sim.ArmyById("ent_1")!.Regiments.Select(r => r.CurrentModels).ToList(), garrison.Regiments.Select(_ => 0).ToList()));
        Assert.Equal(Alliance.Entente, essen.OwnerAlliance);
        Assert.Empty(essen.RecruitQueue);
        Assert.Empty(essen.BuildQueue);
        Assert.Contains("orders are lost", sim.LastLog);
    }

    [Fact]
    public void UnreadableSave_LeavesTheRunningCampaignAlone()
    {
        var (state, sim) = NewCampaign(Alliance.CentralPowers);
        string json = CampaignPersistence.ToJson(state, sim).Replace("fr_poilu", "no_such_unit");
        var running = new GameState();
        running.StartNewCampaign(Alliance.Entente);
        running.AdvanceTurn();
        Assert.ThrowsAny<Exception>(() => CampaignPersistence.LoadFromJson(json, running));
        Assert.Equal((2, Alliance.Entente), (running.Turn, running.PlayerAlliance));
    }

    [Fact]
    public void Slots_KeepTheirOwnSaves_AndTellWhatIsInThem()
    {
        var slots = new SaveSlots(_folder);
        Assert.Empty(slots.All());
        Assert.Null(slots.Newest());

        var (state, sim) = NewCampaign(Alliance.CentralPowers);
        slots.Save(SaveSlot.One, state, sim);
        state.AdvanceTurn();
        slots.Save(SaveSlot.Auto, state, sim);
        slots.Save(SaveSlot.Auto, state, sim); // over an existing one
        File.SetLastWriteTime(slots.PathOf(SaveSlot.One), DateTime.Now.AddHours(-1));

        Assert.Equal((SaveSlot.Auto, 2), (slots.Newest()!.Slot, slots.Newest()!.Turn));
        Assert.Equal((1, Alliance.CentralPowers), (slots.Read(SaveSlot.One)!.Turn, slots.Read(SaveSlot.One)!.Side));
        Assert.Null(slots.Read(SaveSlot.Two));
        Assert.Empty(Directory.GetFiles(_folder, "*.tmp"));

        slots.SetAutosaveAside();
        Assert.Null(slots.Read(SaveSlot.Auto));
        Assert.Equal(2, slots.Read(SaveSlot.Previous)!.Turn);
    }

    [Fact]
    public void DamagedFile_IsListedAsUnreadable_AndNeverTheNewest()
    {
        var slots = new SaveSlots(_folder);
        var (state, sim) = NewCampaign();
        slots.Save(SaveSlot.One, state, sim);
        string whole = File.ReadAllText(slots.PathOf(SaveSlot.One));
        File.WriteAllText(slots.PathOf(SaveSlot.Auto), whole[..(whole.Length / 2)]);
        File.WriteAllText(slots.PathOf(SaveSlot.Two), "");
        Assert.False(slots.Read(SaveSlot.Auto)!.IsReadable);
        Assert.False(slots.Read(SaveSlot.Two)!.IsReadable);
        Assert.Equal(SaveSlot.One, slots.Newest()!.Slot);
    }
}
