using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>How the war ended, and what it took.</summary>
public partial class CampaignEndModal : PanelContainer
{
    private readonly Label _title = UiKit.MakeLabel("", 30, UiKit.Parchment);
    private readonly Label _summary = UiKit.MakeLabel("", 18, UiKit.Parchment.Darkened(0.1f));

    public override void _Ready()
    {
        Visible = false;
        CustomMinimumSize = new Vector2(540, 310);
        UiKit.StylePanel(this, WarRoomTheme.FrameKind.Brass, padH: 20, padV: 16);
        SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        (GrowHorizontal, GrowVertical) = (GrowDirection.Both, GrowDirection.Both);
        var box = UiParts.Column(14, _title, _summary, UiKit.MakeButton("Return to Main Menu", () =>
        {
            GameStateNode.Instance.State.EndCampaign();
            SceneRouter.GoToMainMenu(this);
        }, 280));
        box.Alignment = BoxContainer.AlignmentMode.Center;
        AddChild(box);
    }

    public void Refresh(CampaignSim sim)
    {
        Visible = sim.IsCampaignOver;
        if (!Visible) return;

        var player = sim.PlayerAlliance;
        int turn = GameStateNode.Instance.State.Turn;
        var forces = sim.Armies.Where(a => a.Owner == player).ToList();
        _title.Text = sim.Winner == player ? "CAMPAIGN VICTORY" : "CAMPAIGN DEFEAT";
        _summary.Text =
            $"Alliance: {NationInfo.DisplayName(player)}\n" +
            $"Turns: {turn} ({WarCalendar.FromTurn(turn).Label})\n" +
            $"Cities held: {sim.Provinces.Cities.Count(c => c.OwnerAlliance == player)} of {sim.Provinces.Cities.Count}\n" +
            $"Victory Points captured: {sim.EnemyVictoryPointsCapturedBy(player)} of {CampaignSim.VictoryPointsRequired}\n" +
            $"Enemy capitals captured: {sim.EnemyCapitalsCapturedBy(player)} of {CampaignSim.EnemyCapitalsRequired}\n" +
            $"Enemy cities captured: {sim.EnemyStartingCitiesCapturedBy(player)} of {CampaignSim.EnemyCitiesRequiredToWin(player)}\n" +
            $"Battles won: {sim.BattlesWonByPlayer} of {sim.BattlesFought}\n" +
            $"Surviving forces: {forces.Sum(a => a.Regiments.Count)} regiments ({forces.Sum(a => a.TotalModels)} soldiers)";
    }
}
