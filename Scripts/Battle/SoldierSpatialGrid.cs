namespace OverTheVeil.Battle;

/// <summary>
/// Spatial hash grid (1 m cells) for O(1) neighbor personal-space separation across all squads.
/// Pure C# — no Godot types.
/// </summary>
public sealed class SoldierSpatialGrid
{
    public const float CellSize = 1.0f;
    private readonly Dictionary<long, List<int>> _buckets = new();
    private readonly List<float> _posX = new();
    private readonly List<float> _posZ = new();
    private readonly List<float> _radius = new();
    private readonly List<int> _squadTag = new();
    private readonly List<int> _soldierIdx = new();

    public int Count => _posX.Count;

    public void Clear()
    {
        foreach (var list in _buckets.Values) list.Clear();
        _posX.Clear();
        _posZ.Clear();
        _radius.Clear();
        _squadTag.Clear();
        _soldierIdx.Clear();
    }

    private static long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

    public void Insert(int squadTag, int soldierIndex, float x, float z, float radius)
    {
        int id = _posX.Count;
        _posX.Add(x);
        _posZ.Add(z);
        _radius.Add(radius);
        _squadTag.Add(squadTag);
        _soldierIdx.Add(soldierIndex);

        long k = Key((int)MathF.Floor(x / CellSize), (int)MathF.Floor(z / CellSize));
        if (!_buckets.TryGetValue(k, out var list))
        {
            list = new List<int>(4);
            _buckets[k] = list;
        }
        list.Add(id);
    }

    /// <summary>
    /// Computes personal-space push vector away from neighboring alive soldiers. Men of the same squad
    /// count with <paramref name="ownSquadWeight"/>, so a man standing in his place is not nudged by his neighbours.
    /// </summary>
    public void ComputeSeparation(
        int selfSquadTag, int selfSoldierIdx, float x, float z, float selfRadius,
        out float pushX, out float pushZ, float ownSquadWeight = 1f)
    {
        pushX = 0f;
        pushZ = 0f;
        int cx = (int)MathF.Floor(x / CellSize);
        int cz = (int)MathF.Floor(z / CellSize);

        for (int oz = -1; oz <= 1; oz++)
        {
            for (int ox = -1; ox <= 1; ox++)
            {
                if (!_buckets.TryGetValue(Key(cx + ox, cz + oz), out var list)) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    int id = list[i];
                    bool own = _squadTag[id] == selfSquadTag;
                    if (own && (_soldierIdx[id] == selfSoldierIdx || ownSquadWeight <= 0f)) continue;
                    float minDist = selfRadius + _radius[id];
                    float dx = x - _posX[id];
                    float dz = z - _posZ[id];
                    float dSq = dx * dx + dz * dz;
                    if (dSq >= minDist * minDist) continue;
                    if (dSq < 1e-6f)
                    {
                        float sign = ((selfSoldierIdx + selfSquadTag) & 1) == 0 ? 1f : -1f;
                        pushX += sign * 0.45f * (own ? ownSquadWeight : 1f);
                        continue;
                    }
                    float d = MathF.Sqrt(dSq);
                    float w = (minDist - d) / minDist * (own ? ownSquadWeight : 1f);
                    pushX += (dx / d) * w;
                    pushZ += (dz / d) * w;
                }
            }
        }
    }
}
