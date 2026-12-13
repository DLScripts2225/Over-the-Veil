using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>Phase 1 placeholder: shows chosen alliance, resources and available roster. Replaced by the war-room map in Phase 2.</summary>
public partial class CampaignScreen : Control
{
    public override void _Ready()
    {
        var state = GameStateNode.Instance.State;
        if (!state.CampaignActive) state.StartNewCampaign(Alliance.Entente); // allow running this scene directly

        UiKit.AddBackground(this);

        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", 40);
        AddChild(margin);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        margin.AddChild(column);

        var a = state.PlayerAlliance;
        column.AddChild(UiKit.MakeLabel($"Campaign — {NationInfo.DisplayName(a)} ({UiKit.AllianceNations(a)})", 36, UiKit.Parchment, HorizontalAlignment.Left));
        column.AddChild(UiKit.MakeLabel($"Turn {state.Turn}    Requisition {state.Requisition(a)}    Aether {state.Aether(a)}", 22, UiKit.Veil, HorizontalAlignment.Left));
        column.AddChild(UiKit.MakeLabel("War-room map arrives in Phase 2. Available regiments:", 18, UiKit.Parchment, HorizontalAlignment.Left));

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(list);

        foreach (var nation in NationInfo.NationsOf(a))
        {
            list.AddChild(UiKit.MakeLabel(NationInfo.DisplayName(nation), 24, UiKit.ToColor(NationInfo.AccentColor(nation)), HorizontalAlignment.Left));
            foreach (var u in UnitRoster.ForNation(nation))
            {
                string kind = u.IsSupernatural ? "✦" : "•";
                string ranged = u.HasRanged ? $"{u.RangedDps}/{u.Range}m" : "—";
                string morale = u.IsUnbreakable ? "Unbreakable" : u.Morale.ToString();
                string cost = u.AetherCost > 0 ? $"{u.ReqCost} Req + {u.AetherCost} Ae" : $"{u.ReqCost} Req";
                list.AddChild(UiKit.MakeLabel(
                    $"  {kind} {u.Name,-24} {u.ModelCount}×{u.HpPerModel}hp  Arm {u.Armor}  Rng {ranged}  Mel {u.MeleeDps}  Mor {morale}  Spd {u.Speed}  {cost}",
                    16, UiKit.ToColor(NationInfo.PrimaryColor(nation)).Lightened(0.35f), HorizontalAlignment.Left));
            }
        }

        var back = UiKit.MakeButton("Back to Main Menu", () =>
        {
            state.EndCampaign();
            SceneRouter.GoToMainMenu(this);
        });
        back.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        column.AddChild(back);
    }
}
