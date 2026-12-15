namespace OverTheVeil.Battle;

/// <summary>
/// One soldier's resting place in a regiment, in formation-local metres (+Z = forward), plus the
/// per-soldier variation used to break the grid: yaw offset, lean, height, stance variant and idle timing.
/// </summary>
public readonly record struct SoldierSlot(
    float X, float Z, float Yaw, float LeanX, float LeanZ, float HeightScale,
    int Variant, float IdlePhase, float IdleRate);

/// <summary>
/// Deterministic loose-order formation: a staggered grid with per-soldier jitter seeded from the regiment
/// id, so every client and every frame sees the same squad. Pure C# (no Godot types) and unit tested.
/// </summary>
public static class FormationLayout
{
    public const float MaxYawJitter = 0.16f;   // ~9 degrees
    public const float MaxLean = 0.035f;       // ~2 degrees

    public static float Spacing(int modelCount) => modelCount <= 6 ? 2.6f : 1.05f;

    public static int Columns(int modelCount) => Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(modelCount * 2.4f)));

    /// <summary>Stable FNV-1a seed (string.GetHashCode is randomised per process).</summary>
    public static uint Seed(string id)
    {
        uint h = 2166136261u;
        foreach (char c in id) { h ^= c; h *= 16777619u; }
        return h;
    }

    /// <summary>Uniform 0..1 for soldier i on an independent channel.</summary>
    public static float Hash01(uint seed, int i, int channel)
    {
        unchecked
        {
            uint h = seed ^ (uint)(i * 0x9E3779B1) ^ (uint)(channel * 0x85EBCA77);
            h ^= h >> 16; h *= 0x7FEB352Du;
            h ^= h >> 15; h *= 0x846CA68Bu;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }

    private static float Signed(uint seed, int i, int ch) => Hash01(seed, i, ch) * 2f - 1f;

    public static SoldierSlot[] Build(int modelCount, uint seed, int variantCount = 2)
    {
        var slots = new SoldierSlot[Math.Max(0, modelCount)];
        if (modelCount <= 0) return slots;

        int cols = Columns(modelCount);
        int rows = (modelCount + cols - 1) / cols;
        float spacing = Spacing(modelCount);
        bool line = modelCount > 6;
        // Jitter stays well under half the spacing so neighbours never interpenetrate.
        float jitter = spacing * (line ? 0.17f : 0.06f);

        for (int i = 0; i < modelCount; i++)
        {
            int r = i / cols, c = i % cols;
            // Odd ranks shuffle half a file over (loose skirmish order), and each rank bows slightly.
            float stagger = line && (r & 1) == 1 ? spacing * 0.5f : 0f;
            float x = (c - (cols - 1) * 0.5f) * spacing + stagger + Signed(seed, i, 0) * jitter;
            float z = ((rows - 1) * 0.5f - r) * spacing + Signed(seed, i, 1) * jitter * 1.3f;
            // Men drift toward the centre-line of their rank: a gentle forward bow.
            z -= 0.04f * spacing * MathF.Abs(c - (cols - 1) * 0.5f) / Math.Max(1f, cols * 0.5f);

            int variant = variantCount <= 1 ? 0 : (Hash01(seed, i, 7) < 0.35f ? 1 : 0);
            slots[i] = new SoldierSlot(
                x, z,
                Yaw: Signed(seed, i, 2) * (line ? MaxYawJitter : MaxYawJitter * 0.4f),
                LeanX: Signed(seed, i, 3) * MaxLean,
                LeanZ: Signed(seed, i, 4) * MaxLean,
                HeightScale: 0.95f + Hash01(seed, i, 5) * 0.09f,
                Variant: variant,
                IdlePhase: Hash01(seed, i, 6) * MathF.Tau,
                IdleRate: 0.8f + Hash01(seed, i, 8) * 0.45f);
        }
        return slots;
    }

    /// <summary>
    /// Idle / march offsets for one soldier at time t: (bob metres, roll, pitch, breath scale).
    /// Each soldier runs on its own phase and rate so a squad never breathes or sways in unison.
    /// </summary>
    public static (float Bob, float Roll, float Pitch, float Breath) Animate(in SoldierSlot s, float t, bool marching, float suppression01)
    {
        float ph = s.IdlePhase + t * s.IdleRate;
        if (marching)
        {
            float step = ph * 4.2f;
            return (MathF.Abs(MathF.Sin(step)) * 0.035f, MathF.Sin(step) * 0.035f, 0.07f + suppression01 * 0.12f, 1f);
        }
        float breath = MathF.Sin(ph * 1.7f);
        float shift = MathF.Sin(ph * 0.45f) + 0.35f * MathF.Sin(ph * 1.13f + 1.3f); // slow weight shifts
        float crouch = suppression01 * 0.18f;
        return (-crouch * 0.12f, shift * 0.018f, crouch + 0.012f * breath, 1f + 0.006f * breath - crouch * 0.25f);
    }
}
