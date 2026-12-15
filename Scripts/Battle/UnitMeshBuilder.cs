using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>
/// Dispatches each unit type to its procedural mesh: proportioned infantry (two stance variants so a squad
/// is not a parade of clones), gun crews, mounted cuirassiers, the Mark IV and the Prague Golem.
/// </summary>
public static class UnitMeshBuilder
{
    private static readonly Dictionary<string, ArrayMesh> Cache = new();

    private static StandardMaterial3D Wood => UnitMaterials.Plain(new Color(0.36f, 0.22f, 0.12f), 0.75f);
    private static StandardMaterial3D GunMetal => UnitMaterials.Plain(new Color(0.24f, 0.26f, 0.28f), 0.38f, 0.78f);

    /// <summary>Number of distinct stance meshes for this unit (infantry alternate port arms / trail arms).</summary>
    public static int VariantCount(UnitDefinition def) => IsInfantry(def) ? 2 : 1;

    private static bool IsInfantry(UnitDefinition def) =>
        def.VisualTag is not ("gb_tank" or "ah_golem") && !def.Has(UnitTrait.Artillery) && !def.Has(UnitTrait.Cavalry);

    public static ArrayMesh GetMesh(UnitDefinition def, int variant = 0)
    {
        variant = Math.Clamp(variant, 0, VariantCount(def) - 1);
        string key = $"{def.VisualTag}#{variant}";
        if (Cache.TryGetValue(key, out var mesh)) return mesh;
        var b = new MeshPartBuilder();
        BuildForUnit(b, def, variant);
        mesh = b.Commit();
        Cache[key] = mesh;
        return mesh;
    }

    private static void BuildForUnit(MeshPartBuilder b, UnitDefinition def, int variant)
    {
        if (def.VisualTag == "gb_tank") { BuildMarkIvTank(b, UiKit.ToColor(NationInfo.PrimaryColor(def.Nation))); return; }
        if (def.VisualTag == "ah_golem") { PragueGolemBuilder.Build(b); return; }
        var style = SoldierStyle.For(def);
        if (def.Has(UnitTrait.Artillery)) { BuildArtillery(b, def, style); return; }
        if (def.Has(UnitTrait.Cavalry)) { BuildCavalry(b, style); return; }
        SoldierMeshBuilder.Build(b, style, variant == 0 ? SoldierPose.PortArms : SoldierPose.Trail, Vector3.Zero);
    }

    private static void BuildMarkIvTank(MeshPartBuilder b, Color khaki)
    {
        var hull = UnitMaterials.Plain(khaki.Darkened(0.25f), 0.58f, 0.55f);
        var track = UnitMaterials.Plain(new Color(0.14f, 0.12f, 0.10f), 0.85f, 0.35f);
        b.AddBox(hull, new(2.1f, 1.25f, 3.6f), new(0f, 0.92f, 0f));
        b.AddBox(hull, new(1.9f, 0.65f, 1.3f), new(0f, 1.55f, 0.45f)); // armored cab
        foreach (float sx in new[] { -1.25f, 1.25f })
        {
            b.AddBox(track, new(0.55f, 1.15f, 4.3f), new(sx, 0.65f, 0f));
            b.AddBox(track, new(0.56f, 0.85f, 1.3f), new(sx, 0.92f, 2.0f), new(-0.55f, 0f, 0f)); // front horn
            b.AddBox(track, new(0.56f, 0.75f, 1.1f), new(sx, 0.82f, -2.0f), new(0.50f, 0f, 0f)); // rear horn
            b.AddBox(hull, new(0.65f, 0.72f, 1.25f), new(sx * 1.32f, 0.88f, 0.25f));            // sponson
            b.AddCylinder(GunMetal, 0.06f, 0.05f, 1.15f, new(sx * 1.48f, 0.92f, 1.0f), new(Mathf.Pi / 2f, 0f, 0f), 8);
        }
    }

    private static void BuildArtillery(MeshPartBuilder b, UnitDefinition def, SoldierStyle style)
    {
        var gunPaint = UnitMaterials.WornHelmet(UnitMaterials.UniformDye(def.Nation).Darkened(0.3f));
        foreach (float sx in new[] { -0.78f, 0.78f })
        {
            b.AddCylinder(Wood, 0.58f, 0.58f, 0.14f, new(sx, 0.58f, 0f), new(0f, 0f, Mathf.Pi / 2f), 18);
            b.AddCylinder(GunMetal, 0.18f, 0.18f, 0.18f, new(sx, 0.58f, 0f), new(0f, 0f, Mathf.Pi / 2f), 10);
            for (int k = 0; k < 6; k++) // spokes
            {
                float a = k * Mathf.Pi / 6f;
                var d = new Vector3(0f, MathF.Cos(a), MathF.Sin(a)) * 0.52f;
                b.AddRod(Wood, new Vector3(sx, 0.58f, 0f) - d, new Vector3(sx, 0.58f, 0f) + d, 0.022f, 5);
            }
        }
        b.AddBox(gunPaint, new(1.6f, 0.14f, 0.16f), new(0f, 0.58f, 0f));
        b.AddBox(gunPaint, new(0.24f, 0.18f, 1.85f), new(0f, 0.42f, -0.95f), new(0.22f, 0f, 0f));
        b.AddBox(gunPaint, new(1.35f, 0.95f, 0.06f), new(0f, 0.90f, 0.25f)); // gun shield
        b.AddCylinder(GunMetal, 0.12f, 0.08f, 2.05f, new(0f, 0.98f, 0.95f), new(Mathf.Pi / 2f - 0.18f, 0f, 0f), 12);
        SoldierMeshBuilder.Build(b, style, SoldierPose.Crew, new Vector3(-1.25f, 0f, -0.55f));
    }

    private static void BuildCavalry(MeshPartBuilder b, SoldierStyle s)
    {
        var horse = UnitMaterials.Plain(new Color(0.30f, 0.19f, 0.12f), 0.62f);
        var hoof = UnitMaterials.Wool(new Color(0.1f, 0.08f, 0.07f), 0.45f, "hoof");
        b.AddLump(horse, new(0.33f, 0.36f, 0.86f), new(0f, 1.28f, 0f), 80, 0.04f);
        b.AddLimb(horse, new(0f, 1.42f, 0.62f), new(0f, 1.95f, 0.98f), 0.21f, 0.12f, 0.75f, 10);
        b.AddLimb(horse, new(0f, 2.0f, 0.98f), new(0f, 1.7f, 1.3f), 0.12f, 0.075f, 0.8f, 10);
        b.AddLimb(horse, new(0f, 1.42f, -0.78f), new(0f, 0.9f, -1.0f), 0.07f, 0.03f, 1f, 6); // tail
        foreach (var (lx, lz, fwd) in new[] { (-0.18f, 0.5f, 0.12f), (0.18f, 0.5f, -0.08f), (-0.18f, -0.52f, -0.1f), (0.18f, -0.52f, 0.1f) })
        {
            var top = new Vector3(lx, 1.12f, lz);
            var knee = new Vector3(lx, 0.55f, lz + fwd);
            var foot = new Vector3(lx, 0.08f, lz + fwd * 0.4f);
            b.AddLimb(horse, top, knee, 0.11f, 0.06f, 0.9f, 8);
            b.AddLimb(horse, knee, foot, 0.055f, 0.05f, 0.9f, 8);
            b.AddLimb(hoof, foot, foot + new Vector3(0f, -0.06f, 0.03f), 0.06f, 0.065f, 1f, 8);
        }
        b.AddLump(UnitMaterials.Leather(new Color(0.22f, 0.13f, 0.08f)), new(0.36f, 0.06f, 0.3f), new(0f, 1.62f, -0.08f), 81, 0.05f);

        // Rider: upper body from the infantry builder, legs straddling the saddle.
        var o = new Vector3(0f, 0.7f, -0.1f);
        var pose = SoldierPose.Crew with
        {
            RElbow = new(0.27f, 1.15f, 0.0f), RWrist = new(0.22f, 1.05f, 0.2f), RHand = new(0.2f, 1.05f, 0.26f),
            LElbow = new(-0.25f, 1.15f, 0.05f), LWrist = new(-0.12f, 1.05f, 0.25f), LHand = new(-0.08f, 1.04f, 0.3f),
        };
        SoldierMeshBuilder.BuildUpper(b, s, pose, o);
        var breeches = UnitMaterials.Wool(s.Trousers, 0f, "rider");
        var boot = UnitMaterials.Leather(new Color(0.1f, 0.075f, 0.06f));
        foreach (float sx in new[] { -1f, 1f })
        {
            var hip = o + new Vector3(sx * 0.1f, 0.93f, 0f);
            var knee = o + new Vector3(sx * 0.38f, 0.72f, 0.28f);
            var ankle = o + new Vector3(sx * 0.36f, 0.3f, 0.12f);
            b.AddLimb(breeches, hip, knee, 0.08f, 0.06f);
            b.AddLimb(boot, knee, ankle, 0.062f, 0.05f);
            b.AddLimb(boot, ankle, ankle + new Vector3(0f, -0.02f, 0.2f), 0.045f, 0.04f, 0.75f);
        }
        // Lance couched under the right arm: ash shaft, steel head, small pennon.
        var grip = o + pose.RHand;
        var dir = new Vector3(-0.05f, 0.16f, 1f).Normalized();
        b.AddRod(Wood, grip - dir * 0.9f, grip + dir * 1.9f, 0.018f, 6);
        b.AddLimb(UnitMaterials.PlateSteel(), grip + dir * 1.9f, grip + dir * 2.12f, 0.02f, 0.003f, 0.5f, 6);
        b.AddBox(UnitMaterials.Wool(new Color(0.75f, 0.72f, 0.65f), 0f, "pennon"), new(0.004f, 0.12f, 0.24f), grip + dir * 1.7f + new Vector3(0f, -0.06f, -0.05f));
    }
}
