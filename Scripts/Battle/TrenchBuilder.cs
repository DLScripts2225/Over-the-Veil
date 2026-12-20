using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Dresses every zigzag trench line with TrenchKit modules: corrugated-iron revetments and pickets on
/// both walls, duckboards along the floor, a three-high sandbag parapet on the enemy lip and a lower
/// parados behind. One MultiMeshInstance3D per module type keeps it to a handful of draw calls.
/// </summary>
public static class TrenchBuilder
{
    public static void Build(Node3D parent)
    {
        var panels = new List<Transform3D>();
        var pickets = new List<Transform3D>();
        var ducks = new List<Transform3D>();
        var bags = new List<(Transform3D, Color)>();
        var rng = new Random(1915);

        const float wallMid = (TrenchLines.FloorHalfWidth + TrenchLines.TopHalfWidth) * 0.5f - 0.07f;
        float lean = MathF.Atan2(TrenchLines.TopHalfWidth - TrenchLines.FloorHalfWidth, TrenchLines.Depth);

        foreach (var line in TrenchLines.All)
        {
            DressLine(line, isAux: false, panels, pickets, ducks, bags, rng, wallMid, lean);
        }
        foreach (var aux in TrenchLines.AuxLines)
        {
            DressLine(aux, isAux: true, panels, pickets, ducks, bags, rng, wallMid * 0.78f, lean);
        }

        parent.AddChild(Instance(TrenchKit.CorrugatedPanel(), TrenchKit.RustyIron(), panels, "Revetments"));
        parent.AddChild(Instance(TrenchKit.Picket(), TrenchKit.WetTimber(), pickets, "Pickets"));
        parent.AddChild(Instance(TrenchKit.Duckboard(), TrenchKit.WetTimber(), ducks, "Duckboards"));

        var burlap = TrenchKit.Burlap();
        burlap.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = TrenchKit.Sandbag(),
            InstanceCount = bags.Count,
        };
        for (int i = 0; i < bags.Count; i++)
        {
            mm.SetInstanceTransform(i, bags[i].Item1);
            mm.SetInstanceColor(i, bags[i].Item2);
        }
        parent.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = burlap, Name = "Sandbags" });

        BuildPillboxes(parent);
        BuildBogCauseways(parent);
    }

    private static void DressLine(
        TrenchLine line, bool isAux,
        List<Transform3D> panels, List<Transform3D> pickets, List<Transform3D> ducks,
        List<(Transform3D, Color)> bags, Random rng, float wallMid, float lean)
    {
        float depthScale = isAux ? 0.78f : 1f;
        float topHalf = TrenchLines.TopHalfWidth * depthScale;

        foreach (var s in line.Segments)
        {
            float len = s.Length;
            if (len < 0.2f) continue;
            var dir = new Vector3((s.BX - s.AX) / len, 0f, (s.BZ - s.AZ) / len);
            var nrm = new Vector3(-dir.Z, 0f, dir.X);
            var a = new Vector3(s.AX, 0f, s.AZ);

            float Floor(Vector3 p) => TerrainField.SampleHeight(p.X, p.Z);

            int n = Math.Max(1, (int)MathF.Ceiling(len / TrenchKit.PanelWidth));
            float pw = len / n;
            foreach (float side in new[] { -1f, 1f })
            {
                var outward = nrm * side;
                var up = (Vector3.Up * MathF.Cos(lean) + outward * MathF.Sin(lean)).Normalized();
                var fwd = dir.Cross(up).Normalized();
                for (int i = 0; i < n; i++)
                {
                    var c = a + dir * (pw * (i + 0.5f));
                    if (IsOpen(line, c, side * nrm.Z, pw * 0.4f)) continue;
                    float fy = Floor(c);
                    var basis = new Basis(dir * (pw / TrenchKit.PanelWidth * 1.03f), up * depthScale, fwd)
                        * Basis.FromEuler(new Vector3(0f, 0f, (float)(rng.NextDouble() - 0.5) * 0.04f));
                    panels.Add(new Transform3D(basis, c + outward * wallMid + Vector3.Up * (fy + TrenchLines.Depth * depthScale * 0.5f + 0.02f)));

                    var pk = a + dir * (pw * i);
                    pickets.Add(new Transform3D(new Basis(dir, up * depthScale, fwd), pk + outward * (wallMid - 0.05f) + Vector3.Up * (Floor(pk) + TrenchLines.Depth * depthScale * 0.5f + 0.1f)));
                }
            }

            int nd = Math.Max(1, (int)MathF.Round(len / TrenchKit.DuckLength));
            float dl = len / nd;
            for (int i = 0; i < nd; i++)
            {
                var c = a + dir * (dl * (i + 0.5f));
                var basis = new Basis(dir * (dl / TrenchKit.DuckLength * 0.97f), Vector3.Up, dir.Cross(Vector3.Up) * depthScale)
                    * Basis.FromEuler(new Vector3((float)(rng.NextDouble() - 0.5) * 0.05f, 0f, (float)(rng.NextDouble() - 0.5) * 0.04f));
                ducks.Add(new Transform3D(basis, c + Vector3.Up * (Floor(c) + 0.08f)));
            }

            foreach (var ramp in line.Crossings)
                if (ramp.IsRamp && ramp.X > s.AX && ramp.X <= s.BX) AddRampBoards(ducks, ramp);

            if (isAux)
            {
                AddBagWall(bags, rng, a, dir, nrm, len, topHalf + 0.25f, 1);
                AddBagWall(bags, rng, a, dir, -nrm, len, topHalf + 0.25f, 1);
            }
            else
            {
                AddBagWall(bags, rng, a, dir, nrm * line.FrontDir, len, topHalf + 0.3f, 3, line);
                if (rng.NextDouble() > 0.25) AddBagWall(bags, rng, a, dir, -nrm * line.FrontDir, len, topHalf + 0.28f, 2, line);
            }
        }
    }

    /// <summary>True where a ramp or side trench leaves no room for a wall.</summary>
    private static bool IsOpen(TrenchLine line, Vector3 p, float sideZ, float margin)
    {
        foreach (var c in line.Crossings)
            if (MathF.Abs(p.X - c.X) < c.HalfWidth + margin && (c.Side == 0 || c.Side == MathF.Sign(sideZ))) return true;
        return false;
    }

    /// <summary>Duckboards up both slopes of a crossing, so the way in and out is easy to see.</summary>
    private static void AddRampBoards(List<Transform3D> ducks, TrenchCrossing ramp)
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
            ducks.Add(new Transform3D(basis, (low + high) * 0.5f + up * 0.08f));
        }
    }

    private static void BuildPillboxes(Node3D parent) => PillboxMeshBuilder.Build(parent);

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
            parent.AddChild(Instance(TrenchKit.Duckboard(), TrenchKit.WetTimber(), planks, "CausewayDuckboards"));
    }

    /// <summary>Builds a compact 3D hasty forward trench: shallow earth berm, 2-high sandbag parapet, and duckboards.</summary>
    public static Node3D BuildHastyTrenchMesh(TrenchSegment tr)
    {
        var root = new Node3D { Name = $"Hasty_{tr.Id}" };
        float frontDir = tr.Side == Core.Alliance.Entente ? 1f : -1f;
        float len = tr.HalfWidth * 1.8f;
        var a = new Vector3(tr.Center.X - len * 0.5f, 0f, tr.Center.Z);
        var dir = new Vector3(1f, 0f, 0f);
        var outward = new Vector3(0f, 0f, frontDir);
        var rng = new Random(tr.Id.GetHashCode());

        var bags = new List<(Transform3D, Color)>();
        AddBagWall(bags, rng, a, dir, outward, len, offset: 0.72f, rows: 2);

        var burlap = TrenchKit.Burlap();
        burlap.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        var bagMm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = TrenchKit.Sandbag(),
            InstanceCount = bags.Count,
        };
        for (int i = 0; i < bags.Count; i++)
        {
            bagMm.SetInstanceTransform(i, bags[i].Item1);
            bagMm.SetInstanceColor(i, bags[i].Item2);
        }
        root.AddChild(new MultiMeshInstance3D { Multimesh = bagMm, MaterialOverride = burlap, Name = "HastySandbags" });

        // Shallow earth berm in front of sandbags
        float gy = TerrainTextures.SampleHeight(tr.Center.X, tr.Center.Z);
        var bermMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.28f, 0.22f, 0.16f),
            Roughness = 0.96f,
        };
        var berm = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(len * 1.04f, 0.34f, 0.65f) },
            MaterialOverride = bermMat,
            Position = new Vector3(tr.Center.X, gy + 0.08f, tr.Center.Z + frontDir * 1.05f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
        root.AddChild(berm);

        // Two wooden duckboards along the hasty firing bay floor
        var ducks = new List<Transform3D>();
        for (float dx = -len * 0.28f; dx <= len * 0.28f; dx += TrenchKit.DuckLength + 0.15f)
        {
            float px = tr.Center.X + dx;
            float py = TerrainTextures.SampleHeight(px, tr.Center.Z);
            ducks.Add(new Transform3D(Basis.Identity, new Vector3(px, py + 0.02f, tr.Center.Z)));
        }
        if (ducks.Count > 0)
            root.AddChild(Instance(TrenchKit.Duckboard(), TrenchKit.WetTimber(), ducks, "HastyDuckboards"));

        return root;
    }

    private static void AddBagWall(List<(Transform3D, Color)> bags, Random rng, Vector3 a, Vector3 dir, Vector3 outward,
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
                if (line is not null && IsOpen(line, p, outward.Z, 0.15f)) continue;
                float g = TerrainField.SampleHeight(p.X, p.Z);
                var yaw = Basis.FromEuler(new Vector3(
                    (float)(rng.NextDouble() - 0.5) * 0.12f,
                    (float)(rng.NextDouble() - 0.5) * 0.18f,
                    (float)(rng.NextDouble() - 0.5) * 0.10f));
                var basis = new Basis(dir, Vector3.Up, dir.Cross(Vector3.Up)) * yaw
                    * Basis.FromScale(new Vector3(0.9f + (float)rng.NextDouble() * 0.2f, 0.9f + (float)rng.NextDouble() * 0.25f, 1f));
                var pos = p + Vector3.Up * (g + 0.05f + r * TrenchKit.BagHeight * 0.85f);
                float shade = 0.62f + (float)rng.NextDouble() * 0.3f;
                var tint = new Color(shade, shade * 0.95f, shade * 0.83f);
                if (rng.NextDouble() < 0.3) tint = tint.Darkened(0.35f); // mud-soaked
                bags.Add((new Transform3D(basis, pos), tint));
            }
        }
    }

    public static MultiMeshInstance3D Instance(Mesh mesh, Material mat, List<Transform3D> xforms, string name)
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
