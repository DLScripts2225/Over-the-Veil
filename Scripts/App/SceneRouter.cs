using Godot;

namespace OverTheVeil.App;

/// <summary>Central place for scene transitions. Scene paths live here only.</summary>
public static class SceneRouter
{
    public const string MainMenuScene = "res://Scenes/MainMenu.tscn";
    public const string CampaignScene = "res://Scenes/Campaign.tscn";
    public const string BattleScene = "res://Scenes/Battle.tscn"; // Phase 3
    public const string PlaytestScene = "res://Scenes/Playtest.tscn"; // headless army-vs-army runner

    public static void GoToMainMenu(Node from) => Change(from, MainMenuScene);
    public static void GoToCampaign(Node from) => Change(from, CampaignScene);
    public static void GoToBattle(Node from) => Change(from, BattleScene);

    private static void Change(Node from, string path)
    {
        if (!ResourceLoader.Exists(path))
        {
            GD.PushError($"[SceneRouter] Missing scene: {path}");
            return;
        }
        from.GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, path);
    }
}
