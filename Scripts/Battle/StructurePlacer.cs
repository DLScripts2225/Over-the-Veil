using OverTheVeil.Core;

namespace OverTheVeil.Battle;

public enum StructureKind { Pillbox, Farm, Church, Wall }

/// <summary>A solid box on the battlefield. Local +z is the front (the firing slit of a pillbox); the door is at the back.</summary>
public readonly record struct StructureDef(float X, float Z, float YawRad, float Width, float Depth, StructureKind Kind = StructureKind.Pillbox)
{
    public Vec2 Center => new(X, Z);

    public Vec2 ToLocal(float x, float z)
    {
        float sin = MathF.Sin(YawRad), cos = MathF.Cos(YawRad);
        return new((x - X) * cos - (z - Z) * sin, (x - X) * sin + (z - Z) * cos);
    }

    public Vec2 ToWorld(float u, float v)
    {
        float sin = MathF.Sin(YawRad), cos = MathF.Cos(YawRad);
        return new(X + u * cos + v * sin, Z - u * sin + v * cos);
    }

    /// <summary>Distance from a point to the outside of the box; 0 inside it.</summary>
    public float DistanceTo(Vec2 p)
    {
        var at = ToLocal(p.X, p.Z);
        float du = MathF.Max(0f, MathF.Abs(at.X) - Width * 0.5f), dv = MathF.Max(0f, MathF.Abs(at.Z) - Depth * 0.5f);
        return MathF.Sqrt(du * du + dv * dv);
    }

    public bool Contains(Vec2 p) => DistanceTo(p) <= 0f;
}

/// <summary>Puts a ruined farm or church and a few lengths of garden wall on the flanks, clear of trenches, wire gaps, craters and objectives.</summary>
public static class StructurePlacer
{
    /// <summary>The middle of the field belongs to the assault lanes.</summary>
    private const float InnerEdge = 27f, OuterEdge = 47f;

    public static void AddBuildings(List<StructureDef> structures, int seed, float ruinDensity, IReadOnlyList<TrenchLine> trenches,
        IReadOnlyList<TerrainField.Crater> craters, IReadOnlyList<WireGap> gaps, IReadOnlyList<ObjectiveSpec> objectives, IReadOnlyList<WoodCluster> woods)
    {
        var rng = new Random(seed ^ 0x5eed); // its own dice, so the rest of the layout is unchanged
        float Next(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        bool IsClear(StructureDef s)
        {
            float reach = MathF.Max(s.Width, s.Depth) * 0.5f;
            foreach (var line in trenches)
                if (s.Z > line.MinZ - reach - 4f && s.Z < line.MaxZ + reach + 4f && line.Query(s.X, s.Z).Dist < reach + 3f) return false;
            foreach (var c in craters)
                if (c.Radius > 1.6f && s.DistanceTo(new Vec2(c.X, c.Z)) < c.Radius * 0.6f) return false;
            foreach (var g in gaps)
                if (s.Center.DistanceTo(new Vec2(g.X, g.Z)) < reach + 7f) return false;
            foreach (var o in objectives)
                if (s.Center.DistanceTo(o.Position) < reach + 9f) return false;
            foreach (var w in woods)
                if (s.Kind != StructureKind.Wall && s.Center.DistanceTo(new Vec2(w.X, w.Z)) < w.Radius * 0.6f) return false;
            foreach (var other in structures)
                if (s.Center.DistanceTo(other.Center) < reach + MathF.Max(other.Width, other.Depth) * 0.5f + 5f) return false;
            return true;
        }

        void Place(StructureKind kind, float width, float depth, float zReach, float nearX = 0f, float nearZ = 0f, float spread = 0f)
        {
            for (int guard = 0; guard < 160; guard++)
            {
                float side = rng.Next(2) == 0 ? -1f : 1f;
                float x = spread > 0f ? nearX + Next(-spread, spread) : side * Next(InnerEdge, OuterEdge);
                float z = spread > 0f ? nearZ + Next(-spread, spread) : Next(-zReach, zReach);
                if (MathF.Abs(x) < InnerEdge || MathF.Abs(x) > OuterEdge + 3f) continue;
                float yaw = kind == StructureKind.Wall ? Next(0f, MathF.PI) : Next(-0.45f, 0.45f) + rng.Next(2) * MathF.PI;
                var s = new StructureDef(x, z, yaw, width, depth, kind);
                if (!IsClear(s)) continue;
                structures.Add(s);
                return;
            }
        }

        int before = structures.Count;
        if (rng.Next(3) != 0) Place(StructureKind.Farm, 8f, 5.6f, 8f);
        else Place(StructureKind.Church, 8.6f, 5.4f, 8f);
        if (ruinDensity > 0.9f) Place(StructureKind.Farm, 8f, 5.6f, 40f);
        var yard = structures.Count > before ? structures[before] : default;
        int walls = 2 + (int)MathF.Round(ruinDensity * 2f);
        for (int i = 0; i < walls; i++)
        {
            if (i < 2 && yard.Width > 0f) Place(StructureKind.Wall, 3.6f, 0.45f, 0f, yard.X, yard.Z, 11f);
            else Place(StructureKind.Wall, 3.6f, 0.45f, 38f);
        }
    }
}
