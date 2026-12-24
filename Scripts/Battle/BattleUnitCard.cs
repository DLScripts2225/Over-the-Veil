using Godot;
using OverTheVeil.Campaign;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>
/// One of the player's squads or batteries in the bar below: portrait, name, what it is doing in words, men left, and bars.
/// A squad shows health, morale and how hard it is under fire; a battery shows how far it is with reloading.
/// </summary>
public partial class BattleUnitCard : Button
{
    private const float CardWidth = 228f, CardHeight = 58f, BarWidth = 168f;
    private static readonly Color MoraleColour = new(0.55f, 0.78f, 1f), FireColour = new(0.96f, 0.55f, 0.18f);
    private static readonly Color Calm = new(0.76f, 0.76f, 0.72f);

    private readonly UnitDefinition _unit;
    private readonly Label _status = UiParts.Text("", 12), _count = UiParts.Text("", 12);
    private readonly MeterBar _health = new(1f, UiParts.Good, BarWidth, 5f);
    private readonly MeterBar _morale = new(1f, MoraleColour, BarWidth * 0.5f - 2f, 3f), _fire = new(0f, FireColour, BarWidth * 0.5f - 2f, 3f);
    private bool? _selected;

    public BattleUnitCard(UnitDefinition unit, string name, Action onPressed)
    {
        _unit = unit;
        CustomMinimumSize = new Vector2(CardWidth, CardHeight);
        FocusMode = FocusModeEnum.None;
        var bars = unit.Has(UnitTrait.Artillery) ? UiParts.Column(2, _health) : UiParts.Column(2, _health, UiParts.Row(4, _morale, _fire));
        var title = UiParts.Text(name, 13, bold: true);
        title.ClipText = true;
        var row = UiParts.Row(7, UiParts.Portrait(unit, 40f),
            UiParts.Wide(UiParts.Column(1, title, UiParts.Row(4, UiParts.Wide(_status), _count), bars)));
        row.SetAnchorsPreset(LayoutPreset.FullRect);
        (row.OffsetLeft, row.OffsetTop, row.OffsetRight, row.OffsetBottom) = (7f, 4f, -9f, -4f);
        AddChild(row);
        Select(false);
        Pressed += () =>
        {
            Audio.AudioManager.PlayUi(Audio.SoundIds.UiClick);
            onPressed();
        };
    }

    public void ShowSquad(SquadState sq, bool selected)
    {
        Select(selected);
        float health = sq.TotalHp / Math.Max(1f, sq.Def.TotalHp);
        bool trouble = sq.IsRouted || sq.IsPinned || sq.IsFlanked;
        Write(_status, SquadText.Status(sq), trouble ? UiParts.Bad : Calm);
        Write(_count, SquadText.Men(sq), UiKit.Parchment);
        _health.Set(health, UiParts.ByShare(health));
        _morale.Set(sq.Def.IsUnbreakable ? 1f : sq.Morale / Math.Max(1f, sq.Def.Morale), MoraleColour);
        _fire.Set(sq.Def.IsUnbreakable ? 0f : sq.Suppression / 100f, FireColour);
    }

    public void ShowBattery(ArtilleryBatteryState state, float progress, bool smoke, int shells, bool selected)
    {
        Select(selected);
        bool loading = state is ArtilleryBatteryState.AwaitingResupply or ArtilleryBatteryState.Reloading;
        Write(_status, state switch
        {
            ArtilleryBatteryState.Firing => "Firing",
            ArtilleryBatteryState.AwaitingResupply => "Waiting for shells",
            ArtilleryBatteryState.Reloading => "Reloading",
            _ => smoke ? "Ready with smoke" : "Ready to shell",
        }, loading ? UiParts.Fair : Calm);
        Write(_count, $"{shells} shells", UiKit.Parchment);
        _health.Set(loading ? progress : 1f, loading ? UiParts.Fair : UiParts.Good);
    }

    private static void Write(Label label, string text, Color colour)
    {
        if (label.Text != text) label.Text = text;
        if (label.SelfModulate != colour) label.SelfModulate = colour;
    }

    private void Select(bool selected)
    {
        if (_selected == selected) return;
        _selected = selected;
        if (selected) UiKit.StyleButton(this, accent: true);
        else if (_unit.IsSupernatural) UiKit.StyleAetherButton(this);
        else UiKit.StyleButton(this);
        if (selected) AddThemeStyleboxOverride("normal", WarRoomTheme.GetFrameStyle(WarRoomTheme.FrameKind.Brass, 12, 5, new Color(1.35f, 1.28f, 1.1f)));
    }
}
