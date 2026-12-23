using System.Diagnostics;
using System.Globalization;
using System.Text;
using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>
/// Writes one row per rendered frame of a battle to memory, and to CSV once it is over, so that the recording itself causes
/// neither disk access nor garbage. A row covers the time from one frame's start to the next; only the GPU's own time
/// lags, by the two or three frames it is queued for. Runs before everything else in the frame.
/// </summary>
public sealed partial class PerfRecorder : Node
{
    private const int MaxFrames = 160_000;
    private static readonly string[] FixedColumns =
    {
        "frame", "wall_s", "battle_s", "frame_ms", "gpu_ms", "render_cpu_ms", "render_setup_ms", "draw_calls", "shadow_draw_calls",
        "objects", "primitives", "shadow_primitives", "vram_mb", "pipelines", "gc0", "gc1", "gc2", "gc_pause_ms", "alloc_kb",
        "men", "spells", "smoke_clouds", "lights", "camera", "probe_ms",
    };

    private readonly BattleSim _sim;
    private readonly BattleScreen _battle;
    private readonly Func<int> _cameraShot;
    private readonly int _columns = FixedColumns.Length + PerfProbe.SectionCount * 2;
    private readonly float[] _rows;
    private readonly float[] _sectionMs = new float[PerfProbe.SectionCount];
    private readonly int[] _sectionBytes = new int[PerfProbe.SectionCount];
    private readonly List<(int Frame, float Battle, string Kind, string Detail)> _events = new(8192);
    private readonly HashSet<string> _routed = new(), _dead = new();
    private OmniLight3D[] _lights = [];
    private Rid _viewport;
    private long _start, _last;
    private float _battleAtStart;
    private int _frames, _gc0, _gc1, _gc2, _pipelines;
    private long _allocated;
    private double _paused;

    public int Frames => _frames;

    public PerfRecorder(BattleScreen battle, Func<int> cameraShot)
    {
        _battle = battle;
        _sim = battle.GetSim();
        _cameraShot = cameraShot;
        _rows = new float[MaxFrames * _columns];
        ProcessPriority = int.MinValue;
        Name = "PerfRecorder";
    }

    public override void _Ready()
    {
        _viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(_viewport, true);
        _lights = _battle.FindChildren("*", nameof(OmniLight3D), true, false).OfType<OmniLight3D>().ToArray();

        _sim.SpellCast += z => Note("spell", z.SpellId);
        _sim.CraterSpawned += (x, z, r, _) => Note("shell_impact", string.Create(CultureInfo.InvariantCulture, $"r{r:0.0} at {x:0} {z:0}"));
        _sim.WireHit += _ => Note("wire_hit", "");
        _sim.TreeFelled += _ => Note("tree_felled", "");
        _sim.StructureBroken += s => Note("structure", $"{s.Def.Kind} {s.Stage}");
        _sim.HastyTrenchConstructed += t => Note("hasty_trench", t.Id);
        _sim.SquadMortarFired += (_, _, kind) => Note("squad_mortar", kind.ToString());
        _sim.BreakthroughRefundTriggered += (o, _) => Note("breakthrough", o.Name);
        _sim.Artillery.ShellFired += (_, _, _, smoke) => Note("gun_fired", smoke ? "smoke" : "HE");
        _sim.Artillery.SmokeDeployed += (_, r, _) => Note("smoke_cloud", string.Create(CultureInfo.InvariantCulture, $"r{r:0.0}"));
    }

    public void Note(string kind, string detail) => _events.Add((_frames, _sim.ElapsedTime, kind, detail));

    public override void _Process(double delta)
    {
        long now = Stopwatch.GetTimestamp();
        if (_start == 0) Begin(now);
        else if (_frames < MaxFrames) Record(now);
        _last = now;
    }

    private void Begin(long now)
    {
        _start = now;
        _battleAtStart = _sim.ElapsedTime;
        PerfProbe.Drain(_sectionMs, _sectionBytes);
        (_gc0, _gc1, _gc2) = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
        _paused = GC.GetTotalPauseDuration().TotalMilliseconds;
        _allocated = GC.GetTotalAllocatedBytes();
        _pipelines = Pipelines();
    }

    private void Record(long now)
    {
        int at = _frames * _columns;
        void Put(double value) => _rows[at++] = (float)value;

        PerfProbe.Drain(_sectionMs, _sectionBytes);
        int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2), pipelines = Pipelines();
        double paused = GC.GetTotalPauseDuration().TotalMilliseconds;
        long allocated = GC.GetTotalAllocatedBytes();
        int men = 0, lights = 0;
        foreach (var squad in _sim.Squads)
        {
            if (squad.IsAlive) men += squad.AliveModels;
            else if (_dead.Add(squad.Id)) Note("squad_destroyed", $"{squad.Side} {squad.Def.Id}");
            if (squad.IsRouted && squad.IsAlive && _routed.Add(squad.Id)) Note("squad_routed", $"{squad.Side} {squad.Def.Id}");
        }
        foreach (var light in _lights) if (light.Visible) lights++;

        Put(_frames);
        Put(Milliseconds(_start, now) / 1000.0);
        Put(_sim.ElapsedTime - _battleAtStart);
        Put(Milliseconds(_last, now));
        Put(RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewport));
        Put(RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewport));
        Put(RenderingServer.GetFrameSetupTimeCpu());
        Put(Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame));
        Put(Info(RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.DrawCallsInFrame));
        Put(Performance.GetMonitor(Performance.Monitor.RenderTotalObjectsInFrame));
        Put(Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame));
        Put(Info(RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.PrimitivesInFrame));
        Put(Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576.0);
        Put(pipelines - _pipelines);
        Put(gc0 - _gc0);
        Put(gc1 - _gc1);
        Put(gc2 - _gc2);
        Put(paused - _paused);
        Put((allocated - _allocated) / 1024.0);
        Put(men);
        Put(_sim.ActiveSpells.Count);
        Put(_sim.Artillery.SmokeClouds.Count);
        Put(lights);
        Put(_cameraShot());
        (_gc0, _gc1, _gc2, _paused, _pipelines) = (gc0, gc1, gc2, paused, pipelines);
        Put(Milliseconds(now, Stopwatch.GetTimestamp()));
        foreach (float ms in _sectionMs) Put(ms);
        foreach (int bytes in _sectionBytes) Put(bytes / 1024.0);
        _allocated = GC.GetTotalAllocatedBytes();
        _frames++;
    }

    private int Info(RenderingServer.ViewportRenderInfoType type, RenderingServer.ViewportRenderInfo info) =>
        RenderingServer.ViewportGetRenderInfo(_viewport, type, info);

    private static double Milliseconds(long from, long to) => (to - from) * 1000.0 / Stopwatch.Frequency;

    private static int Pipelines() => (int)(Performance.GetMonitor(Performance.Monitor.PipelineCompilationsCanvas)
        + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsMesh) + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSurface)
        + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsDraw) + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSpecialization));

    public void Save(string folder)
    {
        var names = Enum.GetNames<PerfSection>();
        var text = new StringBuilder(string.Join(',', FixedColumns.Concat(names.Select(n => $"{n}_ms")).Concat(names.Select(n => $"{n}_kb")))).Append('\n');
        for (int f = 0; f < _frames; f++)
            for (int c = 0; c < _columns; c++)
                text.Append(_rows[f * _columns + c].ToString("0.####", CultureInfo.InvariantCulture)).Append(c == _columns - 1 ? '\n' : ',');
        File.WriteAllText(Path.Combine(folder, "frames.csv"), text.ToString());

        text.Clear().Append("frame,battle_s,kind,detail\n");
        foreach (var (frame, battle, kind, detail) in _events)
            text.Append(CultureInfo.InvariantCulture, $"{frame},{battle:0.00},{kind},{detail}\n");
        File.WriteAllText(Path.Combine(folder, "events.csv"), text.ToString());
    }
}
