namespace OverTheVeil.Core;

using System.Diagnostics;

/// <summary>Parts of a battle frame timed by <see cref="PerfProbe"/>. Names with an underscore are inside the part before it.</summary>
public enum PerfSection
{
    Sim,
    Sim_Artillery,
    Sim_Ai,
    Sim_Movement,
    Sim_Cover,
    Sim_Combat,
    Soldiers,
    Soldiers_Grid,
    Views,
    CombatVfx,
    SpellVfx,
    ArtilleryView,
    ArtilleryView_Cart,
    OrderOverlay,
    FieldSync,
    FieldSync_Wire,
    CraterSpawn,
    Hud,
    Minimap,
}

/// <summary>
/// Lightweight timers for the performance capture (`--capture-perf-battle`). Off in normal play, where a timer costs one
/// check of a flag. Main thread only. Pure C#.
/// </summary>
public static class PerfProbe
{
    public static readonly int SectionCount = Enum.GetValues<PerfSection>().Length;

    public static bool Enabled { get; set; }

    private static readonly long[] Ticks = new long[SectionCount];
    private static readonly long[] Bytes = new long[SectionCount];

    /// <summary>A running timer: <c>using var _ = PerfProbe.Time(...)</c>.</summary>
    public readonly struct Scope : IDisposable
    {
        private readonly int _section; // one more than the section, so that a default scope does nothing
        private readonly long _ticks, _bytes;

        internal Scope(PerfSection section)
        {
            _section = (int)section + 1;
            _bytes = GC.GetAllocatedBytesForCurrentThread();
            _ticks = Stopwatch.GetTimestamp();
        }

        public void Dispose()
        {
            if (_section == 0) return;
            Ticks[_section - 1] += Stopwatch.GetTimestamp() - _ticks;
            Bytes[_section - 1] += GC.GetAllocatedBytesForCurrentThread() - _bytes;
        }
    }

    public static Scope Time(PerfSection section) => Enabled ? new Scope(section) : default;

    /// <summary>Copies out the milliseconds and allocated bytes gathered since the last call, and starts again from zero.</summary>
    public static void Drain(Span<float> milliseconds, Span<int> bytes)
    {
        for (int i = 0; i < SectionCount; i++)
        {
            milliseconds[i] = (float)(Ticks[i] * 1000.0 / Stopwatch.Frequency);
            bytes[i] = (int)Math.Min(int.MaxValue, Bytes[i]);
            Ticks[i] = Bytes[i] = 0;
        }
    }
}
