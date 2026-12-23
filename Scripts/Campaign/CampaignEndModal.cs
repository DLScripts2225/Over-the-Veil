using Godot;
using OverTheVeil.App;
using OverTheVeil.Battle;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>How the war ended, why, and what it took.</summary>
public partial class CampaignEndModal : ModalCard
{
    private const float Width = 620f;

    protected override float BackdropDarkness => 0.5f;

    public void Refresh(CampaignSim sim)
    {
        if (Visible || !sim.IsCampaignOver) return;
        var player = sim.PlayerAlliance;
        int turn = GameStateNode.Instance.State.Turn;
        var forces = sim.Armies.Where(a => a.Owner == player).ToList();
        bool won = sim.Winner == player;

        Clear();
        var banner = BattleResultModal.Banner(won ? "THE WAR IS WON" : "THE WAR IS LOST", sim.EndingReason(), won);
        banner.CustomMinimumSize = new Vector2(Width, 0f);
        Box.AddChild(banner);
        Fact("Your alliance", NationInfo.DisplayName(player));
        Fact("The war lasted", $"{turn} turns, until {WarCalendar.FromTurn(turn).Label}");
        Fact("Victory points", $"{sim.EnemyVictoryPointsCapturedBy(player)} of {CampaignSim.VictoryPointsRequired}, the enemy {sim.EnemyVictoryPointsCapturedBy(NationInfo.Opponent(player))}");
        Fact("Capitals taken", $"{sim.EnemyCapitalsCapturedBy(player)} of {CampaignSim.EnemyCapitalsRequired}");
        Fact("Cities held", $"{sim.Provinces.Cities.Count(c => c.OwnerAlliance == player)} of {sim.Provinces.Cities.Count}");
        Fact("Battles won", $"{sim.BattlesWonByPlayer} of {sim.BattlesFought}");
        Fact("Still under arms", $"{forces.Sum(a => a.TotalModels)} men in {forces.Sum(a => a.Regiments.Count)} regiments");
        AddButton("Return to the main menu", () =>
        {
            GameStateNode.Instance.State.EndCampaign();
            SceneRouter.GoToMainMenu(this);
        }, accent: true);
        Appear();
    }

    private void Fact(string name, string value)
    {
        var row = UiParts.Row(12, UiParts.Wide(UiParts.Text(name, 17, UiParts.Quiet)), UiParts.Text(value, 17));
        row.CustomMinimumSize = new Vector2(Width, 0f);
        Box.AddChild(row);
    }
}
