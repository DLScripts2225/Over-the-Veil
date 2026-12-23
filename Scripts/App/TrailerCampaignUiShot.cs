using Godot;
using OverTheVeil.Campaign;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>Films the campaign screen with its interface in every state a player meets, to review it before and after a change.</summary>
public static class TrailerCampaignUiShot
{
    // The next turns: the report, a line of it clicked, and the armies called up with the keys as a player would.
    private static async Task TurnsAsync(GameStateNode game, CampaignScreen screen, CampaignView view)
    {
        var sim = game.EnsureCampaign();
        void Press(Key key)
        {
            foreach (bool down in new[] { true, false }) screen.GetViewport().PushInput(new InputEventKey { Keycode = key, Pressed = down }, true);
        }
        for (int turn = 0; turn < 4 && !sim.IsCampaignOver; turn++)
        {
            Press(Key.Enter);
            GD.Print($"[Trailer] turn {game.State.Turn}: {string.Join(" / ", sim.Report!.News.Select(n => n.Text))}");
            if (sim.PendingClash is not null)
            {
                sim.ResolvePendingAuto();
                screen.RefreshAll();
            }
            await TrailerShotRunner.Film(game, $"report{turn}", 40, _ => { });
        }
        Press(Key.Tab);
        await TrailerShotRunner.Film(game, "next_army", 40, _ => { });
        Press(Key.F1);
        await TrailerShotRunner.Film(game, "manual", 30, _ => { });
        var manual = screen.FindChildren("FieldManualModal", "", true, false).OfType<UI.FieldManualModal>().First();
        manual.Open(3);
        await TrailerShotRunner.Film(game, "manual_battle", 30, _ => { });
        manual.Open(4);
        await TrailerShotRunner.Film(game, "manual_veil", 30, _ => { });
        Press(Key.F1);
        Press(Key.Escape);
        await TrailerShotRunner.Film(game, "put_away", 30, _ => { });
        Press(Key.Escape); // lets go of the army
        Press(Key.Escape);
        await TrailerShotRunner.Film(game, "menu", 30, _ => { });
    }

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

        var quickStart = screen.FindChildren("QuickStartModal", "", true, false).OfType<UI.QuickStartModal>().First();
        quickStart.Open();
        await Show("quick_start", "metz", 44f);
        quickStart.Close();
        await Show("start", "metz", 44f);
        screen.GetViewport().PushInput(new InputEventMouseMotion { Position = new Vector2(290f, 27f), GlobalPosition = new Vector2(290f, 27f) }, true);
        await Show("goal_tip", "metz", 26f);
        await Show("start_close", "metz", 16f);
        screen.OnArmyClicked("ent_1");
        await Show("army", "verdun", 22f);
        void PressRecruit()
        {
            var button = screen.FindChildren("*", nameof(Button), true, false).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text is "Recruit" or "Close");
            var at = button.GetGlobalRect().GetCenter();
            foreach (bool down in new[] { true, false })
                screen.GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at }, true);
        }
        PressRecruit();
        await Show("recruit", "verdun", 22f);
        PressRecruit();
        var metz = EuropeMapData.GetCity("metz");
        await TrailerShotRunner.Film(game, "odds", 40, _ =>
        {
            view.SetCameraView(new Vector3(metz.X, 0f, metz.Z), 18f);
            screen.OnTerrainHovered(new Vector3(metz.X, 0f, metz.Z));
        });

        // Armies of every size, side by side
        int n = 0;
        var tours = EuropeMapData.GetCity("tours");
        string[] french = { "fr_poilu", "fr_canon75", "fr_chasseurs", "fr_poilu", "fr_cuirassiers", "fr_templars", "fr_poilu", "fr_canon75" };
        string[] british = { "gb_tommy", "gb_markiv", "gb_sappers", "gb_vickers", "gb_mistwalkers", "gb_tommy", "gb_tommy", "gb_tommy" };
        string[] austrian = { "ah_landwehr", "ah_golem", "ah_bosniaks", "ah_skoda", "ah_muddead", "ah_landwehr" };
        foreach (var (size, x, nation, ids) in new[]
                 { (1, -6f, Nation.France, french), (3, -3f, Nation.France, french), (5, 0f, Nation.France, french), (8, 3.2f, Nation.Britain, british), (6, 6.6f, Nation.AustriaHungary, austrian) })
        {
            var army = new Army($"size_{n++}", $"{size} regiments", nation == Nation.AustriaHungary ? Alliance.CentralPowers : Alliance.Entente, nation, "paris")
            {
                WorldPos = new SectorPoint(tours.X + x, tours.Z + 2.6f), GarrisonedCityId = null,
            };
            for (int i = 0; i < size; i++) army.Regiments.Add(new Regiment(ids[i], n == 2 ? 3 : null));
            if (n == 3) (army.IsEntrenched, army.CarriedMunitions) = (true, 10);
            sim.Armies.Add(army);
        }
        screen.RefreshAll();
        await TrailerShotRunner.Film(game, "sizes", 40, _ => view.SetCameraView(new Vector3(tours.X + 0.5f, 0f, tours.Z + 1.8f), 18f));
        await TrailerShotRunner.Film(game, "sizes_far", 40, _ => view.SetCameraView(new Vector3(metz.X - 3f, 0f, metz.Z + 3f), 74f));

        FortWorks.Shell(sim.Provinces.GetCity("verdun"), 0.65f);
        screen.OnCityClicked("verdun");
        await Show("shelled", "verdun", 14f);
        screen.OnCityClicked("paris");
        await Show("capital", "paris", 22f);

        // Every badge a city can wear, and queues in its panel
        var paris = sim.Provinces.GetCity("paris");
        game.State.AddBundle(Alliance.Entente, new ResourceBundle(3000, 3000, 3000, 3000, 3000, 3000));
        sim.TryQueueBuilding("paris", BuildingType.Barracks);
        sim.TryQueueBuilding("paris", BuildingType.FieldHospital);
        sim.TryQueueCityRecruit("paris", "fr_poilu");
        sim.TryQueueCityRecruit("paris", "fr_canon75");
        sim.TryRepairFort("verdun");
        sim.Provinces.GetProvince(paris.Def.ProvinceId).PublicOrder = 34;
        screen.RefreshAll();
        await Show("queues", "paris", 22f);
        screen.HideProvincePanel();
        await Show("badges", "reims", 20f);

        screen.OnArmyClicked("ent_1");
        sim.TryMoveFreeRoam("ent_1", new SectorPoint(metz.X, metz.Z));
        screen.RefreshAll();
        await Show("battle", "metz", 22f);

        // The fullest window there can be
        if (sim.PendingClash is { } clash)
        {
            foreach (var (armyId, ids) in new[] { (clash.AttackerArmyId, french), (clash.DefenderArmyId, new[] { "de_infanterie", "de_sturm", "de_minenwerfer", "de_ironhex", "de_alchemists", "ah_golem", "ah_skoda", "ah_muddead" }) })
            {
                var army = sim.ArmyById(armyId)!;
                army.Regiments.Clear();
                foreach (var id in ids) army.Regiments.Add(new Regiment(id, Math.Max(1, UnitRoster.Get(id).ModelCount * (army.Regiments.Count + 2) / 9)));
            }
            screen.RefreshAll();
            await Show("battle_full", "metz", 22f);
            sim.ResolvePendingAuto();
        }
        screen.RefreshAll();
        await TurnsAsync(game, screen, view);
    }
}
