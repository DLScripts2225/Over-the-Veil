namespace OverTheVeil.Battle;

/// <summary>
/// A narrow place on a squad's route: a wire gap, trench crossing or trench floor. Key names the place so squads can
/// queue for it (negative: no queue). EntryLeft and ExitLeft are the metres of route still to walk at each end.
/// </summary>
public readonly record struct RoutePassage(Vec2 Entry, Vec2 Exit, int Key, float EntryLeft, float ExitLeft, float GateX);

/// <summary>
/// Remembers the ground a squad has covered and what narrow places lie ahead. The squad forms a column only to
/// pass such a place, keeps it until the last man is through, and each man follows the path rather than swinging
/// around the squad centre. Pure C#.
/// </summary>
public sealed class SquadMarch
{
    public const float FormColumnDistance = 10f; // start narrowing this far before a narrow place
    private const float ReshapeSeconds = 2.4f;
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
    public bool HasEntered => HasPassage && _left <= Passage.EntryLeft;
    /// <summary>Metres until the squad centre is out of the current narrow place; negative once it is out.</summary>
    public float ToExit => HasPassage ? _left - Passage.ExitLeft : float.MaxValue;
    /// <summary>Metres until the squad centre enters the current narrow place; negative once inside.</summary>
    public float ToEntry => HasPassage ? _left - Passage.EntryLeft : float.MaxValue;
    /// <summary>The squad is walking somewhere this tick, rather than holding or shooting.</summary>
    public bool IsTravelling { get; set; }
    /// <summary>Halted on a trench floor, so the men stand in a thin row along it.</summary>
    public bool HoldsFloor { get; private set; }
    /// <summary>Seconds the squad has barely moved while trying to get somewhere.</summary>
    public float StuckTime { get; set; }

    /// <summary>Goal of the current route, or null when there is none.</summary>
    public Vec2? RouteGoal { get; private set; }
    public Vec2 RouteStart { get; private set; }
    public float SinceRoutePlanned { get; private set; }
    /// <summary>X positions of the trench crossings the squad used lately or is about to use, so its men take the same ones.</summary>
    public List<float> CrossingXs { get; } = new();
    /// <summary>Communication trench the route should use.</summary>
    public TrenchLine? Via { get; set; }

    /// <summary>The trench the route ends in, if any: the column then strings out along its floor.</summary>
    public TrenchLine? EndsIn { get; private set; }

    private readonly List<Vec2> _trail = new();
    private int _next;
    private float _left;

    public void SetColumnSize(int men) => HalfLength = FormationLayout.ColumnHalfLength(men);

    /// <summary>
    /// Call after a new route was planned into <see cref="Passages"/>. A squad setting out along a trench floor is in
    /// column from the first step, strung out along the floor behind it.
    /// </summary>
    public void StartRoute(SquadState s, Vec2 goal, TrenchLine? startsIn, TrenchLine? endsIn)
    {
        EndsIn = endsIn;
        _next = 0;
        _left = RouteLeft(s);
        RouteGoal = goal;
        RouteStart = s.Position;
        foreach (var p in Passages)
            if (p.Key >= RouteBarriers.TrenchKeys) CrossingXs.Add(p.GateX);
        if (CrossingXs.Count > 8) CrossingXs.RemoveRange(0, CrossingXs.Count - 8);
        SinceRoutePlanned = 0f;
        StuckTime = 0f;
        if (startsIn is null || Blend > 0f || Passages.Count == 0 || s.Waypoints.Count == 0) return;
        float back = s.Waypoints[0].X >= s.Position.X ? -1f : 1f;
        _trail.Clear();
        for (float d = MathF.Ceiling(HalfLength) + 2f; d > 0f; d -= 0.5f)
        {
            float x = Math.Clamp(s.Position.X + back * d, startsIn.MinX, startsIn.MaxX);
            _trail.Add(new Vec2(x, startsIn.CenterZ(x)));
        }
        Blend = 1f;
    }

    public bool IsHeadingFor(int key)
    {
        for (int i = _next; i < Passages.Count; i++)
            if (Passages[i].Key == key) return true;
        return false;
    }

    public void ClearRoute()
    {
        Passages.Clear();
        _next = 0;
        _left = 0f;
        RouteGoal = null;
        EndsIn = null;
        Via = null;
        StuckTime = 0f;
    }

    public void Update(SquadState s, float dt)
    {
        SinceRoutePlanned += dt;
        if (_trail.Count == 0 || _trail[^1].DistanceTo(s.Position) >= TrailSpacing)
        {
            if (_trail.Count == TrailPoints) _trail.RemoveAt(0);
            _trail.Add(s.Position);
        }

        HoldsFloor = !IsTravelling && !s.IsInTrench && OnAnyFloor(s.Position);
        InColumn = false;
        if (IsTravelling && s.Def.ModelCount > 1)
        {
            _left = RouteLeft(s);
            while (HasPassage && _left < Passage.ExitLeft - HalfLength - 0.6f) _next++; // last man is through
            InColumn = HasPassage && _left <= Passage.EntryLeft + FormColumnDistance;
        }
        float change = dt / ReshapeSeconds;
        Blend = Math.Clamp(Blend + (InColumn ? change : -change), 0f, 1f);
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
            if (EndsIn is null) return from + dir * left;
            float x = Math.Clamp(from.X + (dir.X >= 0f ? left : -left), EndsIn.MinX, EndsIn.MaxX);
            return new Vec2(x, EndsIn.CenterZ(x));
        }
        dir *= -1f;
        for (int i = _trail.Count - 1; i >= 0; i--)
            if (StepAlong(ref from, ref dir, _trail[i], ref left)) return from;
        // The squad has not walked that far yet: queue up behind it, but on the same side of any trench.
        Vec2 tail = from + dir * left;
        float tx = tail.X, tz = tail.Z;
        if (!SoldierGround.InTheOpen(from.X, from.Z, tx, tz)) SoldierGround.ClearPlace(from, 1, ref tx, ref tz);
        return new Vec2(tx, tz);
    }

    /// <summary>
    /// For a man who has dropped behind: a point a little further along the ground the squad has covered, so he uses
    /// the same gap in the wire. Null when he is nowhere near that ground, or already past it.
    /// </summary>
    public Vec2? CatchUpPoint(float x, float z, float ahead = 1.6f)
    {
        int nearest = -1;
        float best = 9f;
        for (int i = 0; i < _trail.Count; i++)
        {
            float dx = _trail[i].X - x, dz = _trail[i].Z - z, d = dx * dx + dz * dz;
            if (d < best) (best, nearest) = (d, i);
        }
        int to = nearest + (int)(ahead / TrailSpacing);
        return nearest < 0 || to >= _trail.Count ? null : _trail[to];
    }

    /// <summary>Half the depth of ground a squad fills when it holds a trench floor.</summary>
    public const float FloorHalfDepth = 1f;

    /// <summary>Half the stretch of floor it takes up: close enough together for three squads to share a sector.</summary>
    public static float FloorHalfWidth(float footprintHalfWidth) => Math.Clamp(footprintHalfWidth + 0.6f, 2f, 3.7f);

    public static bool OnAnyFloor(Vec2 p)
    {
        foreach (var line in TrenchLines.All)
            if (line.IsOnFloor(p.X, p.Z, 0.95f)) return true;
        return false;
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
