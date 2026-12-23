using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>
/// `--capture-orders`: selects, previews and gives orders with real mouse events, and saves pictures of the order
/// lines, the cover preview and a squad in a shell hole to verify_shots/.
/// </summary>
public static class OrderShotRunner
{
    public static bool Requested() => OS.GetCmdlineUserArgs().Contains("--capture-orders");

    public static async Task RunAsync(GameStateNode game)
    {
        string outDir = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "verify_shots"));
        Directory.CreateDirectory(outDir);
        game.State.PendingBattle = GameStateNode.MakeReviewBattleSetup(102, "Passchendaele Bog", "plains") with
        {
            AttackerRegiments = new BattleRegimentSpec[] { new("fr_poilu", 28), new("fr_poilu", 28), new("fr_poilu", 28), new("fr_canon75", 4) },
        };
        await game.WaitFrames(5);
        SceneRouter.GoToBattle(game);
        await game.WaitFrames(30);
        if (game.GetTree().CurrentScene is not BattleScreen battle) { game.GetTree().Quit(1); return; }

        var sim = battle.GetSim();
        sim.AiOverride = (_, _) => { };
        var cam = battle.GetRtsCamera();
        var mine = sim.Squads.Where(s => s.Side == Alliance.Entente && s.Def.Id == "fr_poilu").ToList();
        void Look(Vec2 at, float distance, float pitch, float yaw) =>
            cam.SetView(new Vector3(at.X, TerrainTextures.SampleHeight(at.X, at.Z) + 0.5f, at.Z), distance, pitch, yaw);
        Vector2 Screen(Vec2 at) => cam.Camera.UnprojectPosition(new Vector3(at.X, TerrainTextures.SampleHeight(at.X, at.Z), at.Z));
        void Shot(string name) => game.SaveShot(Path.Combine(outDir, name));
        async Task Click(Vector2 at, MouseButton button)
        {
            battle.PointerOverride = at;
            foreach (bool down in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton
                {
                    ButtonIndex = button, Pressed = down, Position = at, GlobalPosition = at,
                    ButtonMask = down ? button == MouseButton.Left ? MouseButtonMask.Left : MouseButtonMask.Right : 0,
                });
                await game.WaitFrames(3);
            }
        }

        var hole = TerrainField.Craters.Where(c => MathF.Abs(c.X) < 18f && c.Z is > -12f and < 4f && ShellHole.At(sim, new Vec2(c.X, c.Z)) is not null
                && OrderPlanner.TrenchAt(sim, new Vec2(c.X, c.Z)) is null)
            .OrderByDescending(c => MathF.Min(c.Radius, 3.2f)).First();
        var middle = new Vec2(hole.X, hole.Z);
        GD.Print($"[Orders] hole at {hole.X:0.0},{hole.Z:0.0} radius {hole.Radius:0.0}");

        // Hover and select a squad by one of its men, then look at the preview over the hole.
        Look(mine[0].Position, 34f, 42f, 20f);
        await game.WaitFrames(10);
        await Click(Screen(mine[0].Position), MouseButton.Left);
        GD.Print($"[Orders] squad selected by a click: {cam.IsInsideTree() && battle.IsSelected(mine[0].Id)}");
        Shot("orders_selected.png");
        Look(middle, 40f, 45f, 20f);
        await game.WaitFrames(10);
        battle.PointerOverride = Screen(middle + new Vec2(0.8f, 0.4f));
        await game.WaitFrames(12);
        Shot("orders_cover_preview.png");
        await Click(Screen(middle + new Vec2(0.8f, 0.4f)), MouseButton.Right);
        GD.Print($"[Orders] sent {mine[0].TargetPos.DistanceTo(middle):0.00} m from the middle of the hole");

        battle.SelectSquads(mine.Select(s => s.Id).Skip(1));
        var open = middle + new Vec2(middle.X > 0f ? -12f : 12f, 4f);
        Look(middle, 58f, 45f, 20f);
        await game.WaitFrames(10);
        battle.PointerOverride = Screen(open);
        await game.WaitFrames(12);
        Shot("orders_group_preview.png");
        await Click(Screen(open), MouseButton.Right);
        battle.SelectSquads(mine.Select(s => s.Id));
        battle.PointerOverride = new Vector2(5f, 300f);
        await game.WaitFrames(5);
        Look((mine[0].Position + middle) * 0.5f, 62f, 50f, 20f);
        await game.WaitFrames(10);
        Shot("orders_lines.png");

        // Let them get there and settle.
        sim.IsPaused = false;
        for (int i = 0; i < 1800 && (mine[0].Position.DistanceTo(middle) > 0.6f || i < 200); i++) { battle.Tick(); if (i % 4 == 0) await game.WaitFrames(1); }
        for (int i = 0; i < 400; i++) { battle.Tick(); if (i % 4 == 0) await game.WaitFrames(1); }
        battle.SelectSquads(Array.Empty<string>());
        await game.WaitFrames(5);
        GD.Print($"[Orders] arrived {mine[0].Position.DistanceTo(middle):0.00} m from the middle: {SquadText.Status(mine[0])}, {SquadText.Protection(mine[0], sim.Rules)}");
        Look(middle, 11f, 32f, 35f);
        await game.WaitFrames(10);
        Shot("orders_shell_hole.png");
        Look(middle, 13f, 24f, 200f);
        await game.WaitFrames(10);
        Shot("orders_shell_hole_back.png");

        // Guns: selecting them shows the range and arms nothing.
        var guns = sim.Squads.First(s => s.Side == Alliance.Entente && s.Def.Has(UnitTrait.Artillery));
        battle.SelectSquads(new[] { guns.Id });
        Look(guns.Position, 40f, 42f, 20f);
        await game.WaitFrames(12);
        Shot("orders_guns.png");
        game.GetTree().Quit(0);
    }
}
