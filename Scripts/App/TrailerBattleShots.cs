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
    internal sealed class Stage(GameStateNode game, BattleScreen battle, Alliance side)
    {
        public readonly BattleSim Sim = battle.GetSim();
        public readonly CombatVfx Vfx = battle.GetCombatVfx();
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

        public async Task LookAtAsync(string name, Vec2 spot, int frames, Func<float, Lens> lens, Action? perFrame = null)
        {
            Cam.Cut();
            await TrailerShotRunner.Film(game, name, frames, t => { perFrame?.Invoke(); Aim(spot, lens(t)); });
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
    internal readonly record struct Lens(float Distance, float Height, float Look, float Yaw, float Fov);

    internal static float Mix(float a, float b, float t) => Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t));

    internal static async Task<Stage> OpenAsync(GameStateNode game, BattleSetup setup)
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

        // So has the cavalry: it is only at the gallop between its own trench and the enemy's wire.
        s = await OpenAsync(game, TrailerShotRunner.EntenteAttack);
        await s.RunUntilAsync(() => s.Mine("fr_cuirassiers") is not { } riders || riders.CurrentSpeed > 4f && riders.Position.Z > -12f && !TerrainMovement.IsCrossingTrench(riders.Position.X, riders.Position.Z), 25f);
        await s.FollowAsync("cavalry", s.Mine("fr_cuirassiers"), 130, t => new(Mix(19f, 15f, t), 2.4f, 1.6f, Mix(42f, 24f, t), 36f));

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
        await s.SpellAsync("gb_arc_tempest", s.NearestEnemy(), t => new(Mix(25f, 21f, t), 9f, 3f, Mix(30f, 12f, t), 40f));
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

    /// <summary>Not in the trailer: shells one held trench through every stage of damage until it is blown in.</summary>
    public static async Task ReviewTrenchAsync(GameStateNode game)
    {
        var s = await OpenAsync(game, TrailerShotRunner.EntenteAttack);
        var trench = s.Sim.Trenches.Where(t => t.Side == Alliance.CentralPowers).OrderBy(t => t.Center.X).ThenBy(t => t.Center.Z).First();
        s.Sim.AiOverride = (_, _) => { }; // nobody charges into the picture
        await s.LookAtAsync("sound", trench.Center, 60, t => new(9f, 6f, 0f, Mix(35f, 20f, t), 45f));
        await s.LookAtAsync("inside", trench.Center, 45, _ => new(3.4f, 1.9f, 0.5f, 268f, 60f));
        for (int hit = 1; hit <= 4; hit++)
        {
            float x = trench.Center.X + (hit * 2.7f % 7f) - 3.5f;
            s.Sim.RegisterDynamicCrater(x, trench.Center.Z + (hit % 2 == 0 ? -1.6f : 1.2f), 1.8f, 0.45f);
            s.Sim.DamageTrench(trench.Id, 0.26f);
            await s.LookAtAsync($"hit{hit}", trench.Center, 60, _ => new(9f, 6f, 0f, 20f, 45f));
        }
        if (s.Sim.Trenches.Where(t => t.Side == Alliance.CentralPowers && !t.IsPillbox && t.OccupantSquadId is not null).MinBy(t => MathF.Abs(t.Center.X)) is { } held)
        {
            for (int hit = 0; hit < 3; hit++)
            {
                s.Sim.RegisterDynamicCrater(held.Center.X - 3f + hit * 3f, held.Center.Z + (hit == 1 ? -1.4f : 1.2f), 1.8f, 0.45f);
                s.Sim.DamageTrench(held.Id, 0.26f);
            }
            await s.LookAtAsync("repair0", held.Center, 60, _ => new(9f, 6f, 0f, 20f, 45f));
            await s.RunUntilAsync(() => held.Integrity > 0.6f, 90f);
            await s.LookAtAsync("repair1", held.Center, 60, _ => new(9f, 6f, 0f, 20f, 45f));
            await s.RunUntilAsync(() => held.Integrity >= 1f, 90f);
            await s.LookAtAsync("repair2", held.Center, 60, _ => new(9f, 6f, 0f, 20f, 45f));
            GD.Print($"[Trailer] repaired to {held.Integrity:0.00}");
        }
        await s.LookAtAsync("inside_after", trench.Center, 45, _ => new(3.4f, 1.9f, 0.5f, 268f, 60f));
        await s.LookAtAsync("player", trench.Center, 60, t => new(PlayerDistance(t) * 0.695f, PlayerDistance(t) * 0.719f, 0f, 180f, 48f));

        if (s.Mine("fr_poilu") is not { } men) return;
        bool digging = s.Sim.TryOrderDigHastyTrench(men.Id, new Vec2(men.Position.X, -5f), out var reason);
        GD.Print($"[Trailer] hasty trench ordered: {digging} {reason}");
        await s.RunUntilAsync(() => men.GarrisonTrenchId?.StartsWith("tr_hasty") == true, 90f);
        if (s.Sim.Trenches.FirstOrDefault(t => t.IsHasty) is not { } hasty) return;
        await s.LookAtAsync("hasty", hasty.Center, 60, _ => new(8f, 4.5f, 0.3f, 30f, 45f));
        s.Sim.DestroyTrench(hasty.Id);
        await s.LookAtAsync("hasty_blown_in", hasty.Center, 60, _ => new(8f, 4.5f, 0.3f, 30f, 45f));
    }

    /// <summary>Not in the trailer: walks one wood through three shells.</summary>
    public static async Task ReviewTreesAsync(GameStateNode game)
    {
        var s = await OpenAsync(game, TrailerShotRunner.EntenteAttack with { TerrainType = "forest" });
        s.Sim.AiOverride = (_, _) => { };
        var wood = s.Sim.Layout.WoodClusters.OrderBy(w => MathF.Abs(w.Z) + MathF.Abs(MathF.Abs(w.X) - 24f)).First();
        var middle = new Vec2(wood.X, wood.Z);
        await s.LookAtAsync("wood", middle, 60, t => new(16f, 5f, 2f, Mix(40f, 20f, t), 45f));
        await s.LookAtAsync("close", middle, 45, _ => new(6f, 2.2f, 1.8f, 20f, 50f));
        foreach (var (x, z) in new[] { (0f, 2f), (-4f, -1f), (4f, -2f) })
        {
            s.Sim.RegisterDynamicCrater(middle.X + x, middle.Z + z, 2.4f, 0.35f);
            await s.LookAtAsync("hit", middle, 60, _ => new(16f, 5f, 2f, 20f, 45f));
        }
        await s.LookAtAsync("player", middle, 60, t => new(PlayerDistance(t) * 0.695f, PlayerDistance(t) * 0.719f, 0f, 180f, 48f));
    }

    /// <summary>Not in the trailer: every kind of building and a pillbox, shelled stage by stage.</summary>
    public static async Task ReviewStructuresAsync(GameStateNode game)
    {
        var seen = new HashSet<StructureKind>();
        for (int seed = 1; seed < 60 && seen.Count < 4; seed++)
        {
            var probe = BattlefieldLayout.Generate(seed, "review", "plains");
            if (!probe.Structures.Any(d => !seen.Contains(d.Kind))) continue;
            var s = await OpenAsync(game, TrailerShotRunner.EntenteAttack with { BattleSeed = seed, TerrainType = "plains" });
            s.Sim.AiOverride = (_, _) => { };
            foreach (var structure in s.Sim.Structures.ToArray())
            {
                if (!seen.Add(structure.Def.Kind)) continue;
                string name = structure.Def.Kind.ToString().ToLowerInvariant();
                float size = MathF.Max(structure.Def.Width, 4f), yaw = Mathf.RadToDeg(structure.Def.YawRad) + 35f;
                await s.LookAtAsync(name, structure.Position, 45, t => new(size * 1.75f, size * 0.62f, size * 0.16f, yaw, 45f));
                await s.LookAtAsync(name + "_back", structure.Position, 30, t => new(size * 1.75f, size * 0.8f, size * 0.16f, yaw + 180f, 45f));
                for (var stage = StructureStage.Cracked; stage <= StructureStage.Collapsed; stage++)
                {
                    while (structure.Stage < stage) s.Sim.DamageStructure(structure, 0.05f);
                    await s.LookAtAsync($"{name}_{(int)stage}", structure.Position, 75, _ => new(size * 1.75f, size * 0.62f, size * 0.16f, yaw, 45f));
                }
                await s.LookAtAsync(name + "_player", structure.Position, 45, t => new(PlayerDistance(t) * 0.695f, PlayerDistance(t) * 0.719f, 0f, 180f, 48f));
            }
        }
    }

    /// <summary>Not in the trailer: every spell, from the filming height and from the player's camera.</summary>
    public static async Task ReviewSpellsAsync(GameStateNode game)
    {
        foreach (var spell in Magic.SpellBook.All)
        {
            var s = await OpenAsync(game, spell.Alliance == Alliance.Entente ? TrailerShotRunner.EntenteAttack : TrailerShotRunner.CentralAttack);
            s.Sim.AiOverride = (_, _) => { };
            var squad = spell.TargetKind == Magic.SpellTargetKind.EnemyArea ? s.NearestEnemy() : s.Sim.Squads.First(q => q.Side == spell.Alliance && !q.Def.Has(UnitTrait.Armored));
            var spot = squad!.Position;
            s.Sim.Aether.Add(spell.Alliance, 100f);
            GD.Print($"[Trailer] cast {spell.Id}: {s.Sim.TryCastSpell(spell.Alliance, spell.Id, spot)}");
            await s.LookAtAsync(spell.Id, spot, 75, _ => new(22f, 10f, 1f, 20f, 40f));
            await s.LookAtAsync(spell.Id + "_player", spot, 45, _ => new(26f, 27f, 0f, 180f, 48f));
        }
    }

    public static async Task ReviewWireAsync(GameStateNode game)
    {
        var s = await OpenAsync(game, TrailerShotRunner.EntenteAttack);
        s.Sim.AiOverride = (_, _) => { };
        var wire = s.Sim.Wire.Where(w => w.Position.Z is > 0f and < 18f && w.HalfWidth > 2.2f).MinBy(w => MathF.Abs(w.Position.X))!;
        await s.LookAtAsync("close", wire.Position, 45, _ => new(4.5f, 1.8f, 0.6f, 20f, 50f));
        await s.LookAtAsync("belt", wire.Position, 45, t => new(13f, 4f, 0.8f, Mix(35f, 20f, t), 45f));
        for (int hit = 0; hit < WireSection.ShellsToCut; hit++)
        {
            s.Sim.RegisterDynamicCrater(wire.Position.X, wire.Position.Z, 1.8f, 0.35f);
            await s.LookAtAsync("hit", wire.Position, 60, _ => new(8f, 3.5f, 0.5f, 20f, 50f));
        }
        await s.LookAtAsync("player", wire.Position, 60, t => new(PlayerDistance(t) * 0.695f, PlayerDistance(t) * 0.719f, 0f, 180f, 48f));
        // The landship goes through wood and wire alike.
        var tank = s.Mine("gb_markiv")!;
        var next = s.Sim.Wire.Where(w => w.Line == wire.Line && !w.IsCut).MinBy(w => MathF.Abs(w.Position.X - wire.Position.X - 10f))!;
        tank.Position = tank.PrevPosition = new Vec2(next.Position.X, next.Position.Z - 7f);
        s.Sim.IssueMove(tank.Id, new Vec2(next.Position.X, next.Position.Z + 2.6f));
        await s.LookAtAsync("tank", next.Position, 170, _ => new(12f, 5f, 0.5f, 40f, 50f));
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
        await s.FollowAsync("golem_late", s.Mine("ah_golem"), 240, t => new(Mix(15f, 8.5f, t), 2.4f, 2.6f, Mix(-24f, 4f, t), 34f));
        await s.SpellAsync("ah_dread_toll", s.NearestEnemy(), t => new(Mix(27f, 23f, t), 8f, 4.2f, Mix(-35f, -15f, t), 40f));
    }
}
