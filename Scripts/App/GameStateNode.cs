using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>Autoload "Game": owns the persistent GameState across scene changes.</summary>
public partial class GameStateNode : Node
{
    public static GameStateNode Instance { get; private set; } = null!;

    public GameState State { get; } = new();

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        var errors = UnitRoster.Validate();
        if (errors.Count == 0)
            GD.Print($"[Over the Veil] Roster OK: {UnitRoster.All.Count} units.");
        else
            foreach (var e in errors) GD.PushError($"[Roster] {e}");
    }
}
