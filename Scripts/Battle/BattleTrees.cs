using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>One tree of a wood. A shell snaps it for good; the direction it falls in is part of the state, so every replay looks the same.</summary>
public sealed class BattleTree
{
    public required int Wood { get; init; }
    public required Vec2 Position { get; init; }
    public required int Variant { get; init; }
    public required float Width { get; init; }
    public required float Height { get; init; }
    public required float Yaw { get; init; }
    public bool IsFelled { get; internal set; }
    public Vec2 FallDirection { get; internal set; }
}

/// <summary>Plants the woods of the active battlefield. Needs the layout's trenches and craters to be in place.</summary>
public static class BattleTrees
{
    public const int Variants = 4;

    public static List<BattleTree> Plant(BattlefieldLayout layout)
    {
        var trees = new List<BattleTree>();
        var rng = new Random(layout.Seed);
        for (int w = 0; w < layout.WoodClusters.Length; w++)
        {
            var wood = layout.WoodClusters[w];
            int placed = 0;
            for (int guard = 0; placed < wood.TreeCount && guard < wood.TreeCount * 12; guard++)
            {
                float angle = (float)rng.NextDouble() * MathF.Tau;
                float reach = MathF.Sqrt((float)rng.NextDouble()) * wood.Radius;
                float x = wood.X + MathF.Cos(angle) * reach, z = wood.Z + MathF.Sin(angle) * reach;
                if (NearTrench(x, z, 3.6f) || InCrater(x, z) || layout.Structures.Any(s => s.DistanceTo(new Vec2(x, z)) < 1.2f)) continue;
                float size = 0.75f + (float)rng.NextDouble() * 0.55f;
                trees.Add(new BattleTree
                {
                    Wood = w,
                    Position = new Vec2(x, z),
                    Variant = rng.Next(Variants),
                    Width = size,
                    Height = size * (0.85f + (float)rng.NextDouble() * 0.3f),
                    Yaw = (float)rng.NextDouble() * MathF.Tau,
                });
                placed++;
            }
        }
        return trees;
    }

    public static bool NearTrench(float x, float z, float margin)
    {
        foreach (var l in TrenchLines.All)
        {
            if (z < l.MinZ - margin || z > l.MaxZ + margin) continue;
            if (l.Query(x, z).Dist < margin) return true;
        }
        foreach (var l in TrenchLines.AuxLines)
        {
            if (z < l.MinZ - margin || z > l.MaxZ + margin || x < l.MinX - margin || x > l.MaxX + margin) continue;
            if (l.Query(x, z).Dist < margin) return true;
        }
        return false;
    }

    public static bool InCrater(float x, float z)
    {
        foreach (var c in TerrainField.Craters)
            if ((x - c.X) * (x - c.X) + (z - c.Z) * (z - c.Z) < c.Radius * c.Radius * 0.8f) return true;
        return false;
    }
}
