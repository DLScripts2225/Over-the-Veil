using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>Standing woods give light cover from rifles on every side. Each shell snaps the trees around its crater, so shelling a wood removes that cover.</summary>
public sealed partial class BattleSim
{
    public const float WoodsReach = 5f;
    public const int TreesForCover = 3;
    private const float BlastBeyondCrater = 1f;
    private const float JuggernautReach = 2.6f;

    public IReadOnlyList<BattleTree> Trees { get; private set; } = Array.Empty<BattleTree>();
    public event Action<BattleTree>? TreeFelled;

    /// <summary>True among enough trees that still stand.</summary>
    public bool IsInWoods(Vec2 at)
    {
        int standing = 0;
        for (int i = 0; i < Trees.Count; i++)
        {
            var tree = Trees[i];
            if (tree.IsFelled) continue;
            float dx = tree.Position.X - at.X, dz = tree.Position.Z - at.Z;
            if (dx * dx + dz * dz <= WoodsReach * WoodsReach && ++standing >= TreesForCover) return true;
        }
        return false;
    }

    /// <summary>The closest spot among standing trees, or null when there is none within reach.</summary>
    public Vec2? NearestWoods(Vec2 from, float within)
    {
        if (IsInWoods(from)) return from;
        Vec2? best = null;
        float nearest = within;
        for (int i = 0; i < Trees.Count; i++)
        {
            var tree = Trees[i];
            float d = tree.IsFelled ? float.MaxValue : tree.Position.DistanceTo(from);
            if (d >= nearest || !IsInWoods(tree.Position) || Layout.IsInWire(tree.Position.X, tree.Position.Z)) continue;
            (best, nearest) = (tree.Position, d);
        }
        return best;
    }

    /// <summary>Share of rifle damage that still reaches a squad among trees. A trench is better cover, and the two do not add up.</summary>
    private float WoodsRifleMult(SquadState target) =>
        (target.IsInWoods || target.IsByWalls) && target.CurrentCover is (CoverState.Open or CoverState.Crater) ? Rules.WoodsRifleDamageMult : 1f;

    private void FellTrees(float x, float z, float craterRadius)
    {
        float reach = craterRadius + BlastBeyondCrater;
        for (int i = 0; i < Trees.Count; i++)
        {
            var tree = Trees[i];
            var away = tree.Position - new Vec2(x, z);
            if (tree.IsFelled || away.Length > reach) continue;
            Fell(tree, away.Length > 0.05f ? away.Normalized() : new Vec2(MathF.Cos(tree.Yaw), MathF.Sin(tree.Yaw)));
        }
    }

    private void Fell(BattleTree tree, Vec2 direction)
    {
        tree.IsFelled = true;
        tree.FallDirection = direction;
        TreeFelled?.Invoke(tree);
    }

    /// <summary>The landship and the Golem: one huge body that flattens what it walks over.</summary>
    public static bool IsJuggernaut(UnitDefinition def) => def.ModelCount == 1 && def.Has(UnitTrait.WireCrusher);

    /// <summary>Juggernauts push over every tree they run into, in the direction they are going.</summary>
    private void PushOverTrees()
    {
        for (int s = 0; s < Squads.Count; s++)
        {
            var sq = Squads[s];
            if (!sq.IsAlive || !IsJuggernaut(sq.Def) || sq.CurrentSpeed < 0.2f) continue;
            for (int i = 0; i < Trees.Count; i++)
            {
                var tree = Trees[i];
                if (!tree.IsFelled && tree.Position.DistanceTo(sq.Position) < JuggernautReach) Fell(tree, sq.Facing);
            }
        }
    }
}
