namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

// The turn report, and who can still march. Both only tell the player what the rules have done.
public sealed partial class CampaignSim
{
    /// <summary>What the last end of turn brought, or null before the first one and after loading a save.</summary>
    public TurnReport? Report { get; private set; }

    public IEnumerable<Army> ArmiesOf(Alliance side) => Armies.Where(a => a.Owner == side && !a.IsGarrison);

    /// <summary>The armies that could still be given a march this turn.</summary>
    public IEnumerable<Army> ArmiesAbleToMarch(Alliance side) => ArmiesOf(side).Where(a => a.CanMove);

    /// <summary>The outcome of a battle as the player sees it. A battle the enemy brought also goes into the turn report.</summary>
    private string TellOutcome(PendingClash clash, Army attacker, Army defender, bool attackerWon, string detail)
    {
        var player = _state.PlayerAlliance;
        bool weAttacked = attacker.Owner == player, weWon = weAttacked == attackerWon;
        var city = EuropeMapData.GetCity(clash.SectorId);
        bool taken = clash.IsCityAssault && attackerWon && Provinces.GetCity(clash.SectorId).OwnerAlliance == attacker.Owner;
        var (ours, theirs) = weAttacked ? (attacker, defender) : (defender, attacker);
        string result = (weAttacked, weWon) switch
        {
            (true, true) when taken => $"{ours.Name} took {city.Name}.",
            (true, false) when clash.IsCityAssault => $"{city.Name} held out against {ours.Name}.",
            (false, true) when clash.IsCityAssault => $"{city.Name} held out against {theirs.Name}.",
            (false, false) when taken => $"{city.Name} fell to {theirs.Name}.",
            (_, true) => $"{ours.Name} beat {theirs.Name} near {city.Name}.",
            _ => $"{ours.Name} was beaten by {theirs.Name} near {city.Name}.",
        };
        string text = $"{result} {detail}".TrimEnd();
        if (!weAttacked && Report is { IsClosed: false } report)
        {
            report.RemoveBattle();
            report.Add(new TurnNews(TurnNewsKind.Battle, text, new SectorPoint(city.X, city.Z), !weWon));
        }
        return text;
    }
}
