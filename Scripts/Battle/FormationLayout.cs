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
public enum FormationMode { OpenLine, NarrowColumn, TrenchGarrison }

public readonly record struct WorldSoldierSlot(
    float X, float Z, float Yaw, float HeightScale, int Variant, float IdlePhase, float IdleRate);

public readonly record struct SquadFootprint(float HalfWidth, float HalfDepth);

public static class FormationLayout
{
    public const float MaxYawJitter = 0.16f;   // ~9 degrees
    public const float MaxLean = 0.035f;       // ~2 degrees

    public static float Spacing(int modelCount) => modelCount <= 6 ? 2.6f : 1.05f;

    public static int Columns(int modelCount) => Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(modelCount * 2.4f)));

    /// <summary>Computes the actual formation bounding footprint from slot positions plus body padding.</summary>
    public static SquadFootprint ComputeFootprint(int modelCount, uint seed, bool isLargeUnit = false)
    {
        var slots = Build(Math.Max(1, modelCount), seed, 2);
        float maxX = 0f, maxZ = 0f;
        for (int i = 0; i < slots.Length; i++)
        {
            maxX = MathF.Max(maxX, MathF.Abs(slots[i].X));
            maxZ = MathF.Max(maxZ, MathF.Abs(slots[i].Z));
        }
        float pad = isLargeUnit ? 1.35f : 0.45f;
        return new SquadFootprint(MathF.Max(1.6f, maxX + pad), MathF.Max(1.6f, maxZ + pad));
    }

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

    /// <summary>Tight 1-2 rank garrison layout conforming to a narrow fire trench (depth within ±0.58m).</summary>
    public static SoldierSlot[] BuildTrenchLine(int modelCount, uint seed, int variantCount = 2, float trenchHalfWidth = 5.8f)
    {
        var slots = new SoldierSlot[Math.Max(0, modelCount)];
        if (modelCount <= 0) return slots;

        int rows = modelCount > 14 ? 2 : 1;
        int cols = (modelCount + rows - 1) / rows;
        float width = trenchHalfWidth * 2f;
        float dx = cols <= 1 ? 0f : width / (cols - 1);

        for (int i = 0; i < modelCount; i++)
        {
            int r = i / cols, c = i % cols;
            float x = cols <= 1 ? 0f : (-trenchHalfWidth + c * dx);
            float z = rows == 1 ? 0f : (r == 0 ? 0.36f : -0.36f);
            z += Signed(seed, i, 1) * 0.08f;
            x += Signed(seed, i, 0) * Math.Min(0.14f, dx * 0.12f);

            int variant = variantCount <= 1 ? 0 : (Hash01(seed, i, 7) < 0.35f ? 1 : 0);
            slots[i] = new SoldierSlot(
                x, z,
                Yaw: Signed(seed, i, 2) * (MaxYawJitter * 0.5f),
                LeanX: Signed(seed, i, 3) * MaxLean,
                LeanZ: Signed(seed, i, 4) * MaxLean,
                HeightScale: 0.95f + Hash01(seed, i, 5) * 0.09f,
                Variant: variant,
                IdlePhase: Hash01(seed, i, 6) * MathF.Tau,
                IdleRate: 0.8f + Hash01(seed, i, 8) * 0.45f);
        }
        return slots;
    }

    public const float ColumnFileSpacing = 0.85f;
    public const float ColumnRankSpacing = 1.0f;

    public static int ColumnFiles(int men) => men <= 6 ? 1 : men <= 12 ? 2 : 3;

    public static float ColumnHalfLength(int men)
    {
        int files = ColumnFiles(men);
        return (Math.Max(1, (men + files - 1) / files) - 1) * 0.5f * ColumnRankSpacing;
    }

    /// <summary>Narrow 1-3 file column for moving through barbed-wire breach gaps and trench crossings.</summary>
    public static SoldierSlot[] BuildColumn(int modelCount, uint seed, int variantCount = 2)
    {
        var slots = new SoldierSlot[Math.Max(0, modelCount)];
        if (modelCount <= 0) return slots;

        int cols = ColumnFiles(modelCount);
        int rows = (modelCount + cols - 1) / cols;

        for (int i = 0; i < modelCount; i++)
        {
            int r = i / cols, c = i % cols;
            int inRow = Math.Min(cols, modelCount - r * cols);
            float x = (c - (inRow - 1) * 0.5f) * ColumnFileSpacing + Signed(seed, i, 0) * 0.05f;
            float z = ((rows - 1) * 0.5f - r) * ColumnRankSpacing + Signed(seed, i, 1) * 0.07f;
            int variant = variantCount <= 1 ? 0 : (Hash01(seed, i, 7) < 0.35f ? 1 : 0);
            slots[i] = new SoldierSlot(
                x, z,
                Yaw: Signed(seed, i, 2) * (MaxYawJitter * 0.5f),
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
    /// Places garrisoned soldiers in world space strictly along the real zigzag trench centreline
    /// (within ±(FloorHalfWidth - 0.20m) so no man stands in a wall or on the parapet), facing the enemy.
    /// </summary>
    public static WorldSoldierSlot[] BuildTrenchSlotsOnLine(
        int modelCount, uint seed, TrenchSegment seg, TrenchLine? fireLine, int variantCount = 2)
    {
        var slots = new WorldSoldierSlot[Math.Max(0, modelCount)];
        if (modelCount <= 0) return slots;

        float usableHalf = MathF.Max(1.0f, seg.HalfWidth - 0.45f);
        float maxLat = TrenchLines.FloorHalfWidth - 0.20f; // 0.52m inside 0.72m floor half-width
        float faceYaw = fireLine is not null
            ? (fireLine.FrontDir >= 0f ? 0f : MathF.PI)
            : (seg.Side == Core.Alliance.Entente ? 0f : MathF.PI);

        int rows = (modelCount > 16 && !seg.IsHasty) ? 2 : 1;
        int cols = (modelCount + rows - 1) / rows;
        float xSpan = usableHalf * 2f;
        float dx = cols <= 1 ? 0f : xSpan / (cols - 1);

        for (int i = 0; i < modelCount; i++)
        {
            int r = i / cols, c = i % cols;
            float localX = cols <= 1 ? 0f : (-usableHalf + c * dx);
            localX += Signed(seed, i, 0) * MathF.Min(0.10f, dx * 0.10f);
            localX = Math.Clamp(localX, -usableHalf, usableHalf);
            float wx = seg.Center.X + localX;

            float baseZ = (fireLine is not null && !seg.IsHasty)
                ? fireLine.CenterZ(wx)
                : seg.Center.Z;

            float latOffset = rows == 1
                ? Signed(seed, i, 1) * (maxLat * 0.38f)
                : (r == 0 ? maxLat * 0.48f : -maxLat * 0.48f) + Signed(seed, i, 1) * 0.06f;
            latOffset = Math.Clamp(latOffset, -maxLat, maxLat);

            // If we have a real zigzag fire line, align facing bias toward the trench front direction.
            float frontDir = fireLine?.FrontDir ?? (seg.Side == Core.Alliance.Entente ? 1f : -1f);
            float wz = baseZ + latOffset * frontDir;
            int variant = variantCount <= 1 ? 0 : (Hash01(seed, i, 7) < 0.35f ? 1 : 0);

            slots[i] = new WorldSoldierSlot(
                wx, wz,
                Yaw: faceYaw + Signed(seed, i, 2) * (MaxYawJitter * 0.4f),
                HeightScale: 0.95f + Hash01(seed, i, 5) * 0.09f,
                Variant: variant,
                IdlePhase: Hash01(seed, i, 6) * MathF.Tau,
                IdleRate: 0.8f + Hash01(seed, i, 8) * 0.45f);
        }
        return slots;
    }

    /// <summary>Finds the fire line closest to a non-hasty garrison segment center.</summary>
    public static TrenchLine? FindFireLineFor(TrenchSegment seg, IReadOnlyList<TrenchLine>? fireLines)
    {
        if (seg.IsHasty || fireLines is null || fireLines.Count == 0) return null;
        TrenchLine? best = null;
        float bestDist = float.MaxValue;
        for (int i = 0; i < fireLines.Count; i++)
        {
            var line = fireLines[i];
            if (seg.Center.X < line.MinX - 2f || seg.Center.X > line.MaxX + 2f) continue;
            float d = MathF.Abs(seg.Center.Z - line.CenterZ(seg.Center.X));
            if (d < bestDist && d <= 3.5f)
            {
                bestDist = d;
                best = line;
            }
        }
        return best;
    }

    /// <summary>
    /// Idle / march offsets for one soldier at time t: (bob metres, roll, pitch, breath scale).
    /// Each soldier runs on its own phase and rate so a squad never breathes or sways in unison.
    /// </summary>
    public static (float Bob, float Roll, float Pitch, float Breath) Animate(in SoldierSlot s, float t, bool marching, float suppression01)
        => Animate(in s, t, t * 4.2f, marching ? 1f : 0f, suppression01);

    /// <summary>
    /// Speed-scaled walk cycle and idle blend: vertical stride bob, side-to-side sway, and forward
    /// lean scaled by ground speed, with per-soldier randomized phase offset and stride rate.
    /// </summary>
    public static (float Bob, float Roll, float Pitch, float Breath) Animate(
        in SoldierSlot s, float t, float walkPhase, float speedRatio, float suppression01)
    {
        float ph = s.IdlePhase + t * s.IdleRate;
        float breath = MathF.Sin(ph * 1.7f);
        float shift = MathF.Sin(ph * 0.45f) + 0.35f * MathF.Sin(ph * 1.13f + 1.3f); // slow weight shifts
        float crouch = suppression01 * 0.18f;
        float idleBob = -crouch * 0.12f;
        float idleRoll = shift * 0.018f;
        float idlePitch = crouch + 0.012f * breath;
        float idleBreath = 1f + 0.006f * breath - crouch * 0.25f;

        float moveBlend = TerrainField.SmoothStep(0.05f, 0.35f, speedRatio);
        if (moveBlend <= 0.001f)
            return (idleBob, idleRoll, idlePitch, idleBreath);

        float step = s.IdlePhase + walkPhase * s.IdleRate;
        float amp = Math.Clamp(speedRatio, 0.25f, 1.35f);
        float walkBob = MathF.Abs(MathF.Sin(step)) * 0.085f * amp;
        float walkRoll = MathF.Sin(step) * 0.065f * amp;
        float walkPitch = 0.11f * Math.Clamp(speedRatio, 0f, 1.35f) + suppression01 * 0.16f;

        return (
            idleBob + (walkBob - idleBob) * moveBlend,
            idleRoll + (walkRoll - idleRoll) * moveBlend,
            idlePitch + (walkPitch - idlePitch) * moveBlend,
            idleBreath + (1f - idleBreath) * moveBlend);
    }

    /// <summary>
    /// Extended micro-animation blend adding trench crouch, weapon aim/recoil kick,
    /// and directional hit-flinch stagger on top of the speed-scaled walk/idle cycle.
    /// </summary>
    public static (float Bob, float Roll, float Pitch, float Breath) Animate(
        in SoldierSlot s, float t, float walkPhase, float speedRatio, float suppression01,
        bool inTrench, float fireRecoil01, float hitFlinch01)
    {
        var (bob, roll, pitch, breath) = Animate(in s, t, walkPhase, speedRatio, suppression01);

        if (inTrench)
        {
            bob -= 0.14f;
            pitch += 0.14f;
            breath *= 0.92f;
        }
        if (fireRecoil01 > 0.001f)
        {
            float kick = MathF.Sin(fireRecoil01 * MathF.PI);
            pitch -= 0.18f * kick;
            bob += 0.018f * kick;
        }
        if (hitFlinch01 > 0.001f)
        {
            float flinch = MathF.Sin(hitFlinch01 * MathF.PI);
            float side = (s.IdlePhase > MathF.PI) ? 1f : -1f;
            roll += 0.18f * flinch * side;
            pitch -= 0.12f * flinch;
        }

        return (bob, roll, pitch, breath);
    }
}
