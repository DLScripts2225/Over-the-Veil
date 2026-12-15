using Godot;

namespace OverTheVeil.Battle;

/// <summary>Period kit: belts, cartridge pouches, braces, packs, canteens, helmets, rifles and bayonets.</summary>
public static class SoldierGear
{
    private static StandardMaterial3D Wood => UnitMaterials.Plain(new Color(0.33f, 0.2f, 0.11f), 0.62f);
    private static StandardMaterial3D Blued => UnitMaterials.Plain(new Color(0.16f, 0.17f, 0.18f), 0.42f, 0.85f);
    private static StandardMaterial3D Blade => UnitMaterials.Plain(new Color(0.56f, 0.57f, 0.58f), 0.28f, 0.95f);
    private static StandardMaterial3D Brass => UnitMaterials.Plain(new Color(0.66f, 0.52f, 0.25f), 0.36f, 0.9f);

    public static void AddBeltAndPouches(MeshPartBuilder b, SoldierStyle s, TorsoShape t, Vector3 o)
    {
        var leather = UnitMaterials.Leather(s.Webbing);
        var w = t.At(1.0f);
        b.AddLathe(leather, new[] { new Ring(0.975f, w.Rx + 0.011f, w.Rz + 0.011f, w.Oz), new Ring(1.03f, w.Rx + 0.011f, w.Rz + 0.011f, w.Oz) }, o, null, 16);
        b.AddBox(Brass, new(0.05f, 0.04f, 0.01f), o + t.Surface(0f, 1.0f, true, 0.015f));

        // Cartridge pouches seated on the belt, following the torso curve.
        float[] xs = s.Nation switch
        {
            Core.Nation.Germany => new[] { -0.14f, -0.095f, -0.05f, 0.05f, 0.095f, 0.14f },
            Core.Nation.France => new[] { -0.09f, 0.09f },
            Core.Nation.Britain => new[] { -0.13f, -0.085f, 0.085f, 0.13f },
            _ => new[] { -0.1f, 0.1f },
        };
        var pouchSize = s.Nation switch
        {
            Core.Nation.Germany => new Vector3(0.042f, 0.07f, 0.045f),
            Core.Nation.France => new Vector3(0.11f, 0.075f, 0.055f),
            Core.Nation.Britain => new Vector3(0.042f, 0.12f, 0.04f),
            _ => new Vector3(0.09f, 0.07f, 0.05f),
        };
        float py = s.Nation == Core.Nation.Britain ? 1.08f : 1.0f;
        foreach (float x in xs)
        {
            var n = t.Normal(x, py, true);
            var p = t.Surface(x, py, true, pouchSize.Z * 0.5f + 0.008f);
            float yaw = Mathf.Atan2(n.X, n.Z);
            b.AddBox(leather, pouchSize, o + p, new(0f, yaw, 0f));
            b.AddBox(leather, new(pouchSize.X + 0.006f, 0.022f, pouchSize.Z + 0.008f), o + p + new Vector3(0f, pouchSize.Y * 0.5f, 0.002f), new(0f, yaw, 0f)); // flap
        }
        if (s.Nation == Core.Nation.France) // rear cartouchière
            b.AddBox(leather, new(0.12f, 0.075f, 0.055f), o + t.Surface(0f, 1.0f, false, 0.035f));

        // Braces / Y-straps over the shoulders, kept just proud of the coat.
        foreach (float sx in new[] { -1f, 1f })
        {
            var p0 = o + t.Surface(sx * 0.085f, 1.03f, true, 0.008f);
            var p1 = o + t.Surface(sx * 0.10f, 1.26f, true, 0.008f);
            var p2 = o + new Vector3(sx * 0.12f, 1.475f, 0.03f);
            var p3 = o + new Vector3(sx * 0.12f, 1.47f, -0.06f);
            var p4 = o + t.Surface(sx * 0.07f, 1.12f, false, 0.008f);
            b.AddBeam(leather, p0, p1, 0.038f, 0.008f, t.Normal(sx * 0.09f, 1.14f, true));
            b.AddBeam(leather, p1, p2, 0.038f, 0.008f, new Vector3(sx * 0.3f, 0.5f, 1f));
            b.AddBeam(leather, p2, p3, 0.038f, 0.008f, Vector3.Up);
            b.AddBeam(leather, p3, p4, 0.038f, 0.008f, t.Normal(sx * 0.09f, 1.25f, false));
        }

        // Canteen on the right hip, haversack / bread bag on the left.
        Material canteenMat = s.Nation == Core.Nation.France ? UnitMaterials.Wool(new Color(0.42f, 0.34f, 0.24f), 0.2f, "felt") : UnitMaterials.Leather(new Color(0.25f, 0.24f, 0.2f));
        b.AddLathe(canteenMat, new[] { new Ring(-0.09f, 0f, 0f), new Ring(-0.085f, 0.055f, 0.03f), new Ring(0f, 0.07f, 0.038f), new Ring(0.07f, 0.05f, 0.03f), new Ring(0.095f, 0.015f, 0.015f), new Ring(0.11f, 0f, 0f) },
            o + t.Surface(0.17f, 0.9f, false, 0.03f), new(0f, -0.4f, 0f), 10);
        b.AddLump(UnitMaterials.Wool(s.Coat.Lerp(new Color(0.45f, 0.4f, 0.3f), 0.6f), 0.4f, "bag"), new(0.03f, 0.1f, 0.11f), o + t.Surface(-0.175f, 0.88f, false, 0.0f) + new Vector3(-0.02f, 0f, 0.02f), 14, 0.08f);

        if (s.StickGrenades)
            foreach (float x in new[] { -0.03f, 0.04f })
            {
                var p = o + t.Surface(x, 1.0f, true, 0.02f);
                b.AddRod(Wood, p + new Vector3(0f, -0.08f, 0f), p + new Vector3(0.01f, 0.12f, 0.0f), 0.012f);
                b.AddCylinder(UnitMaterials.WornHelmet(s.HelmetPaint), 0.032f, 0.032f, 0.075f, p + new Vector3(0.012f, 0.16f, 0f), null, 8);
            }
    }

    public static void AddPack(MeshPartBuilder b, SoldierStyle s, TorsoShape t, Vector3 o)
    {
        var back = o + t.Surface(0f, 1.24f, false, 0f);
        switch (s.Pack)
        {
            case PackKind.Azor: // tall square French pack with rolled blanket and mess tin on top
            {
                var canvas = UnitMaterials.Leather(new Color(0.2f, 0.17f, 0.13f));
                b.AddBox(canvas, new(0.31f, 0.36f, 0.15f), back + new Vector3(0f, -0.01f, -0.08f));
                b.AddLimb(UnitMaterials.Wool(new Color(0.34f, 0.29f, 0.22f), 0f, "roll"), back + new Vector3(-0.2f, 0.215f, -0.08f), back + new Vector3(0.2f, 0.215f, -0.08f), 0.05f, 0.05f);
                b.AddLathe(UnitMaterials.Plain(new Color(0.4f, 0.41f, 0.42f), 0.45f, 0.8f), new[] { new Ring(0f, 0.065f, 0.045f), new Ring(0.12f, 0.065f, 0.045f), new Ring(0.121f, 0f, 0f) },
                    back + new Vector3(0f, 0.26f, -0.085f), new(0f, 0f, Mathf.Pi / 2f), 10);
                break;
            }
            case PackKind.Tornister: // calfhide pack with horseshoe greatcoat roll
            {
                var hide = UnitMaterials.Leather(new Color(0.36f, 0.22f, 0.13f));
                b.AddBox(hide, new(0.30f, 0.29f, 0.12f), back + new Vector3(0f, -0.02f, -0.065f));
                var roll = UnitMaterials.Wool(s.Coat.Darkened(0.12f), 0f, "roll");
                var l = back + new Vector3(-0.17f, -0.14f, -0.07f);
                var lt = back + new Vector3(-0.14f, 0.16f, -0.07f);
                var rt = back + new Vector3(0.14f, 0.16f, -0.07f);
                var r = back + new Vector3(0.17f, -0.14f, -0.07f);
                b.AddLimb(roll, l, lt, 0.042f, 0.045f);
                b.AddLimb(roll, lt, rt, 0.045f, 0.045f);
                b.AddLimb(roll, rt, r, 0.045f, 0.042f);
                // Entrenching spade on the left hip.
                var hip = o + t.Surface(-0.12f, 0.92f, false, 0.03f);
                b.AddBox(UnitMaterials.Leather(s.Webbing), new(0.13f, 0.17f, 0.02f), hip);
                b.AddRod(Wood, hip + new Vector3(0f, 0.08f, 0f), hip + new Vector3(0.02f, 0.3f, -0.02f), 0.013f);
                break;
            }
            case PackKind.Austro:
            {
                var hide = UnitMaterials.Leather(new Color(0.31f, 0.2f, 0.12f));
                b.AddBox(hide, new(0.29f, 0.27f, 0.11f), back + new Vector3(0f, -0.03f, -0.06f));
                b.AddLimb(UnitMaterials.Wool(s.Coat.Darkened(0.1f), 0f, "roll"), back + new Vector3(-0.19f, 0.13f, -0.06f), back + new Vector3(0.19f, 0.13f, -0.06f), 0.045f, 0.045f);
                break;
            }
            default: // light assault order: small haversack and slung entrenching tool
            {
                var web = UnitMaterials.Leather(s.Webbing);
                b.AddBox(web, new(0.24f, 0.2f, 0.09f), back + new Vector3(0f, -0.06f, -0.05f));
                b.AddLimb(UnitMaterials.Wool(s.Coat.Darkened(0.1f), 0f, "roll"), back + new Vector3(-0.15f, 0.09f, -0.05f), back + new Vector3(0.15f, 0.09f, -0.05f), 0.035f, 0.035f);
                break;
            }
        }
    }

    public static void AddHelmet(MeshPartBuilder b, SoldierStyle s, Vector3 p)
    {
        var steel = UnitMaterials.WornHelmet(s.HelmetPaint);
        switch (s.Helmet)
        {
            case HelmetKind.Adrian: // M1915: rounded bowl, front/back peaks, riveted comb, grenade badge
                b.AddLathe(steel, new[] { new Ring(-0.012f, 0f, 0f, -0.012f), new Ring(-0.01f, 0.142f, 0.198f, -0.012f), new Ring(-0.003f, 0.138f, 0.19f, -0.01f),
                    new Ring(0.004f, 0.118f, 0.136f), new Ring(0.045f, 0.113f, 0.13f), new Ring(0.082f, 0.093f, 0.107f), new Ring(0.106f, 0.06f, 0.07f), new Ring(0.118f, 0f, 0f) }, p, null, 18);
                b.AddBeam(steel, p + new Vector3(0f, 0.093f, 0.09f), p + new Vector3(0f, 0.128f, 0.0f), 0.014f, 0.03f);
                b.AddBeam(steel, p + new Vector3(0f, 0.128f, 0.0f), p + new Vector3(0f, 0.093f, -0.095f), 0.014f, 0.03f);
                b.AddBox(Brass, new(0.03f, 0.035f, 0.008f), p + new Vector3(0f, 0.055f, 0.125f), new(-0.35f, 0f, 0f));
                break;
            case HelmetKind.Brodie: // Mk I: shallow bowl, wide flat brim
                p += new Vector3(0f, 0.02f, 0f);
                b.AddLathe(steel, new[] { new Ring(-0.008f, 0f, 0f), new Ring(-0.006f, 0.198f, 0.21f), new Ring(0.002f, 0.196f, 0.208f),
                    new Ring(0.01f, 0.123f, 0.135f), new Ring(0.06f, 0.115f, 0.126f), new Ring(0.094f, 0.072f, 0.08f), new Ring(0.105f, 0f, 0f) }, p, null, 18);
                break;
            case HelmetKind.Stahlhelm: // M1916: deep bowl, flared neck skirt, ventilation lugs
                b.AddLathe(steel, new[] { new Ring(-0.1f, 0f, 0f, -0.02f), new Ring(-0.098f, 0.162f, 0.176f, -0.02f), new Ring(-0.07f, 0.146f, 0.156f, -0.012f),
                    new Ring(-0.042f, 0.128f, 0.139f, -0.004f), new Ring(-0.03f, 0.131f, 0.141f), new Ring(0.02f, 0.128f, 0.138f), new Ring(0.07f, 0.11f, 0.12f),
                    new Ring(0.108f, 0.07f, 0.078f), new Ring(0.128f, 0f, 0f) }, p, new(-0.16f, 0f, 0f), 18);
                b.AddCylinder(steel, 0.016f, 0.016f, 0.03f, p + new Vector3(-0.128f, 0.0f, -0.005f), new(0f, 0f, Mathf.Pi / 2f), 8);
                b.AddCylinder(steel, 0.016f, 0.016f, 0.03f, p + new Vector3(0.128f, 0.0f, -0.005f), new(0f, 0f, Mathf.Pi / 2f), 8);
                if (s.Armor == ArmorKind.Sappenpanzer) // Stirnpanzer brow plate
                    b.AddLathe(UnitMaterials.WornHelmet(s.HelmetPaint.Darkened(0.15f)), new[] { new Ring(-0.035f, 0.135f, 0.148f), new Ring(0.07f, 0.12f, 0.132f) }, p + new Vector3(0f, 0f, 0.012f), new(-0.16f, 0f, 0f), 18);
                break;
            case HelmetKind.Pickelhaube: // boiled leather, front visor, brass spike and plate
                var lea = UnitMaterials.Plain(s.HelmetPaint, 0.32f);
                b.AddLathe(lea, new[] { new Ring(-0.035f, 0f, 0f), new Ring(-0.033f, 0.112f, 0.125f), new Ring(0.04f, 0.108f, 0.122f), new Ring(0.085f, 0.085f, 0.095f), new Ring(0.115f, 0.04f, 0.045f), new Ring(0.122f, 0f, 0f) }, p, null, 16);
                b.AddLathe(lea, new[] { new Ring(-0.036f, 0f, 0f, 0.07f), new Ring(-0.035f, 0.11f, 0.09f, 0.07f), new Ring(-0.03f, 0.11f, 0.09f, 0.07f), new Ring(-0.029f, 0f, 0f, 0.07f) }, p + new Vector3(0f, -0.004f, 0f), new(0.12f, 0f, 0f), 14);
                b.AddLathe(Brass, new[] { new Ring(0f, 0.032f, 0.032f), new Ring(0.025f, 0.024f, 0.024f), new Ring(0.03f, 0.012f, 0.012f), new Ring(0.115f, 0.003f, 0.003f), new Ring(0.12f, 0f, 0f) }, p + new Vector3(0f, 0.11f, 0f), null, 8);
                b.AddBox(Brass, new(0.06f, 0.07f, 0.008f), p + new Vector3(0f, 0.03f, 0.118f), new(-0.2f, 0f, 0f));
                break;
            case HelmetKind.Kepi:
                var cloth = UnitMaterials.Wool(s.HelmetPaint, 0f, "cap");
                b.AddLathe(cloth, new[] { new Ring(-0.04f, 0f, 0f), new Ring(-0.038f, 0.1f, 0.112f), new Ring(0.05f, 0.106f, 0.118f, -0.01f), new Ring(0.065f, 0.1f, 0.112f, -0.01f), new Ring(0.066f, 0f, 0f, -0.01f) }, p, new(-0.12f, 0f, 0f), 14);
                b.AddBox(UnitMaterials.Plain(new Color(0.08f, 0.07f, 0.06f), 0.3f), new(0.15f, 0.008f, 0.06f), p + new Vector3(0f, -0.035f, 0.12f), new(0.25f, 0f, 0f));
                break;
            case HelmetKind.Fez:
                b.AddLathe(UnitMaterials.Wool(s.HelmetPaint, 0f, "fez"), new[] { new Ring(-0.035f, 0f, 0f), new Ring(-0.033f, 0.098f, 0.108f), new Ring(0.1f, 0.085f, 0.094f), new Ring(0.101f, 0f, 0f) }, p, null, 14);
                b.AddLimb(UnitMaterials.Plain(new Color(0.08f, 0.06f, 0.05f), 0.9f), p + new Vector3(0f, 0.1f, 0f), p + new Vector3(-0.06f, 0.02f, -0.07f), 0.008f, 0.014f);
                break;
            case HelmetKind.Beret: // Chasseurs alpins "tarte"
                b.AddLump(UnitMaterials.Wool(s.HelmetPaint, 0f, "beret"), new(0.17f, 0.035f, 0.165f), p + new Vector3(0.03f, 0.04f, -0.01f), 17, 0.06f, new(0.05f, 0f, -0.18f));
                break;
            case HelmetKind.GasHood: // P.H. hood: flannel bag over the head, mica eyepieces, tucked into the collar
                b.AddLump(UnitMaterials.Wool(s.Coat.Lerp(new Color(0.5f, 0.47f, 0.38f), 0.5f), 0f, "hood"), new(0.105f, 0.15f, 0.115f), p + new Vector3(0f, -0.07f, 0.0f), 19, 0.05f);
                var lens = UnitMaterials.Rune(s.Rune, 1.6f);
                b.AddCylinder(lens, 0.022f, 0.022f, 0.01f, p + new Vector3(-0.038f, -0.045f, 0.11f), new(Mathf.Pi / 2f, 0f, 0f), 10);
                b.AddCylinder(lens, 0.022f, 0.022f, 0.01f, p + new Vector3(0.038f, -0.045f, 0.11f), new(Mathf.Pi / 2f, 0f, 0f), 10);
                b.AddLimb(UnitMaterials.Plain(new Color(0.2f, 0.19f, 0.17f), 0.6f), p + new Vector3(0f, -0.11f, 0.1f), p + new Vector3(0f, -0.13f, 0.13f), 0.012f, 0.012f);
                break;
        }
    }

    public static void AddGasMask(MeshPartBuilder b, SoldierStyle s, Vector3 o)
    {
        var rubber = UnitMaterials.Plain(new Color(0.22f, 0.2f, 0.16f), 0.55f);
        b.AddLump(rubber, new(0.088f, 0.085f, 0.05f), o + new Vector3(0f, 1.6f, 0.07f), 23, 0.04f);
        b.AddLathe(Blued, new[] { new Ring(0f, 0.04f, 0.04f), new Ring(0.09f, 0.04f, 0.04f), new Ring(0.091f, 0f, 0f) }, o + new Vector3(0f, 1.55f, 0.13f), new(1.2f, 0f, 0f), 10);
        var lens = UnitMaterials.Rune(s.Rune, 1.5f);
        b.AddCylinder(lens, 0.024f, 0.024f, 0.01f, o + new Vector3(-0.035f, 1.645f, 0.112f), new(Mathf.Pi / 2f, 0f, 0f), 10);
        b.AddCylinder(lens, 0.024f, 0.024f, 0.01f, o + new Vector3(0.035f, 1.645f, 0.112f), new(Mathf.Pi / 2f, 0f, 0f), 10);
    }

    /// <summary>Bolt-action rifle with fixed bayonet. grip is the right hand; frac is how far up the rifle it holds.</summary>
    public static void AddRifle(MeshPartBuilder b, RifleKind kind, Vector3 grip, Vector3 dir, float frac)
    {
        var (len, bayonet, bladeW) = kind switch
        {
            RifleKind.Lebel => (1.30f, 0.46f, 0.008f),      // Lebel + Rosalie épée
            RifleKind.Gewehr98 => (1.25f, 0.37f, 0.03f),    // Gew 98 + S98/05 "butcher"
            RifleKind.Enfield => (1.13f, 0.43f, 0.022f),    // SMLE + P1907
            _ => (1.27f, 0.25f, 0.024f),                    // M1895 + knife bayonet
        };
        dir = dir.Normalized();
        var butt = grip - dir * (frac * len);
        Vector3 At(float f) => butt + dir * (f * len);
        var side = dir.Cross(Vector3.Up).Normalized();
        var down = side.Cross(dir).Normalized() * -1f; // underside of the rifle

        b.AddBeam(Wood, At(0f) + down * 0.03f, At(0.12f) + down * 0.02f, 0.042f, 0.11f, down);   // butt
        b.AddBeam(Wood, At(0.12f) + down * 0.01f, At(0.3f), 0.038f, 0.05f, down);                  // wrist
        b.AddBeam(Wood, At(0.3f), At(kind == RifleKind.Enfield ? 0.97f : 0.86f), 0.034f, 0.04f, down); // forestock
        b.AddRod(Blued, At(0.26f) - down * 0.02f, At(1f) - down * 0.012f, 0.009f, 6);                 // barrel
        b.AddBeam(Blued, At(0.24f) - down * 0.022f, At(0.34f) - down * 0.022f, 0.026f, 0.03f, down); // receiver
        b.AddRod(Blued, At(0.3f) - down * 0.02f, At(0.3f) - down * 0.02f + side * 0.055f, 0.006f, 5); // bolt handle
        b.AddRod(UnitMaterials.Leather(new Color(0.3f, 0.2f, 0.12f)), At(0.1f) + down * 0.075f, At(0.75f) + down * 0.03f, 0.006f, 4); // sling
        var tip = At(1f) - down * 0.012f;
        if (kind == RifleKind.Lebel)
            b.AddLimb(Blade, tip, tip + dir * bayonet, 0.008f, 0.002f, 1f, 4);
        else
            b.AddBeam(Blade, tip + down * 0.012f, tip + down * 0.012f + dir * bayonet, 0.004f, bladeW, down);
    }
}
