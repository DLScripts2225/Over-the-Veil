using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Campaign;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>
/// Films trailer footage with `--write-movie out.avi --fixed-fps 30 -- --trailer-shot=NAME`.
/// `Tools/Trailer/reshoot.ps1` films every shot and cuts the trailer. Shots: menu, campaign, entente, central, conquest, destruction.
/// Prints "[Trailer] MARK name frame" so the edit can cut on exact movie frames.
/// </summary>
public static class TrailerShotRunner
{
    public const string ArgPrefix = "--trailer-shot=";

    public static string? RequestedShot() =>
        OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(ArgPrefix))?[ArgPrefix.Length..];

    public static async Task RunAsync(GameStateNode game, string shot)
    {
        try
        {
            await game.WaitFrames(5);
            switch (shot)
            {
                case "menu": await Film(game, "menu", 150, _ => { }); break;
                case "campaign": await CampaignAsync(game); break;
                case "entente": await TrailerBattleShots.EntenteAsync(game); break;
                case "central": await TrailerBattleShots.CentralAsync(game); break;
                case "conquest": await TrailerConquestShot.RunAsync(game); break;
                case "destruction": await TrailerDestructionShot.RunAsync(game); break;
                case "review-trees": await TrailerBattleShots.ReviewTreesAsync(game); break;
                case "review-map": await TrailerMapShot.RunAsync(game); break;
                case "review-campaign-ui": await TrailerCampaignUiShot.RunAsync(game); break;
                case "review-battle-ui": await TrailerBattleUiShot.RunAsync(game); break;
                case "review-wire": await TrailerBattleShots.ReviewWireAsync(game); break;
                case "review-spells": await TrailerBattleShots.ReviewSpellsAsync(game); break;
                case "review-structures": await TrailerBattleShots.ReviewStructuresAsync(game); break;
                case "review-trench": await TrailerBattleShots.ReviewTrenchAsync(game); break;
                case var _ when shot.StartsWith("review-"): await TrailerBattleShots.ReviewAsync(game, shot["review-".Length..]); break;
                default: GD.PushError($"[Trailer] Unknown shot '{shot}'"); break;
            }
            Mark("end");
        }
        catch (Exception ex)
        {
            GD.PushError($"[Trailer] {shot} failed: {ex}");
        }
        game.GetTree().Quit();
    }

    internal static readonly BattleSetup EntenteAttack = new(
        "trailer_entente", "Vimy Ridge", Alliance.Entente, Alliance.CentralPowers,
        Specs("fr_poilu", "gb_tommy", "fr_templars", "gb_markiv", "fr_canon75", "fr_cuirassiers"),
        Specs("de_infanterie", "de_sturm", "de_minenwerfer", "ah_landwehr", "ah_bosniaks"),
        null, PlayerSide: Alliance.Entente, AttackerMunitions: 140, BattleSeed: 100);

    internal static readonly BattleSetup CentralAttack = new(
        "trailer_central", "Verdun Redoubt", Alliance.CentralPowers, Alliance.Entente,
        Specs("ah_golem", "de_ironhex", "ah_muddead", "de_infanterie", "de_minenwerfer", "de_sturm"),
        Specs("fr_poilu", "gb_tommy", "fr_canon75", "fr_chasseurs", "gb_vickers"),
        null, PlayerSide: Alliance.CentralPowers, AttackerMunitions: 140, BattleSeed: 103);

    internal static BattleRegimentSpec[] Specs(params string[] ids) =>
        ids.Select(id => new BattleRegimentSpec(id, UnitRoster.Get(id).ModelCount)).ToArray();

    internal static void Mark(string name) => GD.Print($"[Trailer] MARK {name} {Engine.GetProcessFrames()}");

    internal static async Task Film(GameStateNode game, string name, int frames, Action<float> perFrame)
    {
        Mark(name);
        for (int f = 0; f < frames; f++)
        {
            perFrame(f / (float)Math.Max(1, frames - 1));
            await game.WaitFrames(1);
        }
    }

    private static async Task CampaignAsync(GameStateNode game)
    {
        game.State.StartNewCampaign(Alliance.Entente);
        game.ResetCampaign();
        var sim = game.EnsureCampaign();
        SceneRouter.GoToCampaign(game);
        await game.WaitFrames(20);
        var screen = (CampaignScreen)game.GetTree().CurrentScene;
        var view = screen.GetChildren().OfType<CampaignView>().First();

        SetHud(screen, false);
        await Film(game, "map_wide", 210, t =>
            view.SetCameraView(new Vector3(Mathf.Lerp(-6f, 4f, t), 0f, 0f), Mathf.Lerp(72f, 62f, t)));
        await Film(game, "map_zoom", 150, t =>
        {
            float s = Mathf.SmoothStep(0f, 1f, t);
            view.SetCameraView(new Vector3(Mathf.Lerp(4f, -6f, s), 0f, Mathf.Lerp(0f, 0.5f, s)), Mathf.Lerp(62f, 18f, s));
        });

        SetHud(screen, true);
        view.SetCameraView(new Vector3(-14f, 0f, 1f), 26f);
        screen.ShowProvincePanel("paris");
        await Film(game, "province", 105, t => view.SetCameraView(new Vector3(Mathf.Lerp(-15f, -13f, t), 0f, 1f), 26f));
        screen.HideProvincePanel();

        screen.OnArmyClicked("ent_1");
        var metz = EuropeMapData.GetCity("metz");
        var target = new Vector3(metz.X, 0f, metz.Z);
        await Film(game, "orders", 60, _ =>
        {
            view.SetCameraView(new Vector3(-4.2f, 0f, 0.8f), 15f);
            screen.OnTerrainHovered(target);
        });
        screen.OnCityRightClicked("metz");
        await Film(game, "march", 120, _ => view.SetCameraView(new Vector3(-4.2f, 0f, 0.8f), 15f));
        GD.Print($"[Trailer] pending clash: {sim.PendingClash is not null}");
    }

    /// <summary>Shows or hides a screen's flat interface.</summary>
    internal static void SetHud(Node screen, bool visible)
    {
        foreach (var layer in screen.GetChildren().OfType<CanvasLayer>()) layer.Visible = visible;
    }

    internal static async Task<BattleScreen> LoadBattleAsync(GameStateNode game, BattleSetup setup)
    {
        game.State.PendingBattle = setup;
        SceneRouter.GoToBattle(game);
        await game.WaitFrames(25);
        return (BattleScreen)game.GetTree().CurrentScene;
    }
}
