using OverTheVeil.Core;

namespace OverTheVeil.Battle;

public enum StructureStage { Intact, Cracked, Breached, Collapsed }

/// <summary>A pillbox, building or garden wall and what the shells have left of it.</summary>
public sealed class BattleStructure
{
    public required StructureDef Def { get; init; }
    public Vec2 Position => Def.Center;
    /// <summary>1 = sound, 0 = a heap of rubble.</summary>
    public float Integrity { get; internal set; } = 1f;
    public StructureStage Stage => Integrity <= 0f ? StructureStage.Collapsed
        : Integrity < 0.45f ? StructureStage.Breached
        : Integrity < 0.75f ? StructureStage.Cracked : StructureStage.Intact;
    public bool IsCollapsed => Stage == StructureStage.Collapsed;
}

/// <summary>
/// Pillboxes that a squad can hold, and buildings that give light cover. Shells crack, breach and finally flatten them; a
/// flattened one leaves the layout, so routes, formations and soldiers go over the rubble, which then shelters men like a crater.
/// </summary>
public sealed partial class BattleSim
{
    private const float WallShelter = 2.5f, RubbleReach = 0.8f;
    /// <summary>How long the few survivors of a collapsed pillbox need to dig themselves out.</summary>
    public const float DigOutSeconds = 5f;

    public IReadOnlyList<BattleStructure> Structures { get; private set; } = Array.Empty<BattleStructure>();
    /// <summary>Raised when a structure reaches a worse stage.</summary>
    public event Action<BattleStructure>? StructureBroken;

    private void BuildStructures()
    {
        var all = Layout.Structures.Select(d => new BattleStructure { Def = d }).ToArray();
        Structures = all;
        int n = 0;
        foreach (var s in all)
        {
            if (s.Def.Kind != StructureKind.Pillbox) continue;
            // The slit faces the enemy, so the way it points says whose it is.
            var side = MathF.Cos(s.Def.YawRad) > 0f ? Alliance.Entente : Alliance.CentralPowers;
            Trenches.Add(new TrenchSegment($"tr_pillbox_{n++}", side, s.Position, s.Def.Width * 0.5f) { Pillbox = s });
        }
    }

    public BattleStructure? PillboxOf(SquadState s) =>
        s.IsInTrench ? Trenches.Find(t => t.Id == s.GarrisonTrenchId)?.Pillbox : null;

    public bool IsByWalls(Vec2 at)
    {
        for (int i = 0; i < Structures.Count; i++)
            if (!Structures[i].IsCollapsed && Structures[i].Def.DistanceTo(at) <= WallShelter) return true;
        return false;
    }

    private bool IsInRubble(Vec2 at)
    {
        for (int i = 0; i < Structures.Count; i++)
        {
            var s = Structures[i];
            if (s.IsCollapsed && s.Def.Kind != StructureKind.Wall && s.Def.DistanceTo(at) <= RubbleReach) return true;
        }
        return false;
    }

    private void ShellStructures(float x, float z, float craterRadius, bool heavy)
    {
        var at = new Vec2(x, z);
        for (int i = 0; i < Structures.Count; i++)
        {
            var s = Structures[i];
            if (!s.IsCollapsed && s.Def.DistanceTo(at) <= craterRadius * 0.35f) DamageStructure(s, ShellDamage(s.Def.Kind, heavy));
        }
    }

    private float ShellDamage(StructureKind kind, bool heavy) => kind switch
    {
        StructureKind.Pillbox => heavy ? Rules.HeavyShellPillboxDamage : Rules.LightShellPillboxDamage,
        StructureKind.Wall => 0.34f,
        _ => heavy ? 0.34f : 0.17f,
    };

    public void DamageStructure(BattleStructure s, float amount)
    {
        var before = s.Stage;
        if (before == StructureStage.Collapsed) return;
        s.Integrity = MathF.Max(0f, s.Integrity - amount);
        if (s.Integrity < 1e-3f) s.Integrity = 0f;
        if (s.Stage == before) return;

        var segment = Trenches.Find(t => t.Pillbox == s);
        if (segment?.OccupantSquadId is { } id && GetSquad(id) is { IsInTrench: true } men) HurtGarrison(men, s);
        if (s.IsCollapsed)
        {
            Layout.RemoveStructure(s.Def);
            if (segment is not null) DestroyTrench(segment.Id);
            ReplanAround(s.Position);
        }
        StructureBroken?.Invoke(s);
    }

    private void HurtGarrison(SquadState men, BattleStructure pillbox)
    {
        var stage = pillbox.Stage;
        float share = stage switch { StructureStage.Breached => 0.12f, StructureStage.Collapsed => 0.70f, _ => 0f };
        if (share <= 0f) return;
        OnModelsLost(men, men.ApplyDamage(men.TotalHp * share));
        if (men.HexSurgeTimer <= 0f) men.Suppression = Math.Min(100f, men.Suppression + share * 100f);
        if (stage != StructureStage.Collapsed || !men.IsAlive) return;
        // Whoever is left crawls out at the back, stunned. The losses may have routed them, so they no longer count as garrison.
        var box = pillbox.Def;
        men.BuriedTimer = DigOutSeconds;
        men.Position = men.PrevPosition = box.ToWorld(0f, -box.Depth * 0.5f - 0.7f);
        men.FireFlashTimer = 0f;
        men.HaltedSeconds = 60f; // they stay on their bellies
    }
}
