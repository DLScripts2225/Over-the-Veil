using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// How a squad takes cover in a shell hole: men lie and kneel against its rim, facing the enemy, and those who do not
/// fit lie down behind it. Pure C#, visual only; the cover itself is in BattleSim.CoverFigures.
/// </summary>
public static class ShellHole
{
    public const float Kneeling = 1f, Prone = 2f;
    public const float SmallestRadius = 1.2f;
    private const float ShallowestRatio = 0.11f; // depth to radius; the shallow dips of hilly maps are no holes
    private const float ManWidth = 0.8f;

    /// <summary>Riflemen on foot. Horsemen, armoured men and the undead stay standing, and machines do not fit.</summary>
    public static bool Suits(UnitDefinition def) => SquadSoldiers.MovesAsMen(def) && BattleSim.CanGoToGround(def);

    /// <summary>The hole a point lies in, the one whose middle is nearest for its size; null on level ground.</summary>
    public static TerrainField.Crater? At(BattleSim sim, Vec2 at, float slack = 0f)
    {
        TerrainField.Crater? best = null;
        float nearest = 1f;
        void Try(float x, float z, float radius, float depth)
        {
            if (radius < SmallestRadius || depth < radius * ShallowestRatio) return;
            float share = at.DistanceTo(new Vec2(x, z)) / (radius + slack);
            if (share >= nearest) return;
            nearest = share;
            best = new TerrainField.Crater(x, z, radius, depth);
        }
        foreach (var c in TerrainField.Craters) Try(c.X, c.Z, c.Radius, c.Depth);
        foreach (var c in sim.DynamicCraters) Try(c.X, c.Z, c.Radius, c.Depth);
        return best;
    }

    /// <summary>
    /// Places for a squad, the best first, and how far down each man goes (1 kneeling, 2 lying).
    /// <paramref name="front"/> points to the enemy.
    /// </summary>
    public static (WorldSoldierSlot[] Places, float[] Down) Places(TerrainField.Crater hole, Vec2 front, int count, uint seed)
    {
        var places = new List<WorldSoldierSlot>(count);
        var down = new List<float>(count);
        float yaw = MathF.Atan2(front.X, front.Z);

        void Row(float radius, float from, float halfArc, Func<int, float, (float Yaw, float Down)> pose)
        {
            int fit = Math.Max(1, (int)(2f * halfArc * radius / ManWidth));
            bool closed = halfArc >= MathF.PI - 1e-3f;
            for (int i = 0; i < fit && places.Count < count; i++)
            {
                // From the middle outwards: 0, +1, -1, +2, ...
                int step = (i + 1) / 2 * ((i & 1) == 1 ? 1 : -1);
                float jitter = (FormationLayout.Hash01(seed, places.Count, 71) - 0.5f) * 0.12f;
                float angle = step * (2f * halfArc / (closed ? fit : MathF.Max(1f, fit - 1f + 1e-3f)));
                float r = radius + jitter;
                var (turn, low) = pose(places.Count, angle);
                places.Add(new WorldSoldierSlot(hole.X + MathF.Sin(from + angle) * r, hole.Z + MathF.Cos(from + angle) * r,
                    yaw + turn, 1f, 0, 0f, 1f));
                down.Add(low);
            }
        }

        // Against the rim. In front they look out over it; the men at the back kneel and fire across the hole.
        float rim = hole.Radius * 0.78f;
        Row(rim, yaw, MathF.PI, (i, angle) => MathF.Abs(angle) > 1.9f
            ? (angle * 0.15f, Kneeling)
            : (angle * 0.8f, FormationLayout.Hash01(seed, i, 73) < 0.6f ? Prone : Kneeling));
        // Down in the hole, where there is room behind the men at the rim.
        for (float r = rim - 1.35f; r > 0.45f; r -= 1.1f) Row(r, yaw, MathF.PI, (_, _) => (0f, Kneeling));
        // Whoever is left lies behind the far lip, sheltered by the thrown-up earth.
        for (float r = hole.Radius + 1f; places.Count < count; r += 1.5f) Row(r, yaw + MathF.PI, 1.5f, (_, _) => (0f, Prone));
        return (places.ToArray(), down.ToArray());
    }
}
