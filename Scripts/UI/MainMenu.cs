using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;

namespace OverTheVeil.UI;

public partial class MainMenu : Control
{
    public override void _Ready()
    {
        Audio.AudioManager.PlayAmbient(Audio.SoundIds.AmbientWarRoom);
        UiKit.AddBackground(this);

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 14);
        center.AddChild(column);

        column.AddChild(UiKit.MakeLabel("OVER THE VEIL", 64, UiKit.Parchment));
        column.AddChild(UiKit.MakeLabel("The Western Front, 1916 — where the trenches bleed Aether", 20, UiKit.Veil));
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 30) });
        column.AddChild(UiKit.MakeLabel("Choose your alliance", 24, UiKit.Parchment));

        if (GameStateNode.Instance.HasSaveFile())
        {
            column.AddChild(UiKit.MakeButton("Continue Saved Campaign", () =>
            {
                if (GameStateNode.Instance.LoadSavedCampaign())
                    SceneRouter.GoToCampaign(this);
            }, 480));
        }

        foreach (Alliance alliance in Enum.GetValues<Alliance>())
        {
            var a = alliance;
            var button = UiKit.MakeButton(
                $"{NationInfo.DisplayName(a)}  —  {UiKit.AllianceNations(a)}",
                () => StartCampaign(a), 480);
            button.Name = $"Start{a}";
            column.AddChild(button);
        }

        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 20) });
        column.AddChild(UiKit.MakeButton("Quit", () => GetTree().Quit(), 480));
    }

    private void StartCampaign(Alliance alliance)
    {
        GameStateNode.Instance.ResetCampaign();
        GameStateNode.Instance.State.StartNewCampaign(alliance);
        SceneRouter.GoToCampaign(this);
    }
}
