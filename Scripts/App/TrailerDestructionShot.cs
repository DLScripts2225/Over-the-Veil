using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>
/// The trailer's bombardment: a wood, a church, a farm, wire and a pillbox brought down. The shells are aimed for the
/// camera and the pillbox has already been worn down, but every shell does what the rules of the game say it does.
/// </summary>
public static class TrailerDestructionShot
{
    private const string Terrain = "plains";
    private const float Flight = 1.5f; // seconds a distant shell is in the air, as CombatVfx draws it
    // Enough men for the trenches and a pillbox besides.
    private static readonly string[] Garrisons = { "de_infanterie", "de_sturm", "ah_landwehr", "ah_bosniaks", "de_infanterie", "ah_landwehr", "de_infanterie", "ah_landwehr" };
    private static readonly ArtilleryBatterySpec Heavy = ArtillerySystem.SpecFor(UnitRoster.Get("ah_skoda"));

    public static async Task RunAsync(GameStateNode game)
    {
        var setup = TrailerShotRunner.EntenteAttack with { DefenderRegiments = TrailerShotRunner.Specs(Garrisons), BattleSeed = SeedWithClearView(), TerrainType = Terrain };
        var s = await TrailerBattleShots.OpenAsync(game, setup);

        // A garrison firing from its slit comes first, while the battle is young.
        var held = s.Sim.Structures.Where(p => p.Def.Kind == StructureKind.Pillbox && Garrison(s.Sim, p) is { Side: Alliance.CentralPowers }).ToList();
        if (held.Count > 0)
        {
            var post = held.MinBy(p => Mounds(p.Position))!;
            await s.RunUntilAsync(() => Garrison(s.Sim, post) is not { } men || men.FireFlashTimer > 0f, 40f);
            await s.LookAtAsync("pillbox_held", post.Position, 120, t => new(Mix(9f, 7f, t), 2.0f, 1.2f, Yaw(post) + Mix(38f, 24f, t), 38f));
        }
        else GD.Print("[Trailer] no garrisoned pillbox");

        // The bombardment falls before anybody has gone over the top.
        s = await TrailerBattleShots.OpenAsync(game, setup);
        s.Sim.AiOverride = (_, _) => { };
        var wood = s.Sim.Layout.WoodClusters.OrderBy(w => MathF.Abs(w.Z)).First();
        var middle = new Vec2(wood.X, wood.Z);
        await ShellAsync(s, "wood", middle, new[] { (-3f, 2f), (3.5f, 0f), (0f, -2f), (-4f, -3f) }, 0.45f, t => new(Mix(17f, 15f, t), 3.2f, 3.2f, Mix(30f, 20f, t), 44f));

        await BuildingAsync(s, StructureKind.Church, 2.6f);
        await BuildingAsync(s, StructureKind.Farm, 1.8f);

        var wire = s.Sim.Wire.Where(w => !w.IsCut && w.Position.Z is > 0f and < 18f && w.HalfWidth > 2.2f).MinBy(w => MathF.Abs(w.Position.X))!;
        await ShellAsync(s, "wire", wire.Position, new[] { (0f, 0f), (0.4f, 0f), (-0.4f, 0f) }, 0.5f, t => new(Mix(9f, 8f, t), 2.2f, 0.7f, Mix(35f, 24f, t), 44f));

        var target = s.Sim.Structures.Where(p => p.Def.Kind == StructureKind.Pillbox && !p.IsCollapsed).MinBy(p => Mounds(p.Position))!;
        s.Sim.DamageStructure(target, target.Integrity - s.Sim.Rules.HeavyShellPillboxDamage * 2.5f);
        await ShellAsync(s, "pillbox", target.Position, new[] { (1.2f, 0.6f), (-0.9f, 0.3f), (0.2f, 0f) }, 0.75f, t => new(Mix(10.5f, 9f, t), 3f, 1.2f, Yaw(target) + Mix(40f, 28f, t), 42f));
    }

    private static float Mix(float a, float b, float t) => TrailerBattleShots.Mix(a, b, t);

    private static float Yaw(BattleStructure s) => Mathf.RadToDeg(s.Def.YawRad);

    private static SquadState? Garrison(BattleSim sim, BattleStructure pillbox) =>
        sim.Squads.FirstOrDefault(q => q.IsAlive && sim.PillboxOf(q) == pillbox);

    private static async Task BuildingAsync(TrailerBattleShots.Stage s, StructureKind kind, float look)
    {
        var b = s.Sim.Structures.First(x => x.Def.Kind == kind);
        float size = b.Def.Width;
        await ShellAsync(s, kind.ToString().ToLowerInvariant(), b.Position, new[] { (2.4f, 0.8f), (-1f, 1f), (-2.6f, 0f) }, 0.7f,
            t => new(size * Mix(2.0f, 1.85f, t), size * 0.42f, look, Yaw(b) + Mix(40f, 30f, t), 46f));
    }

    /// <summary>How far the ground around a spot rises above it, which would hide it from a low camera.</summary>
    private static float Mounds(Vec2 at) => Enumerable.Range(0, 24).Max(i =>
        TerrainField.SampleHeight(at.X + (3.5f + i % 2 * 2f) * MathF.Cos(i * 0.26f), at.Z + (3.5f + i % 2 * 2f) * MathF.Sin(i * 0.26f))) - TerrainField.SampleHeight(at.X, at.Z);

    /// <summary>Films a spot for six seconds while shells come in from behind the camera, the first landing after <see cref="Flight"/>.</summary>
    private static async Task ShellAsync(TrailerBattleShots.Stage s, string name, Vec2 at, (float X, float Z)[] hits, float spacing, Func<float, TrailerBattleShots.Lens> lens)
    {
        int frame = 0, next = 0;
        await s.LookAtAsync(name, at, 180, lens, () =>
        {
            if (next >= hits.Length || frame++ < next * spacing * 30f) return;
            var spot = new Vec2(at.X + hits[next].X, at.Z + hits[next].Z);
            next++;
            s.Sim.Artillery.PendingImpacts.Add(new PendingArtilleryImpact(spot, Heavy, Alliance.Entente, false, Flight));
            s.Vfx.SpawnManualArtilleryShell(TrailerCamera.Ground(spot.X - 12f, spot.Z - 55f, 1.5f), TrailerCamera.Ground(spot.X, spot.Z, 0.15f), Heavy.ExplosionRadius * 0.45f, false);
        });
    }

    /// <summary>A field with both kinds of building, and few trees between the church and the camera.</summary>
    private static int SeedWithClearView()
    {
        int best = 1;
        float clearest = -1f;
        for (int seed = 1; seed < 200; seed++)
        {
            var layout = BattlefieldLayout.Generate(seed, TrailerShotRunner.EntenteAttack.SectorId, Terrain);
            var church = layout.Structures.FirstOrDefault(d => d.Kind == StructureKind.Church);
            var farm = layout.Structures.FirstOrDefault(d => d.Kind == StructureKind.Farm);
            if (church.Width <= 0f || farm.Width <= 0f || !layout.WoodClusters.Any()) continue;
            float room = new[] { church, farm }.Min(d => layout.WoodClusters.Min(w => d.Center.DistanceTo(new Vec2(w.X, w.Z))));
            if (room > clearest) (best, clearest) = (seed, room);
        }
        GD.Print($"[Trailer] bombardment seed {best}, nearest wood {clearest:0} m");
        return best;
    }
}
