using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>How individual soldiers use a pillbox: in and out by the back door, and close together inside. Pure C#, visual only.</summary>
public static class PillboxInterior
{
    private const float Wall = 0.45f, DoorHalf = 0.5f, Threshold = 0.75f;

    /// <summary>Places for a garrison: ranks behind the slit; those who do not fit wait in the lee of the back wall.</summary>
    public static WorldSoldierSlot[] Places(int men, uint seed, StructureDef box, int variants)
    {
        var slots = new WorldSoldierSlot[Math.Max(0, men)];
        const float spacing = 0.62f;
        float halfW = box.Width * 0.5f - Wall - 0.15f, halfD = box.Depth * 0.5f - Wall - 0.15f;
        int perRow = Math.Max(1, (int)(halfW * 2f / spacing) + 1), rows = Math.Max(1, (int)(halfD * 2f / spacing) + 1);
        for (int i = 0; i < slots.Length; i++)
        {
            int row = i / perRow, col = i % perRow;
            float u = perRow == 1 ? 0f : -halfW + halfW * 2f * col / (perRow - 1);
            float v = row < rows ? halfD - row * spacing : -box.Depth * 0.5f - 0.8f - (row - rows) * 0.8f;
            var at = box.ToWorld(u, v);
            slots[i] = new WorldSoldierSlot(at.X, at.Z, box.YawRad, 0.96f + 0.08f * FormationLayout.Hash01(seed, i, 3),
                (int)(FormationLayout.Hash01(seed, i, 5) * variants) % Math.Max(1, variants), FormationLayout.Hash01(seed, i, 7) * MathF.Tau, 0.8f + 0.4f * FormationLayout.Hash01(seed, i, 11));
        }
        return slots;
    }

    /// <summary>The next point on a way that leads into or out of a pillbox, or null if it does neither.</summary>
    public static (float X, float Z)? StepThrough(StructureDef box, float x, float z, float toX, float toZ, out Vec2 door)
    {
        door = box.ToWorld(0f, -box.Depth * 0.5f - Threshold);
        if (box.Kind != StructureKind.Pillbox) return null;
        bool inside = box.Contains(new Vec2(x, z)), wants = box.Contains(new Vec2(toX, toZ));
        if (!inside && !wants) return null;
        if (inside && wants) return (toX, toZ);
        var at = box.ToLocal(x, z);
        bool inLane = MathF.Abs(at.X) < DoorHalf * 0.7f && at.Z < 0f && at.Z > -box.Depth * 0.5f - Threshold - 0.3f;
        var next = wants
            ? inLane ? box.ToWorld(0f, -box.Depth * 0.5f + 0.6f) : door
            : inLane ? door : box.ToWorld(0f, -box.Depth * 0.5f + 0.6f);
        return (next.X, next.Z);
    }

    /// <summary>True for a man who may be where he is: inside the walls, or in the doorway.</summary>
    public static bool Admits(StructureDef box, float fromX, float fromZ, float x, float z)
    {
        if (box.Kind != StructureKind.Pillbox) return false;
        var at = box.ToLocal(x, z);
        if (MathF.Abs(at.X) < DoorHalf && at.Z < 0f) return true;
        return box.Contains(new Vec2(fromX, fromZ)) && box.Contains(new Vec2(x, z));
    }
}
