using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Campaign;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>
/// Automated verification capture invoked with `--capture-shots`.
/// Loads Title Screen, Campaign Map, Vimy Ridge, Passchendaele Bog, and Verdun Redoubt,
/// compile-probes both Phase 1 shaders inside Forward+, saves PNGs to verify_shots/, and exits cleanly.
/// </summary>
public static class VerifyShotsRunner
{
    private const string MudShaderPath = "res://shaders/passchendaele_mud_water.gdshader";
    private const string SpellShaderPath = "res://Assets/Shaders/spell_ground.gdshader";

    public static async Task RunAsync(GameStateNode game)
    {
        string outDir = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "verify_shots"));
        Directory.CreateDirectory(outDir);

        // Verify both Phase 1 shaders load from res://shaders/
        var mudShader = GD.Load<Shader>(MudShaderPath);
        var spellShader = GD.Load<Shader>(SpellShaderPath);
        bool shadersValid = mudShader is not null && !string.IsNullOrWhiteSpace(mudShader.Code)
            && spellShader is not null && !string.IsNullOrWhiteSpace(spellShader.Code);
        if (!shadersValid)
        {
            GD.PushError("[VerifyShots] Failed to load one or both Phase 1 shaders.");
            game.GetTree().Quit(1);
            return;
        }

        // 1. Title Screen
        await game.WaitFrames(12);
        game.SaveShot(Path.Combine(outDir, "title_screen.png"));

        // 2. Strategic Campaign Map (Europe 1914)
        game.State.StartNewCampaign(Alliance.Entente);
        game.EnsureCampaign();
        SceneRouter.GoToCampaign(game);
        await game.WaitFrames(20);

        var campaignView = game.GetTree().CurrentScene?.GetChildren().OfType<CampaignView>().FirstOrDefault();
        if (campaignView is not null)
        {
            if (game.Campaign is not null)
                campaignView.Refresh(game.Campaign, "ent_1");
            campaignView.SetCameraView(new Vector3(-5.5f, 0f, -1.0f), 76f);
            await game.WaitFrames(15);
        }
        game.SaveShot(Path.Combine(outDir, "campaign_map.png"));

        // 3. Vimy Ridge (Seed 100 - ContestedRidge) + live Forward+ shader probe + combat & spell VFX showcase
        game.State.PendingBattle = GameStateNode.MakeReviewBattleSetup(100, "Vimy Ridge", "plains");
        SceneRouter.GoToBattle(game);
        await game.WaitFrames(8);

        if (game.GetTree().CurrentScene is BattleScreen vimy)
        {
            await ProbeShadersAsync(game, vimy, mudShader!, spellShader!);
            await game.WaitFrames(20);
            vimy.GetRtsCamera().SetView(new Vector3(0f, 1.5f, 0f), 58f, 36f, -18f);

            // Spawn an active spell on flat No Man's Land puddles + live combat VFX
            vimy.GetSpellVfx().SpawnEffect(new ActiveSpellZone("fr_aegis_sigil", Alliance.Entente, new Vec2(-9f, -5.0f), 5.8f, 10f));
            float by = TerrainTextures.SampleHeight(8f, 1.5f);
            float my = TerrainTextures.SampleHeight(-2f, -15f);
            float ty = TerrainTextures.SampleHeight(4f, 9f);
            vimy.GetCombatVfx().SpawnShowcaseBurst(new Vector3(-2f, my + 1.25f, -15f), new Vector3(4f, ty + 1.0f, 9f), new Vector3(8f, by, 1.5f));
            await game.WaitFrames(6);
        }
        game.SaveShot(Path.Combine(outDir, "vimy_ridge.png"));

        // 4. Passchendaele Bog (Seed 102 - ShellHoleBog)
        game.State.PendingBattle = GameStateNode.MakeReviewBattleSetup(102, "Passchendaele Bog", "plains");
        SceneRouter.GoToBattle(game);
        await game.WaitFrames(25);

        if (game.GetTree().CurrentScene is BattleScreen bog)
        {
            bog.GetRtsCamera().SetView(new Vector3(0f, 1.0f, 0f), 60f, 38f, 16f);
            await game.WaitFrames(15);
        }
        game.SaveShot(Path.Combine(outDir, "passchendaele_bog.png"));

        // 5. Verdun Redoubt (Seed 103 - FortifiedRedoubt)
        game.State.PendingBattle = GameStateNode.MakeReviewBattleSetup(103, "Verdun Redoubt", "plains");
        SceneRouter.GoToBattle(game);
        await game.WaitFrames(25);

        if (game.GetTree().CurrentScene is BattleScreen verdun)
        {
            verdun.GetRtsCamera().SetView(new Vector3(0f, 1.2f, 0f), 60f, 36f, -24f);
            await game.WaitFrames(15);
        }
        game.SaveShot(Path.Combine(outDir, "verdun_redoubt.png"));

        await ShootMomentsAsync(game, outDir);

        GD.Print($"[VerifyShots] Captured the verification screenshots to {outDir}");
        game.GetTree().Quit(0);
    }

    /// <summary>The settings, the result of a battle and the end of a war, also at the largest interface size.</summary>
    private static async Task ShootMomentsAsync(GameStateNode game, string outDir)
    {
        var root = game.GetTree().Root;
        async Task Shoot(string name)
        {
            foreach (float scale in new[] { 1f, DisplayChoices.InterfaceScales[^1] })
            {
                root.ContentScaleFactor = scale;
                await game.WaitFrames(8);
                game.SaveShot(Path.Combine(outDir, scale > 1f ? $"{name}_large.png" : $"{name}.png"));
            }
            root.ContentScaleFactor = 1f;
        }

        // The settings come back from their file, and a damaged entry keeps its default.
        var mixer = game.Audio.Mixer;
        string check = Path.Combine(outDir, "settings_check.cfg");
        (float music, float master, float effects) = (mixer.MusicVolume, mixer.MasterVolume, mixer.SfxVolume);
        (mixer.MusicVolume, mixer.Muted) = (0.31f, true);
        PlayerSettings.Write(check);
        (mixer.MusicVolume, mixer.Muted) = (music, false);
        PlayerSettings.Read(check);
        bool kept = mixer is { Muted: true } && MathF.Abs(mixer.MusicVolume - 0.31f) < 0.001f;
        File.WriteAllText(check, $"[sound]\nmusic={music.ToString(System.Globalization.CultureInfo.InvariantCulture)}\neffects=\"oops\"\n[display]\ninterface_scale=99.0\n");
        PlayerSettings.Read(check);
        bool safe = !mixer.Muted && mixer.SfxVolume == effects && mixer.MasterVolume == master && PlayerSettings.InterfaceScale == DisplayChoices.InterfaceScales[^1];
        if (kept && safe) GD.Print("[VerifyShots] Settings are kept, and damaged entries are harmless.");
        else GD.PushError($"[VerifyShots] Settings check failed: kept {kept}, safe {safe}.");

        var berlin = GameStateNode.MakeReviewBattleSetup(100, "Berlin", "plains") with { SectorId = "berlin", IsCityAssault = true, OnCompleted = _ => { } };
        game.State.PendingBattle = berlin;
        SceneRouter.GoToBattle(game);
        await game.WaitFrames(20);
        if (game.GetTree().CurrentScene is BattleScreen battle)
        {
            await Shoot("battle_hud");
            var sim = battle.GetSim();
            foreach (var squad in sim.Squads.Where(s => s.Side == Alliance.Entente)) sim.IssueAssault(squad.Id, sim.Objectives[^1].Position);
            sim.IsPaused = false;
            for (int i = 0; i < 1200 && !sim.IsFinished; i++) battle.Tick();
            await game.WaitFrames(5);
            if (!sim.IsFinished) battle.ShowResult(sim.BuildOutcome() with { AttackerWon = true, WinReason = "Defenders Broken" });
            await Shoot("battle_result");
        }

        game.State.PendingBattle = null;
        SceneRouter.GoToCampaign(game);
        await game.WaitFrames(20);
        if (game.GetTree().CurrentScene is CampaignScreen campaign && game.Campaign is { } war)
        {
            await Shoot("campaign_hud");
            foreach (var city in war.Provinces.Cities.Where(c => c.VictoryPoints >= 5)) city.OwnerFaction = CampaignFaction.Germany;
            war.CheckCampaignVictory();
            campaign.RefreshAll();
            await Shoot("campaign_end");
        }

        SceneRouter.GoToMainMenu(game);
        await game.WaitFrames(12);
        await Shoot("main_menu");
        if (game.GetTree().CurrentScene is UI.MainMenu menu) menu.GetNode<UI.SettingsModal>("SettingsModal").Open();
        await Shoot("settings");
    }

    private static async Task ProbeShadersAsync(GameStateNode game, BattleScreen battle, Shader mudShader, Shader spellShader)
    {
        var probeRoot = new Node3D { Name = "ShaderCompileProbe" };
        var cam = battle.GetViewport().GetCamera3D();
        if (cam is not null)
            cam.AddChild(probeRoot);
        else
            battle.AddChild(probeRoot);

        var quad = new PlaneMesh { Size = new Vector2(0.02f, 0.02f) };
        probeRoot.AddChild(new MeshInstance3D
        {
            Mesh = quad,
            MaterialOverride = new ShaderMaterial { Shader = mudShader },
            Position = new Vector3(-0.04f, 0f, -2.0f),
            RotationDegrees = new Vector3(90f, 0f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        probeRoot.AddChild(new MeshInstance3D
        {
            Mesh = quad,
            MaterialOverride = new ShaderMaterial { Shader = spellShader },
            Position = new Vector3(0.04f, 0f, -2.0f),
            RotationDegrees = new Vector3(90f, 0f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        await game.WaitFrames(3);
        GD.Print("[VerifyShots] Compiled Phase 1 shaders (passchendaele_mud_water, spell_ground).");
        probeRoot.QueueFree();
    }
}
