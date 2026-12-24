using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Campaign;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>
/// One continuous, unstaged trailer shot: recruit, march on Metz, capture two trench sectors with that army,
/// watch the city change hands, then keep playing turns until the campaign is won.
/// </summary>
public static class TrailerConquestShot
{
    private const string ArmyId = "ent_1", CityId = "metz";

    public static async Task RunAsync(GameStateNode game)
    {
        game.State.StartNewCampaign(Alliance.Entente);
        game.ResetCampaign();
        var campaign = game.EnsureCampaign();
        var plan = new FrontAdvancePlan(game.State, campaign);
        plan.PrepareAttack(ArmyId, CityId); // one regiment a turn: attacking at once would be hopeless
        var (screen, view) = await OpenCampaignAsync(game);

        TrailerShotRunner.SetHud(screen, false);
        await TrailerShotRunner.Film(game, "metz_before", 75, t => MetzCamera(view, t));
        TrailerShotRunner.SetHud(screen, true);
        await MarchAsync(game, screen, view, campaign);
        if (campaign.PendingClash is null) throw new InvalidOperationException("The march on Metz did not start a battle.");

        var battle = await TrailerShotRunner.LoadBattleAsync(game, campaign.CreateBattleSetup());
        await CaptureSectorsAsync(game, battle);

        // Same hand-over as the battle screen's "Return to Campaign" button.
        game.State.PendingBattle!.OnCompleted!(battle.GetSim().BuildOutcome());
        game.State.PendingBattle = null;
        GD.Print($"[Trailer] metz owner={campaign.Provinces.GetCity(CityId).OwnerAlliance}");
        (screen, view) = await OpenCampaignAsync(game);
        TrailerShotRunner.SetHud(screen, false);
        await TrailerShotRunner.Film(game, "metz_after", 105, t => MetzCamera(view, t));

        for (int turn = 0; turn < 45 && !campaign.IsCampaignOver; turn++)
        {
            plan.PlayTurn();
            screen.RefreshAll();
            string mark = campaign.IsCampaignOver ? "campaign_won" : $"turn_{game.State.Turn}";
            await TrailerShotRunner.Film(game, mark, campaign.IsCampaignOver ? 60 : 20, _ => view.SetCameraView(new Vector3(1f, 0f, 1f), 44f));
        }
        foreach (var line in plan.BattleLog) GD.Print($"[Trailer] {line}");
        int cities = campaign.Provinces.Cities.Count(c => c.OwnerAlliance == Alliance.Entente);
        GD.Print($"[Trailer] campaign winner={campaign.Winner} turn={game.State.Turn} cities={cities}");
    }

    private static async Task<(CampaignScreen, CampaignView)> OpenCampaignAsync(GameStateNode game)
    {
        SceneRouter.GoToCampaign(game);
        await game.WaitFrames(20);
        var screen = (CampaignScreen)game.GetTree().CurrentScene;
        return (screen, screen.GetChildren().OfType<CampaignView>().First());
    }

    private static void MetzCamera(CampaignView view, float _) => view.SetCameraView(new Vector3(-2.5f, 0f, -2.2f), 17f);

    private static async Task MarchAsync(GameStateNode game, CampaignScreen screen, CampaignView view, CampaignSim campaign)
    {
        void Camera() => view.SetCameraView(new Vector3(-3.6f, 0f, -2.2f), 15f);
        screen.OnArmyClicked(ArmyId);
        int frame = 0;
        await TrailerShotRunner.Film(game, "recruit", 105, _ =>
        {
            Camera();
            int next = frame / 15 - 1;
            if (frame++ % 15 == 0 && next >= 0 && next < FrontAdvancePlan.OpeningRecruits.Length)
            {
                campaign.TryRecruit(ArmyId, FrontAdvancePlan.OpeningRecruits[next]);
                screen.RefreshAll();
            }
        });
        var metz = FrontAdvancePlan.PointOf(CityId);
        await TrailerShotRunner.Film(game, "orders", 90, _ => { Camera(); screen.OnTerrainHovered(new Vector3(metz.X, 0f, metz.Z)); });
        screen.OnCityRightClicked(CityId);
        await TrailerShotRunner.Film(game, "march", 105, _ => Camera());
    }

    private static async Task CaptureSectorsAsync(GameStateNode game, BattleScreen battle)
    {
        var sim = battle.GetSim();
        var cam = battle.GetRtsCamera();
        var fronts = sim.Objectives.Where(o => o.Kind == ObjectiveKind.FrontSector).ToList();
        var mine = sim.Squads.Where(s => s.Side == Alliance.Entente && !s.Def.Has(UnitTrait.Artillery)).ToList();

        var first = fronts[FrontAdvancePlan.FirstSector];
        var second = fronts[FrontAdvancePlan.SecondSector];
        foreach (var sq in mine) sim.IssueAssault(sq.Id, first.Position);
        battle.SelectSquads(mine.Select(s => s.Id));
        await TrailerShotRunner.Film(game, "plan", 75, t => cam.SetView(new Vector3(MathF.Sign(first.Position.X) * 8f, 0f, -14f), Mathf.Lerp(56f, 48f, t), 40f, 180f));

        sim.AiOverride = FrontAdvancePlan.OpeningAssault().AgainstDoctrine();
        sim.SpeedMultiplier = 1f;
        foreach (var lines in battle.GetChildren().OfType<BattleOrderOverlay>()) lines.Visible = false;
        await TrailerShotRunner.Film(game, "advance", 180, t =>
        {
            var alive = mine.Where(s => s.IsCombatEffective).ToList();
            if (alive.Count == 0) return;
            var centre = new Vector3(alive.Average(s => s.Position.X), 1f, alive.Average(s => s.Position.Z));
            cam.SetView(centre, 34f, 26f, 180f + Mathf.Lerp(22f, -10f, t));
        });

        TrailerBattleShots.HideInterface(battle);
        var film = TrailerCamera.Attach(battle);
        foreach (var (sector, name) in new[] { (first, "sector1"), (second, "sector2") })
        {
            await SkipUntilAsync(game, battle, () => sector.CaptureProgress > 0.6f);
            film.Cut();
            float turn = 0f;
            void Orbit() => film.Follow(new Vector2(sector.Position.X, sector.Position.Z), 2f, 18f, 8.5f, 200f - (turn += 0.06f), 38f);
            TrailerShotRunner.Mark(name);
            for (int f = 0; f < 1800 && !sim.IsFinished && sector.Controller != Alliance.Entente; f++)
            {
                Orbit();
                await game.WaitFrames(1);
            }
            TrailerShotRunner.Mark($"{name}_flip");
            for (int f = 0; f < 120; f++) { Orbit(); await game.WaitFrames(1); }
        }
        GD.Print($"[Trailer] conquest: finished={sim.IsFinished} winner={sim.Winner} reason={sim.WinReason} time={sim.ElapsedTime:0}s");
    }

    private static async Task SkipUntilAsync(GameStateNode game, BattleScreen battle, Func<bool> ready)
    {
        var sim = battle.GetSim();
        while (!sim.IsFinished && !ready())
        {
            for (int i = 0; i < 20 && !sim.IsFinished && !ready(); i++) battle.Tick();
            await game.WaitFrames(1);
        }
    }
}
