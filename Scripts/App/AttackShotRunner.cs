using Godot;
using OverTheVeil.Campaign;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>`--capture-attack`: two armies attack Metz; pictures of the battle window with and without the second one, and of its reserves in battle, to verify_shots/.</summary>
public static class AttackShotRunner
{
    public static bool Requested() => OS.GetCmdlineUserArgs().Contains("--capture-attack");

    public static async Task RunAsync(GameStateNode game)
    {
        string outDir = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "verify_shots"));
        Directory.CreateDirectory(outDir);
        game.State.StartNewCampaign(Alliance.Entente);
        game.ResetCampaign();
        var campaign = game.EnsureCampaign();
        var (first, second) = (campaign.ArmyById("ent_1")!, campaign.ArmyById("ent_2")!);
        first.Regiments.AddRange(new[] { "fr_poilu", "fr_poilu", "gb_tommy" }.Select(u => new Regiment(u)));
        second.Regiments.AddRange(new[] { "gb_tommy", "gb_sappers" }.Select(u => new Regiment(u)));
        var metz = EuropeMapData.GetCity("metz");
        var at = new SectorPoint(metz.X, metz.Z);
        second.WorldPos = new SectorPoint(at.X - 5f, at.Z);
        campaign.CompleteFreeRoamMove(first, at, "metz");
        SceneRouter.GoToCampaign(game);
        await game.WaitFrames(30);
        game.SaveShot(Path.Combine(outDir, "attack_two_armies.png"));
        GD.Print($"[Attack] with {campaign.PendingSupport()?.Name}: {campaign.EstimatePendingOdds().WinChancePercent}%");
        campaign.SetPendingSupport(false);
        ((CampaignScreen)game.GetTree().CurrentScene).RefreshAll();
        await game.WaitFrames(10);
        game.SaveShot(Path.Combine(outDir, "attack_one_army.png"));
        GD.Print($"[Attack] alone: {campaign.EstimatePendingOdds().WinChancePercent}%");
        campaign.SetPendingSupport(true);
        game.State.PendingBattle = campaign.CreateBattleSetup();
        SceneRouter.GoToBattle(game);
        await game.WaitFrames(60);
        game.SaveShot(Path.Combine(outDir, "attack_reserves.png"));
        game.GetTree().Quit(0);
    }
}
