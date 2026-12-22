using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Battle.Playtest;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>
/// The trailer's cinematic battle takes, filmed at ground level without the interface. The battles run by themselves;
/// only the armies, the spell Aether and the moment each spell is cast are staged.
/// </summary>
public static class TrailerBattleShots
{
    private sealed class Stage(GameStateNode game, BattleScreen battle, Alliance side)
    {
        public readonly BattleSim Sim = battle.GetSim();
        public readonly TrailerCamera Cam = TrailerCamera.Attach(battle);
        public float Front => side == Alliance.Entente ? 0f : 180f; // camera yaw that faces the attackers

        public SquadState? Mine(string unitId) => Sim.Squads.FirstOrDefault(s => s.Side == side && s.Def.Id == unitId && s.IsAlive);

        /// <summary>Lets the battle run unseen, but still rendered, until <paramref name="ready"/> or a time limit.</summary>
        public async Task RunUntilAsync(Func<bool> ready, float maxSeconds)
        {
            float end = Sim.ElapsedTime + maxSeconds;
            while (!Sim.IsFinished && !ready() && Sim.ElapsedTime < end) await game.WaitFrames(1);
        }

        public async Task FollowAsync(string name, SquadState? sq, int frames, Func<float, Lens> lens)
        {
            if (sq is null) { GD.Print($"[Trailer] no subject for {name}"); return; }
            Cam.Cut();
            await TrailerShotRunner.Film(game, name, frames, t => Aim(sq.Position, lens(t)));
        }

        public async Task SpellAsync(string spell, SquadState? victim, Func<float, Lens> lens)
        {
            if (victim is null) { GD.Print($"[Trailer] no target for {spell}"); return; }
            Sim.Aether.Add(side, 100f);
            var spot = victim.Position;
            bool cast = false;
            Cam.Cut();
            await TrailerShotRunner.Film(game, spell, 120, t =>
            {
                if (!cast && t > 0.1f) { cast = true; GD.Print($"[Trailer] cast {spell}: {Sim.TryCastSpell(side, spell, spot)}"); }
                Aim(spot, lens(t));
            });
        }

        public SquadState? NearestEnemy(Func<SquadState, bool>? filter = null) => Sim.Squads
            .Where(s => s.Side != side && s.IsCombatEffective && !s.Def.Has(UnitTrait.Artillery) && (filter?.Invoke(s) ?? true))
            .OrderBy(s => Sim.Squads.Where(m => m.Side == side && m.IsAlive).Min(m => m.Position.DistanceTo(s.Position)))
            .FirstOrDefault();

        private void Aim(Vec2 p, Lens l) => Cam.Follow(new Vector2(p.X, p.Z), l.Look, l.Distance, l.Height, Front + l.Yaw, l.Fov);
    }

    /// <summary>One camera setting. Yaw is measured from straight in front of the attackers.</summary>
    private readonly record struct Lens(float Distance, float Height, float Look, float Yaw, float Fov);

    private static float Mix(float a, float b, float t) => Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t));

    private static async Task<Stage> OpenAsync(GameStateNode game, BattleSetup setup)
    {
        var battle = await TrailerShotRunner.LoadBattleAsync(game, setup);
        var side = setup.AttackerAlliance;
        HideInterface(battle);
        var stage = new Stage(game, battle, side);
        var attacker = new PlaytestCommander(side, PlaytestStrategy.AllOutAssault, useSpells: false);
        var defender = new PlaytestCommander(NationInfo.Opponent(side), PlaytestStrategy.Doctrine, useSpells: false);
        stage.Sim.AiOverride = (s, dt) => { attacker.Update(s, dt); defender.Update(s, dt); };
        stage.Sim.SpeedMultiplier = 1f;
        stage.Sim.IsPaused = false;
        return stage;
    }

    /// <summary>Hides HUD, order lines, aiming rings and floating names, which only make sense from the player's camera.</summary>
    internal static void HideInterface(BattleScreen battle)
    {
        battle.SelectSquads(Array.Empty<string>());
        foreach (var layer in battle.GetChildren().OfType<CanvasLayer>()) layer.Visible = false;
        foreach (var node in battle.GetChildren().OfType<Node3D>().Where(n => n is BattleOrderOverlay or ArtilleryController)) node.Visible = false;
        foreach (var label in battle.FindChildren("*", nameof(Label3D), true, false).OfType<Label3D>()) label.Transparency = 1f;
        foreach (var bars in battle.FindChildren("*", "", true, false).OfType<RegimentBars>()) bars.Scale = Vector3.One * 0.001f;
    }

    public static async Task EntenteAsync(GameStateNode game)
    {
        // The charge has a battle of its own: the infantry soon halts to shoot, while the landship is being filmed.
        var s = await OpenAsync(game, TrailerShotRunner.EntenteAttack);
        await s.RunUntilAsync(() => s.Mine("fr_poilu") is not { } men || men.CurrentSpeed > 1.2f && !TerrainMovement.IsCrossingTrench(men.Position.X, men.Position.Z), 12f);
        await s.FollowAsync("charge", s.Mine("fr_poilu"), 90, t => new(Mix(15f, 12.5f, t), 3.6f, 0.9f, Mix(34f, 22f, t), 36f));
        await s.FollowAsync("behind", s.Mine("fr_poilu"), 120, t => new(Mix(17f, 13f, t), 3f, 1.4f, Mix(172f, 185f, t), 38f));

        s = await OpenAsync(game, TrailerShotRunner.EntenteAttack);
        // The landship goes first: it reaches its own front trench within seconds and halts to fire once it is across.
        await s.RunUntilAsync(() => s.Mine("gb_markiv") is { } tank && TerrainMovement.IsCrossingTrench(tank.Position.X, tank.Position.Z), 10f);
        await s.FollowAsync("landship", s.Mine("gb_markiv"), 210, t => new(Mix(12.5f, 10f, t), 4.4f, 1f, Mix(66f, 44f, t), 36f));
        await s.FollowAsync("templars", s.Mine("fr_templars"), 130, t => new(Mix(12f, 9f, t), 1.7f, 1.2f, Mix(38f, 20f, t), 30f));
        // A real order through the normal rules, so the salvo is on film: it needs a loaded battery and shells in store.
        await s.RunUntilAsync(() => s.Mine("fr_canon75") is not { } guns || s.Sim.Artillery.GetBatteryState(guns.Id) == ArtilleryBatteryState.Ready, 25f);
        if (s.Mine("fr_canon75") is { } battery && s.NearestEnemy() is { } mark)
            GD.Print($"[Trailer] salvo: {s.Sim.Artillery.TryOrderFire(s.Sim, battery.Id, ArtilleryFireMode.CreepingBarrage, mark.Position, mark.Position)}");
        await s.FollowAsync("guns", s.Mine("fr_canon75"), 100, t => new(Mix(9f, 7.5f, t), 2.2f, 1.0f, Mix(74f, 60f, t), 38f));
        await s.RunUntilAsync(() => s.Mine("fr_cuirassiers") is not { } riders || riders.CurrentSpeed > 4f && !TerrainMovement.IsCrossingTrench(riders.Position.X, riders.Position.Z), 25f);
        await s.FollowAsync("cavalry", s.Mine("fr_cuirassiers"), 130, t => new(Mix(17f, 12f, t), 2.6f, 1.6f, Mix(48f, 26f, t), 36f));
        await s.SpellAsync("gb_arc_tempest", s.NearestEnemy(), t => new(Mix(24f, 19f, t), 11f, 1f, Mix(30f, 12f, t), 38f));
        await s.SpellAsync("fr_solar_flare", s.NearestEnemy(), t => new(Mix(24f, 19f, t), 11f, 1f, Mix(200f, 185f, t), 38f));
    }

    private static float PlayerDistance(float t) => Mix(52f, 20f, t);

    /// <summary>Not in the trailer: looks regiments ("fr_poilu,gb_tommy") over from close by and from the player's camera, to judge new models.</summary>
    public static async Task ReviewAsync(GameStateNode game, string units)
    {
        var ids = units.Split(',');
        bool central = NationInfo.AllianceOf(UnitRoster.Get(ids[0]).Nation) == Alliance.CentralPowers;
        var s = await OpenAsync(game, (central ? TrailerShotRunner.CentralAttack : TrailerShotRunner.EntenteAttack) with { AttackerRegiments = TrailerShotRunner.Specs(ids) });
        foreach (var unitId in ids) await LookOverAsync(s, unitId);
        foreach (var unitId in ids)
        {
            await s.RunUntilAsync(() => s.Mine(unitId) is not { } u || u.AliveModels < u.Def.ModelCount || u.FireFlashTimer > 0f, 40f);
            await s.FollowAsync("fight_" + unitId, s.Mine(unitId), 120, t => new(Mix(11f, 8f, t), 3f, 0.7f, Mix(60f, 35f, t), 36f));
        }
    }

    private static async Task LookOverAsync(Stage s, string unitId)
    {
        await s.FollowAsync("front_" + unitId, s.Mine(unitId), 60, t => new(Mix(9f, 7f, t), 1.9f, 1.0f, Mix(30f, 12f, t), 32f));
        await s.FollowAsync("side_" + unitId, s.Mine(unitId), 60, t => new(8f, 2.8f, 0.9f, Mix(100f, 75f, t), 34f));
        await s.FollowAsync("player_" + unitId, s.Mine(unitId), 45, t => new(PlayerDistance(t) * 0.695f, PlayerDistance(t) * 0.719f, 0f, 180f, 48f)); // 46 degrees down, like RtsCamera
    }

    public static async Task CentralAsync(GameStateNode game)
    {
        var s = await OpenAsync(game, TrailerShotRunner.CentralAttack);
        await s.FollowAsync("ironhex", s.Mine("de_ironhex"), 90, t => new(Mix(11f, 8.5f, t), 2.4f, 1.2f, Mix(26f, 12f, t), 32f));
        await s.FollowAsync("muddead", s.Mine("ah_muddead"), 120, t => new(Mix(13f, 9.5f, t), 2.4f, 1.5f, Mix(-14f, -4f, t), 30f));
        await s.FollowAsync("golem", s.Mine("ah_golem"), 130, t => new(Mix(15f, 11.5f, t), 2f, 2.3f, Mix(-30f, -16f, t), 34f));
        await s.FollowAsync("defence", s.NearestEnemy(q => q.IsInTrench), 150, t => new(Mix(15f, 12f, t), 6f, 1.8f, Mix(12f, -2f, t), 42f));
        await s.SpellAsync("de_viridian_barrage", s.NearestEnemy(), t => new(Mix(24f, 19f, t), 10f, 1f, Mix(40f, 22f, t), 38f));
        await s.FollowAsync("golem_late", s.Mine("ah_golem"), 210, t => new(Mix(15f, 8.5f, t), 2.4f, 2.6f, Mix(-24f, 4f, t), 34f));
        await s.SpellAsync("ah_dread_toll", s.NearestEnemy(), t => new(Mix(24f, 19f, t), 11f, 1f, Mix(-35f, -15f, t), 38f));
    }
}
