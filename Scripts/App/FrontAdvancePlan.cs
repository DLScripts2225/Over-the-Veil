using OverTheVeil.Battle;
using OverTheVeil.Battle.Playtest;
using OverTheVeil.Campaign;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>
/// Plays the Entente's campaign turns for the trailer under normal rules: real costs, movement, enemy turns and tactical battles.
/// It builds up both armies, keeps them close so they attack together, and only fights battles it should win. Pure C#.
/// </summary>
public sealed class FrontAdvancePlan(GameState state, CampaignSim campaign)
{
    public static readonly string[] OpeningRecruits = { "fr_templars", "fr_poilu", "fr_chasseurs", "fr_poilu" };
    private static readonly string[] FrenchRecruits = { "fr_templars", "fr_cuirassiers", "fr_poilu" };
    private static readonly string[] BritishRecruits = { "gb_markiv", "gb_mistwalkers", "gb_tommy" };
    private const int MaxPrepareTurns = 12, OpeningChance = 70, MinChance = 65;
    private const int RaiseReserve = 500;
    private const float SupportGap = 5f;

    public List<string> BattleLog { get; } = new();

    public const int FirstSector = 0, SecondSector = 1;

    /// <summary>The filmed plan: storm the west sector behind smoke and shellfire, then roll up the centre.</summary>
    public static SectorAssaultPlan OpeningAssault() => new(Alliance.Entente, FirstSector, SecondSector, 8f, concentrate: true);

    public static SectorPoint PointOf(string cityId)
    {
        var c = EuropeMapData.GetCity(cityId);
        return new SectorPoint(c.X, c.Z);
    }

    /// <summary>The quiet turns before filming: the first army fills up where it stands while the others come up beside it.</summary>
    public void PrepareAttack(string armyId, string cityId)
    {
        for (int turn = 0; turn < MaxPrepareTurns; turn++)
        {
            if (campaign.ArmyById(armyId) is not { } army || Chance(army, cityId) >= OpeningChance) return;
            foreach (var other in Mine()) Refit(other);
            RaiseArmies();
            foreach (var other in Mine().Where(a => a != army)) CloseUp(other, army);
            campaign.EndTurn();
            ResolveClash();
        }
    }

    /// <summary>Ends the turn, refits, fights every battle worth fighting, then brings the other armies up beside the strongest.</summary>
    public void PlayTurn()
    {
        campaign.EndTurn();
        ResolveClash();
        foreach (var army in Mine()) Refit(army);
        RaiseArmies();
        while (!campaign.IsCampaignOver && BestAttack() is { } attack)
        {
            campaign.TryMoveFreeRoam(attack.Army.Id, PointOf(attack.CityId));
            ResolveClash();
        }
        if (campaign.IsCampaignOver || Mine().MaxBy(a => a.TotalModels) is not { } lead) return;
        Advance(lead);
        foreach (var army in Mine().Where(a => a != lead)) CloseUp(army, lead);
    }

    /// <summary>Spare money becomes new regiments at the capitals; those without an army close by form one of their own.</summary>
    private void RaiseArmies()
    {
        foreach (var city in campaign.Provinces.Cities.Where(c => c.OwnerAlliance == Alliance.Entente && c.Def.IsCapital && c.RecruitQueue.Count == 0))
            if (state.GetResources(Alliance.Entente).Treasury >= RaiseReserve)
                campaign.Provinces.TryQueueRecruit(city.Def.Id, FactionInfo.UnitNationOf(city.OwnerFaction) == Nation.France ? "fr_poilu" : "gb_tommy", state, Alliance.Entente);
    }

    /// <summary>Marches towards the nearest city worth attacking when none can be reached this turn.</summary>
    private void Advance(Army army)
    {
        if (!army.CanMove) return;
        var target = campaign.Provinces.Cities.Where(c => c.OwnerAlliance == Alliance.CentralPowers).Select(c => PointOf(c.Def.Id))
            .OrderBy(p => army.WorldPos.DistanceTo(p)).Take(12).Cast<SectorPoint?>()
            .FirstOrDefault(p => campaign.ForecastAttack(army, p!.Value) is { ArrivesThisTurn: false } later && later.Odds.WinChancePercent >= MinChance);
        if (target is { } point) campaign.TryMoveFreeRoam(army.Id, point);
        ResolveClash();
    }

    private List<Army> Mine() => campaign.Armies.Where(a => a.Owner == Alliance.Entente && !a.IsGarrison && !a.IsDefeated).ToList();

    private void Refit(Army army)
    {
        campaign.TryReinforceArmy(army.Id);
        var wish = FactionInfo.UnitNationOf(army.Faction) == Nation.France ? FrenchRecruits : BritishRecruits;
        for (int i = 0; i < wish.Length; i++)
            if (campaign.TryRecruit(army.Id, wish[(army.Regiments.Count + i) % wish.Length])) return;
    }

    /// <summary>The chance of an attack this turn; 0 if the army cannot get there.</summary>
    private int Chance(Army army, string cityId) =>
        campaign.ForecastAttack(army, PointOf(cityId)) is { ArrivesThisTurn: true } attack ? attack.Odds.WinChancePercent : 0;

    private (Army Army, string CityId)? BestAttack()
    {
        (Army, string)? best = null;
        float bestScore = float.NegativeInfinity;
        foreach (var army in Mine().Where(a => a.CanMove))
            foreach (var city in campaign.Provinces.Cities.Where(c => c.OwnerAlliance == Alliance.CentralPowers)
                         .OrderBy(c => army.WorldPos.DistanceTo(PointOf(c.Def.Id))).Take(6))
            {
                int chance = Chance(army, city.Def.Id);
                float score = chance + city.VictoryPoints * 2f;
                if (chance >= MinChance && score > bestScore) (best, bestScore) = ((army, city.Def.Id), score);
            }
        return best;
    }

    /// <summary>Marches to the own city nearest the lead army that nobody holds yet, to be at hand for its next attack.</summary>
    private void CloseUp(Army army, Army lead)
    {
        if (!army.CanMove || army.WorldPos.DistanceTo(lead.WorldPos) <= SupportGap) return;
        var place = campaign.Provinces.Cities.Where(c => c.OwnerAlliance == army.Owner)
            .Select(c => PointOf(c.Def.Id))
            .Where(p => campaign.Armies.All(a => a == army || a.WorldPos.DistanceTo(p) > CampaignSim.CitySnapRadius))
            .OrderBy(p => p.DistanceTo(lead.WorldPos)).Cast<SectorPoint?>().FirstOrDefault();
        if (place is not { } point || army.WorldPos.DistanceTo(point) <= CampaignSim.CitySnapRadius
            || campaign.ForecastAttack(army, point) is not null) return; // an enemy stands in the way
        campaign.TryMoveFreeRoam(army.Id, point);
        ResolveClash();
    }

    private void ResolveClash()
    {
        if (campaign.PendingClash is null) return;
        int shown = campaign.EstimatePendingOdds().WinChancePercent;
        var setup = campaign.CreateBattleSetup();
        var sim = new BattleSim(setup);
        var entente = new PlaytestCommander(Alliance.Entente, PlaytestStrategy.Doctrine);
        var central = new PlaytestCommander(Alliance.CentralPowers, PlaytestStrategy.Doctrine);
        sim.AiOverride = (s, dt) => { entente.Update(s, dt); central.Update(s, dt); };
        while (!sim.IsFinished) sim.Step(0.05f);
        campaign.ApplyBattleOutcome(sim.BuildOutcome());
        BattleLog.Add($"turn {state.Turn} {setup.SectorName}: {setup.AttackerAlliance} attack at {shown}%, {sim.Winner} ({sim.WinReason})");
    }
}
