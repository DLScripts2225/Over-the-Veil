using Godot;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>The card at the left edge that shows what the guide to a first battle asks for. Clicks go through it, except on its button.</summary>
public partial class BattleCoachPanel : PanelContainer
{
    private const float CardWidth = 300f, FarewellSeconds = 9f;

    private readonly Label _step = UiParts.Text("", 13, UiParts.Quiet);
    private readonly Label _title = UiParts.Text("", 19, WarRoomTheme.BrassBright, bold: true);
    private readonly Label _text = UiParts.Text("", 15);
    private readonly Label _goal = UiParts.Text("", 13, UiParts.Quiet);
    private readonly MeterBar _progress = new(0f, WarRoomTheme.Brass, CardWidth, 5f);
    private BattleCoach? _coach;
    private Button _close = null!;
    private float _farewell;

    /// <summary>The player has done every step, or does not want the guide.</summary>
    public event Action? Finished;

    public override void _Ready()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        UiKit.StylePanel(this, WarRoomTheme.FrameKind.Brass, padH: 14, padV: 10);
        SetAnchorsPreset(LayoutPreset.TopLeft);
        Position = new Vector2(14f, 118f);
        foreach (var label in new[] { _title, _text, _goal })
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.CustomMinimumSize = new Vector2(CardWidth, 0f);
        }
        _close = UiKit.MakeButton("Skip the guide", Stop, 130);
        _close.CustomMinimumSize = new Vector2(130f, 28f);
        _close.AddThemeFontSizeOverride("font_size", 13);
        _close.FocusMode = FocusModeEnum.None; // Space belongs to the battle
        _close.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        AddChild(UiParts.Column(7, _step, _progress, _title, _text, new HSeparator { MouseFilter = MouseFilterEnum.Ignore }, _goal, _close));
    }

    public void Start(BattleCoach coach)
    {
        (_coach, _farewell) = (coach, FarewellSeconds);
        _goal.Text = coach.Goal;
        Visible = true;
        Refresh(0, 0f);
    }

    public void Refresh(int selectedSquads, float seconds)
    {
        if (_coach is null) return;
        _coach.Update(selectedSquads);
        int step = (int)_coach.Step;
        bool finished = _coach.Step == CoachStep.Finished;
        _step.Text = finished ? "Guide complete" : $"Battle guide, step {step + 1} of {BattleCoach.StepCount}";
        _progress.Set((float)step / BattleCoach.StepCount, WarRoomTheme.Brass);
        _title.Text = _coach.Title;
        _text.Text = _coach.Text;
        _close.Text = finished ? "Close" : "Skip the guide";
        ResetSize(); // the texts differ in length
        if (finished && (_farewell -= seconds) <= 0f) Stop();
    }

    private void Stop()
    {
        if (_coach is null) return;
        _coach = null;
        Visible = false;
        Finished?.Invoke();
    }
}
