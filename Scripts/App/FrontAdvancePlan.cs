using OverTheVeil.Battle;
using OverTheVeil.Battle.Playtest;
using OverTheVeil.Campaign;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>Plays the Entente's campaign turns for the trailer under normal rules: real costs, movement, enemy turns and tactical battles. Pure C#.</summary>
public sealed class FrontAdvancePlan(GameState state, CampaignSim campaign)
{
    public static readonly string[] OpeningRecruits = { "fr_templars", "fr_poilu", "fr_chasseurs", "fr_poilu" };
    private static readonly string[] FrenchRecruits = { "fr_templars", "fr_cuirassiers", "fr_poilu" };
    private static readonly string[] BritishRecruits = { "gb_markiv", "gb_mistwalkers", "gb_tommy" };
    private const int MinRegimentsToAttack = 6;
    private const int MaxRegiments = 8;

    public List<string> BattleLog { get; } = new();

    public const int FirstSector = 0, SecondSector = 1;

    /// <summary>The filmed plan: storm the west sector behind smoke and shellfire, then roll up the centre.</summary>
    public static SectorAssaultPlan OpeningAssault() => new(Alliance.Entente, FirstSector, SecondSector, 8f, concentrate: true);

    public static SectorPoint PointOf(string cityId)
    {
        var c = EuropeMapData.GetCity(cityId);
        return new SectorPoint(c.X, c.Z);
    }

    /// <summary>Ends the turn, then each army refits and, if strong enough, attacks the nearest enemy city.</summary>
    public void PlayTurn()
    {
        campaign.EndTurn();
        ResolveClash();
        foreach (var id in campaign.Armies.Where(a => a.Owner == Alliance.Entente).Select(a => a.Id).ToList())
        {
            if (campaign.IsCampaignOver || campaign.ArmyById(id) is not { } army) continue;
            for (int i = 0; i < 4; i++) campaign.TryReinforceArmy(id);
            var wish = FactionInfo.UnitNationOf(army.Faction) == Nation.France ? FrenchRecruits : BritishRecruits;
            for (int i = 0; i < 12 && army.Regiments.Count < MaxRegiments; i++) campaign.TryRecruit(id, wish[i % wish.Length]);
            if (army.Regiments.Count < MinRegimentsToAttack) continue;

            var target = EuropeMapData.Cities
                .Where(c => campaign.Provinces.GetCity(c.Id).OwnerAlliance == Alliance.CentralPowers)
                .OrderBy(c => army.WorldPos.DistanceTo(new SectorPoint(c.X, c.Z)))
                .FirstOrDefault();
            if (target is null) return;
            campaign.TryMoveFreeRoam(id, PointOf(target.Id));
            ResolveClash();
        }
    }

    private void ResolveClash()
    {
        if (campaign.PendingClash is null) return;
        var setup = campaign.CreateBattleSetup();
        var sim = new BattleSim(setup);
        if (setup.AttackerAlliance == Alliance.Entente)
        {
            sim.AiOverride = OpeningAssault().AgainstDoctrine();
        }
        else
        {
            var attacker = new PlaytestCommander(Alliance.CentralPowers, PlaytestStrategy.Doctrine);
            var defender = new PlaytestCommander(Alliance.Entente, PlaytestStrategy.HoldTheLine);
            sim.AiOverride = (s, dt) => { attacker.Update(s, dt); defender.Update(s, dt); };
        }
        while (!sim.IsFinished) sim.Step(0.05f);
        campaign.ApplyBattleOutcome(sim.BuildOutcome());
        BattleLog.Add($"turn {state.Turn} {setup.SectorName}: {sim.Winner} ({sim.WinReason})");
    }
}
