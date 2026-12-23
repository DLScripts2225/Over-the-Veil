using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>
/// The player's armies in a row under the top bar: flag, name, men left and how far each can still march. Those that are
/// spent are dimmed. The chips shrink as armies are raised, so that the row never reaches the minimap.
/// </summary>
public partial class ArmyStrip : Control
{
    public const float Top = 60f, ChipHeight = 48f;
    private const float Left = 16f, RightReserve = 262f, Gap = 5f, WidestChip = 178f;
    private static readonly Color MarchColour = new(0.55f, 0.78f, 1f);

    private readonly HBoxContainer _row = UiParts.Row((int)Gap);
    private UiKit.HoverTooltipCard _tips = null!;

    public event Action<string>? ArmyPressed;

    public void SetHoverCard(UiKit.HoverTooltipCard card) => _tips = card;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Position = new Vector2(Left, Top);
        AddChild(_row);
    }

    public void Refresh(CampaignSim sim, Alliance player, string? selectedId)
    {
        foreach (Node chip in _row.GetChildren())
        {
            _row.RemoveChild(chip);
            chip.QueueFree();
        }
        var armies = sim.ArmiesOf(player).ToList();
        float room = GetViewportRect().Size.X - Left - RightReserve;
        float width = MathF.Min(WidestChip, room / Math.Max(1, armies.Count) - Gap);
        foreach (var army in armies) _row.AddChild(Chip(army, width, army.Id == selectedId));
    }

    private Button Chip(Army army, float width, bool selected)
    {
        int full = Math.Max(1, army.Regiments.Sum(r => r.Definition.ModelCount));
        float men = army.TotalModels / (float)full, march = army.CanMove ? army.FreeMp / Math.Max(1f, army.MaxFreeMp) : 0f;
        const float flag = 26f;
        float barWidth = MathF.Max(20f, width - flag - 24f);
        var name = UiParts.Text(army.Name, 13, selected ? WarRoomTheme.BrassBright : UiKit.Parchment, bold: true);
        name.ClipText = true;
        var content = UiParts.Row(6, UiParts.Picture(NationalFlags.Picture(army.Faction), flag, 17f),
            UiParts.Wide(UiParts.Column(3, name, new MeterBar(men, UiParts.ByShare(men), barWidth, 4f), new MeterBar(march, MarchColour, barWidth, 3f))));
        string id = army.Id;
        var chip = UiParts.Card(content, width, ChipHeight, true, () => ArmyPressed?.Invoke(id), accent: selected);
        (content.OffsetTop, content.OffsetBottom) = (5f, -7f);
        if (!army.CanMove) content.Modulate = new Color(1f, 1f, 1f, 0.55f);
        string state = army.IsEntrenched ? "Dug in until next turn" : army.CanMove ? $"Can still march, {march * 100f:0}% left" : "Spent until next turn";
        UiKit.BindHoverTip(chip, _tips, $"{army.Name}: {army.TotalModels} of {full} men. {state}. Click to go there, or press Tab for the next army that can march.");
        return chip;
    }
}
