using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

// Puts the campaign screen's interface together: the top bar, the minimap, the panels and the menus over them.
public partial class CampaignScreen
{
    private void BuildHud()
    {
        var hud = new CanvasLayer();
        AddChild(hud);

        // Top bar: Faction Crest + Nation/Turn + 6 Icon Resource Pills (Aether in glass chrome) + Help / Menu / End Turn
        var topPanel = new PanelContainer { CustomMinimumSize = new Vector2(0, 54) };
        topPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        UiKit.StylePanel(topPanel, WarRoomTheme.FrameKind.Brass, padH: 10, padV: 6);
        hud.AddChild(topPanel);

        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 8);
        topPanel.AddChild(topRow);

        var crestTex = IconFactory.GetFactionCrest(GameStateNode.Instance.State.PlayerAlliance);
        if (crestTex is not null)
        {
            topRow.AddChild(new TextureRect
            {
                Texture = crestTex,
                CustomMinimumSize = new Vector2(30, 30),
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            });
        }

        _turnBadge = UiKit.MakeLabel("", 14, WarRoomTheme.BrassBright, HorizontalAlignment.Left);
        _turnBadge.CustomMinimumSize = new Vector2(142, 0);
        topRow.AddChild(_turnBadge);

        var (tPill, tVal) = UiKit.MakeResourcePill(UiIconId.Treasury, "Treasury: Construction, recruitment, and tiered army upkeep (+25% in hostile territory)");
        _treasuryVal = tVal; topRow.AddChild(tPill);
        var (fPill, fVal) = UiKit.MakeResourcePill(UiIconId.Food, "Food: Tiered army upkeep (+25% hostile; CP blockaded from Turn 8). Deficit causes 8% attrition.");
        _foodVal = fVal; topRow.AddChild(fPill);
        var (cPill, cVal) = UiKit.MakeResourcePill(UiIconId.CoalSteel, "Coal & Steel: Industry, heavy upkeep, and Munitions conversion (50 Coal -> 45 Mun)");
        _coalVal = cVal; topRow.AddChild(cPill);
        var (muPill, muVal) = UiKit.MakeResourcePill(UiIconId.Munitions, "Munitions: Resupplies armies in friendly territory for battle artillery");
        _munitionsVal = muVal; topRow.AddChild(muPill);
        var (mpPill, mpVal) = UiKit.MakeResourcePill(UiIconId.Manpower, "Manpower: Recruitment pool. Below 250 reduces industry to 75%.");
        _manpowerVal = mpVal; topRow.AddChild(mpPill);
        var (aePill, aeVal) = UiKit.MakeResourcePill(UiIconId.Aether, "Aether: Arcane energy for mythic upkeep, Sanctums, Edicts, and battle infusion", aether: true);
        _aetherVal = aeVal; topRow.AddChild(aePill);

        var spacer = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        topRow.AddChild(spacer);

        topRow.AddChild(UiKit.MakeIconButton(UiIconId.Help, "", () =>
        {
            _fieldManualModal.Open(0);
            SyncModalInputState();
        }, 38, 34, 13, false, "Open the field manual [F1]"));
        topRow.AddChild(UiKit.MakeIconButton(UiIconId.Menu, "Menu", () =>
        {
            _pauseMenuModal.Open();
            SyncModalInputState();
        }, 90, 34, 13, false, "Open Game Menu (Save / Load / Audio / Manual)"));
        _endTurnButton = UiKit.MakeIconButton(UiIconId.EndTurn, "End turn", OnEndTurn, 196, 34, 13, true);
        topRow.AddChild(_endTurnButton);

        // Top-right docked Strategic Minimap inside 9-slice brass bezel
        var minimapFrame = new PanelContainer();
        minimapFrame.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        minimapFrame.OffsetLeft = -246;
        minimapFrame.OffsetRight = -14;
        minimapFrame.OffsetTop = 62;
        minimapFrame.OffsetBottom = 220;
        UiKit.StylePanel(minimapFrame, WarRoomTheme.FrameKind.Brass, padH: 6, padV: 6);
        hud.AddChild(minimapFrame);

        _minimap = new CampaignMinimap(_sim, _view.CameraController, () => _selection.SelectedArmyId);
        minimapFrame.AddChild(_minimap);

        // Bottom log bar (explicit offsets so it anchors cleanly at bottom edge)
        var botPanel = new PanelContainer { CustomMinimumSize = new Vector2(0, 36) };
        botPanel.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        botPanel.OffsetTop = -38;
        botPanel.OffsetBottom = 0;
        UiKit.StylePanel(botPanel, WarRoomTheme.FrameKind.Iron, padH: 12, padV: 5);
        hud.AddChild(botPanel);
        _logLabel = UiKit.MakeLabel("", 14, UiKit.Parchment, HorizontalAlignment.Center);
        botPanel.AddChild(_logLabel);

        // Bottom Province & City Panel
        _provinceHud = new ProvincePanelHud();
        hud.AddChild(_provinceHud);

        _hoverCard = new UiKit.HoverTooltipCard { Name = "CampaignHoverTooltip" };
        hud.AddChild(_hoverCard);
        _provinceHud.SetHoverCard(_hoverCard);

        BuildTurnFlow(hud);

        _oddsCard = new AttackOddsCard();
        hud.AddChild(_oddsCard);

        _armyPanel = new ArmyPanelHud();
        _armyPanel.SetHoverCard(_hoverCard);
        _armyPanel.Changed += RefreshAll;
        _armyPanel.HaltPressed += HaltMarch;
        hud.AddChild(_armyPanel);

        _battleModal = new BattleWindow();
        _battleModal.CancelPressed += OnRetreatClash;
        _battleModal.AutoPressed += OnAutoResolve;
        _battleModal.FightPressed += OnCommandBattle;
        hud.AddChild(_battleModal);

        _endCampaignModal = new CampaignEndModal();
        hud.AddChild(_endCampaignModal);
        BuildMenus(hud);
    }

    private void BuildMenus(CanvasLayer hud)
    {
        // Quick-Start Guide, Pause Menu & Field Manual overlays (rendered above HUD)
        _fieldManualModal = new FieldManualModal { Name = "FieldManualModal" };
        _fieldManualModal.Closed += SyncModalInputState;
        hud.AddChild(_fieldManualModal);

        _pauseMenuModal = new PauseMenuModal { Name = "PauseMenuModal" };
        _pauseMenuModal.Resumed += SyncModalInputState;
        _pauseMenuModal.FieldManualRequested += () =>
        {
            _fieldManualModal.Open(0);
            SyncModalInputState();
        };
        _pauseMenuModal.SaveRequested += () =>
        {
            GameStateNode.Instance.SaveCurrentCampaign();
            _logLabel.Text = "Campaign saved.";
            _pauseMenuModal.Close();
            SyncModalInputState();
        };
        _pauseMenuModal.LoadRequested += () =>
        {
            if (GameStateNode.Instance.LoadSavedCampaign())
            {
                _sim = GameStateNode.Instance.Campaign!;
                _selection.ClearAll();
                _armyCtrl.ClearPreview();
                _pauseMenuModal.Close();
                RefreshAll();
                _logLabel.Text = "Campaign loaded.";
            }
            else
            {
                _logLabel.Text = "No saved campaign found.";
            }
        };
        _pauseMenuModal.MainMenuRequested += () =>
        {
            GameStateNode.Instance.State.EndCampaign();
            SceneRouter.GoToMainMenu(this);
        };
        hud.AddChild(_pauseMenuModal);

        _quickStartModal = new QuickStartModal { Name = "QuickStartModal" };
        _quickStartModal.StartCampaignPressed += SyncModalInputState;
        _quickStartModal.FullManualPressed += () =>
        {
            _fieldManualModal.Open(0);
            SyncModalInputState();
        };
        hud.AddChild(_quickStartModal);
    }
}
