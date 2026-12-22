using Godot;
using OverTheVeil.Campaign;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>Films the campaign screen with its interface in every state a player meets, to review it before and after a change.</summary>
public static class TrailerCampaignUiShot
{
    public static async Task RunAsync(GameStateNode game)
    {
        game.State.StartNewCampaign(Alliance.Entente);
        game.ResetCampaign();
        var sim = game.EnsureCampaign();
        SceneRouter.GoToCampaign(game);
        await game.WaitFrames(20);
        var screen = (CampaignScreen)game.GetTree().CurrentScene;
        var view = screen.GetChildren().OfType<CampaignView>().First();
        async Task Show(string name, string cityId, float zoom)
        {
            var c = EuropeMapData.GetCity(cityId);
            await TrailerShotRunner.Film(game, name, 40, _ => view.SetCameraView(new Vector3(c.X, 0f, c.Z), zoom));
        }

        await Show("start", "metz", 44f);
        await Show("start_close", "metz", 16f);
        screen.OnArmyClicked("ent_1");
        await Show("army", "verdun", 22f);
        var metz = EuropeMapData.GetCity("metz");
        await TrailerShotRunner.Film(game, "odds", 40, _ =>
        {
            view.SetCameraView(new Vector3(metz.X, 0f, metz.Z), 18f);
            screen.OnTerrainHovered(new Vector3(metz.X, 0f, metz.Z));
        });

        // Armies of every size, side by side
        int n = 0;
        foreach (var (size, x) in new[] { (1, -9f), (3, -5f), (5, -1f), (8, 3f) })
        {
            var army = new Army($"size_{n++}", $"{size} regiments", Alliance.Entente, Nation.France, "paris") { WorldPos = new SectorPoint(x + metz.X, metz.Z + 7f), GarrisonedCityId = null };
            string[] ids = { "fr_poilu", "fr_canon75", "fr_chasseurs", "fr_poilu", "fr_cuirassiers", "fr_templars", "fr_poilu", "fr_canon75" };
            for (int i = 0; i < size; i++) army.Regiments.Add(new Regiment(ids[i]));
            sim.Armies.Add(army);
        }
        screen.RefreshAll();
        await TrailerShotRunner.Film(game, "sizes", 40, _ => view.SetCameraView(new Vector3(metz.X - 3f, 0f, metz.Z + 6f), 20f));
        await TrailerShotRunner.Film(game, "sizes_far", 40, _ => view.SetCameraView(new Vector3(metz.X - 3f, 0f, metz.Z + 3f), 44f));

        FortWorks.Shell(sim.Provinces.GetCity("verdun"), 0.65f);
        screen.OnCityClicked("verdun");
        await Show("shelled", "verdun", 14f);
        screen.OnCityClicked("paris");
        await Show("capital", "paris", 22f);

        screen.OnArmyClicked("ent_1");
        sim.TryMoveFreeRoam("ent_1", new SectorPoint(metz.X, metz.Z));
        screen.RefreshAll();
        await Show("battle", "metz", 22f);
        GD.Print($"[Trailer] pending clash: {sim.PendingClash is not null}");
    }
}
