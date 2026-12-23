using System.Text.Json;
using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Battle.Playtest;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>
/// Plays one 16 against 16 battle between two computer players at normal speed and High quality with no frame cap, and records how
/// long every frame takes (`-- --capture-perf-battle`, see Tools/Perf/run_perf_capture.ps1). Options:
/// `--perf-out=NAME` the folder under artifacts/perf_capture, `--perf-seconds=N` stop early,
/// `--perf-ablate=N` skip to second N, freeze the battle and measure what each effect costs the GPU instead,
/// `--perf-look=UNIT,UNIT` only take a close-up of each of these units.
/// </summary>
public static class PerfCaptureRunner
{
    private const string Flag = "--capture-perf-battle";
    private const int Seed = 16;

    // Sixteen regiments a side. Each side has two batteries, so each also gets the usual two infantry escorts.
    private const string Entente = "fr_poilu*3,gb_tommy*2,fr_chasseurs,gb_vickers*2,fr_canon75*2,gb_markiv*2,fr_templars,fr_cuirassiers,gb_mistwalkers,gb_sappers";
    private const string Central = "de_infanterie*3,ah_landwehr*2,de_sturm*2,ah_bosniaks,de_minenwerfer,ah_skoda,ah_golem*2,de_ironhex,de_alchemists*2,ah_muddead";

    public static readonly PlaytestConfig Battle = new(Entente, Central, Seed: Seed, MapMode: PlaytestMapMode.Varied,
        Rules: new BattleRulesConfig(AllowSyntheticReserves: false));

    public static bool Requested() => OS.GetCmdlineUserArgs().Contains(Flag);

    private static string? Option(string name) =>
        OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith($"--perf-{name}="))?[$"--perf-{name}=".Length..];

    public static async Task RunAsync(GameStateNode game)
    {
        string folder = Path.Combine(ProjectSettings.GlobalizePath("res://"), "artifacts", "perf_capture", Option("out") ?? "run");
        int exit = 0;
        try
        {
            Directory.CreateDirectory(folder);
            await game.WaitFrames(5);
            var tree = game.GetTree();
            tree.Root.Borderless = true;
            tree.Root.AlwaysOnTop = true;
            tree.Root.Size = new Vector2I(1920, 1080);
            tree.Root.Position = Vector2I.Zero;
            GraphicsSettings.SetQuality(GraphicsQuality.High, tree, save: false);
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            Engine.MaxFps = 0;

            PlaytestWatch.Pending = Battle;
            game.State.PendingBattle = PlaytestWatch.CreateSetup(Battle);
            SceneRouter.GoToBattle(game);
            await game.WaitFrames(30);
            var battle = (BattleScreen)tree.CurrentScene;

            if (Option("look") is { } units) await LookAsync(game, battle, units.Split(','), folder);
            else if (Option("ablate") is { } second) await PerfAblation.RunAsync(game, battle, float.Parse(second), folder);
            else await RecordAsync(game, battle, folder);
            game.State.PendingBattle = null;
        }
        catch (Exception ex)
        {
            GD.PushError($"[Perf] failed: {ex}");
            exit = 1;
        }
        game.GetTree().Quit(exit);
    }

    private static async Task LookAsync(GameStateNode game, BattleScreen battle, string[] units, string folder)
    {
        for (int i = 0; i < 90; i++) battle.Tick(); // three seconds in, so that they move
        foreach (var unit in units)
        {
            var at = battle.GetSim().Squads.First(s => s.Def.Id == unit).Position;
            battle.GetRtsCamera().SetView(new Vector3(at.X, TerrainTextures.SampleHeight(at.X, at.Z) + 1f, at.Z), 11f, 24f, 40f);
            await game.WaitFrames(30);
            game.SaveShot(Path.Combine(folder, $"look_{unit}.png"));
        }
    }

    private static async Task RecordAsync(GameStateNode game, BattleScreen battle, string folder)
    {
        var sim = battle.GetSim();
        var camera = new PerfCamera(battle);
        camera.Update(0f);
        GD.Print("[Perf] READY"); // the screen recorder starts now
        await game.ToSignal(game.GetTree().CreateTimer(4.0), SceneTreeTimer.SignalName.Timeout);

        float limit = Option("seconds") is { } s ? float.Parse(s) : float.MaxValue;
        var recorder = new PerfRecorder(battle, () => camera.Shot);
        PerfProbe.Enabled = true;
        game.GetTree().Root.AddChild(recorder);
        double startedAt = Time.GetUnixTimeFromSystem();
        GD.Print($"[Perf] START {startedAt:0.000}");
        sim.SetSpeed(1f);

        while (!sim.IsFinished && sim.ElapsedTime < limit)
        {
            await game.WaitFrames(1);
            camera.Update((float)game.GetProcessDeltaTime());
        }
        PerfProbe.Enabled = false;
        recorder.ProcessMode = Node.ProcessModeEnum.Disabled;
        GD.Print($"[Perf] END battle {sim.ElapsedTime:0.0} s, {recorder.Frames} frames, winner {sim.Winner}, {sim.WinReason}");
        recorder.Save(folder);

        var window = game.GetTree().Root;
        File.WriteAllText(Path.Combine(folder, "info.json"), JsonSerializer.Serialize(new
        {
            startedAt,
            seed = sim.Setup.BattleSeed,
            layout = sim.Layout.Archetype.ToString(),
            resolution = $"{window.Size.X}x{window.Size.Y}",
            quality = GraphicsSettings.Current.ToString(),
            renderer = RenderingServer.GetCurrentRenderingMethod(),
            gpu = RenderingServer.GetVideoAdapterName(),
            cpu = OS.GetProcessorName(),
            debugBuild = OS.IsDebugBuild(),
            vsync = DisplayServer.WindowGetVsyncMode().ToString(),
            maxFps = Engine.MaxFps,
            finished = sim.IsFinished,
            battleSeconds = sim.ElapsedTime,
            winner = sim.Winner?.ToString(),
            reason = sim.WinReason,
            squads = sim.Squads.GroupBy(q => q.Side).ToDictionary(g => g.Key.ToString(), g => new { squads = g.Count(), escorts = g.Count(q => q.IsEscort), men = g.Sum(q => q.Def.ModelCount) }),
        }, new JsonSerializerOptions { WriteIndented = true }));
        await game.ToSignal(game.GetTree().CreateTimer(4.0), SceneTreeTimer.SignalName.Timeout); // the result stays on the film
    }
}
