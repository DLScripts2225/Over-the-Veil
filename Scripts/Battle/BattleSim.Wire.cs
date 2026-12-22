using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>One stretch of a wire belt. Two shells, or one juggernaut, open it.</summary>
public sealed class WireSection
{
    /// <summary>Wire is divided into stretches of about this length.</summary>
    public const float Length = 5f;
    public const int ShellsToCut = 2;

    public required int Line { get; init; }
    /// <summary>Middle of the stretch, on the centre line of the belt.</summary>
    public required Vec2 Position { get; init; }
    public required float HalfWidth { get; init; }
    public int Hits { get; internal set; }
    public bool IsCut => Hits >= ShellsToCut;
}

/// <summary>Barbed wire that can be cut. A cut stretch becomes one more gap in the layout, so slowing, routes and formations all follow from it.</summary>
public sealed partial class BattleSim
{
    private const float ReplanReach = 32f;
    private const float SeamOverlap = 0.1f; // leaves no thread standing between two cut stretches

    public IReadOnlyList<WireSection> Wire { get; private set; } = Array.Empty<WireSection>();
    /// <summary>Raised when a stretch is torn or cut.</summary>
    public event Action<WireSection>? WireHit;

    private void BuildWire()
    {
        var wire = new List<WireSection>();
        for (int l = 0; l < Layout.FireLines.Length; l++)
        {
            // Divide each run of wire between two gaps evenly, so every bit of it belongs to a stretch.
            const float step = 0.1f;
            var line = Layout.FireLines[l];
            float? from = null;
            int steps = (int)MathF.Round(TrenchLines.HalfLength * 2f / step);
            for (int i = 0; i <= steps + 1; i++)
            {
                float x = -TrenchLines.HalfLength + i * step;
                bool wired = i <= steps && Layout.IsInWire(Math.Min(x, TrenchLines.HalfLength), Layout.WireZ(line, x));
                if (wired) from ??= x;
                else if (from is { } start)
                {
                    AddRun(wire, l, start - step * 0.5f, x - step * 0.5f);
                    from = null;
                }
            }
        }
        Wire = wire;
    }

    private void AddRun(List<WireSection> wire, int line, float from, float to)
    {
        int n = Math.Max(1, (int)MathF.Round((to - from) / WireSection.Length));
        float half = (to - from) / n * 0.5f;
        for (int i = 0; i < n; i++)
        {
            float x = from + half * (2 * i + 1);
            wire.Add(new WireSection { Line = line, Position = new Vec2(x, Layout.WireZ(Layout.FireLines[line], x)), HalfWidth = half });
        }
    }

    private void ShellWire(float x, float z, float craterRadius)
    {
        float spill = craterRadius * 0.5f;
        for (int i = 0; i < Wire.Count; i++)
        {
            var w = Wire[i];
            if (!w.IsCut && MathF.Abs(x - w.Position.X) <= w.HalfWidth + spill && MathF.Abs(z - w.Position.Z) <= BattlefieldLayout.WireHalfDepth + spill) Tear(w, 1);
        }
    }

    /// <summary>The landship and the Golem flatten the wire they cross, so infantry can follow in their tracks.</summary>
    private void CrushWire()
    {
        for (int s = 0; s < Squads.Count; s++)
        {
            var sq = Squads[s];
            if (!sq.IsAlive || !IsJuggernaut(sq.Def) || sq.CurrentSpeed < 0.2f) continue;
            for (int i = 0; i < Wire.Count; i++)
            {
                var w = Wire[i];
                if (!w.IsCut && MathF.Abs(sq.Position.X - w.Position.X) <= w.HalfWidth && MathF.Abs(sq.Position.Z - w.Position.Z) <= 1f)
                    Tear(w, WireSection.ShellsToCut);
            }
        }
    }

    private void Tear(WireSection wire, int hits)
    {
        wire.Hits += hits;
        if (wire.IsCut && Layout.OpenWire(new WireGap(wire.Position.X, wire.Position.Z, wire.HalfWidth + SeamOverlap))) ReplanAround(wire.Position);
        WireHit?.Invoke(wire);
    }

    /// <summary>Squads on the march nearby may now have a shorter way. Those already filing through a narrow place finish that first.</summary>
    private void ReplanAround(Vec2 opening)
    {
        foreach (var s in Squads)
        {
            if (!s.IsAlive || s.March.RouteGoal is not { } goal || s.Waypoints.Count == 0 || s.March.InColumn || s.March.Via is not null) continue;
            if (s.IsInTrench || s.Position.DistanceTo(opening) > ReplanReach) continue;
            PlanRoute(s, goal);
        }
    }
}
