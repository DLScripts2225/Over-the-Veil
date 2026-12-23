using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>
/// The selected army: its size and strength, what it has left to march and fire with, a card for every regiment, and its
/// orders. New regiments are offered in a second panel, which one button opens.
/// </summary>
public partial class ArmyPanelHud : Control
{
    private const float Inner = 272f, OrderWidth = 133f;

    private readonly PanelContainer _panel = new(), _recruitPanel = new() { Visible = false };
    private readonly VBoxContainer _box = UiParts.Column(6), _recruitBox = UiParts.Column(5);
    private UiKit.HoverTooltipCard _tips = null!;
    private bool _recruiting;
    private string? _shownArmy;

    /// <summary>The panel or an order in it changed the campaign.</summary>
    public event Action? Changed;
    public event Action? HaltPressed;

    public void SetHoverCard(UiKit.HoverTooltipCard card) => _tips = card;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.TopLeft);
        Position = new Vector2(16f, ArmyStrip.Top + ArmyStrip.ChipHeight + 6f);
        var row = UiParts.Row(6, _panel, _recruitPanel);
        AddChild(row);
        foreach (var (panel, box) in new[] { (_panel, _box), (_recruitPanel, _recruitBox) })
        {
            UiKit.StylePanel(panel, WarRoomTheme.FrameKind.Brass, 11, 9);
            panel.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            box.CustomMinimumSize = new Vector2(Inner, 0f);
            panel.AddChild(box);
        }
    }

    public void Show(Army? army, CampaignSim sim, bool isMarching)
    {
        foreach (var box in new[] { _box, _recruitBox })
            foreach (Node c in box.GetChildren())
            {
                box.RemoveChild(c);
                c.QueueFree();
            }
        if (army?.Id != _shownArmy) _recruiting = false;
        _shownArmy = army?.Id;
        Visible = army is not null;
        if (army is null) return;

        AddSummary(army, sim.WarYear);
        foreach (var regiment in army.Regiments) _box.AddChild(RegimentCard(regiment));
        AddOrders(army, sim, isMarching);
        _recruitPanel.Visible = _recruiting;
        if (_recruiting) AddRecruits(army, sim);
    }

    private void AddSummary(Army army, int warYear)
    {
        _box.AddChild(UiParts.Text(army.Name, 18, UiKit.Parchment, bold: true));
        _box.AddChild(UiParts.Text($"{ArmySizes.Name(ArmySizes.Of(army))} of {(army.Regiments.Count == 1 ? "1 regiment" : $"{army.Regiments.Count} regiments")}, strength {ArmySizes.StrengthShown(army, warYear)}", 14, WarRoomTheme.BrassBright));

        float march = army.FreeMp / Math.Max(1f, army.MaxFreeMp);
        string marchText = army.IsEntrenched ? "Dug in" : !army.CanMove ? "Spent until next turn" : march > 0.995f ? "Ready to march" : $"{march * 100f:0}% of its march left";
        var marchRow = Tipped(UiParts.Row(7, UiParts.Icon(army.IsEntrenched ? UiIconId.DugIn : UiIconId.March), UiParts.Wide(UiParts.Text(marchText)), new MeterBar(march, new Color(0.55f, 0.78f, 1f), 76f)),
            $"{army.FreeMp:0.#} of {army.MaxFreeMp:0} movement points left. Roads are quick, forest, hills and rivers slow. End the turn to rest.");
        _box.AddChild(marchRow);

        bool low = army.CarriedMunitions < ArmySizes.LowMunitions;
        var shells = Tipped(UiParts.Row(7, UiParts.Icon(UiIconId.Munitions), UiParts.Wide(UiParts.Text($"{army.CarriedMunitions} shells{(low ? ", running low" : "")}", 13, low ? UiParts.Bad : UiKit.Parchment)),
                new MeterBar(army.CarriedMunitions / (float)Army.MaxCarriedMunitions, low ? UiParts.Bad : new Color(0.95f, 0.66f, 0.30f), 76f)),
            $"Shells carried for the guns in battle, at most {Army.MaxCarriedMunitions}. Friendly territory refills them from your stock each turn.");
        _box.AddChild(shells);
    }

    /// <summary>One regiment: its portrait, name and the men it has left.</summary>
    private Control RegimentCard(Regiment regiment)
    {
        var unit = regiment.Definition;
        float health = (float)regiment.CurrentModels / unit.ModelCount;
        string men = unit.ModelCount == 1 ? "1 of 1" : $"{regiment.CurrentModels} of {unit.ModelCount}";
        var text = UiParts.Wide(UiParts.Column(3, UiParts.Text(unit.Name, 13, unit.IsSupernatural ? new Color(0.88f, 0.80f, 1f) : UiKit.Parchment, bold: true), new MeterBar(health, UiParts.ByShare(health), 0f)));
        text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var count = UiParts.Text(men, 12, health < 0.35f ? UiParts.Bad : UiParts.Quiet);
        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.12f, 0.14f, 0.17f, 0.9f), ContentMarginLeft = 3f, ContentMarginTop = 2f, ContentMarginRight = 8f, ContentMarginBottom = 2f,
            BorderColor = unit.IsSupernatural ? WarRoomTheme.AetherRim.Darkened(0.35f) : new Color(0.32f, 0.33f, 0.35f), BorderWidthLeft = 2,
        });
        card.AddChild(UiParts.Row(9, UiParts.Portrait(unit, 38f), text, count));
        return Tipped(card, UnitText.Describe(unit));
    }

    private void AddOrders(Army army, CampaignSim sim, bool isMarching)
    {
        if (isMarching)
        {
            _box.AddChild(Order(UiIconId.Retreat, "Halt the march (Esc)", "Stops this army at once, before it reaches its target.", () => HaltPressed?.Invoke(), Inner, accent: true));
            return;
        }
        var grid = UiParts.Grid(2);
        _box.AddChild(grid);
        bool friendly = sim.Provinces.GetCity(army.SectorId).OwnerAlliance == army.Owner;
        grid.AddChild(Order(UiIconId.Barracks, _recruiting ? "Close" : "Recruit", friendly ? "Shows the regiments this army can take on." : "An army can only recruit in friendly territory.", () =>
        {
            _recruiting = !_recruiting;
            Changed?.Invoke();
        }, OrderWidth, accent: _recruiting));
        if (army.CanMove && !army.IsEntrenched)
            grid.AddChild(Order(UiIconId.DugIn, "Dig in", "Spends the rest of this turn's march on fieldworks. Until it moves, the army defends as if in a fort one level higher.", () =>
            {
                sim.TryEntrench(army.Id);
                Changed?.Invoke();
            }));
        if (friendly && sim.HasRegimentToReinforce(army))
            grid.AddChild(Order(UiIconId.Hospital, "Reinforce", $"Each damaged regiment regains up to 1/{CampaignSim.TurnsToRebuildRegiment} of its full strength, once a turn.", () =>
            {
                sim.TryReinforceArmy(army.Id);
                Changed?.Invoke();
            }));
        if (army.FreeMp <= 0.4f) return;
        foreach (var other in sim.Armies.Where(o => o.Owner == army.Owner && o.Id != army.Id && o.WorldPos.DistanceTo(army.WorldPos) <= 6.5f).ToList())
            _box.AddChild(Order(UiIconId.Manpower, $"Join {other.Name}", $"Hands these regiments over to {other.Name}, as many as it has room for.", () =>
            {
                sim.TryMergeArmies(army.Id, other.Id);
                Changed?.Invoke();
            }, Inner));
    }

    private void AddRecruits(Army army, CampaignSim sim)
    {
        var purse = GameStateNode.Instance.State.GetResources(army.Owner);
        _recruitBox.AddChild(UiParts.Heading("New regiments"));
        var offers = UnitRoster.ForNation(army.PrimaryNation).Select(u => (Unit: u, Obstacle: sim.RecruitObstacle(army, u))).ToList();
        // What stops every one of them is said once, not on each card
        if (offers.Select(o => o.Obstacle).Distinct().ToList() is [{ } shared]) _recruitBox.AddChild(Note(shared));
        foreach (var (unit, obstacle) in offers)
        {
            var cost = sim.RecruitCost(army, unit);
            var text = UiParts.Wide(UiParts.Column(1, UiParts.Text(unit.Name, 13, bold: true), UiParts.Price(cost, purse, brief: true)));
            text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            var card = UiParts.Card(UiParts.Row(9, UiParts.Portrait(unit, 40f), text), Inner, 46f, obstacle is null, () =>
            {
                sim.TryRecruit(army.Id, unit.Id);
                Changed?.Invoke();
            }, aether: unit.IsSupernatural);
            UiKit.BindHoverTip(card, _tips, $"{UnitText.Describe(unit)} Costs {cost.InWords()}. {obstacle}");
            _recruitBox.AddChild(card);
        }
        if (army.GarrisonedCityId is null) _recruitBox.AddChild(Note("Outside a city, regiments cost a quarter more money."));
    }

    private static Label Note(string text)
    {
        var note = UiParts.Text(text, 12, UiParts.Quiet);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        note.CustomMinimumSize = new Vector2(Inner, 0f);
        return note;
    }

    private Button Order(UiIconId icon, string text, string tip, Action onPressed, float width = OrderWidth, bool accent = false)
    {
        var button = UiKit.MakeIconButton(icon, text, onPressed, (int)width, 34, 13, accent);
        button.ClipText = true;
        UiKit.BindHoverTip(button, _tips, tip);
        return button;
    }

    private T Tipped<T>(T control, string tip) where T : Control
    {
        control.MouseFilter = MouseFilterEnum.Stop;
        UiKit.BindHoverTip(control, _tips, tip);
        return control;
    }
}
