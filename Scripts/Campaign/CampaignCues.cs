using OverTheVeil.Audio;
using OverTheVeil.Core;

namespace OverTheVeil.Campaign;

/// <summary>Watches the campaign and names the one cue that matters most since the last look. It only reads the campaign.</summary>
public sealed class CampaignCues
{
    private PendingClash? _clash;
    private TurnReport? _report;
    private HashSet<string> _cities;
    private int _fought, _won;
    private bool _over;

    public CampaignCues(CampaignSim sim)
    {
        _report = sim.Report;
        _cities = Held(sim);
        (_fought, _won) = (sim.BattlesFought, sim.BattlesWonByPlayer);
    }

    public string? Next(CampaignSim sim)
    {
        var held = Held(sim);
        bool lostCity = _cities.Except(held).Any(), tookCity = held.Except(_cities).Any();
        bool wonBattle = sim.BattlesWonByPlayer > _won, lostBattle = sim.BattlesFought - _fought > sim.BattlesWonByPlayer - _won;
        bool attacked = sim.PendingClash is { } clash && clash != _clash && sim.ArmyById(clash.AttackerArmyId)?.Owner != sim.PlayerAlliance;
        bool newTurn = sim.Report is not null && sim.Report != _report;
        bool badNews = newTurn && sim.Report!.News.Any(n => n.IsBad && n.Kind is TurnNewsKind.Hunger or TurnNewsKind.Unrest);
        bool justEnded = sim.IsCampaignOver && !_over;
        (_clash, _report, _cities, _over) = (sim.PendingClash, sim.Report, held, sim.IsCampaignOver);
        (_fought, _won) = (sim.BattlesFought, sim.BattlesWonByPlayer);

        return justEnded ? sim.Winner == sim.PlayerAlliance ? SoundIds.Victory : SoundIds.Defeat
            : attacked ? SoundIds.Warning
            : lostCity || lostBattle ? SoundIds.SectorLost
            : tookCity || wonBattle ? SoundIds.SectorTaken
            : badNews ? SoundIds.Warning
            : newTurn ? SoundIds.NewTurn
            : null;
    }

    private static HashSet<string> Held(CampaignSim sim) =>
        sim.Provinces.Cities.Where(c => c.OwnerAlliance == sim.PlayerAlliance).Select(c => c.Def.Id).ToHashSet();
}
