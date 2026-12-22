namespace OverTheVeil.Battle;

/// <summary>
/// Solid things for individual soldiers: fire trench walls with their sandbags, and structures. Men use the ramps and
/// trench mouths to get in and out. Pure C#, visual only.
/// </summary>
public static class SoldierGround
{
    private const float FloorLimit = 0.66f;     // furthest from the centreline a man on the floor can stand
    private const float LipLimit = 1.72f;       // closest a man outside can stand, clear of the sandbags
    private const float WallMiddle = 0.95f;
    private const float PlaceLimit = 2.4f;
    private const float SlideStep = 0.12f;      // metres per tick a man is eased off a wall
    private const float StructureMargin = 0.4f;

    /// <summary>0 = on the trench floor, otherwise which side of the trench (+1 = +Z).</summary>
    public static int Region(TrenchLine line, float x, float z)
    {
        if (z > line.MaxZ + 2f) return 1;
        if (z < line.MinZ - 2f) return -1;
        if (line.IsOnFloor(x, z, WallMiddle)) return 0;
        return z >= line.CenterZ(x) ? 1 : -1;
    }

    /// <summary>Where to walk right now to reach a place: the place itself, or the way round through the nearest crossing.</summary>
    public static (float X, float Z) StepToward(float x, float z, float toX, float toZ, List<float>? squadCrossings = null)
    {
        foreach (var box in TerrainField.ActiveLayout?.Structures ?? Array.Empty<StructureDef>())
        {
            if (PillboxInterior.StepThrough(box, x, z, toX, toZ, out var door) is not { } next) continue;
            if (next != (door.X, door.Z) || box.Contains(new Vec2(x, z))) return next;
            (toX, toZ) = next; // walk to the back door first, by the usual ways round
        }
        var lines = TrenchLines.All;
        bool up = toZ >= z;
        for (int n = 0; n < lines.Length; n++)
        {
            var line = lines[up ? n : lines.Length - 1 - n];
            if (MathF.Max(z, toZ) < line.MinZ - 2f || MathF.Min(z, toZ) > line.MaxZ + 2f) continue;
            if (MathF.Max(x, toX) < line.MinX || MathF.Min(x, toX) > line.MaxX) continue;
            int here = Region(line, x, z), there = Region(line, toX, toZ);
            if (here == there)
            {
                if (here == 0 && MathF.Abs(toX - x) > 1f) return AlongFloor(line, x, toX);
                continue;
            }

            TrenchCrossing? nearest = null;
            float best = float.MaxValue;
            foreach (var c in line.Crossings)
            {
                if (!c.Joins(here, there)) continue;
                float walk = MathF.Abs(x - c.X) * 1.15f + MathF.Abs(toX - c.X); // nearest first, so he never dithers between two
                if (squadCrossings is not null)
                    foreach (float used in squadCrossings)
                        if (MathF.Abs(used - c.X) < 0.3f) { walk -= 8f; break; }
                if (walk < best) (best, nearest) = (walk, c);
            }
            if (nearest is not { } gate) continue;

            float inside = gate.HalfWidth - 0.45f;
            float lane = gate.X + Math.Clamp(x - gate.X, -inside, inside);
            if (here == 0)
                return MathF.Abs(x - gate.X) > inside + 0.1f ? AlongFloor(line, x, gate.X) : (lane, gate.Z + there * 2.3f);
            bool inMouth = MathF.Abs(x - gate.X) <= inside + 0.1f || (line.IsOpenAt(x, here) && MathF.Abs(x - gate.X) < gate.HalfWidth + 1f);
            return !inMouth ? (lane, gate.Z + here * 2.3f) : (lane, gate.Z + (there == 0 ? 0f : there * 2.3f));
        }
        return AroundStructures(x, z, toX, toZ);
    }

    /// <summary>The nearer corner to aim for when a pillbox stands in the way.</summary>
    private static (float X, float Z) AroundStructures(float x, float z, float toX, float toZ)
    {
        if (TerrainField.ActiveLayout?.Structures is not { Length: > 0 } boxes) return (toX, toZ);
        foreach (var pb in boxes)
        {
            if ((x - pb.X) * (x - pb.X) + (z - pb.Z) * (z - pb.Z) > 144f) continue;
            float sin = MathF.Sin(pb.YawRad), cos = MathF.Cos(pb.YawRad);
            Vec2 Local(float wx, float wz) => new((wx - pb.X) * cos - (wz - pb.Z) * sin, (wx - pb.X) * sin + (wz - pb.Z) * cos);
            Vec2 from = Local(x, z), to = Local(toX, toZ);
            float halfW = pb.Width * 0.5f + StructureMargin, halfD = pb.Depth * 0.5f + StructureMargin;
            if (!Crosses(from, to, halfW - 0.05f, halfD - 0.05f)) continue;
            Vec2 corner = to;
            float best = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                var c = new Vec2((i & 1) == 0 ? halfW + 0.3f : -halfW - 0.3f, (i & 2) == 0 ? halfD + 0.3f : -halfD - 0.3f);
                if (from.DistanceTo(c) < 0.25f || Crosses(from, c, halfW - 0.05f, halfD - 0.05f)) continue;
                float walk = from.DistanceTo(c) * 1.1f + c.DistanceTo(to);
                if (Crosses(c, to, halfW - 0.05f, halfD - 0.05f)) walk += halfW * 2f + halfD * 2f; // still another corner to turn
                if (walk < best) (best, corner) = (walk, c);
            }
            return (pb.X + corner.X * cos + corner.Z * sin, pb.Z - corner.X * sin + corner.Z * cos);
        }
        return (toX, toZ);
    }

    /// <summary>Whether the straight line between two points passes through a box centred on the origin.</summary>
    private static bool Crosses(Vec2 a, Vec2 b, float halfW, float halfD) => Crosses(a, b, halfW, halfD, out _);

    private static bool Crosses(Vec2 a, Vec2 b, float halfW, float halfD, out float enter)
    {
        enter = 0f;
        float leave = 1f;
        foreach (var (start, step, half) in new[] { (a.X, b.X - a.X, halfW), (a.Z, b.Z - a.Z, halfD) })
        {
            if (MathF.Abs(step) < 1e-5f)
            {
                if (MathF.Abs(start) > half) return false;
                continue;
            }
            float t0 = (-half - start) / step, t1 = (half - start) / step;
            enter = MathF.Max(enter, MathF.Min(t0, t1));
            leave = MathF.Min(leave, MathF.Max(t0, t1));
        }
        return enter < leave;
    }

    /// <summary>True when two points are on open ground with no trench or pillbox between them.</summary>
    public static bool InTheOpen(float x, float z, float toX, float toZ)
    {
        foreach (var line in TrenchLines.All)
        {
            int here = Region(line, x, z);
            if (here == 0 || here != Region(line, toX, toZ)) return false;
        }
        return AroundStructures(x, z, toX, toZ) == (toX, toZ);
    }

    private static (float X, float Z) AlongFloor(TrenchLine line, float x, float toX)
    {
        float next = x + Math.Clamp(toX - x, -0.9f, 0.9f);
        return (next, line.CenterZ(next));
    }

    /// <summary>Eases a man who walked into a wall back to the side he came from. Returns true if he was moved.</summary>
    public static bool KeepOut(float fromX, float fromZ, ref float x, ref float z)
    {
        bool moved = false;
        foreach (var line in TrenchLines.All)
        {
            if (z < line.MinZ - LipLimit || z > line.MaxZ + LipLimit) continue;
            var (dist, side, centre) = line.Nearest(x, z);
            if (dist <= FloorLimit || dist >= LipLimit || line.IsOpenAt(x, side)) continue;
            bool wasInside = line.Query(fromX, fromZ).Dist < WallMiddle;
            float limit = wasInside ? FloorLimit : LipLimit;
            float change = Math.Clamp(limit - dist, -SlideStep, SlideStep);
            x += (x - centre.X) / dist * change;
            z += (z - centre.Z) / dist * change;
            moved = true;
        }
        return KeepOutOfStructures(ref x, ref z, SlideStep, (fromX, fromZ)) || moved;
    }

    /// <summary>Keeps a man's place in the column on the same side of every trench wall as the path he follows.</summary>
    public static void KeepBeside(Vec2 path, ref float x, ref float z)
    {
        foreach (var line in TrenchLines.All)
        {
            if (MathF.Min(z, path.Z) > line.MaxZ + LipLimit || MathF.Max(z, path.Z) < line.MinZ - LipLimit) continue;
            int region = Region(line, path.X, path.Z);
            if (region == Region(line, x, z) && (region != 0 || line.IsOnFloor(x, z, FloorLimit))) continue;
            x = path.X + (x - path.X) * 0.4f;
            z = path.Z + (z - path.Z) * 0.4f;
            if (Region(line, x, z) != region) (x, z) = (path.X, path.Z);
        }
    }

    /// <summary>Moves a place that landed in or across a trench, or in a pillbox, to clear ground on the squad's side.</summary>
    public static void ClearPlace(Vec2 squad, int holdSide, ref float x, ref float z)
    {
        foreach (var line in TrenchLines.All)
        {
            if (MathF.Min(z, squad.Z) > line.MaxZ + PlaceLimit || MathF.Max(z, squad.Z) < line.MinZ - PlaceLimit) continue;
            if (x < line.MinX - 0.5f || x > line.MaxX + 0.5f) continue;
            int side = Region(line, squad.X, squad.Z);
            if (side == 0) side = holdSide;
            float centre = line.CenterZ(x);
            float off = (z - centre) * side;
            // Ranks that do not fit stand closer together behind the lip.
            if (off < PlaceLimit) z = centre + side * (PlaceLimit + MathF.Min(2.2f, (PlaceLimit - off) * 0.35f));
        }
        ThisSideOfStructures(squad, ref x, ref z);
        KeepOutOfStructures(ref x, ref z, float.MaxValue);
    }

    /// <summary>A line passing a pillbox bunches up on the squad's side of it instead of splitting around it.</summary>
    private static void ThisSideOfStructures(Vec2 squad, ref float x, ref float z)
    {
        if (TerrainField.ActiveLayout?.Structures is not { Length: > 0 } boxes) return;
        foreach (var pb in boxes)
        {
            if ((x - pb.X) * (x - pb.X) + (z - pb.Z) * (z - pb.Z) > 144f) continue;
            float sin = MathF.Sin(pb.YawRad), cos = MathF.Cos(pb.YawRad);
            Vec2 Local(float wx, float wz) => new((wx - pb.X) * cos - (wz - pb.Z) * sin, (wx - pb.X) * sin + (wz - pb.Z) * cos);
            Vec2 from = Local(squad.X, squad.Z), to = Local(x, z);
            float halfW = pb.Width * 0.5f + StructureMargin, halfD = pb.Depth * 0.5f + StructureMargin;
            if (!Crosses(from, to, halfW, halfD, out float enter) || enter <= 0f) continue;
            float t = MathF.Max(0f, enter - 0.04f) * 0.8f + 0.2f * enter * enter;
            x = squad.X + (x - squad.X) * t;
            z = squad.Z + (z - squad.Z) * t;
        }
    }

    private static bool KeepOutOfStructures(ref float x, ref float z, float step, (float X, float Z)? from = null)
    {
        if (TerrainField.ActiveLayout?.Structures is not { Length: > 0 } boxes) return false;
        bool moved = false;
        foreach (var pb in boxes)
        {
            float dx = x - pb.X, dz = z - pb.Z;
            if (dx * dx + dz * dz > 49f) continue;
            if (from is { } was && PillboxInterior.Admits(pb, was.X, was.Z, x, z)) continue;
            float sin = MathF.Sin(pb.YawRad), cos = MathF.Cos(pb.YawRad);
            float u = dx * cos - dz * sin, v = dx * sin + dz * cos;
            float overU = pb.Width * 0.5f + StructureMargin - MathF.Abs(u), overV = pb.Depth * 0.5f + StructureMargin - MathF.Abs(v);
            if (overU <= 0f || overV <= 0f) continue;
            if (overU < overV) u += MathF.CopySign(MathF.Min(overU, step), u);
            else v += MathF.CopySign(MathF.Min(overV, step), v);
            x = pb.X + u * cos + v * sin;
            z = pb.Z - u * sin + v * cos;
            moved = true;
        }
        return moved;
    }
}
