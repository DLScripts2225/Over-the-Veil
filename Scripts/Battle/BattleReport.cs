using OverTheVeil.Campaign;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

public sealed record RegimentLoss(UnitDefinition Unit, int Brought, int Left)
{
    public int Lost => Math.Max(0, Brought - Left);
}

public sealed record SideReport(Alliance Alliance, string Name, bool Attacked, IReadOnlyList<RegimentLoss> Regiments, int Shells)
{
    public int Brought => Regiments.Sum(r => r.Brought);
    public int Lost => Regiments.Sum(r => r.Lost);
}

/// <summary>A finished battle in the player's words: who won, why, what it cost and what it brought.</summary>
/// <param name="Prize">What became of the city, or empty for a battle outside a campaign.</param>
public sealed record BattleReport(bool Won, string Place, string Reason, SideReport Ours, SideReport Theirs, string Prize)
{
    public const string Withdrawal = "Tactical Withdrawal";

    public static BattleReport From(BattleSetup setup, BattleOutcome outcome, Alliance player)
    {
        bool attacking = setup.AttackerAlliance == player, won = attacking == outcome.AttackerWon;
        var attacker = new SideReport(setup.AttackerAlliance, Named(setup.AttackerName, setup.AttackerAlliance), true,
            Losses(setup.AttackerRegiments, setup.AttackerReserves, outcome.AttackerSurvivingModels), outcome.AttackerMunitionsRemaining);
        var defender = new SideReport(setup.DefenderAlliance, Named(setup.DefenderName, setup.DefenderAlliance), false,
            Losses(setup.DefenderRegiments, setup.DefenderReserves, outcome.DefenderSurvivingModels), outcome.DefenderMunitionsRemaining);
        return new(won, setup.SectorName, ReasonFor(outcome.WinReason, won), attacking ? attacker : defender, attacking ? defender : attacker,
            setup.OnCompleted is null ? "" : PrizeOf(setup, outcome, player));
    }

    private static string Named(string name, Alliance side) => name.Length > 0 ? name : NationInfo.DisplayName(side);

    private static List<RegimentLoss> Losses(IReadOnlyList<BattleRegimentSpec> line, IReadOnlyList<BattleRegimentSpec>? reserves, IReadOnlyList<int> left) =>
        line.Concat(reserves ?? []).Select((r, i) => new RegimentLoss(UnitRoster.Get(r.UnitId), r.ModelCount, i < left.Count ? left[i] : 0)).ToList();

    private static string ReasonFor(string reason, bool won) => (reason, won) switch
    {
        ("Command Trench Captured", true) => "Your men stormed the enemy's command trench.",
        ("Command Trench Captured", false) => "The enemy stormed your command trench.",
        ("Trench Sectors Captured", true) => "Your men took two front sectors, and the enemy's line gave way.",
        ("Trench Sectors Captured", false) => "The enemy took two front sectors, and your line gave way.",
        ("Defenders Broken", true) => "No enemy squad was left to hold the line.",
        ("Defenders Broken", false) => "None of your squads was left to hold the line.",
        ("Assault Momentum Exhausted", true) => "The enemy's attack ran out of momentum.",
        ("Assault Momentum Exhausted", false) => "Your attack ran out of momentum.",
        ("Attackers Broken", true) => "The attacking enemy squads were killed or fled.",
        ("Attackers Broken", false) => "Your attacking squads were killed or fled.",
        ("Time Expired — Line Held", true) => "Time ran out, and your line held.",
        ("Time Expired — Line Held", false) => "Time ran out before your men broke the enemy's line.",
        (Withdrawal, false) => "You ordered the retreat.",
        _ => $"{reason}.",
    };

    private static string PrizeOf(BattleSetup setup, BattleOutcome outcome, Alliance player)
    {
        if (!setup.IsCityAssault) return "This was a battle in the field. No city changes hands.";
        bool weAttacked = setup.AttackerAlliance == player;
        string city = setup.SectorName;
        // An attacker without a man left cannot march in.
        if (!outcome.AttackerWon || outcome.AttackerSurvivingModels.Sum() == 0) return weAttacked ? $"{city} stays in enemy hands." : $"{city} remains yours.";

        var def = EuropeMapData.GetCity(setup.SectorId);
        int points = CityState.PointsFor(def.Tier);
        string worth = points == 1 ? "1 victory point" : $"{points} victory points";
        bool backHome = FactionInfo.AllianceOf(def.DefaultFaction) == setup.AttackerAlliance;
        return (weAttacked, backHome) switch
        {
            (true, false) => $"{city} is yours: you gain {worth}.",
            (true, true) => $"{city} is yours again: the enemy loses {worth}.",
            (false, false) => $"{city} has fallen: the enemy gains {worth}.",
            (false, true) => $"{city} is lost again: you lose {worth}.",
        };
    }
}
