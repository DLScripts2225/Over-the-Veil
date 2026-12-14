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
            foreach (var s in line.Segments)
            {
                float len = s.Length;
                if (len < 0.2f) continue;
                var dir = new Vector3((s.BX - s.AX) / len, 0f, (s.BZ - s.AZ) / len);
                var nrm = new Vector3(-dir.Z, 0f, dir.X); // +Z side for a segment running +X
                var a = new Vector3(s.AX, 0f, s.AZ);

                float Floor(Vector3 p) => TerrainField.SampleHeight(p.X, p.Z);

                // Revetment sheets + pickets on both walls.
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
                        float fy = Floor(c);
                        var basis = new Basis(dir * (pw / TrenchKit.PanelWidth * 1.03f), up, fwd)
                            * Basis.FromEuler(new Vector3(0f, 0f, (float)(rng.NextDouble() - 0.5) * 0.04f));
                        panels.Add(new Transform3D(basis, c + outward * wallMid + Vector3.Up * (fy + TrenchLines.Depth * 0.5f + 0.02f)));

                        var pk = a + dir * (pw * i);
                        pickets.Add(new Transform3D(new Basis(dir, up, fwd), pk + outward * (wallMid - 0.05f) + Vector3.Up * (Floor(pk) + TrenchLines.Depth * 0.5f + 0.1f)));
                    }
                }

                // Duckboards along the floor.
                int nd = Math.Max(1, (int)MathF.Round(len / TrenchKit.DuckLength));
                float dl = len / nd;
                for (int i = 0; i < nd; i++)
                {
                    var c = a + dir * (dl * (i + 0.5f));
                    var basis = new Basis(dir * (dl / TrenchKit.DuckLength * 0.97f), Vector3.Up, dir.Cross(Vector3.Up))
                        * Basis.FromEuler(new Vector3((float)(rng.NextDouble() - 0.5) * 0.05f, 0f, (float)(rng.NextDouble() - 0.5) * 0.04f));
                    ducks.Add(new Transform3D(basis, c + Vector3.Up * (Floor(c) + 0.08f)));
                }

                // Parapet (enemy side, 3 high) and parados (rear, 2 high).
                AddBagWall(bags, rng, a, dir, nrm * line.FrontDir, len, TrenchLines.TopHalfWidth + 0.3f, 3);
                if (rng.NextDouble() > 0.25) AddBagWall(bags, rng, a, dir, -nrm * line.FrontDir, len, TrenchLines.TopHalfWidth + 0.28f, 2);
            }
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
    }

    private static void AddBagWall(List<(Transform3D, Color)> bags, Random rng, Vector3 a, Vector3 dir, Vector3 outward,
                                   float len, float offset, int rows)
    {
        const float step = TrenchKit.BagLength * 0.92f;
        for (int r = 0; r < rows; r++)
        {
            float rowOffset = offset + r * 0.07f;
            for (float t = (r % 2) * step * 0.5f; t < len; t += step)
            {
                if (rng.NextDouble() < 0.04) continue; // shot-away gap
                var p = a + dir * t + outward * rowOffset;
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
