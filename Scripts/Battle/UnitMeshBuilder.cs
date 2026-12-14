using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>Builds detailed, multi-material historical WWI soldiers, artillery, tanks, and supernatural units.</summary>
public static class UnitMeshBuilder
{
    private static readonly Dictionary<string, ArrayMesh> Cache = new();

    private static readonly StandardMaterial3D SkinMat = MeshPartBuilder.Mat(new Color(0.82f, 0.66f, 0.54f), 0.72f);
    private static readonly StandardMaterial3D LeatherMat = MeshPartBuilder.Mat(new Color(0.24f, 0.15f, 0.09f), 0.62f);
    private static readonly StandardMaterial3D BootMat = MeshPartBuilder.Mat(new Color(0.11f, 0.09f, 0.08f), 0.50f);
    private static readonly StandardMaterial3D WoodMat = MeshPartBuilder.Mat(new Color(0.36f, 0.22f, 0.12f), 0.75f);
    private static readonly StandardMaterial3D GunMetalMat = MeshPartBuilder.Mat(new Color(0.24f, 0.26f, 0.28f), 0.38f, 0.78f);
    private static readonly StandardMaterial3D BrassMat = MeshPartBuilder.Mat(new Color(0.74f, 0.58f, 0.24f), 0.32f, 0.85f);
    private static readonly StandardMaterial3D StoneMat = MeshPartBuilder.Mat(new Color(0.34f, 0.31f, 0.28f), 0.92f);

    public static ArrayMesh GetMesh(UnitDefinition def)
    {
        if (Cache.TryGetValue(def.VisualTag, out var mesh)) return mesh;
        var b = new MeshPartBuilder();
        BuildForUnit(b, def);
        mesh = b.Commit();
        Cache[def.VisualTag] = mesh;
        return mesh;
    }

    private static void BuildForUnit(MeshPartBuilder b, UnitDefinition def)
    {
        var primary = UiKit.ToColor(NationInfo.PrimaryColor(def.Nation));
        var accent = UiKit.ToColor(NationInfo.AccentColor(def.Nation));
        var coatMat = MeshPartBuilder.Mat(primary, 0.86f);
        var trouserMat = MeshPartBuilder.Mat(primary.Darkened(0.22f), 0.88f);
        var helmetMat = MeshPartBuilder.Mat(primary.Darkened(0.30f), 0.42f, 0.55f);
        var glowMat = MeshPartBuilder.Mat(accent, 0.25f, 0.15f, emit: true, emitEnergy: 1.4f);

        if (def.VisualTag == "gb_tank") { BuildMarkIvTank(b, primary); return; }
        if (def.VisualTag == "ah_golem") { BuildPragueGolem(b, glowMat); return; }
        if (def.Has(UnitTrait.Artillery)) { BuildArtillery(b, def, coatMat, trouserMat, helmetMat); return; }
        if (def.Has(UnitTrait.Cavalry)) { BuildCavalry(b, def, coatMat, trouserMat, helmetMat, glowMat); return; }

        BuildSoldier(b, def, coatMat, trouserMat, helmetMat, glowMat, Vector3.Zero);
    }

    private static void BuildSoldier(
        MeshPartBuilder b, UnitDefinition def,
        StandardMaterial3D coat, StandardMaterial3D trousers, StandardMaterial3D helmet, StandardMaterial3D glow,
        Vector3 o)
    {
        bool armored = def.Has(UnitTrait.Armored);
        bool spectral = def.VisualTag is "gb_mistwalker" or "ah_revenant";
        var armorMat = def.Nation == Nation.France
            ? MeshPartBuilder.Mat(new Color(0.66f, 0.68f, 0.72f), 0.30f, 0.82f)
            : MeshPartBuilder.Mat(new Color(0.25f, 0.27f, 0.26f), 0.38f, 0.80f);
        var bodyMat = armored ? armorMat : coat;

        // Boots & puttees / trousers (realistic stride stance)
        b.AddBox(BootMat, new(0.11f, 0.16f, 0.22f), o + new Vector3(-0.11f, 0.08f, 0.04f));
        b.AddBox(BootMat, new(0.11f, 0.16f, 0.22f), o + new Vector3(0.11f, 0.08f, -0.02f));
        b.AddCylinder(trousers, 0.065f, 0.082f, 0.62f, o + new Vector3(-0.11f, 0.45f, 0.02f), new(0.06f, 0f, 0f), 8);
        b.AddCylinder(trousers, 0.065f, 0.082f, 0.62f, o + new Vector3(0.11f, 0.45f, -0.02f), new(-0.06f, 0f, 0f), 8);

        // Greatcoat / tunic skirt & torso
        b.AddCylinder(coat, 0.21f, 0.17f, 0.34f, o + new Vector3(0f, 0.78f, 0f), null, 10);
        b.AddBox(bodyMat, new(0.36f, 0.44f, 0.22f), o + new Vector3(0f, 1.13f, 0f));

        // Belt, ammo pouches & backpack
        b.AddBox(LeatherMat, new(0.38f, 0.07f, 0.24f), o + new Vector3(0f, 0.92f, 0f));
        b.AddBox(LeatherMat, new(0.10f, 0.09f, 0.06f), o + new Vector3(-0.11f, 0.93f, 0.13f));
        b.AddBox(LeatherMat, new(0.10f, 0.09f, 0.06f), o + new Vector3(0.11f, 0.93f, 0.13f));
        b.AddBox(LeatherMat, new(0.28f, 0.32f, 0.14f), o + new Vector3(0f, 1.15f, -0.17f)); // rucksack

        // Shoulders & arms holding rifle at the ready
        b.AddSphere(bodyMat, 0.10f, o + new Vector3(-0.22f, 1.28f, 0f));
        b.AddSphere(bodyMat, 0.10f, o + new Vector3(0.22f, 1.28f, 0f));
        b.AddCapsule(bodyMat, 0.055f, 0.38f, o + new Vector3(-0.19f, 1.12f, 0.14f), new(0.85f, 0.25f, 0.2f));
        b.AddCapsule(bodyMat, 0.055f, 0.38f, o + new Vector3(0.21f, 1.10f, 0.12f), new(0.75f, -0.15f, -0.1f));
        b.AddSphere(spectral ? glow : SkinMat, 0.048f, o + new Vector3(-0.08f, 1.03f, 0.30f));
        b.AddSphere(spectral ? glow : SkinMat, 0.048f, o + new Vector3(0.14f, 1.02f, 0.24f));

        // Neck & Head
        b.AddCylinder(spectral ? glow : SkinMat, 0.055f, 0.055f, 0.10f, o + new Vector3(0f, 1.39f, 0f), null, 8);
        b.AddSphere(spectral ? glow : SkinMat, 0.115f, o + new Vector3(0f, 1.50f, 0.01f), new(0.95f, 1.08f, 1.0f));

        // Nation-accurate historical helmet
        BuildHelmet(b, def, helmet, glow, o + new Vector3(0f, 1.56f, 0.01f));

        // Supernatural armor trim / runes
        if (def.IsSupernatural)
        {
            b.AddBox(glow, new(0.12f, 0.22f, 0.24f), o + new Vector3(0f, 1.16f, 0.01f)); // chest sigil
            if (armored)
            {
                b.AddBox(glow, new(0.14f, 0.06f, 0.14f), o + new Vector3(-0.23f, 1.35f, 0f));
                b.AddBox(glow, new(0.14f, 0.06f, 0.14f), o + new Vector3(0.23f, 1.35f, 0f));
            }
        }

        // Wood-stocked rifle + steel barrel + bayonet
        b.AddBox(WoodMat, new(0.045f, 0.065f, 0.78f), o + new Vector3(0.06f, 1.04f, 0.32f), new(-0.18f, -0.22f, 0f));
        b.AddCylinder(GunMetalMat, 0.016f, 0.016f, 0.62f, o + new Vector3(-0.02f, 1.11f, 0.68f), new(Mathf.Pi / 2f - 0.18f, -0.22f, 0f), 6);
        b.AddBox(GunMetalMat, new(0.012f, 0.024f, 0.26f), o + new Vector3(-0.08f, 1.15f, 0.96f), new(-0.18f, -0.22f, 0f)); // bayonet
    }

    private static void BuildHelmet(MeshPartBuilder b, UnitDefinition def, StandardMaterial3D helmet, StandardMaterial3D glow, Vector3 p)
    {
        if (def.VisualTag == "ah_fez")
        {
            b.AddCylinder(MeshPartBuilder.Mat(new Color(0.62f, 0.12f, 0.14f), 0.85f), 0.12f, 0.10f, 0.16f, p + new Vector3(0f, 0.05f, 0f));
            return;
        }
        switch (def.Nation)
        {
            case Nation.France: // Adrian helmet with central comb crest
                b.AddSphere(helmet, 0.135f, p, new(1f, 0.72f, 1.08f));
                b.AddCylinder(helmet, 0.165f, 0.155f, 0.025f, p - new Vector3(0f, 0.02f, 0f));
                b.AddBox(def.IsSupernatural ? glow : BrassMat, new(0.032f, 0.065f, 0.22f), p + new Vector3(0f, 0.07f, 0f));
                break;
            case Nation.Britain: // Brodie wide-brim dish helmet
                b.AddSphere(helmet, 0.13f, p + new Vector3(0f, 0.01f, 0f), new(1f, 0.55f, 1f));
                b.AddCylinder(helmet, 0.205f, 0.195f, 0.022f, p - new Vector3(0f, 0.01f, 0f));
                break;
            case Nation.Germany: // M1916 Stahlhelm with flared neck skirt
                b.AddSphere(helmet, 0.138f, p + new Vector3(0f, 0.02f, 0f), new(1.02f, 0.78f, 1.06f));
                b.AddCylinder(helmet, 0.168f, 0.145f, 0.095f, p - new Vector3(0f, 0.03f, 0.01f));
                break;
            default: // Austria-Hungary steel helmet / kepi
                b.AddCylinder(helmet, 0.145f, 0.130f, 0.12f, p + new Vector3(0f, 0.02f, 0f));
                b.AddBox(helmet, new(0.18f, 0.022f, 0.12f), p + new Vector3(0f, -0.02f, 0.11f));
                break;
        }
    }

    private static void BuildMarkIvTank(MeshPartBuilder b, Color khaki)
    {
        var hull = MeshPartBuilder.Mat(khaki.Darkened(0.25f), 0.58f, 0.55f);
        var track = MeshPartBuilder.Mat(new Color(0.14f, 0.12f, 0.10f), 0.85f, 0.35f);
        b.AddBox(hull, new(2.1f, 1.25f, 3.6f), new(0f, 0.92f, 0f));
        b.AddBox(hull, new(1.9f, 0.65f, 1.3f), new(0f, 1.55f, 0.45f)); // armored cab
        // Rhomboid track housings
        foreach (float sx in new[] { -1.25f, 1.25f })
        {
            b.AddBox(track, new(0.55f, 1.15f, 4.3f), new(sx, 0.65f, 0f));
            b.AddBox(track, new(0.56f, 0.85f, 1.3f), new(sx, 0.92f, 2.0f), new(-0.55f, 0f, 0f)); // front horn
            b.AddBox(track, new(0.56f, 0.75f, 1.1f), new(sx, 0.82f, -2.0f), new(0.50f, 0f, 0f)); // rear horn
            // Side sponsons + 6-pdr guns
            b.AddBox(hull, new(0.65f, 0.72f, 1.25f), new(sx * 1.32f, 0.88f, 0.25f));
            b.AddCylinder(GunMetalMat, 0.06f, 0.05f, 1.15f, new(sx * 1.48f, 0.92f, 1.0f), new(Mathf.Pi / 2f, 0f, 0f), 8);
        }
    }

    private static void BuildArtillery(MeshPartBuilder b, UnitDefinition def, StandardMaterial3D coat, StandardMaterial3D trousers, StandardMaterial3D helmet)
    {
        var gunPaint = MeshPartBuilder.Mat(UiKit.ToColor(NationInfo.PrimaryColor(def.Nation)).Darkened(0.28f), 0.55f, 0.45f);
        // Carriage wheels + axle + trails
        foreach (float sx in new[] { -0.78f, 0.78f })
        {
            b.AddCylinder(WoodMat, 0.58f, 0.58f, 0.14f, new(sx, 0.58f, 0f), new(0f, 0f, Mathf.Pi / 2f), 14);
            b.AddCylinder(GunMetalMat, 0.18f, 0.18f, 0.18f, new(sx, 0.58f, 0f), new(0f, 0f, Mathf.Pi / 2f), 8);
        }
        b.AddBox(gunPaint, new(1.6f, 0.14f, 0.16f), new(0f, 0.58f, 0f));
        b.AddBox(gunPaint, new(0.24f, 0.18f, 1.85f), new(0f, 0.42f, -0.95f), new(0.22f, 0f, 0f));
        b.AddBox(gunPaint, new(1.35f, 0.95f, 0.10f), new(0f, 0.90f, 0.25f)); // gun shield
        b.AddCylinder(GunMetalMat, 0.12f, 0.08f, 2.05f, new(0f, 0.98f, 0.95f), new(Mathf.Pi / 2f - 0.18f, 0f, 0f), 10);
        // Gun crewman standing beside carriage
        BuildSoldier(b, def, coat, trousers, helmet, BrassMat, new Vector3(-1.25f, 0f, -0.55f));
    }

    private static void BuildCavalry(MeshPartBuilder b, UnitDefinition def, StandardMaterial3D coat, StandardMaterial3D trousers, StandardMaterial3D helmet, StandardMaterial3D glow)
    {
        var horse = MeshPartBuilder.Mat(new Color(0.32f, 0.20f, 0.13f), 0.72f);
        b.AddCapsule(horse, 0.34f, 1.45f, new(0f, 1.10f, 0f), new(Mathf.Pi / 2f, 0f, 0f));
        foreach (var lx in new[] { -0.18f, 0.18f })
            foreach (var lz in new[] { -0.45f, 0.45f })
                b.AddCylinder(horse, 0.07f, 0.09f, 0.95f, new(lx, 0.48f, lz), null, 6);
        b.AddCapsule(horse, 0.18f, 0.72f, new(0f, 1.52f, 0.65f), new(0.55f, 0f, 0f));
        // Rider mounted on saddle
        b.AddBox(coat, new(0.36f, 0.46f, 0.22f), new(0f, 1.72f, -0.05f));
        b.AddSphere(SkinMat, 0.11f, new(0f, 2.06f, -0.05f));
        BuildHelmet(b, def, helmet, glow, new(0f, 2.12f, -0.05f));
        b.AddCylinder(glow, 0.025f, 0.015f, 2.3f, new(0.28f, 1.82f, 0.85f), new(Mathf.Pi / 2f - 0.15f, 0f, 0f), 6);
    }

    private static void BuildPragueGolem(MeshPartBuilder b, StandardMaterial3D glow)
    {
        // Sculpted cracked stone/clay colossus with glowing violet occult core
        b.AddBox(StoneMat, new(0.58f, 1.25f, 0.58f), new(-0.48f, 0.62f, 0.08f));
        b.AddBox(StoneMat, new(0.58f, 1.25f, 0.58f), new(0.48f, 0.62f, -0.06f));
        b.AddBox(StoneMat, new(1.65f, 1.55f, 1.05f), new(0f, 1.95f, 0f));
        b.AddSphere(StoneMat, 0.48f, new(-1.05f, 2.48f, 0f));
        b.AddSphere(StoneMat, 0.48f, new(1.05f, 2.48f, 0f));
        b.AddBox(StoneMat, new(0.48f, 1.35f, 0.50f), new(-1.18f, 1.65f, 0.18f), new(-0.2f, 0f, 0.08f));
        b.AddBox(StoneMat, new(0.48f, 1.35f, 0.50f), new(1.18f, 1.65f, 0.18f), new(-0.2f, 0f, -0.08f));
        b.AddBox(StoneMat, new(0.68f, 0.72f, 0.68f), new(0f, 3.05f, 0.05f));
        // Glowing violet runes on chest, forehead, and fists
        b.AddBox(glow, new(0.42f, 0.52f, 1.12f), new(0f, 2.02f, 0f));
        b.AddBox(glow, new(0.32f, 0.10f, 0.72f), new(0f, 3.16f, 0.08f));
    }
}
