namespace OverTheVeil.Battle;

using OverTheVeil.Core;

/// <summary>
/// Keeps squads apart without letting them block each other. Squads on the march step around friends who are holding,
/// and take turns at gaps in a fixed order, so there is always one squad free to go. Pure C#.
/// </summary>
public static class SquadSpacing
{
    private const float ColumnHalfWidth = 1.3f;
    private const float QueueReach = 24f;    // start matching the pace of the squad ahead this far from a gap
    private const float WaitAtMost = 2.5f;   // then go anyway: the squad ahead is pinned or fighting

    /// <summary>The ground a squad takes up right now: its line, its column, or something in between.</summary>
    public static (float HalfWidth, float HalfDepth, Vec2 Forward) Ground(SquadState s)
    {
        if (s.March.HoldsFloor) return (SquadMarch.FloorHalfWidth(s.FootprintHalfWidth), SquadMarch.FloorHalfDepth, new Vec2(0f, 1f));
        float b = s.March.Blend;
        return (s.FootprintHalfWidth + (ColumnHalfWidth - s.FootprintHalfWidth) * b,
            s.FootprintHalfDepth + (s.March.HalfLength + 0.5f - s.FootprintHalfDepth) * b,
            (b > 0.5f ? s.Facing : s.FormationFacing).Normalized());
    }

    /// <summary>Clear ground between two squads (negative when they overlap) and the shortest way to move a off b.</summary>
    public static float Gap(SquadState a, SquadState b, out Vec2 away)
    {
        var ga = Ground(a);
        var gb = Ground(b);
        Vec2 delta = a.Position - b.Position;
        float best = float.MinValue;
        away = new Vec2(1f, 0f);
        for (int i = 0; i < 4; i++)
        {
            Vec2 f = i < 2 ? ga.Forward : gb.Forward;
            Vec2 axis = (i & 1) == 0 ? f : new Vec2(f.Z, -f.X);
            float apart = Dot(delta, axis);
            float gap = MathF.Abs(apart) - Reach(ga, axis) - Reach(gb, axis);
            if (gap <= best) continue;
            best = gap;
            bool positive = MathF.Abs(apart) > 1e-3f ? apart > 0f : string.CompareOrdinal(a.Id, b.Id) < 0;
            away = positive ? axis : axis * -1f;
        }
        return best;
    }

    private static float Reach((float HalfWidth, float HalfDepth, Vec2 Forward) g, Vec2 axis) =>
        MathF.Abs(Dot(g.Forward, axis)) * g.HalfDepth + MathF.Abs(g.Forward.Z * axis.X - g.Forward.X * axis.Z) * g.HalfWidth;

    private static float Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Z * b.Z;

    /// <summary>Push that keeps a squad off the others. Friends turn a marching squad aside but never hold it back.</summary>
    public static Vec2 Push(SquadState s, IReadOnlyList<SquadState> squads, Vec2 wanted, bool idle)
    {
        Vec2 total = default;
        bool inPassage = s.March.InColumn && s.March.HasEntered;
        for (int i = 0; i < squads.Count; i++)
        {
            var other = squads[i];
            if (other.Id == s.Id || !other.IsAlive || other.IsInTrench) continue;
            bool friend = other.Side == s.Side;
            if (friend && (inPassage || (idle && other.March.IsTravelling) || SameQueue(s, other))) continue;
            float reach = s.FootprintHalfWidth + other.FootprintHalfWidth + s.March.HalfLength + other.March.HalfLength + 2f;
            if ((s.Position - other.Position).LengthSq > reach * reach) continue;

            float gap = Gap(s, other, out var away);
            float keep = idle ? 0.2f : 0.65f;
            if (gap >= keep) continue;
            float strength = Math.Clamp((keep - gap) / 2.5f, 0f, 1f) * 1.9f;
            Vec2 push = away * strength;
            if (friend && !idle)
            {
                float back = Dot(push, wanted);
                if (back < 0f) push -= wanted * back;
                if (push.Length < strength * 0.5f) // straight ahead: pass on the nearer side
                {
                    var side = new Vec2(wanted.Z, -wanted.X);
                    float offset = Dot(s.Position - other.Position, side);
                    push += side * (strength * (MathF.Abs(offset) > 0.05f ? MathF.Sign(offset) : string.CompareOrdinal(s.Id, other.Id) < 0 ? 1f : -1f) * 0.6f);
                }
            }
            total += push;
        }
        return total;
    }

    /// <summary>0..1 speed factor: hang back behind the squad ahead at a gap, and ease off behind slower friends.</summary>
    public static float Yield(SquadState s, IReadOnlyList<SquadState> squads, Vec2 wanted)
    {
        if (s.IsInTrench || s.IsRouted || s.March.StuckTime > WaitAtMost) return 1f;
        float factor = 1f;
        for (int i = 0; i < squads.Count; i++)
        {
            var other = squads[i];
            if (other.Id == s.Id || !other.IsAlive || other.Side != s.Side || other.IsInTrench || !other.March.IsTravelling) continue;
            if (SameQueue(s, other))
            {
                if (!GoesBefore(other, s)) continue;
                float space = s.March.ToExit - other.March.ToExit - s.March.HalfLength - other.March.HalfLength - 0.8f;
                float f = Math.Clamp(space / 2f, 0f, 1f);
                // Far from the gap there is room to close up slowly; only stop at its mouth.
                float toEntry = s.March.ToEntry;
                if (!s.March.HasEntered && toEntry > s.March.HalfLength) f = MathF.Max(f, 0.35f);
                factor = MathF.Min(factor, f);
            }
            else if (Dot(other.Position - s.Position, wanted) > 0f && GoesBefore(other, s)
                && other.CurrentSpeed < s.Def.Speed * 0.7f && Gap(s, other, out _) < 0.8f)
                factor = MathF.Min(factor, 0.6f);
        }
        return factor;
    }

    private static bool SameQueue(SquadState a, SquadState b)
    {
        var (ma, mb) = (a.March, b.March);
        if (!ma.IsTravelling || !mb.IsTravelling || !ma.HasPassage || !mb.HasPassage) return false;
        var (pa, pb) = (ma.Passage, mb.Passage);
        return pa.Key >= 0 && pa.Key == pb.Key && ma.ToEntry < QueueReach && mb.ToEntry < QueueReach
            && Dot(pa.Exit - pa.Entry, pb.Exit - pb.Entry) > 0f;
    }

    /// <summary>A strict order, so two squads never wait for each other.</summary>
    private static bool GoesBefore(SquadState a, SquadState b)
    {
        bool sameKey = a.March.HasPassage && b.March.HasPassage && a.March.Passage.Key == b.March.Passage.Key;
        float da = sameKey ? a.March.ToExit : 0f, db = sameKey ? b.March.ToExit : 0f;
        return MathF.Abs(da - db) > 0.01f ? da < db : string.CompareOrdinal(a.Id, b.Id) < 0;
    }
}
