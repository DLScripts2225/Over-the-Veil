using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>Phase 2 campaign screen: 3D war-room map + HUD, recruitment, and pre-battle modal.</summary>
public partial class CampaignScreen : Node3D
{
    private CampaignSim _sim = null!;
    private CampaignView _view = null!;
    private string? _selectedArmyId;

    private Label _resourceLabel = null!;
    private Label _logLabel = null!;
    private PanelContainer _armyPanel = null!;
    private VBoxContainer _armyBox = null!;
    private PanelContainer _battleModal = null!;
    private Label _battleTitle = null!;
    private Label _battleInfo = null!;

    public override void _Ready()
    {
        _sim = GameStateNode.Instance.EnsureCampaign();
        _selectedArmyId = _sim.Armies.FirstOrDefault(a => a.Owner == GameStateNode.Instance.State.PlayerAlliance)?.Id;

        _view = new CampaignView();
        _view.SectorClicked += OnSectorClicked;
        AddChild(_view);

        BuildHud();
        RefreshAll();
    }

    private void BuildHud()
    {
        var hud = new CanvasLayer();
        AddChild(hud);

        // Top bar
        var topPanel = new PanelContainer { CustomMinimumSize = new Vector2(0, 56) };
        topPanel.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        hud.AddChild(topPanel);

        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 18);
        topPanel.AddChild(topRow);

        _resourceLabel = UiKit.MakeLabel("", 20, UiKit.Parchment, HorizontalAlignment.Left);
        _resourceLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        topRow.AddChild(_resourceLabel);

        topRow.AddChild(UiKit.MakeButton("End Turn", OnEndTurn, 160));
        topRow.AddChild(UiKit.MakeButton("Menu", () =>
        {
            GameStateNode.Instance.State.EndCampaign();
            SceneRouter.GoToMainMenu(this);
        }, 120));

        // Bottom log bar
        var botPanel = new PanelContainer { CustomMinimumSize = new Vector2(0, 40) };
        botPanel.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        hud.AddChild(botPanel);
        _logLabel = UiKit.MakeLabel("", 17, UiKit.Veil.Lightened(0.3f), HorizontalAlignment.Center);
        botPanel.AddChild(_logLabel);

        // Left army & recruit panel
        _armyPanel = new PanelContainer { Position = new Vector2(16, 72), CustomMinimumSize = new Vector2(310, 0) };
        hud.AddChild(_armyPanel);
        _armyBox = new VBoxContainer();
        _armyBox.AddThemeConstantOverride("separation", 6);
        _armyPanel.AddChild(_armyBox);

        // Pre-battle modal
        _battleModal = new PanelContainer { Visible = false, CustomMinimumSize = new Vector2(520, 260) };
        _battleModal.SetAnchorsPreset(Control.LayoutPreset.Center);
        _battleModal.OffsetLeft = -260;
        _battleModal.OffsetRight = 260;
        _battleModal.OffsetTop = -130;
        _battleModal.OffsetBottom = 130;
        hud.AddChild(_battleModal);

        var modalBox = new VBoxContainer();
        modalBox.AddThemeConstantOverride("separation", 14);
        _battleModal.AddChild(modalBox);

        _battleTitle = UiKit.MakeLabel("Battle Imminent", 28, UiKit.Parchment);
        _battleInfo = UiKit.MakeLabel("", 18, UiKit.Parchment.Darkened(0.1f));
        modalBox.AddChild(_battleTitle);
        modalBox.AddChild(_battleInfo);

        var btnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        btnRow.AddThemeConstantOverride("separation", 16);
        btnRow.AddChild(UiKit.MakeButton("Auto-Resolve", OnAutoResolve, 210));
        btnRow.AddChild(UiKit.MakeButton("Command Trench Battle", OnCommandBattle, 250));
        modalBox.AddChild(btnRow);
    }

    private void OnSectorClicked(string sectorId)
    {
        if (_sim.PendingClash is not null) return;
        var player = GameStateNode.Instance.State.PlayerAlliance;
        var clickedArmy = _sim.ArmyAtSector(sectorId);

        if (clickedArmy is not null && clickedArmy.Owner == player)
        {
            _selectedArmyId = clickedArmy.Id;
            RefreshAll();
            return;
        }

        if (_selectedArmyId is not null)
        {
            _sim.TryMoveArmy(_selectedArmyId, sectorId);
            RefreshAll();
        }
    }

    private void OnEndTurn()
    {
        _sim.EndTurn();
        RefreshAll();
    }

    private void OnAutoResolve()
    {
        _sim.ResolvePendingAuto();
        RefreshAll();
    }

    private void OnCommandBattle()
    {
        GameStateNode.Instance.State.PendingBattle = _sim.CreateBattleSetup();
        SceneRouter.GoToBattle(this);
    }

    private void RefreshAll()
    {
        var state = GameStateNode.Instance.State;
        var a = state.PlayerAlliance;
        _resourceLabel.Text = $"  {NationInfo.DisplayName(a)}  |  Turn {state.Turn}  |  Requisition: {state.Requisition(a)}  |  Aether: {state.Aether(a)}";
        _logLabel.Text = _sim.LastLog;

        if (_selectedArmyId is not null && _sim.ArmyById(_selectedArmyId) is null)
            _selectedArmyId = _sim.Armies.FirstOrDefault(x => x.Owner == a)?.Id;

        _view.Refresh(_sim, _selectedArmyId);
        RefreshArmyPanel();
        RefreshBattleModal();
    }

    private void RefreshArmyPanel()
    {
        foreach (Node c in _armyBox.GetChildren()) c.QueueFree();
        var army = _selectedArmyId is not null ? _sim.ArmyById(_selectedArmyId) : null;
        _armyPanel.Visible = army is not null;
        if (army is null) return;

        _armyBox.AddChild(UiKit.MakeLabel($"{army.Name} (MP {army.MovementPoints})", 20, UiKit.Parchment, HorizontalAlignment.Left));
        foreach (var r in army.Regiments)
            _armyBox.AddChild(UiKit.MakeLabel($"  • {r.Definition.Name}  [{r.CurrentModels}/{r.Definition.ModelCount}]", 15, UiKit.Parchment.Darkened(0.1f), HorizontalAlignment.Left));

        _armyBox.AddChild(UiKit.MakeLabel("Recruit into Army:", 17, UiKit.Veil.Lightened(0.3f), HorizontalAlignment.Left));
        foreach (var u in UnitRoster.ForNation(army.PrimaryNation).Take(5))
        {
            string cost = u.AetherCost > 0 ? $"{u.ReqCost}R+{u.AetherCost}Ae" : $"{u.ReqCost}R";
            var btn = UiKit.MakeButton($"+ {u.Name} ({cost})", () =>
            {
                _sim.TryRecruit(army.Id, u.Id);
                RefreshAll();
            }, 280);
            btn.CustomMinimumSize = new Vector2(280, 32);
            btn.AddThemeFontSizeOverride("font_size", 14);
            _armyBox.AddChild(btn);
        }
    }

    private void RefreshBattleModal()
    {
        var clash = _sim.PendingClash;
        _battleModal.Visible = clash is not null;
        if (clash is null) return;

        var atk = _sim.ArmyById(clash.AttackerArmyId)!;
        var def = _sim.ArmyById(clash.DefenderArmyId)!;
        _battleTitle.Text = $"Battle for {_sim.Sectors.Get(clash.SectorId).Name}";
        _battleInfo.Text = $"{atk.Name} ({atk.Regiments.Count} reg, {atk.TotalModels} models)\nvs\n{def.Name} ({def.Regiments.Count} reg, {def.TotalModels} models)";
    }
}
