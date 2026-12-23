using System.Diagnostics;
using System.Globalization;
using System.Text;
using Godot;
using OverTheVeil.Battle;

namespace OverTheVeil.App;

/// <summary>
/// Finds out what each effect costs: skips to a busy moment of the battle, freezes it, and measures the same picture with one thing
/// switched off at a time. Writes ablation.csv. Part of <see cref="PerfCaptureRunner"/>.
/// </summary>
public static class PerfAblation
{
    private const int Settle = 12, Measure = 40;

    public static async Task RunAsync(GameStateNode game, BattleScreen battle, float second, string folder)
    {
        var sim = battle.GetSim();
        var tree = game.GetTree();
        var viewport = tree.Root.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var camera = new PerfCamera(battle);

        while (sim.ElapsedTime < second && !sim.IsFinished)
        {
            for (int i = 0; i < 30 && sim.ElapsedTime < second; i++) battle.Tick();
            await game.WaitFrames(1);
        }
        sim.SetSpeed(1f);
        for (float t = 0f; t < 6f && !sim.IsFinished; t += (float)game.GetProcessDeltaTime()) await game.WaitFrames(1);
        sim.IsPaused = true;

        var env = battle.FindChildren("*", nameof(WorldEnvironment), true, false).OfType<WorldEnvironment>().First().Environment;
        var sun = battle.FindChildren("*", nameof(DirectionalLight3D), true, false).OfType<DirectionalLight3D>().First();
        var regiments = battle.Views.SelectMany(v => v.FindChildren("*", nameof(GeometryInstance3D), true, false)).OfType<GeometryInstance3D>().Where(g => g.Visible).ToArray();
        var casting = regiments.Where(g => g.CastShadow != GeometryInstance3D.ShadowCastingSetting.Off).ToArray();
        var regimentSet = regiments.ToHashSet();
        var scenery = battle.FindChildren("*", nameof(GeometryInstance3D), true, false).OfType<GeometryInstance3D>()
            .Where(g => g.Visible && !regimentSet.Contains(g) && g.CastShadow != GeometryInstance3D.ShadowCastingSetting.Off).ToArray();
        var terrain = scenery.First(g => g.Name == "Terrain");
        Node3D[] Of(string type) => battle.FindChildren("*", type, true, false).OfType<Node3D>().Where(n => n.Visible).ToArray();
        var decals = Of(nameof(Decal));
        var shadowDecals = decals.Where(d => d.GetParent() is UnitGroundShadowPool).ToArray();
        var craterDecals = decals.Where(d => d.GetParent() is DynamicCraterPool).ToArray();
        var particles = Of("GPUParticles3D");
        var puffs = battle.FindChildren("*", "", true, false).OfType<PuffPool>().ToArray();
        var lights = Of(nameof(OmniLight3D));
        var mist = Of(nameof(FogVolume));
        var layers = battle.FindChildren("*", nameof(CanvasLayer), true, false).OfType<CanvasLayer>().Where(l => l.Visible).ToArray();
        var screenLayers = battle.GetChildren().OfType<CanvasLayer>().Where(l => l.Visible).ToArray();

        static void Show(IEnumerable<Node3D> nodes, bool on) { foreach (var n in nodes) n.Visible = on; }
        static void Cast(IEnumerable<GeometryInstance3D> nodes, bool on)
        {
            foreach (var n in nodes) n.CastShadow = on ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
        }

        var plain = new StandardMaterial3D { AlbedoColor = new Color(0.4f, 0.36f, 0.3f) };
        var own = regiments.Select(g => g.MaterialOverride).ToArray();
        MeshInstance3D? mask = null;
        void MaskHud(bool off)
        {
            mask?.QueueFree();
            mask = null;
            if (off) return;
            mask = HudMask(battle, tree.Root.GetCamera3D());
            battle.AddChild(mask);
        }

        var tests = new (string Name, Action<bool> Set)[]
        {
            ("baseline", _ => { }),
            ("sun shadows off", on => sun.ShadowEnabled = on),
            ("soldiers cast no shadow", on => Cast(casting, on)),
            ("terrain casts no shadow", on => Cast(new[] { terrain }, on)),
            ("scenery casts no shadow", on => Cast(scenery, on)),
            ("shadow filter: hard", on => RenderingServer.DirectionalSoftShadowFilterSetQuality(on ? RenderingServer.ShadowQuality.SoftMedium : RenderingServer.ShadowQuality.Hard)),
            ("shadow split blend off", on => sun.DirectionalShadowBlendSplits = on),
            ("shadow angular size 0 (no PCSS)", on => sun.LightAngularDistance = on ? 2.6f : 0f),
            ("volumetric fog off", on => env.VolumetricFogEnabled = on),
            ("ground mist volume off", on => Show(mist, on)),
            ("SSAO off", on => env.SsaoEnabled = on),
            ("SSIL off", on => env.SsilEnabled = on),
            ("SSR off", on => env.SsrEnabled = on),
            ("glow off", on => env.GlowEnabled = on),
            ("MSAA off", on => tree.Root.Msaa3D = on ? Viewport.Msaa.Msaa4X : Viewport.Msaa.Disabled),
            ("MSAA 2x", on => tree.Root.Msaa3D = on ? Viewport.Msaa.Msaa4X : Viewport.Msaa.Msaa2X),
            ("contact shadow decals off", on => Show(shadowDecals, on)),
            ("crater decals off", on => Show(craterDecals, on)),
            ("all decals off", on => Show(decals, on)),
            ("GPU particles off", on => Show(particles, on)),
            ("puff pools off", on => Show(puffs, on)),
            ("combat lights off", on => Show(lights, on)),
            ("soldiers hidden", on => Show(regiments, on)),
            ("scenery hidden except terrain", on => Show(scenery.Where(s => s != terrain), on)),
            ("terrain hidden", on => terrain.Visible = on),
            ("HUD hidden", on => { foreach (var l in screenLayers) l.Visible = on; }),
            ("3D at half resolution", on => tree.Root.Scaling3DScale = on ? 1f : 0.5f),
            ("mesh LOD threshold 3 px", on => tree.Root.MeshLodThreshold = on ? 1f : 3f),
            ("shadow map 2048", on => RenderingServer.DirectionalShadowAtlasSetSize(on ? GraphicsSettings.CurrentConfig.DirectionalShadowSize : 2048, true)),
            ("soldiers at a third of the detail", on => { foreach (var g in regiments) g.LodBias = on ? 1f : 0.33f; }),
            ("soldiers in a plain material", on => { for (int i = 0; i < regiments.Length; i++) regiments[i].MaterialOverride = on ? own[i] : plain; }),
            ("nothing drawn behind the HUD panel", MaskHud),
            ("baseline again", _ => { }),
        };

        var text = new StringBuilder("camera,test,frame_ms,gpu_ms,render_cpu_ms,draw_calls,shadow_draw_calls,primitives,shadow_primitives\n");
        GD.Print($"[Perf] frozen at {sim.ElapsedTime:0.0} s: {decals.Length} decals ({shadowDecals.Length} contact, {craterDecals.Length} crater), {lights.Length} lights, {particles.Length} particle systems, {regiments.Length} regiment meshes, {scenery.Length} scenery meshes, {layers.Length} canvas layers");
        foreach (int shot in new[] { 0, 3 }) // the player's usual view and the dearest one
        {
            for (int i = 0; i < 3; i++) camera.Hold(shot);
            await game.WaitFrames(40);
            game.SaveShot(Path.Combine(folder, $"frozen_{PerfCamera.Shots[shot].Name}.png"));
            foreach (var (name, set) in tests)
            {
                set(false);
                await game.WaitFrames(Settle);
                var frame = new List<double>();
                var gpu = new List<double>();
                var cpu = new List<double>();
                for (int i = 0; i < Measure; i++)
                {
                    long from = Stopwatch.GetTimestamp();
                    await game.WaitFrames(1);
                    frame.Add((Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency);
                    gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport));
                    cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport));
                }
                int Info(RenderingServer.ViewportRenderInfoType type, RenderingServer.ViewportRenderInfo info) => RenderingServer.ViewportGetRenderInfo(viewport, type, info);
                text.Append(CultureInfo.InvariantCulture, $"{PerfCamera.Shots[shot].Name},{name},{Median(frame):0.000},{Median(gpu):0.000},{Median(cpu):0.000},")
                    .Append(CultureInfo.InvariantCulture, $"{Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)},{Info(RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.DrawCallsInFrame)},")
                    .Append(CultureInfo.InvariantCulture, $"{Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)},{Info(RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.PrimitivesInFrame)}\n");
                set(true);
            }
        }
        File.WriteAllText(Path.Combine(folder, "ablation.csv"), text.ToString());
        GD.Print("[Perf] ablation done");
    }

    /// <summary>A black sheet just before the lens that hides whatever the bottom HUD panel covers anyway.</summary>
    private static MeshInstance3D HudMask(BattleScreen battle, Camera3D camera)
    {
        var panel = battle.FindChildren("*", nameof(PanelContainer), true, false).OfType<PanelContainer>().Where(p => p.IsVisibleInTree())
            .Select(p => p.GetGlobalRect()).OrderByDescending(r => r.Area).First();
        GD.Print($"[Perf] HUD panel {panel} of {battle.GetViewport().GetVisibleRect().Size}");
        float depth = camera.Near * 1.5f;
        var corners = new[] { panel.Position, new(panel.End.X, panel.Position.Y), panel.End, new(panel.Position.X, panel.End.Y) };
        var mesh = new ImmediateMesh();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        foreach (int i in new[] { 0, 1, 2, 0, 2, 3 }) mesh.SurfaceAddVertex(camera.ProjectPosition(corners[i], depth));
        mesh.SurfaceEnd();
        var black = new StandardMaterial3D { AlbedoColor = Colors.Black, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        return new MeshInstance3D { Mesh = mesh, MaterialOverride = black, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    private static double Median(List<double> values)
    {
        values.Sort();
        return values[values.Count / 2];
    }
}
