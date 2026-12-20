using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Grounded Aether armour worn over the soldier body: the Templars' riveted trench cuirass and the
/// Iron Hex Sappenpanzer. Occult detail is limited to thin runes recessed between groove walls.
/// </summary>
public static class AetherArmor
{
    public static void Add(MeshPartBuilder b, SoldierStyle s, TorsoShape t, Vector3 o)
    {
        if (s.Armor == ArmorKind.TemplarCuirass) TemplarCuirass(b, s, t, o);
        else if (s.Armor == ArmorKind.Sappenpanzer) Sappenpanzer(b, s, t, o);
    }

    private static void TemplarCuirass(MeshPartBuilder b, SoldierStyle s, TorsoShape t, Vector3 o)
    {
        var steel = UnitMaterials.PlateSteel();
        var brass = UnitMaterials.AntiqueBrass();
        var rings = new List<Ring>();
        foreach (float y in new[] { 0.965f, 0.975f, 1.05f, 1.15f, 1.25f, 1.34f, 1.41f, 1.45f })
        {
            var r = t.At(y);
            float peascod = 0.024f * MathF.Exp(-MathF.Pow((y - 1.18f) / 0.1f, 2f)); // medial bulge of the breastplate
            float lip = y < 0.97f ? -0.008f : 0f;
            rings.Add(new Ring(y, r.Rx + 0.02f + lip, r.Rz + 0.02f + peascod + lip, r.Oz + peascod * 0.6f));
        }
        b.AddLathe(steel, rings, o, null, 22);
        var shell = TorsoShape.FromRings(rings);

        // Rolled antique-brass bead at the hem and neckline, then brass rivet rows front and back.
        Bead(b, brass, shell.At(0.985f), o, 0.008f);
        Bead(b, brass, shell.At(1.435f), o, 0.007f);
        for (int k = -5; k <= 5; k++)
            foreach (bool front in new[] { true, false })
            {
                b.AddSphere(brass, 0.008f, o + shell.Surface(k * 0.033f, 1.0f, front, 0.004f));
                if (Math.Abs(k) <= 3) b.AddSphere(brass, 0.007f, o + shell.Surface(k * 0.03f, 1.415f, front, 0.002f));
            }
        // Lower plastron ridge (the upper chest is reserved for the rune).
        b.AddBeam(steel, o + shell.Surface(0f, 0.99f, true, 0.002f), o + shell.Surface(0f, 1.12f, true, 0.002f), 0.014f, 0.01f, Vector3.Forward * -1f);

        // Pauldrons with two articulated lames, and a two-hoop fauld below the cuirass.
        foreach (float sx in new[] { -1f, 1f })
        {
            // Shallow spaulder dome tilted outward over the deltoid, plus one lower lame.
            var dome = new[] { new Ring(0f, 0.098f, 0.088f), new Ring(0.012f, 0.096f, 0.086f), new Ring(0.04f, 0.08f, 0.072f), new Ring(0.062f, 0.048f, 0.044f), new Ring(0.07f, 0f, 0f) };
            b.AddLathe(steel, dome, o + new Vector3(sx * 0.19f, 1.405f, 0f), new(0f, 0f, -sx * 0.85f), 16);
            var lame = new[] { new Ring(0f, 0.078f, 0.072f), new Ring(0.01f, 0.077f, 0.071f), new Ring(0.03f, 0.064f, 0.06f), new Ring(0.034f, 0f, 0f) };
            b.AddLathe(steel, lame, o + new Vector3(sx * 0.245f, 1.325f, 0f), new(0f, 0f, -sx * 1.25f), 16);
            b.AddSphere(steel, 0.0065f, o + new Vector3(sx * 0.235f, 1.452f, 0.045f));
            b.AddSphere(steel, 0.0065f, o + new Vector3(sx * 0.235f, 1.452f, -0.045f));
        }
        for (int h = 0; h < 2; h++)
        {
            float top = 0.97f - h * 0.065f;
            var a = t.At(top - 0.07f);
            b.AddLathe(steel, new[] { new Ring(top - 0.075f, a.Rx + 0.03f, a.Rz + 0.03f, a.Oz), new Ring(top, a.Rx + 0.018f, a.Rz + 0.018f, a.Oz) }, o, null, 22);
        }

        // Cross pattée inlaid in the breastplate, ringed by a thin circle.
        var groove = UnitMaterials.Plain(new Color(0.07f, 0.07f, 0.075f), 0.55f, 0.7f);
        var rune = UnitMaterials.Rune(s.Rune, 2.1f);
        Stroke(b, shell, o, groove, rune, (0f, 1.15f), (0f, 1.36f));
        Stroke(b, shell, o, groove, rune, (-0.095f, 1.27f), (0.095f, 1.27f));
        foreach (var (x, y, dx, dy) in new[] { (0f, 1.15f, 1f, 0f), (0f, 1.36f, 1f, 0f), (-0.095f, 1.27f, 0f, 1f), (0.095f, 1.27f, 0f, 1f) })
            Stroke(b, shell, o, groove, rune, (x - dx * 0.022f, y - dy * 0.022f), (x + dx * 0.022f, y + dy * 0.022f)); // flared ends
        const int seg = 14;
        for (int i = 0; i < seg; i++)
        {
            float a0 = i * Mathf.Tau / seg, a1 = (i + 1) * Mathf.Tau / seg;
            Stroke(b, shell, o, groove, rune, (MathF.Cos(a0) * 0.072f, 1.255f + MathF.Sin(a0) * 0.072f), (MathF.Cos(a1) * 0.072f, 1.255f + MathF.Sin(a1) * 0.072f), 1);
        }

        // Brass brow bar above Dunand slatted visor hanging from the helmet brim.
        for (int k = -3; k <= 3; k++)
        {
            float a = k * 0.2f;
            var radial = new Vector3(MathF.Sin(a), 0f, MathF.Cos(a));
            var top = o + new Vector3(0f, 1.675f, 0.012f) + radial * 0.128f;
            var bot = o + new Vector3(0f, 1.575f, 0.012f) + radial * 0.122f;
            b.AddBeam(k == 0 ? brass : steel, top, bot, 0.013f, 0.004f, radial);
        }
        b.AddBeam(brass, o + new Vector3(-0.088f, 1.672f, 0.105f), o + new Vector3(0.088f, 1.672f, 0.105f), 0.014f, 0.008f, Vector3.Forward * -1f);
    }

    private static void Sappenpanzer(MeshPartBuilder b, SoldierStyle s, TorsoShape t, Vector3 o)
    {
        var plate = UnitMaterials.WornHelmet(s.HelmetPaint.Darkened(0.1f));
        TorsoShape? top = null;
        foreach (var (y0, y1) in new[] { (0.93f, 1.05f), (1.02f, 1.14f), (1.11f, 1.23f), (1.2f, 1.44f) })
        {
            var r0 = t.At(y0);
            var r1 = t.At(y1);
            var rings = new List<Ring>
            {
                new(y0, r0.Rx + 0.03f, r0.Rz + 0.032f, r0.Oz + 0.004f),
                new(y0 + 0.012f, r0.Rx + 0.03f, r0.Rz + 0.032f, r0.Oz + 0.004f),
                new(y1, r1.Rx + 0.016f, r1.Rz + 0.018f, r1.Oz),
            };
            b.AddLathe(plate, rings, o, null, 20);
            top = TorsoShape.FromRings(rings);
        }
        foreach (float sx in new[] { -1f, 1f })
            b.AddBox(plate, new(0.05f, 0.012f, 0.14f), o + new Vector3(sx * 0.12f, 1.475f, 0.02f)); // shoulder hooks

        // Hex sigil: a vertical stem and two chevrons on the breastplate.
        var groove = UnitMaterials.Plain(new Color(0.06f, 0.065f, 0.06f), 0.6f, 0.6f);
        var rune = UnitMaterials.Rune(s.Rune, 1.7f);
        Stroke(b, top!, o, groove, rune, (0f, 1.25f), (0f, 1.39f));
        Stroke(b, top!, o, groove, rune, (-0.06f, 1.27f), (0f, 1.32f), 2);
        Stroke(b, top!, o, groove, rune, (0f, 1.32f), (0.06f, 1.27f), 2);
    }

    private static void Bead(MeshPartBuilder b, Material m, Ring r, Vector3 o, float th) =>
        b.AddLathe(m, new[] { new Ring(r.Y - th, r.Rx + 0.001f, r.Rz + 0.001f, r.Oz), new Ring(r.Y, r.Rx + th, r.Rz + th, r.Oz), new Ring(r.Y + th, r.Rx + 0.001f, r.Rz + 0.001f, r.Oz) }, o, null, 22);

    /// <summary>
    /// A rune line recessed into a plate: two dark groove walls standing 3 mm proud of the surface and the
    /// emissive inlay between them sitting 1.5 mm lower, so the glow reads as a thin cut, not a lit block.
    /// </summary>
    private static void Stroke(MeshPartBuilder b, TorsoShape shell, Vector3 o, Material groove, Material rune,
        (float X, float Y) from, (float X, float Y) to, int subdiv = 4)
    {
        for (int i = 0; i < subdiv; i++)
        {
            float t0 = (float)i / subdiv, t1 = (float)(i + 1) / subdiv;
            float x0 = Mathf.Lerp(from.X, to.X, t0), y0 = Mathf.Lerp(from.Y, to.Y, t0);
            float x1 = Mathf.Lerp(from.X, to.X, t1), y1 = Mathf.Lerp(from.Y, to.Y, t1);
            var n = shell.Normal((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, true);
            var a = o + shell.Surface(x0, y0, true, 0f);
            var c = o + shell.Surface(x1, y1, true, 0f);
            var side = n.Cross((c - a).Normalized()).Normalized();
            b.AddBeam(rune, a, c, 0.006f, 0.006f, n); // top at +3 mm minus 1.5 mm offset below
            b.AddBeam(groove, a + side * 0.0045f + n * 0.0015f, c + side * 0.0045f + n * 0.0015f, 0.003f, 0.006f, n);
            b.AddBeam(groove, a - side * 0.0045f + n * 0.0015f, c - side * 0.0045f + n * 0.0015f, 0.003f, 0.006f, n);
        }
    }
}

/// <summary>Prague Golem: cracked clay-and-fieldstone colossus bound in rusted iron, violet core behind a grate.</summary>
public static class PragueGolemBuilder
{
    /// <summary>Object-space position of the smouldering core (particles, light, shader falloff).</summary>
    public static readonly Vector3 CoreLocal = new(0f, 2.25f, 0.5f);

    /// <summary>Joint pivots (object space) the rig swings each limb piece about; x is mirrored per side.</summary>
    public static Vector3 Hip(float sx) => new(sx * 0.42f, 1.58f, -0.02f);
    public static Vector3 Knee(float sx) => new(sx * 0.47f, 0.82f, 0.06f);
    public static Vector3 Shoulder(float sx) => new(sx * 1.02f, 2.7f, -0.05f);
    public static Vector3 Elbow(float sx) => new(sx * 1.17f, 1.95f, 0.12f);

    /// <summary>The whole statue in one mesh (portraits, previews).</summary>
    public static void Build(MeshPartBuilder b)
    {
        BuildBody(b);
        foreach (float sx in new[] { -1f, 1f })
        {
            BuildThigh(b, sx);
            BuildShin(b, sx);
            BuildUpperArm(b, sx);
            BuildForearm(b, sx);
        }
    }

    public static void BuildThigh(MeshPartBuilder b, float sx) =>
        b.AddLimb(UnitMaterials.GolemClay(), Hip(sx), Knee(sx), 0.31f, 0.27f, 0.95f, 12);

    /// <summary>Shin, iron band and foot, sunk into the mud.</summary>
    public static void BuildShin(MeshPartBuilder b, float sx)
    {
        var clay = UnitMaterials.GolemClay();
        var ankle = new Vector3(sx * 0.46f, 0.2f, 0.02f);
        b.AddLimb(clay, Knee(sx), ankle, 0.27f, 0.24f, 0.95f, 12);
        b.AddLump(clay, new(0.29f, 0.15f, 0.42f), new(sx * 0.47f, 0.11f, 0.13f), 31 + (int)sx, 0.14f);
        BandAround(b, UnitMaterials.RustIron(), Knee(sx), ankle, 0.35f, 0.29f, 0.07f);
    }

    public static void BuildUpperArm(MeshPartBuilder b, float sx)
    {
        var clay = UnitMaterials.GolemClay();
        var sh = Shoulder(sx);
        var el = Elbow(sx);
        b.AddLimb(clay, sh, el, 0.27f, 0.23f, 0.95f, 12);
        b.AddLump(clay, new(0.2f, 0.12f, 0.16f), el + new Vector3(sx * 0.1f, 0.25f, -0.05f), 54 + (int)sx, 0.25f); // stone inlay
        BandAround(b, UnitMaterials.RustIron(), sh, el, 0.31f, 0.28f, 0.5f);
    }

    /// <summary>Forearm, wrist shackle and fist.</summary>
    public static void BuildForearm(MeshPartBuilder b, float sx)
    {
        var clay = UnitMaterials.GolemClay();
        var el = Elbow(sx);
        var wr = new Vector3(sx * 1.12f, 1.28f, 0.34f);
        b.AddLimb(clay, el, wr, 0.25f, 0.3f, 0.95f, 12);
        b.AddLump(clay, new(0.28f, 0.3f, 0.28f), wr + new Vector3(0f, -0.25f, 0.06f), 52 + (int)sx, 0.14f);
        BandAround(b, UnitMaterials.RustIron(), el, wr, 0.36f, 0.34f, 0.72f);
    }

    /// <summary>Pelvis, torso, shoulder boulders, head and core: everything that rides on the hips.</summary>
    public static void BuildBody(MeshPartBuilder b)
    {
        var clay = UnitMaterials.GolemClay();
        var rust = UnitMaterials.RustIron();
        var soot = UnitMaterials.Plain(new Color(0.04f, 0.03f, 0.035f), 0.95f);

        b.AddLump(clay, new(0.66f, 0.34f, 0.44f), new(0f, 1.6f, -0.05f), 40, 0.12f);

        // Barrel torso, pushed back so the chest is flat enough for the recessed core.
        b.AddLump(clay, new(0.86f, 0.78f, 0.62f), new(0f, 2.28f, -0.14f), 41, 0.09f);
        b.AddLump(clay, new(0.5f, 0.32f, 0.36f), new(-0.32f, 2.62f, 0.06f), 42, 0.16f); // pectoral slabs
        b.AddLump(clay, new(0.5f, 0.32f, 0.36f), new(0.32f, 2.62f, 0.06f), 43, 0.16f);
        foreach (float y in new[] { 1.86f, 2.72f })
        {
            float k = MathF.Sqrt(Math.Max(0.05f, 1f - MathF.Pow((y - 2.28f) / 0.78f, 2f)));
            Hoop(b, rust, y, 0.86f * k + 0.05f, 0.62f * k + 0.05f, -0.14f, 0.05f);
        }

        // Shoulder boulders (the arms hang from them; see BuildUpperArm).
        foreach (float sx in new[] { -1f, 1f })
            b.AddLump(clay, new(0.4f, 0.36f, 0.4f), new(sx * 0.95f, 2.78f, -0.05f), 50 + (int)sx, 0.15f);

        // Head sunk between the shoulders, iron collar, dim violet eyes beneath a heavy brow.
        b.AddLump(clay, new(0.27f, 0.3f, 0.29f), new(0f, 3.2f, 0.06f), 60, 0.12f);
        b.AddLump(clay, new(0.29f, 0.08f, 0.12f), new(0f, 3.27f, 0.27f), 61, 0.2f);
        Hoop(b, rust, 2.98f, 0.36f, 0.34f, 0.02f, 0.06f);
        var eyes = UnitMaterials.Rune(new Color(0.68f, 0.32f, 1f), 2.0f);
        b.AddSphere(eyes, 0.028f, new(-0.1f, 3.2f, 0.315f));
        b.AddSphere(eyes, 0.028f, new(0.1f, 3.2f, 0.315f));
        b.AddBox(rust, new(0.16f, 0.07f, 0.02f), new(0f, 3.38f, 0.31f), new(-0.3f, 0f, 0f)); // forehead plate

        // Recessed core: soot-black iron housing (open front), glowing heart, rusted grate across the mouth.
        var c = CoreLocal;
        const float hw = 0.22f, hh = 0.24f, front = 0.64f, back = 0.36f;
        float depth = front - back, mid = (front + back) * 0.5f;
        b.AddBox(soot, new(hw * 2f, hh * 2f, 0.02f), new(c.X, c.Y, back));
        b.AddBox(rust, new(hw * 2f + 0.06f, 0.04f, depth), new(c.X, c.Y + hh + 0.02f, mid));
        b.AddBox(rust, new(hw * 2f + 0.06f, 0.04f, depth), new(c.X, c.Y - hh - 0.02f, mid));
        b.AddBox(rust, new(0.04f, hh * 2f, depth), new(c.X - hw - 0.01f, c.Y, mid));
        b.AddBox(rust, new(0.04f, hh * 2f, depth), new(c.X + hw + 0.01f, c.Y, mid));
        b.AddLump(UnitMaterials.Rune(new Color(0.62f, 0.25f, 1f), 3.2f), new(0.11f, 0.13f, 0.09f), new(c.X, c.Y, c.Z - 0.02f), 70, 0.25f);
        b.AddLump(UnitMaterials.Rune(new Color(0.95f, 0.45f, 0.25f), 1.6f), new(0.15f, 0.06f, 0.06f), new(c.X, c.Y - 0.17f, c.Z - 0.04f), 71, 0.4f); // embers pooled below
        for (int i = -2; i <= 2; i++)
            b.AddRod(rust, new(c.X + i * 0.085f, c.Y - hh, front - 0.01f), new(c.X + i * 0.085f, c.Y + hh, front - 0.01f), 0.016f, 6);
        foreach (float dy in new[] { -0.1f, 0.1f })
            b.AddRod(rust, new(c.X - hw, c.Y + dy, front + 0.008f), new(c.X + hw, c.Y + dy, front + 0.008f), 0.014f, 6);
        foreach (float dx in new[] { -1f, 1f })
            foreach (float dy in new[] { -1f, 1f })
                b.AddSphere(rust, 0.022f, new(c.X + dx * (hw + 0.01f), c.Y + dy * (hh + 0.02f), front + 0.01f));
    }

    private static void Hoop(MeshPartBuilder b, Material m, float y, float rx, float rz, float oz, float h) =>
        b.AddLathe(m, new[] { new Ring(y - h, rx - 0.02f, rz - 0.02f, oz), new Ring(y - h * 0.8f, rx, rz, oz), new Ring(y + h * 0.8f, rx, rz, oz), new Ring(y + h, rx - 0.02f, rz - 0.02f, oz) }, Vector3.Zero, null, 24);

    /// <summary>Iron band around a limb at fraction f along a→b, with two bolt heads.</summary>
    private static void BandAround(MeshPartBuilder b, Material m, Vector3 a, Vector3 c, float ra, float rc, float f)
    {
        var p = a.Lerp(c, f);
        var d = (c - a).Normalized();
        float r = Mathf.Lerp(ra, rc, f);
        b.AddLimb(m, p - d * 0.04f, p + d * 0.04f, r, r, 1f, 16);
        var side = d.Cross(Vector3.Forward).Normalized();
        if (side.LengthSquared() < 0.01f) side = Vector3.Right;
        b.AddSphere(m, 0.03f, p + side * (r + 0.005f));
        b.AddSphere(m, 0.03f, p - side * (r + 0.005f));
    }
}
