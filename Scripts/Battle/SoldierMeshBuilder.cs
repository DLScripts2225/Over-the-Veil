using Godot;

namespace OverTheVeil.Battle;

/// <summary>Arm and rifle placement for one stance. Soldier faces +Z, feet at y = 0, ~1.76 m tall bare-headed.</summary>
public readonly record struct SoldierPose(
    Vector3 RElbow, Vector3 RWrist, Vector3 RHand,
    Vector3 LElbow, Vector3 LWrist, Vector3 LHand,
    Vector3 RifleGrip, Vector3 RifleDir, float GripFrac, bool HasRifle)
{
    /// <summary>Advancing at port arms: rifle slanted across the chest, bayonet high.</summary>
    public static readonly SoldierPose PortArms = new(
        new(0.27f, 1.12f, -0.02f), new(0.13f, 1.04f, 0.17f), new(0.079f, 1.053f, 0.19f),
        new(-0.27f, 1.16f, 0.14f), new(-0.12f, 1.32f, 0.26f), new(-0.087f, 1.367f, 0.294f),
        new(0.079f, 1.053f, 0.19f), new Vector3(-0.449f, 0.849f, 0.28f).Normalized(), 0.14f, true);

    /// <summary>Rifle carried at the trail in the right hand, muzzle forward; left arm hanging.</summary>
    public static readonly SoldierPose Trail = new(
        new(0.235f, 1.14f, -0.03f), new(0.24f, 0.90f, 0.0f), new(0.24f, 0.88f, 0.04f),
        new(-0.235f, 1.14f, -0.01f), new(-0.24f, 0.90f, 0.03f), new(-0.235f, 0.83f, 0.05f),
        new(0.24f, 0.88f, 0.04f), new Vector3(0f, 0.35f, 0.94f).Normalized(), 0.45f, true);

    /// <summary>Gun crew: arms relaxed, slightly forward.</summary>
    public static readonly SoldierPose Crew = Trail with
    {
        RElbow = new(0.24f, 1.14f, 0.02f), RWrist = new(0.22f, 0.93f, 0.12f), RHand = new(0.2f, 0.88f, 0.16f),
        HasRifle = false,
    };
}

/// <summary>
/// Builds a proportioned infantryman from tapered limbs and elliptical lathes: wool uniform with mud hems,
/// period kit and weapons (see <see cref="SoldierGear"/>), and optional Aether armour (<see cref="AetherArmor"/>).
/// </summary>
public static class SoldierMeshBuilder
{
    public static readonly Vector3 RShoulder = new(0.20f, 1.41f, 0f);
    public static readonly Vector3 LShoulder = new(-0.20f, 1.41f, 0f);

    public static void Build(MeshPartBuilder b, SoldierStyle s, SoldierPose pose, Vector3 o)
    {
        var trousers = UnitMaterials.Wool(s.Trousers, s.MudHeight);
        var puttees = UnitMaterials.Wool(s.Puttees, s.MudHeight, "putt");
        var boots = UnitMaterials.Wool(new Color(0.16f, 0.11f, 0.08f), s.MudHeight, "boot");
        BuildLegs(b, s, o, trousers, puttees, boots);
        var torso = BuildUpper(b, s, pose, o);
        SoldierGear.AddPack(b, s, torso, o);
        if (pose.HasRifle && s.Rifle != RifleKind.None)
            SoldierGear.AddRifle(b, s.Rifle, o + pose.RifleGrip, pose.RifleDir, pose.GripFrac);
    }

    /// <summary>Torso, arms, head, belt kit, headgear and armour (everything above the hips).</summary>
    public static TorsoShape BuildUpper(MeshPartBuilder b, SoldierStyle s, SoldierPose pose, Vector3 o)
    {
        var coat = UnitMaterials.Wool(s.Coat, s.MudHeight);
        var skin = UnitMaterials.Plain(s.Skin, 0.68f);
        var torso = TorsoShape.For(s);
        b.AddLathe(coat, torso.Rings, o, null, 16);
        b.AddLump(coat, new(0.068f, 0.06f, 0.07f), o + LShoulder + new Vector3(0.01f, 0.005f, 0f), 5, 0.04f);
        b.AddLump(coat, new(0.068f, 0.06f, 0.07f), o + RShoulder + new Vector3(-0.01f, 0.005f, 0f), 6, 0.04f);

        // Arms: shoulder -> elbow -> wrist, sleeves in uniform wool, bare hands.
        var sleeve = s.Armor == ArmorKind.None ? coat : UnitMaterials.Wool(s.Coat.Darkened(0.05f), s.MudHeight, "slv");
        BuildArm(b, sleeve, skin, o + RShoulder, o + pose.RElbow, o + pose.RWrist, o + pose.RHand);
        BuildArm(b, sleeve, skin, o + LShoulder, o + pose.LElbow, o + pose.LWrist, o + pose.LHand);

        BuildHead(b, s, skin, o);

        SoldierGear.AddBeltAndPouches(b, s, torso, o);
        SoldierGear.AddHelmet(b, s, o + new Vector3(0f, 1.69f, 0.005f));
        if (s.Armor != ArmorKind.None) AetherArmor.Add(b, s, torso, o);
        return torso;
    }

    private static void BuildLegs(MeshPartBuilder b, SoldierStyle s, Vector3 o, Material trousers, Material puttees, Material boots)
    {
        // Mid-stride: left foot forward, right foot back and slightly turned out.
        Vector3[] hip = { new(-0.095f, 0.93f, 0.01f), new(0.095f, 0.93f, -0.01f) };
        Vector3[] knee = { new(-0.105f, 0.50f, 0.07f), new(0.105f, 0.50f, -0.04f) };
        Vector3[] ankle = { new(-0.105f, 0.085f, 0.02f), new(0.11f, 0.085f, -0.11f) };
        Vector3[] toe = { new(-0.11f, 0.045f, 0.20f), new(0.13f, 0.045f, 0.08f) };
        for (int i = 0; i < 2; i++)
        {
            b.AddLimb(trousers, o + hip[i], o + knee[i], 0.078f, 0.058f, 0.95f);
            var heel = ankle[i] + new Vector3(0f, -0.035f, -0.055f);
            b.AddLimb(boots, o + heel, o + toe[i], 0.046f, 0.04f, 0.72f);
            if (s.Jackboots)
            {
                b.AddLimb(boots, o + ankle[i], o + knee[i].Lerp(ankle[i], 0.12f), 0.05f, 0.064f, 1f);
            }
            else
            {
                b.AddLimb(puttees, o + ankle[i], o + knee[i], 0.047f, 0.058f, 1f);
                // Puttee wraps: two raised bands near the top.
                for (int k = 1; k <= 2; k++)
                    b.AddLimb(puttees, o + ankle[i].Lerp(knee[i], 0.7f + k * 0.08f), o + ankle[i].Lerp(knee[i], 0.74f + k * 0.08f), 0.06f, 0.06f, 1f, 8);
            }
        }
    }

    private static void BuildArm(MeshPartBuilder b, Material sleeve, Material skin, Vector3 shoulder, Vector3 elbow, Vector3 wrist, Vector3 hand)
    {
        b.AddLimb(sleeve, shoulder, elbow, 0.056f, 0.047f, 0.95f);
        b.AddLimb(sleeve, elbow, wrist, 0.046f, 0.04f, 0.9f);
        b.AddLimb(sleeve, wrist.Lerp(elbow, 0.12f), wrist, 0.047f, 0.046f, 0.9f, 8); // turned-back cuff
        var dir = hand - wrist;
        if (dir.LengthSquared() < 0.0009f) dir = (wrist - elbow).Normalized() * 0.06f;
        b.AddLimb(skin, wrist, wrist + dir.Normalized() * 0.07f, 0.03f, 0.033f, 0.62f, 7);
    }

    private static void BuildHead(MeshPartBuilder b, SoldierStyle s, Material skin, Vector3 o)
    {
        b.AddLimb(skin, o + new Vector3(0f, 1.45f, -0.005f), o + new Vector3(0f, 1.55f, 0.01f), 0.05f, 0.047f, 0.95f, 8);
        b.AddLump(skin, new(0.082f, 0.11f, 0.097f), o + new Vector3(0f, 1.625f, 0.012f), 3, 0.025f);
        b.AddLump(skin, new(0.064f, 0.045f, 0.062f), o + new Vector3(0f, 1.56f, 0.04f), 4, 0.03f); // jaw
        b.AddLimb(skin, o + new Vector3(0f, 1.642f, 0.1f), o + new Vector3(0f, 1.605f, 0.118f), 0.011f, 0.016f, 0.9f, 6);
        b.AddLump(skin, new(0.012f, 0.026f, 0.02f), o + new Vector3(-0.084f, 1.625f, 0.0f), 8, 0.05f);
        b.AddLump(skin, new(0.012f, 0.026f, 0.02f), o + new Vector3(0.084f, 1.625f, 0.0f), 9, 0.05f);

        var eye = s.GlowEyes ? (Material)UnitMaterials.Rune(s.Rune, 2.2f) : UnitMaterials.Plain(new Color(0.06f, 0.05f, 0.05f), 0.3f);
        if (s.Helmet != HelmetKind.GasHood && !s.GasMask)
        {
            b.AddSphere(eye, s.GlowEyes ? 0.008f : 0.009f, o + new Vector3(-0.033f, 1.645f, 0.087f));
            b.AddSphere(eye, s.GlowEyes ? 0.008f : 0.009f, o + new Vector3(0.033f, 1.645f, 0.087f));
        }
        if (s.Moustache)
            b.AddLump(UnitMaterials.Plain(new Color(0.12f, 0.08f, 0.05f), 0.9f), new(0.034f, 0.009f, 0.013f), o + new Vector3(0f, 1.588f, 0.104f), 12, 0.2f);
        if (s.GasMask) SoldierGear.AddGasMask(b, s, o);
    }
}

/// <summary>Elliptical torso/coat profile with a surface lookup used to seat straps, pouches, packs and armour.</summary>
public sealed class TorsoShape
{
    public List<Ring> Rings { get; }
    private TorsoShape(List<Ring> rings) => Rings = rings;

    public static TorsoShape FromRings(List<Ring> rings) => new(rings);

    public static TorsoShape For(SoldierStyle s)
    {
        var r = new List<Ring>();
        if (s.Greatcoat)
        {
            r.Add(new(0.515f, 0f, 0f, -0.01f));
            r.Add(new(0.52f, 0.215f, 0.17f, -0.01f));
            r.Add(new(0.70f, 0.20f, 0.155f, -0.005f));
            r.Add(new(0.86f, 0.185f, 0.138f));
        }
        else
        {
            r.Add(new(0.775f, 0f, 0f));
            r.Add(new(0.78f, 0.19f, 0.14f));
            r.Add(new(0.88f, 0.182f, 0.132f));
        }
        r.Add(new(1.00f, 0.166f, 0.118f));
        r.Add(new(1.12f, 0.175f, 0.12f, 0.005f));
        r.Add(new(1.26f, 0.19f, 0.124f, 0.012f));
        r.Add(new(1.36f, 0.19f, 0.118f, 0.006f));
        r.Add(new(1.42f, 0.168f, 0.10f));
        r.Add(new(1.465f, 0.10f, 0.075f));
        r.Add(new(1.49f, 0.062f, 0.058f, 0.005f));
        r.Add(new(1.50f, 0f, 0f, 0.005f));
        return new TorsoShape(r);
    }

    /// <summary>Interpolated ring at height y.</summary>
    public Ring At(float y)
    {
        for (int i = 1; i < Rings.Count; i++)
        {
            if (Rings[i].Y < y) continue;
            var a = Rings[i - 1];
            var c = Rings[i];
            float t = c.Y - a.Y < 1e-5f ? 0f : Math.Clamp((y - a.Y) / (c.Y - a.Y), 0f, 1f);
            return new Ring(y, Mathf.Lerp(a.Rx, c.Rx, t), Mathf.Lerp(a.Rz, c.Rz, t), Mathf.Lerp(a.Oz, c.Oz, t));
        }
        return Rings[^1];
    }

    /// <summary>Surface point at (x, y) on the front (front = true) or back, pushed out by lift along the normal.</summary>
    public Vector3 Surface(float x, float y, bool front, float lift = 0f)
    {
        var r = At(y);
        float u = Math.Clamp(x / Math.Max(r.Rx, 1e-4f), -0.98f, 0.98f);
        float z = r.Rz * MathF.Sqrt(1f - u * u) * (front ? 1f : -1f);
        var n = new Vector3(x / (r.Rx * r.Rx), 0f, z / (r.Rz * r.Rz)).Normalized();
        return new Vector3(x, y, z + r.Oz) + n * lift;
    }

    public Vector3 Normal(float x, float y, bool front)
    {
        var r = At(y);
        float u = Math.Clamp(x / Math.Max(r.Rx, 1e-4f), -0.98f, 0.98f);
        float z = r.Rz * MathF.Sqrt(1f - u * u) * (front ? 1f : -1f);
        return new Vector3(x / (r.Rx * r.Rx), 0f, z / (r.Rz * r.Rz)).Normalized();
    }
}
