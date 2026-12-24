using Godot;
using OverTheVeil.Core;
using OverTheVeil.Magic;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>
/// The choice before a battle: the player's army on the left, the enemy's on the right with a portrait for every regiment,
/// one bar for the odds, and the ground and fort they fight over.
/// </summary>
public partial class BattleWindow : PanelContainer
{
    private const float SideWidth = 372f, MiddleWidth = 150f, Portrait = 68f;
    private const int PerRow = 4;

    private static bool _takeAether = true; // the last choice holds until the game is closed

    private readonly VBoxContainer _box = UiParts.Column(12);

    public event Action? CancelPressed;
    public event Action? AutoPressed;
    /// <summary>Says whether to take campaign Aether into the battle.</summary>
    public event Action<bool>? FightPressed;

    public override void _Ready()
    {
        Visible = false;
        UiKit.StylePanel(this, WarRoomTheme.FrameKind.Brass, padH: 22, padV: 16);
        SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        (GrowHorizontal, GrowVertical) = (GrowDirection.Both, GrowDirection.Both);
        AddChild(_box);
    }

    public void Refresh(CampaignSim sim)
    {
        Visible = sim.PendingClash is not null;
        if (sim.PendingClash is not { } clash) return;
        foreach (Node c in _box.GetChildren())
        {
            _box.RemoveChild(c);
            c.QueueFree();
        }

        var attacker = sim.PendingAttackers();
        var defender = sim.PendingDefenders();
        bool attacking = attacker.Owner == sim.PlayerAlliance;
        var (mine, theirs) = attacking ? (attacker, defender) : (defender, attacker);
        var odds = sim.EstimatePendingOdds();
        int chance = attacking ? odds.WinChancePercent : 100 - odds.WinChancePercent;
        string place = EuropeMapData.GetCity(clash.SectorId).Name;

        string title = clash.IsCityAssault ? attacking ? $"Assault on {place}" : $"{place} is under attack" : attacking ? $"Attack near {place}" : $"The enemy attacks near {place}";
        _box.AddChild(UiKit.MakeLabel(title, 26, UiKit.Parchment));
        _box.AddChild(UiParts.Row(16,
            Side(mine, attacking ? "Attacking" : "Defending", sim.WarYear),
            Middle(chance, odds, defender),
            Side(theirs, attacking ? "Defending" : "Attacking", sim.WarYear)));
        _box.AddChild(new MeterBar(chance / 100f, ArmyPlate.SideColour(mine.Owner), SideWidth * 2f + MiddleWidth + 32f, 14f, ArmyPlate.SideColour(theirs.Owner), 0.5f));

        var (cost, gain) = sim.PlayerAetherForBattle();
        var fight = Choice("", 270, () => FightPressed?.Invoke(_takeAether), "Fight the battle yourself in the trenches.");
        UiKit.StyleButton(fight, accent: true);
        void NameThePrice() => fight.Text = cost > 0 && _takeAether ? $"Take command, {cost} Aether" : "Take command";
        NameThePrice();
        if (attacking && sim.PossibleSupport() is { } second) _box.AddChild(SupportSwitch(sim, second));
        if (cost > 0) _box.AddChild(AetherSwitch(cost, gain, NameThePrice));

        var buttons = UiParts.Row(12);
        buttons.Alignment = BoxContainer.AlignmentMode.Center;
        if (sim.CanCancelPendingClash) buttons.AddChild(Choice("Call off the attack", 210, () => CancelPressed?.Invoke(), "The army holds its position. Nothing is lost."));
        buttons.AddChild(Choice("Auto-resolve", 170, () => AutoPressed?.Invoke(), "Settles the battle at once by the odds shown here. Costs no Aether."));
        buttons.AddChild(fight);
        _box.AddChild(buttons);
    }

    /// <summary>Whether the army nearby joins. It takes losses and uses its march, so that is for the player to say.</summary>
    private CheckButton SupportSwitch(CampaignSim sim, Army second)
    {
        var button = new CheckButton
        {
            Text = $"{second.Name} joins the attack: up to {AttackSupport.MaxRegiments} regiments in all, those after the first {Army.MaxRegiments} as reserves",
            ButtonPressed = sim.PendingSupport() is not null,
            FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            TooltipText = "It shares the losses, uses up its march and returns to where it stands now.",
        };
        button.AddThemeFontSizeOverride("font_size", 15);
        button.Toggled += on =>
        {
            sim.SetPendingSupport(on);
            Callable.From(() => Refresh(sim)).CallDeferred();
        };
        return button;
    }

    private static CheckButton AetherSwitch(int cost, float gain, Action onChanged)
    {
        var button = new CheckButton
        {
            Text = $"If you take command, bring {cost} Aether from the campaign: start with {AetherPool.Starting + gain:0} for spells instead of {AetherPool.Starting:0}",
            ButtonPressed = _takeAether,
            FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        button.AddThemeFontSizeOverride("font_size", 15);
        button.Toggled += on =>
        {
            _takeAether = on;
            onChanged();
        };
        return button;
    }

    private static Button Choice(string text, int width, Action onPressed, string tip)
    {
        var button = UiKit.MakeButton(text, onPressed, width);
        button.CustomMinimumSize = new Vector2(width, 46f);
        button.AddThemeFontSizeOverride("font_size", 16);
        button.TooltipText = tip;
        return button;
    }

    private static VBoxContainer Side(Army army, string role, int warYear)
    {
        var colour = ArmyPlate.SideColour(army.Owner);
        var band = new PanelContainer();
        band.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = colour.Darkened(0.15f), ContentMarginLeft = 10f, ContentMarginRight = 10f, ContentMarginTop = 4f, ContentMarginBottom = 4f });
        band.AddChild(UiParts.Row(8, UiParts.Wide(UiParts.Text(army.Name, 17, Colors.White, bold: true)), UiParts.Text(role, 14, new Color(1f, 0.95f, 0.85f))));

        var facts = UiParts.Row(6,
            UiParts.Wide(UiParts.Text($"{ArmySizes.Name(ArmySizes.Of(army))}, strength {ArmySizes.StrengthShown(army, warYear)}", 14, WarRoomTheme.BrassBright)),
            UiParts.Icon(UiIconId.Manpower), UiParts.Text($"{army.TotalModels} men  ", 14),
            UiParts.Icon(UiIconId.Munitions), UiParts.Text($"{army.CarriedMunitions} shells", 14));

        var grid = UiParts.Grid(PerRow, 8);
        foreach (var regiment in army.Regiments.Where(r => !r.IsDestroyed))
        {
            float health = (float)regiment.CurrentModels / regiment.Definition.ModelCount;
            var name = UiParts.Text(regiment.Definition.Name, 12);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.CustomMinimumSize = new Vector2((SideWidth - 24f) / PerRow, 0f);
            name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            name.VerticalAlignment = VerticalAlignment.Top;
            var bar = new MeterBar(health, UiParts.ByShare(health), Portrait) { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
            var card = UiParts.Column(3, UiParts.Portrait(regiment.Definition, Portrait), bar, name);
            card.MouseFilter = MouseFilterEnum.Pass;
            card.TooltipText = $"{UnitText.Describe(regiment.Definition)}\n{regiment.CurrentModels} of {regiment.Definition.ModelCount} left";
            grid.AddChild(card);
        }
        var side = UiParts.Column(8, band, facts, grid);
        side.CustomMinimumSize = new Vector2(SideWidth, 0f);
        return side;
    }

    private static VBoxContainer Middle(int chance, CombatOddsEstimate odds, Army defender)
    {
        var colour = chance >= 58 ? UiParts.Good : chance >= 43 ? UiParts.Fair : UiParts.Bad;
        var middle = UiParts.Column(4,
            UiKit.MakeLabel("Your chance", 14, UiParts.Quiet),
            UiKit.MakeLabel($"{chance}%", 44, colour.Lightened(0.15f)),
            UiKit.MakeLabel(AutoResolve.RatingOf(chance), 16, colour.Lightened(0.15f)),
            new Control { CustomMinimumSize = new Vector2(0f, 8f) },
            Ground(TerrainIcon(odds.TerrainName), odds.TerrainName));
        int fort = odds.FortLevel - (defender.IsEntrenched ? 1 : 0);
        if (fort > 0) middle.AddChild(Ground(UiIconId.Fort, $"Fort level {fort}"));
        if (defender.IsEntrenched) middle.AddChild(Ground(UiIconId.DugIn, "Dug in"));
        middle.CustomMinimumSize = new Vector2(MiddleWidth, 0f);
        return middle;
    }

    private static HBoxContainer Ground(UiIconId icon, string text)
    {
        var row = UiParts.Row(7, UiParts.Icon(icon, 24f), UiParts.Text(text, 15));
        row.Alignment = BoxContainer.AlignmentMode.Center;
        return row;
    }

    private static UiIconId TerrainIcon(string terrain) => terrain switch
    {
        nameof(EuropeTerrainKind.Forest) => UiIconId.Forest,
        nameof(EuropeTerrainKind.Hills) => UiIconId.Hills,
        nameof(EuropeTerrainKind.Mountain) => UiIconId.Mountain,
        nameof(EuropeTerrainKind.River) or nameof(EuropeTerrainKind.Sea) => UiIconId.River,
        _ => UiIconId.Plains,
    };
}
