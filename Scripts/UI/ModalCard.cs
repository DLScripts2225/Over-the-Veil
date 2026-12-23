using Godot;

namespace OverTheVeil.UI;

/// <summary>A card in the middle of a dimmed screen that takes all clicks while it is open.</summary>
public abstract partial class ModalCard : Control
{
    /// <summary>Raised whenever the card goes away, whatever the answer was.</summary>
    public event Action? Closed;

    /// <summary>How much of the screen behind the card is taken away.</summary>
    protected virtual float BackdropDarkness => 0.68f;

    protected VBoxContainer Box { get; private set; } = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;

        var backdrop = new ColorRect { Color = new Color(0.03f, 0.04f, 0.06f, BackdropDarkness), MouseFilter = MouseFilterEnum.Ignore };
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(backdrop);
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);
        var panel = new PanelContainer();
        UiKit.StylePanel(panel, brassAccent: true, padH: 22, padV: 18);
        center.AddChild(panel);
        Box = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        Box.AddThemeConstantOverride("separation", 10);
        panel.AddChild(Box);
    }

    protected void Clear()
    {
        foreach (var child in Box.GetChildren())
        {
            Box.RemoveChild(child);
            child.QueueFree();
        }
    }

    protected void AddButton(string text, Action onPressed, bool accent = false, bool enabled = true)
    {
        var button = UiKit.MakeButton(text, onPressed, 460);
        button.CustomMinimumSize = new Vector2(460, 42);
        button.AddThemeFontSizeOverride("font_size", 16);
        button.FocusMode = FocusModeEnum.None;
        button.Disabled = !enabled;
        UiKit.StyleButton(button, accent);
        Box.AddChild(button);
    }

    protected void AddText(string text)
    {
        var label = UiKit.MakeLabel(text, 16, UiKit.Parchment);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.CustomMinimumSize = new Vector2(460, 0);
        Box.AddChild(label);
    }

    protected void Appear()
    {
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        Closed?.Invoke();
    }
}

/// <summary>Asks before something that cannot be taken back.</summary>
public partial class ConfirmModal : ModalCard
{
    /// <param name="never">If given, adds a button that also stops the question from being asked again.</param>
    public void Ask(string title, string text, string yes, Action onYes, string no = "Cancel", Action? never = null)
    {
        Clear();
        Box.AddChild(UiKit.MakeLabel(title, 22, UiKit.Parchment));
        AddText(text);
        AddButton(yes, () => { Close(); onYes(); }, accent: true);
        if (never is not null) AddButton($"{yes}, and stop asking", () => { Close(); never(); onYes(); });
        AddButton(no, Close);
        Appear();
    }
}
