using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.UI;

/// <summary>The small pieces the campaign panels are put together from: bars, prices in icons, and buttons that hold more than a line of text.</summary>
public static class UiParts
{
    public static readonly Color Good = new(0.42f, 0.80f, 0.44f), Fair = new(0.94f, 0.72f, 0.26f), Bad = new(0.96f, 0.40f, 0.32f);
    public static readonly Color Quiet = new(0.70f, 0.67f, 0.59f);

    public static Color ByShare(float share) => share > 0.65f ? Good : share > 0.35f ? Fair : Bad;

    public static Label Text(string text, int size = 13, Color? colour = null, bool bold = false)
    {
        var label = UiKit.MakeLabel(text, size, colour ?? UiKit.Parchment, HorizontalAlignment.Left);
        if (bold) label.AddThemeFontOverride("font", WarRoomTheme.Serif(bold: true));
        label.VerticalAlignment = VerticalAlignment.Center;
        return label;
    }

    public static Label Heading(string text) => Text(text, 14, WarRoomTheme.BrassBright, bold: true);

    public static TextureRect Picture(Texture2D? texture, float width, float? height = null) => new()
    {
        Texture = texture,
        CustomMinimumSize = new Vector2(width, height ?? width),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    /// <summary>The picture's own pixels are twice its size on screen, so that it stays sharp in a large window.</summary>
    public static TextureRect Portrait(UnitDefinition unit, float size) => Picture(IconFactory.GetUnitPortrait(unit, (int)(size * 2f)), size);

    public static TextureRect Icon(UiIconId icon, float size = 20f) => Picture(IconFactory.Get(icon), size);

    public static HBoxContainer Row(int separation, params Control[] parts) => Fill(new HBoxContainer(), separation, parts);

    public static VBoxContainer Column(int separation, params Control[] parts) => Fill(new VBoxContainer(), separation, parts);

    private static T Fill<T>(T box, int separation, Control[] parts) where T : BoxContainer
    {
        box.AddThemeConstantOverride("separation", separation);
        box.MouseFilter = Control.MouseFilterEnum.Ignore;
        foreach (var part in parts) box.AddChild(part);
        return box;
    }

    public static T Wide<T>(T control) where T : Control
    {
        control.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return control;
    }

    public static GridContainer Grid(int columns, int gap = 6)
    {
        var grid = new GridContainer { Columns = columns };
        grid.AddThemeConstantOverride("h_separation", gap);
        grid.AddThemeConstantOverride("v_separation", 4);
        return grid;
    }

    /// <summary>A price in icons. What the purse cannot pay is red. A short price leaves out what is cheap and in stock.</summary>
    public static HBoxContainer Price(ResourceBundle cost, ResourceBundle purse, bool brief = false)
    {
        var row = Row(3);
        void Add(UiIconId icon, int amount, int held, bool main)
        {
            if (amount <= 0 || (brief && !main && amount <= held)) return;
            row.AddChild(Icon(icon, 14f));
            row.AddChild(Text($"{amount}", 12, amount > held ? Bad : UiKit.Parchment, bold: amount > held));
        }
        Add(UiIconId.Treasury, cost.Treasury, purse.Treasury, true);
        Add(UiIconId.Food, cost.Food, purse.Food, false);
        Add(UiIconId.CoalSteel, cost.CoalSteel, purse.CoalSteel, false);
        Add(UiIconId.Munitions, cost.Munitions, purse.Munitions, false);
        Add(UiIconId.Manpower, cost.Manpower, purse.Manpower, true);
        Add(UiIconId.Aether, cost.Aether, purse.Aether, true);
        return row;
    }

    /// <summary>A button that holds any row of parts. A blocked one is dimmed as a whole.</summary>
    public static Button Card(Control content, float width, float height, bool enabled, Action onPressed, bool aether = false, bool accent = false)
    {
        var button = new Button { CustomMinimumSize = new Vector2(width, height), FocusMode = Control.FocusModeEnum.None, Disabled = !enabled };
        if (aether) UiKit.StyleAetherButton(button);
        else UiKit.StyleButton(button, accent);
        content.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        (content.OffsetLeft, content.OffsetTop, content.OffsetRight, content.OffsetBottom) = (6f, 3f, -6f, -3f);
        if (!enabled) content.Modulate = new Color(1f, 1f, 1f, 0.62f);
        button.AddChild(content);
        button.Pressed += () =>
        {
            Audio.AudioManager.PlayUi(Audio.SoundIds.UiClick);
            onPressed();
        };
        return button;
    }
}

/// <summary>A flat bar, filled from the left; with a second colour, the rest belongs to the other side.</summary>
public partial class MeterBar : Control
{
    private float _share;
    private Color _fill;
    private readonly Color _rest;
    private readonly float[] _marks;

    public MeterBar(float share, Color fill, float width, float height = 5f, Color? rest = null, params float[] marks)
    {
        (_share, _fill, _rest, _marks) = (Math.Clamp(share, 0f, 1f), fill, rest ?? new Color(0.24f, 0.25f, 0.28f), marks);
        CustomMinimumSize = new Vector2(width, height);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Set(float share, Color fill)
    {
        share = Math.Clamp(share, 0f, 1f);
        if (MathF.Abs(share - _share) < 0.004f && fill == _fill) return;
        (_share, _fill) = (share, fill);
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), _rest);
        DrawRect(new Rect2(0f, 0f, Size.X * _share, Size.Y), _fill);
        foreach (float mark in _marks) DrawRect(new Rect2(Size.X * mark - 1f, -2f, 2f, Size.Y + 4f), UiKit.Parchment);
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0f, 0f, 0f, 0.65f), false, 1f);
    }
}
