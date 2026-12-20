namespace OverTheVeil.Battle;

/// <summary>A narrow place on a squad's route: a wire gap or a trench crossing. Key names the place itself.</summary>
public readonly record struct RoutePassage(Vec2 Entry, Vec2 Exit, int Key);

/// <summary>
/// Remembers the ground a squad has covered and what narrow places lie ahead. The squad forms a column only to
/// pass such a place, keeps it until the last man is through, and each man follows the path rather than swinging
/// around the squad centre. Pure C#.
/// </summary>
public sealed class SquadMarch
{
    public const float FormColumnDistance = 10f; // start narrowing this far before a narrow place
    private const float ReshapeSeconds = 2.0f;
    private const float TrailSpacing = 0.35f;
    private const int TrailPoints = 64;

    public List<RoutePassage> Passages { get; } = new();
    public bool InColumn { get; private set; }
    /// <summary>0 = full line, 1 = full column.</summary>
    public float Blend { get; private set; }
    /// <summary>Half the length of the column, front man to rear man.</summary>
    public float HalfLength { get; private set; } = 2f;
    public bool HasPassage => _next < Passages.Count;
    public RoutePassage Passage => Passages[_next];
    /// <summary>True once the squad centre has walked into the current narrow place.</summary>
    public bool HasEntered { get; private set; }
    /// <summary>Metres walked since the squad centre left the current narrow place (0 while still in or before it).</summary>
    public float WalkedPastExit { get; private set; }

    private readonly List<Vec2> _trail = new();
    private int _next;
    private bool _pastExit;

    public void SetColumnSize(int men) => HalfLength = FormationLayout.ColumnHalfLength(men);

    /// <summary>Call after a new route was planned into <see cref="Passages"/>.</summary>
    public void StartRoute()
    {
        _next = 0;
        HasEntered = _pastExit = false;
        WalkedPastExit = 0f;
    }

    public void ClearRoute()
    {
        Passages.Clear();
        StartRoute();
    }

    public void Update(SquadState s, bool travelling, float dt)
    {
        float walked = s.Position.DistanceTo(s.PrevPosition);
        if (_trail.Count == 0 || _trail[^1].DistanceTo(s.Position) >= TrailSpacing)
        {
            if (_trail.Count == TrailPoints) _trail.RemoveAt(0);
            _trail.Add(s.Position);
        }

        InColumn = false;
        if (travelling && s.Def.ModelCount > 1)
        {
            while (HasPassage)
            {
                if (!TrackPassage(s.Position, walked)) break;
                _next++;
                HasEntered = _pastExit = false;
                WalkedPastExit = 0f;
            }
            if (HasPassage)
                InColumn = HasEntered || s.Position.DistanceTo(Passage.Entry) <= FormColumnDistance;
        }
        float change = dt / ReshapeSeconds;
        Blend = Math.Clamp(Blend + (InColumn ? change : -change), 0f, 1f);
    }

    /// <summary>Returns true once the whole column is through the current passage.</summary>
    private bool TrackPassage(Vec2 pos, float walked)
    {
        var p = Passage;
        Vec2 along = p.Exit - p.Entry;
        float length = along.Length;
        Vec2 dir = along.Normalized();
        Vec2 rel = pos - p.Entry;
        float t = rel.X * dir.X + rel.Z * dir.Z;
        float side = MathF.Abs(rel.X * dir.Z - rel.Z * dir.X);
        if (!HasEntered && t >= 0f && (side < 3.5f || t > length)) HasEntered = true;
        if (HasEntered && !_pastExit && t >= length - 0.4f) _pastExit = true;
        if (_pastExit) WalkedPastExit += walked;
        return _pastExit && WalkedPastExit >= HalfLength + 0.6f;
    }

    /// <summary>
    /// Point on the squad's path <paramref name="offset"/> metres ahead of (positive) or behind (negative) its centre:
    /// the planned route in front and the ground actually walked behind.
    /// </summary>
    public Vec2 PointOnPath(SquadState s, float offset)
    {
        Vec2 from = s.Position;
        Vec2 dir = s.Facing.Normalized();
        float left = MathF.Abs(offset);
        if (offset >= 0f)
        {
            for (int i = s.WaypointIndex; i < s.Waypoints.Count; i++)
                if (StepAlong(ref from, ref dir, s.Waypoints[i], ref left)) return from;
            return from + dir * left;
        }
        dir *= -1f;
        for (int i = _trail.Count - 1; i >= 0; i--)
            if (StepAlong(ref from, ref dir, _trail[i], ref left)) return from;
        return from + dir * left;
    }

    /// <summary>Distance still to walk along the planned route.</summary>
    public static float RouteLeft(SquadState s)
    {
        float total = 0f;
        Vec2 from = s.Position;
        for (int i = s.WaypointIndex; i < s.Waypoints.Count; i++)
        {
            total += from.DistanceTo(s.Waypoints[i]);
            from = s.Waypoints[i];
        }
        return total;
    }

    private static bool StepAlong(ref Vec2 from, ref Vec2 dir, Vec2 to, ref float left)
    {
        float len = from.DistanceTo(to);
        if (len < 0.05f) return false;
        dir = (to - from) * (1f / len);
        if (len >= left)
        {
            from += dir * left;
            return true;
        }
        left -= len;
        from = to;
        return false;
    }
}
