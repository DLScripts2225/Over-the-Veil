using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Dresses every zigzag trench line with TrenchKit pieces: iron, plank or woven walls with pickets, duckboards along the
/// floor, ladders, dugout doors, a three-high sandbag parapet on the enemy lip and a lower parados behind.
/// </summary>
public static class TrenchBuilder
{
    /// <summary>Adds pillboxes and causeways to <paramref name="parent"/> and returns the trench pieces for TrenchWreckage to draw.</summary>
    public static List<TrenchPiece> Build(Node3D parent)
    {
        var pieces = new List<TrenchPiece>();
        var rng = new Random(1915);
        const float wallMid = (TrenchLines.FloorHalfWidth + TrenchLines.TopHalfWidth) * 0.5f - 0.07f;
        float lean = MathF.Atan2(TrenchLines.TopHalfWidth - TrenchLines.FloorHalfWidth, TrenchLines.Depth);

        foreach (var line in TrenchLines.All) DressLine(line, false, pieces, rng, wallMid, lean);
        foreach (var aux in TrenchLines.AuxLines) DressLine(aux, true, pieces, rng, wallMid * 0.78f, lean);

        PillboxMeshBuilder.Build(parent);
        BuildBogCauseways(parent);
        return pieces;
    }

    private static void DressLine(TrenchLine line, bool isAux, List<TrenchPiece> pieces, Random rng, float wallMid, float lean)
    {
        float depthScale = isAux ? 0.78f : 1f;
        float topHalf = TrenchLines.TopHalfWidth * depthScale;
        int bay = 0;

        foreach (var s in line.Segments)
        {
            float len = s.Length;
            if (len < 0.2f) continue;
            var dir = new Vector3((s.BX - s.AX) / len, 0f, (s.BZ - s.AZ) / len);
            var nrm = new Vector3(-dir.Z, 0f, dir.X);
            var a = new Vector3(s.AX, 0f, s.AZ);
            string wall = TrenchKit.Walls[rng.Next(TrenchKit.Walls.Length)];
            if (s.IsBay) bay++;

            float Floor(Vector3 p) => TerrainField.SampleHeight(p.X, p.Z);

            int n = Math.Max(1, (int)MathF.Ceiling(len / TrenchKit.PanelWidth));
            float pw = len / n;
            foreach (float side in new[] { -1f, 1f })
            {
                var outward = nrm * side;
                var up = (Vector3.Up * MathF.Cos(lean) + outward * MathF.Sin(lean)).Normalized();
                var along = dir * -side; // so that every piece faces the men
                var facing = along.Cross(up).Normalized();
                bool front = side * nrm.Z * line.FrontDir > 0f;
                for (int i = 0; i < n; i++)
                {
                    var c = a + dir * (pw * (i + 0.5f));
                    if (IsOpen(line, c, side * nrm.Z, pw * 0.4f) || (isAux ? InFireTrench(c + outward * wallMid) : InSideTrench(c + outward * 1.3f))) continue;
                    var middle = c + outward * wallMid + Vector3.Up * (Floor(c) + TrenchLines.Depth * depthScale * 0.5f + 0.02f);
                    bool door = !isAux && !front && s.IsBay && bay % 4 == 1 && i == n / 2;
                    var basis = door
                        ? new Basis(along, Vector3.Up, along.Cross(Vector3.Up))
                        : new Basis(along * (pw / TrenchKit.PanelWidth * 1.03f), up * depthScale, facing) * Basis.FromEuler(new Vector3(0f, 0f, Next(rng, -0.02f, 0.02f)));
                    pieces.Add(new TrenchPiece(door ? "dugout" : wall, new Transform3D(basis, middle), Shade(rng), door ? 0f : Next(rng, 0.10f, 0.70f)));

                    if (!isAux && front && s.IsBay && bay % 3 == 0 && i == 0)
                        pieces.Add(new TrenchPiece("ladder", new Transform3D(new Basis(along, up, facing), middle - outward * 0.16f + up * 0.30f), Shade(rng), 0.45f));

                    var pk = a + dir * (pw * i);
                    pieces.Add(new TrenchPiece("picket", new Transform3D(new Basis(along, up * depthScale, facing),
                        pk + outward * (wallMid - 0.05f) + Vector3.Up * (Floor(pk) + TrenchLines.Depth * depthScale * 0.5f + 0.1f)), Shade(rng), Next(rng, 0.10f, 0.60f)));
                }
            }

            int nd = Math.Max(1, (int)MathF.Round(len / TrenchKit.DuckLength));
            float dl = len / nd;
            for (int i = 0; i < nd; i++)
            {
                var c = a + dir * (dl * (i + 0.5f));
                var basis = new Basis(dir * (dl / TrenchKit.DuckLength * 0.97f), Vector3.Up, dir.Cross(Vector3.Up) * depthScale)
                    * Basis.FromEuler(new Vector3(Next(rng, -0.025f, 0.025f), 0f, Next(rng, -0.02f, 0.02f)));
                pieces.Add(new TrenchPiece("duckboard", new Transform3D(basis, c + Vector3.Up * (Floor(c) + 0.08f)), Shade(rng), Next(rng, 0f, 0.5f)));
            }

            foreach (var ramp in line.Crossings)
                if (ramp.IsRamp && ramp.X > s.AX && ramp.X <= s.BX) AddRampBoards(pieces, ramp);

            if (isAux)
            {
                AddBagWall(pieces, rng, a, dir, nrm, len, topHalf + 0.25f, 1);
                AddBagWall(pieces, rng, a, dir, -nrm, len, topHalf + 0.25f, 1);
            }
            else
            {
                AddBagWall(pieces, rng, a, dir, nrm * line.FrontDir, len, topHalf + 0.3f, 3, line);
                if (rng.NextDouble() > 0.25) AddBagWall(pieces, rng, a, dir, -nrm * line.FrontDir, len, topHalf + 0.28f, 2, line);
            }
        }
    }

    private static bool InFireTrench(Vector3 p) => TrenchLines.All.Any(l => l.IsOnFloor(p.X, p.Z, TrenchLines.TopHalfWidth + 0.12f));

    private static bool InSideTrench(Vector3 p) => TrenchLines.AuxLines.Any(l => l.IsOnFloor(p.X, p.Z, 0.8f));

    private static float Next(Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

    private static Color Shade(Random rng)
    {
        float shade = Next(rng, 0.75f, 1.1f);
        return new Color(shade, shade, shade);
    }

    /// <summary>True where a ramp or side trench leaves no room for a wall.</summary>
    private static bool IsOpen(TrenchLine line, Vector3 p, float sideZ, float margin)
    {
        foreach (var c in line.Crossings)
            if (MathF.Abs(p.X - c.X) < c.HalfWidth + margin && (c.Side == 0 || c.Side == MathF.Sign(sideZ))) return true;
        return false;
    }

    /// <summary>Duckboards up both slopes of a crossing, so the way in and out is easy to see.</summary>
    private static void AddRampBoards(List<TrenchPiece> pieces, TrenchCrossing ramp)
    {
        foreach (float side in new[] { -1f, 1f })
        {
            float z0 = ramp.Z + side * 0.85f, z1 = ramp.Z + side * 2.6f;
            var low = new Vector3(ramp.X, TerrainField.SampleHeight(ramp.X, z0), z0);
            var high = new Vector3(ramp.X, TerrainField.SampleHeight(ramp.X, z1), z1);
            var along = (high - low).Normalized();
            var across = Vector3.Right;
            var up = along.Cross(across) * side;
            if (up.Y < 0f) up = -up;
            var basis = new Basis(along * ((high - low).Length() / TrenchKit.DuckLength), up, along.Cross(up) * 1.3f);
            pieces.Add(new TrenchPiece("duckboard", new Transform3D(basis, (low + high) * 0.5f + up * 0.08f), Colors.White, 0.2f));
        }
    }

    private static void BuildBogCauseways(Node3D parent)
    {
        var layout = TerrainField.ActiveLayout;
        if (layout is null || layout.Archetype != BattlefieldArchetype.ShellHoleBog) return;

        var planks = new List<Transform3D>();
        foreach (var hf in layout.Hills)
        {
            if (hf.Height <= 0.2f || hf.RadiusZ < 8f) continue;
            var dir = new Vector3(MathF.Sin(hf.RotationRad), 0f, MathF.Cos(hf.RotationRad));
            var rot = Basis.FromEuler(new Vector3(0f, hf.RotationRad + MathF.PI * 0.5f, 0f));
            for (float s = -hf.RadiusZ * 0.85f; s <= hf.RadiusZ * 0.85f; s += TrenchKit.DuckLength * 1.1f)
            {
                float x = hf.X + dir.X * s;
                float z = hf.Z + dir.Z * s;
                float y = TerrainField.SampleHeight(x, z);
                planks.Add(new Transform3D(rot, new Vector3(x, y + 0.08f, z)));
            }
        }
        if (planks.Count > 0)
            parent.AddChild(Instance(TrenchKit.Piece("duckboard"), null, planks, "CausewayDuckboards"));
    }

    /// <summary>A hasty forward trench: an earth berm (added to <paramref name="parent"/>), a two-high parapet and duckboards.</summary>
    public static List<TrenchPiece> HastyTrench(Node3D parent, TrenchSegment tr)
    {
        var pieces = new List<TrenchPiece>();
        float frontDir = tr.Side == Core.Alliance.Entente ? 1f : -1f;
        float len = tr.HalfWidth * 1.8f;
        var a = new Vector3(tr.Center.X - len * 0.5f, 0f, tr.Center.Z);
        var rng = new Random(tr.Id.GetHashCode());
        AddBagWall(pieces, rng, a, Vector3.Right, new Vector3(0f, 0f, frontDir), len, offset: 0.72f, rows: 2);

        var berm = new List<Transform3D>();
        for (float x = 0f; x <= len; x += 0.55f)
        {
            var at = a + new Vector3(x, 0f, frontDir * Next(rng, 0.95f, 1.2f));
            at.Y = TerrainField.SampleHeight(at.X, at.Z) - 0.05f;
            berm.Add(new Transform3D(Basis.FromEuler(new Vector3(0f, Next(rng, 0f, MathF.Tau), 0f)) * Basis.FromScale(new Vector3(0.6f, Next(rng, 0.22f, 0.36f), 0.5f)), at));
        }
        parent.AddChild(Instance(TrenchKit.EarthHeap(), null, berm, "Berm"));

        for (float dx = -len * 0.28f; dx <= len * 0.28f; dx += TrenchKit.DuckLength + 0.15f)
        {
            float x = tr.Center.X + dx;
            pieces.Add(new TrenchPiece("duckboard", new Transform3D(Basis.Identity, new Vector3(x, TerrainField.SampleHeight(x, tr.Center.Z) + 0.05f, tr.Center.Z)), Shade(rng), 0.3f));
        }
        return pieces;
    }

    private static void AddBagWall(List<TrenchPiece> pieces, Random rng, Vector3 a, Vector3 dir, Vector3 outward,
                                   float len, float offset, int rows, TrenchLine? line = null)
    {
        const float step = TrenchKit.BagLength * 0.92f;
        for (int r = 0; r < rows; r++)
        {
            float rowOffset = offset + r * 0.07f;
            for (float t = (r % 2) * step * 0.5f; t < len; t += step)
            {
                if (rng.NextDouble() < 0.04) continue; // shot-away gap
                var p = a + dir * t + outward * rowOffset;
                if (line is not null && IsOpen(line, p, outward.Z, 0.5f)) continue;
                // At the corners one bay's parapet would reach over the next bay.
                if (InFireTrench(p)) continue;
                float g = TerrainField.SampleHeight(p.X, p.Z);
                var yaw = Basis.FromEuler(new Vector3(
                    (float)(rng.NextDouble() - 0.5) * 0.12f,
                    (float)(rng.NextDouble() - 0.5) * 0.18f,
                    (float)(rng.NextDouble() - 0.5) * 0.10f));
                var basis = new Basis(dir, Vector3.Up, dir.Cross(Vector3.Up)) * yaw
                    * Basis.FromScale(new Vector3(0.9f + (float)rng.NextDouble() * 0.2f, 0.9f + (float)rng.NextDouble() * 0.25f, 1f));
                var pos = p + Vector3.Up * (g + 0.05f + r * TrenchKit.BagHeight * 0.85f);
                float shade = 0.80f + (float)rng.NextDouble() * 0.35f;
                var tint = new Color(shade, shade * 0.95f, shade * 0.83f);
                if (rng.NextDouble() < 0.3) tint = tint.Darkened(0.35f); // mud-soaked
                // The top row goes first, so no bag is left hanging in the air.
                float toughness = 0.25f + 0.6f * (r + 1) / rows + Next(rng, -0.1f, 0.1f);
                pieces.Add(new TrenchPiece(TrenchKit.Bags[rng.Next(TrenchKit.Bags.Length)], new Transform3D(basis, pos), tint, toughness));
            }
        }
    }

    public static MultiMeshInstance3D Instance(Mesh mesh, Material? mat, List<Transform3D> xforms, string name)
    {
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = mesh,
            InstanceCount = xforms.Count,
        };
        for (int i = 0; i < xforms.Count; i++) mm.SetInstanceTransform(i, xforms[i]);
        return new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, Name = name };
    }
}
