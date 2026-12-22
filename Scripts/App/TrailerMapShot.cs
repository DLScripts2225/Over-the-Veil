using Godot;
using OverTheVeil.Campaign;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>Films fixed views of the campaign map, to compare it before and after a change.</summary>
public static class TrailerMapShot
{
    private static readonly (string Name, float Lon, float Lat, float Zoom)[] Views =
    {
        ("alps", 9.0f, 46.6f, 16f), ("alps_wide", 9.0f, 47.5f, 30f), ("channel", 0.8f, 50.6f, 16f), ("paris", 2.35f, 48.8f, 9f),
        ("ruhr", 7.0f, 51.0f, 12f), ("vienna", 16.4f, 48.1f, 12f), ("scotland", -4.0f, 55.8f, 20f), ("adriatic", 14.0f, 44.5f, 22f), ("europe", 8.5f, 49f, 44f),
    };

    public static async Task RunAsync(GameStateNode game)
    {
        game.State.StartNewCampaign(Alliance.Entente);
        game.ResetCampaign();
        game.EnsureCampaign();
        SceneRouter.GoToCampaign(game);
        await game.WaitFrames(20);
        var screen = (CampaignScreen)game.GetTree().CurrentScene;
        var view = screen.GetChildren().OfType<CampaignView>().First();
        TrailerShotRunner.SetHud(screen, false);
        foreach (var (name, lon, lat, zoom) in Views)
        {
            var (x, z) = EuropeMapData.Geo(lon, lat);
            await TrailerShotRunner.Film(game, name, 40, _ => view.SetCameraView(new Vector3(x, 0f, z), zoom));
        }
        var army = game.Campaign!.Armies.First(a => a.Owner == Alliance.Entente);
        var from = new Vector3(army.WorldPos.X, 0f, army.WorldPos.Z);
        int frame = 0;
        await TrailerShotRunner.Film(game, "march", 60, _ =>
        {
            var at = from + new Vector3(0.6f, 0f, 1f) * (0.03f * frame++);
            view.SetCameraView(from + new Vector3(0f, 0f, 1f), 9f);
            view.UpdateArmyVisualPos(army.Id, at with { Y = MapRelief.HeightAt(at.X, at.Z) + 0.035f });
        });
    }
}
