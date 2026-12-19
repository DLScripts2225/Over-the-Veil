using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Builds detailed WWI Verdun reinforced-concrete casemates/pillboxes replacing gray placeholder boxes:
/// beveled tapered concrete walls grounded deeply into terrain, recessed firing slits (embrasures)
/// with brow lintels and steel trim, angled blast-deflecting concrete roofs, rear steel blast doors,
/// protruding rusted rebar stubs, batched sandbag aprons, and radial blast-scorch Decal overlays.
/// </summary>
public static class PillboxMeshBuilder
{
    private static ImageTexture? _scorchTex;

    public static void Build(Node3D parent)
    {
        var layout = TerrainField.ActiveLayout;
        if (layout is null || layout.Pillboxes.Length == 0) return;

        var concrete = LoadConcreteMaterial();
        var darkInterior = new StandardMaterial3D { AlbedoColor = new Color(0.03f, 0.03f, 0.035f), Roughness = 1.0f };
        var steelDoorMat = new StandardMaterial3D
        {
            AlbedoTexture = TrenchKit.NoiseRamp(0.09f, new Color(0.14f, 0.14f, 0.15f), new Color(0.32f, 0.22f, 0.15f)),
            Metallic = 0.65f,
            Roughness = 0.58f,
            Uv1Triplanar = true,
            Uv1WorldTriplanar = true,
        };
        var rebarMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.36f, 0.18f, 0.10f),
            Metallic = 0.72f,
            Roughness = 0.62f,
        };

        var root = new Node3D { Name = "Pillboxes" };
        parent.AddChild(root);

        var bags = new List<(Transform3D Xform, Color Tint)>();
        var scorchTex = GetScorchTexture();
        var rng = new Random((layout.Seed) + 404);

        for (int i = 0; i < layout.Pillboxes.Length; i++)
        {
            var pb = layout.Pillboxes[i];
            float gy = TerrainField.SampleHeight(pb.X, pb.Z);
            var casemate = BuildCasemateNode(pb, concrete, darkInterior, steelDoorMat, rebarMat, rng);
            casemate.Position = new Vector3(pb.X, gy - 0.18f, pb.Z);
            casemate.Rotation = new Vector3(0f, pb.YawRad, 0f);
            root.AddChild(casemate);

            // Ground blast-scorch Decal around casemate base
            root.AddChild(new Decal
            {
                Size = new Vector3(pb.Width + 3.2f, 3.6f, pb.Depth + 3.6f),
                TextureAlbedo = scorchTex,
                Modulate = new Color(0.06f, 0.05f, 0.045f, 0.78f),
                AlbedoMix = 0.85f,
                CullMask = 1,
                Position = new Vector3(pb.X, gy + 0.35f, pb.Z),
                Rotation = new Vector3(0f, pb.YawRad, 0f),
            });

            // Sandbag apron hugging lower front corners & flanks
            CollectApronSandbags(bags, pb, gy, rng);
        }

        if (bags.Count > 0)
        {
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
                mm.SetInstanceTransform(i, bags[i].Xform);
                mm.SetInstanceColor(i, bags[i].Tint);
            }
            root.AddChild(new MultiMeshInstance3D
            {
                Name = "PillboxSandbagAprons",
                Multimesh = mm,
                MaterialOverride = burlap,
            });
        }
    }

    private static Node3D BuildCasemateNode(
        PillboxDef pb,
        Material concrete,
        Material darkInterior,
        Material steelDoorMat,
        Material rebarMat,
        Random rng)
    {
        var b = new MeshPartBuilder();
        float w = pb.Width;
        float d = pb.Depth;
        float hw = w * 0.5f;
        float hd = d * 0.5f;
        const float wallH = 1.85f;
        const float baseH = 0.42f;

        // Heavy battered concrete foundation plinth (embeds deeply into uneven craters/slopes)
        b.AddBox(concrete, new Vector3(w + 0.42f, baseH + 0.4f, d + 0.42f), new Vector3(0f, 0.05f, 0f));

        // Main core body recessed slightly behind beveled corner pilasters
        b.AddBox(concrete, new Vector3(w - 0.16f, wallH, d - 0.16f), new Vector3(0f, wallH * 0.5f, 0f));

        // 4 beveled angled corner buttresses (eliminates boxy silhouette)
        float bx = hw - 0.18f;
        float bz = hd - 0.18f;
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                b.AddBox(concrete, new Vector3(0.56f, wallH + 0.04f, 0.56f),
                    new Vector3(sx * bx, wallH * 0.5f, sz * bz),
                    new Vector3(0f, MathF.PI * 0.25f, 0f));

        // Angled blast-deflecting concrete roof slab (slopes down toward enemy front +Z)
        b.AddBox(concrete, new Vector3(w + 0.62f, 0.44f, d + 0.72f),
            new Vector3(0f, wallH + 0.22f, 0.04f),
            new Vector3(0.085f, 0f, 0f));

        // Rear roof parapet lip & side rain drip overhangs
        b.AddBox(concrete, new Vector3(w + 0.64f, 0.24f, 0.34f), new Vector3(0f, wallH + 0.46f, -hd - 0.14f));
        b.AddBox(concrete, new Vector3(0.28f, 0.22f, d + 0.68f), new Vector3(-hw - 0.16f, wallH + 0.38f, 0.02f), new Vector3(0.085f, 0f, 0f));
        b.AddBox(concrete, new Vector3(0.28f, 0.22f, d + 0.68f), new Vector3(hw + 0.16f, wallH + 0.38f, 0.02f), new Vector3(0.085f, 0f, 0f));

        // Front firing slit (recessed dark embrasure cavity + overhanging brow lintel + steel sill)
        float slitW = w * 0.58f;
        b.AddBox(darkInterior, new Vector3(slitW, 0.30f, 0.28f), new Vector3(0f, 1.32f, hd - 0.04f));
        b.AddBox(concrete, new Vector3(slitW + 0.56f, 0.26f, 0.48f), new Vector3(0f, 1.56f, hd + 0.10f));
        b.AddBox(concrete, new Vector3(slitW + 0.42f, 0.22f, 0.42f), new Vector3(0f, 1.09f, hd + 0.08f));
        b.AddBox(steelDoorMat, new Vector3(slitW + 0.12f, 0.06f, 0.28f), new Vector3(0f, 1.18f, hd + 0.03f));

        // Side flanking firing slits
        float sideSlitW = MathF.Min(1.1f, d * 0.42f);
        foreach (float sx in new[] { -1f, 1f })
        {
            b.AddBox(darkInterior, new Vector3(0.24f, 0.24f, sideSlitW), new Vector3(sx * (hw - 0.04f), 1.30f, 0.18f));
            b.AddBox(concrete, new Vector3(0.36f, 0.18f, sideSlitW + 0.34f), new Vector3(sx * (hw + 0.06f), 1.48f, 0.18f));
        }

        // Rear recessed steel blast door + frame
        b.AddBox(concrete, new Vector3(1.18f, 1.62f, 0.30f), new Vector3(0f, 0.86f, -hd - 0.04f));
        b.AddBox(steelDoorMat, new Vector3(0.86f, 1.38f, 0.22f), new Vector3(0f, 0.82f, -hd - 0.09f));
        b.AddBox(rebarMat, new Vector3(0.14f, 0.06f, 0.26f), new Vector3(0.26f, 0.86f, -hd - 0.12f));

        // Protruding shell-exposed rusted rebar stubs on roof corners
        int stubs = 3 + rng.Next(3);
        for (int s = 0; s < stubs; s++)
        {
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            var pos = new Vector3(side * (hw + 0.28f), wallH + 0.22f + (float)rng.NextDouble() * 0.12f, (float)(rng.NextDouble() - 0.5) * d);
            b.AddCylinder(rebarMat, 0.022f, 0.022f, 0.42f + (float)rng.NextDouble() * 0.24f, pos,
                new Vector3((float)(rng.NextDouble() - 0.5) * 0.5f, 0f, MathF.PI * 0.5f + (float)(rng.NextDouble() - 0.5) * 0.4f), segs: 5);
        }

        return new Node3D { Name = "Casemate", }.AddChildReturn(new MeshInstance3D { Mesh = b.Commit() });
    }

    private static Node3D AddChildReturn(this Node3D parent, Node child)
    {
        parent.AddChild(child);
        return parent;
    }

    private static void CollectApronSandbags(List<(Transform3D, Color)> bags, PillboxDef pb, float gy, Random rng)
    {
        var rot = Basis.FromEuler(new Vector3(0f, pb.YawRad, 0f));
        var center = new Vector3(pb.X, gy, pb.Z);
        float hw = pb.Width * 0.5f + 0.34f;
        float hd = pb.Depth * 0.5f + 0.36f;

        void StackAlong(Vector3 localStart, Vector3 localEnd, int rows)
        {
            Vector3 diff = localEnd - localStart;
            float len = diff.Length();
            if (len < 0.3f) return;
            Vector3 dir = diff / len;
            float step = TrenchKit.BagLength * 0.88f;
            for (int r = 0; r < rows; r++)
            {
                for (float t = (r % 2) * step * 0.45f; t <= len; t += step)
                {
                    if (rng.NextDouble() < 0.08) continue;
                    Vector3 lp = localStart + dir * t;
                    Vector3 wp = center + rot * lp;
                    float y = TerrainField.SampleHeight(wp.X, wp.Z);
                    float yawJitter = (float)(rng.NextDouble() - 0.5) * 0.16f;
                    var b = rot * Basis.FromEuler(new Vector3(0f, MathF.Atan2(dir.X, dir.Z) + MathF.PI * 0.5f + yawJitter, 0f))
                        * Basis.FromScale(new Vector3(0.95f + (float)rng.NextDouble() * 0.16f, 1.0f, 1.05f));
                    float shade = 0.58f + (float)rng.NextDouble() * 0.28f;
                    var tint = new Color(shade, shade * 0.94f, shade * 0.82f);
                    if (rng.NextDouble() < 0.35) tint = tint.Darkened(0.32f);
                    bags.Add((new Transform3D(b, new Vector3(wp.X, y + 0.07f + r * TrenchKit.BagHeight * 0.85f, wp.Z)), tint));
                }
            }
        }

        // Front lower apron beneath firing slit + flanking side aprons
        StackAlong(new Vector3(-hw, 0f, hd), new Vector3(hw, 0f, hd), 3);
        StackAlong(new Vector3(-hw, 0f, -hd * 0.6f), new Vector3(-hw, 0f, hd), 2);
        StackAlong(new Vector3(hw, 0f, -hd * 0.6f), new Vector3(hw, 0f, hd), 2);
    }

    private static Material LoadConcreteMaterial()
    {
        const string path = "res://materials/verdun_concrete_orm.tres";
        if (ResourceLoader.Exists(path))
        {
            var mat = GD.Load<Material>(path);
            if (mat is not null) return mat;
        }
        return new StandardMaterial3D
        {
            AlbedoTexture = TrenchKit.NoiseRamp(0.75f, new Color(0.22f, 0.22f, 0.20f), new Color(0.42f, 0.41f, 0.38f)),
            Roughness = 0.92f,
            Uv1Triplanar = true,
            Uv1WorldTriplanar = true,
        };
    }

    private static ImageTexture GetScorchTexture()
    {
        if (_scorchTex is not null) return _scorchTex;
        const int sz = 64;
        var img = Image.CreateEmpty(sz, sz, false, Image.Format.Rgba8);
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - (sz - 1) * 0.5f) / ((sz - 1) * 0.5f);
                float dy = (y - (sz - 1) * 0.5f) / ((sz - 1) * 0.5f);
                float d = MathF.Sqrt(dx * dx + dy * dy);
                float wobble = 0.08f * MathF.Sin(MathF.Atan2(dy, dx) * 7f);
                float a = Math.Clamp(1f - (d + wobble), 0f, 1f);
                img.SetPixel(x, y, new Color(0.05f, 0.045f, 0.04f, a * a * 0.85f));
            }
        _scorchTex = ImageTexture.CreateFromImage(img);
        return _scorchTex;
    }
}
