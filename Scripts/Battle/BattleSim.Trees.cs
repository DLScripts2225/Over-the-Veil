using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>Standing woods give light cover from rifles on every side. Each shell snaps the trees around its crater, so shelling a wood removes that cover.</summary>
public sealed partial class BattleSim
{
    public const float WoodsReach = 5f;
    public const int TreesForCover = 3;
    private const float BlastBeyondCrater = 1f;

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

    /// <summary>Share of rifle damage that still reaches a squad among trees. A trench is better cover, and the two do not add up.</summary>
    private float WoodsRifleMult(SquadState target) =>
        target.IsInWoods && target.CurrentCover is (CoverState.Open or CoverState.Crater) ? Rules.WoodsRifleDamageMult : 1f;

    private void FellTrees(float x, float z, float craterRadius)
    {
        float reach = craterRadius + BlastBeyondCrater;
        for (int i = 0; i < Trees.Count; i++)
        {
            var tree = Trees[i];
            var away = tree.Position - new Vec2(x, z);
            if (tree.IsFelled || away.Length > reach) continue;
            tree.IsFelled = true;
            tree.FallDirection = away.Length > 0.05f ? away.Normalized() : new Vec2(MathF.Cos(tree.Yaw), MathF.Sin(tree.Yaw));
            TreeFelled?.Invoke(tree);
        }
    }
}
