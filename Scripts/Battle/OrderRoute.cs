namespace OverTheVeil.Battle;

/// <summary>A straight piece of a drawn route: its middle, and the way from its start to its end.</summary>
public readonly record struct RoutePiece(float X, float Y, float Z, float AlongX, float AlongY, float AlongZ);

/// <summary>Turns the route a squad will walk into short pieces that follow the ground. Pure C#, so the tests can check where a line really ends.</summary>
public static class OrderRoute
{
    /// <summary>Adds the pieces from a squad through the waypoints still ahead of it to its goal.</summary>
    public static void Trace(Vec2 from, IReadOnlyList<Vec2> waypoints, int next, Vec2 goal, Func<float, float, float> height,
        float pieceLength, float lift, List<RoutePiece> into)
    {
        var at = from;
        for (int i = Math.Max(0, next); i < waypoints.Count; i++) at = Leg(at, waypoints[i], height, pieceLength, lift, into);
        Leg(at, goal, height, pieceLength, lift, into);
    }

    private static Vec2 Leg(Vec2 from, Vec2 to, Func<float, float, float> height, float pieceLength, float lift, List<RoutePiece> into)
    {
        float length = from.DistanceTo(to);
        if (length < 0.05f) return from;
        int pieces = Math.Max(1, (int)MathF.Ceiling(length / pieceLength));
        var step = (to - from) * (1f / pieces);
        float y = height(from.X, from.Z);
        for (int i = 0; i < pieces; i++)
        {
            var a = from + step * i;
            var b = a + step;
            float yb = height(b.X, b.Z);
            into.Add(new RoutePiece((a.X + b.X) * 0.5f, (y + yb) * 0.5f + lift, (a.Z + b.Z) * 0.5f, step.X, yb - y, step.Z));
            y = yb;
        }
        return to;
    }
}
