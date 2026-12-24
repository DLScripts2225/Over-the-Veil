using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>The note beside the mouse that says how an attack on the place under it would go.</summary>
public partial class AttackOddsCard : PanelContainer
{
    private readonly VBoxContainer _box = UiParts.Column(4);

    public override void _Ready()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 95;
        CustomMinimumSize = new Vector2(270f, 0f);
        UiKit.StylePanel(this, WarRoomTheme.FrameKind.Brass, padH: 12, padV: 8);
        AddChild(_box);
    }

    public void ShowFor(Army army, AttackForecast? forecast)
    {
        foreach (Node c in _box.GetChildren())
        {
            _box.RemoveChild(c);
            c.QueueFree();
        }
        if (forecast is { Odds: var odds } attack)
        {
            var colour = odds.WinChancePercent >= 58 ? UiParts.Good : odds.WinChancePercent >= 43 ? UiParts.Fair : UiParts.Bad;
            _box.AddChild(UiParts.Text($"{odds.WinChancePercent}% to win, {odds.Rating.ToLowerInvariant()}", 16, colour.Lightened(0.2f), bold: true));
            _box.AddChild(new MeterBar(odds.WinChancePercent / 100f, ArmyPlate.SideColour(army.Owner), 246f, 9f, ArmyPlate.SideColour(attack.Defender.Owner), 0.5f));
            _box.AddChild(UiParts.Text($"{attack.Attackers.Name}: {odds.AttackerSquads} regiments, {odds.AttackerModels} men"));
            _box.AddChild(UiParts.Text($"{attack.Defender.Name}: {odds.DefenderSquads} regiments, {odds.DefenderModels} men"));
            int fort = odds.FortLevel - (attack.Defender.IsEntrenched ? 1 : 0); // digging in counts as one level more
            string ground = odds.TerrainName;
            if (fort > 0) ground += $", fort level {fort}";
            if (attack.Defender.IsEntrenched) ground += ", dug in";
            _box.AddChild(UiParts.Text(ground, 13, UiParts.Quiet));
            if (!attack.ArrivesThisTurn) _box.AddChild(UiParts.Text("Too far to attack this turn.", 13, UiParts.Fair));
        }
        else
        {
            _box.AddChild(UiParts.Text("Nobody defends this place", 16, UiParts.Good.Lightened(0.2f), bold: true));
            _box.AddChild(UiParts.Text("Marching in takes it without a battle."));
        }
        ResetSize();
        var screen = GetViewportRect().Size;
        var mouse = GetViewport().GetMousePosition();
        Position = new Vector2(
            Math.Clamp(mouse.X + 18f, 8f, MathF.Max(8f, screen.X - Size.X - 8f)),
            Math.Clamp(mouse.Y - Size.Y - 14f, 60f, MathF.Max(60f, screen.Y - Size.Y - 44f)));
        Visible = true;
    }
}
