using Godot;

namespace OverTheVeil.App;

/// <summary>Remembers, for this player and not for one campaign, that the guide to a first battle has been seen.</summary>
public static class BattleGuideMemory
{
    private const string UserPath = "user://battle_guide_seen";
    private static bool? _seen;

    public static bool Seen => _seen ??= File.Exists(ProjectSettings.GlobalizePath(UserPath));

    public static void MarkSeen()
    {
        if (Seen || GameStateNode.IsCaptureRun) return;
        _seen = true; // even if it cannot be written, once in a session is enough
        try
        {
            File.WriteAllText(ProjectSettings.GlobalizePath(UserPath), "");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"[BattleGuideMemory] Could not remember the guide: {ex.Message}");
        }
    }
}
