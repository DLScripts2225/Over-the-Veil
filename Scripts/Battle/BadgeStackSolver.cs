namespace OverTheVeil.Battle;

/// <summary>
/// Input anchor for one visible unit badge in screen pixels before overlap resolution.
/// </summary>
public readonly record struct BadgeInput(
    string Id,
    float AnchorX,
    float AnchorY,
    float Width,
    float Height,
    float Dist,
    bool Selected);

/// <summary>
/// Stabilized screen-space placement for one unit badge after LOD hysteresis, overlap separation,
/// and vertical offset easing.
/// </summary>
public readonly record struct BadgePlacement(string Id, float X, float Y, int Lod);

/// <summary>
/// Pure C# screen-space badge stack solver with persistent rank memory, reorder hysteresis,
/// LOD hysteresis, and exponential offset easing so crowded badges never swap or flicker.
/// </summary>
public sealed class BadgeStackSolver
{
    public const float ReorderThresholdPx = 10f;
    public const float VerticalGapPx = 3f;
    public const float EaseSpeed = 12f;

    private readonly Dictionary<string, float> _smoothedOffsetY = new();
    private readonly Dictionary<string, int> _lodState = new();
    private readonly Dictionary<string, int> _lastStableRank = new();
    private readonly Dictionary<string, float> _lastAnchorY = new();
    private readonly HashSet<string> _seen = new();
    private readonly List<string> _pruneBuf = new();

    private struct WorkItem
    {
        public BadgeInput Input;
        public int Lod;
        public float OffsetY;
    }

    private readonly List<WorkItem> _work = new();

    public void Solve(IReadOnlyList<BadgeInput> inputs, float dt, List<BadgePlacement> output)
    {
        output.Clear();
        _work.Clear();
        _seen.Clear();

        for (int i = 0; i < inputs.Count; i++)
        {
            var inp = inputs[i];
            int lod = ResolveLod(inp.Id, inp.Dist);
            _seen.Add(inp.Id);
            _work.Add(new WorkItem { Input = inp, Lod = lod, OffsetY = 0f });
        }

        // Stable top-to-bottom sort that respects prior rank when anchor Y values are close.
        _work.Sort(CompareStable);

        // Multi-pass overlap separation that strictly preserves the sorted top-to-bottom order.
        for (int pass = 0; pass < 3; pass++)
        {
            for (int i = 0; i < _work.Count; i++)
            {
                for (int j = i + 1; j < _work.Count; j++)
                {
                    var upper = _work[i];
                    var lower = _work[j];

                    float uLeft = upper.Input.AnchorX - upper.Input.Width * 0.5f;
                    float uRight = uLeft + upper.Input.Width;
                    float lLeft = lower.Input.AnchorX - lower.Input.Width * 0.5f;
                    float lRight = lLeft + lower.Input.Width;
                    if (uRight <= lLeft || lRight <= uLeft) continue;

                    float uTop = upper.Input.AnchorY - upper.Input.Height + upper.OffsetY;
                    float uBot = uTop + upper.Input.Height;
                    float lTop = lower.Input.AnchorY - lower.Input.Height + lower.OffsetY;
                    float lBot = lTop + lower.Input.Height;

                    float overlapY = uBot + VerticalGapPx - lTop;
                    if (overlapY <= 0f) continue;

                    float shift = overlapY * 0.5f;
                    upper.OffsetY -= shift;
                    lower.OffsetY += shift;
                    _work[i] = upper;
                    _work[j] = lower;
                }
            }
        }

        float easeAlpha = dt <= 0f ? 0f : 1f - MathF.Exp(-dt * EaseSpeed);

        for (int i = 0; i < _work.Count; i++)
        {
            var item = _work[i];
            string id = item.Input.Id;
            _lastStableRank[id] = i;
            _lastAnchorY[id] = item.Input.AnchorY;

            float smoothed;
            if (!_smoothedOffsetY.TryGetValue(id, out float prev))
                smoothed = item.OffsetY;
            else
                smoothed = prev + (item.OffsetY - prev) * easeAlpha;

            _smoothedOffsetY[id] = smoothed;
            float x = item.Input.AnchorX - item.Input.Width * 0.5f;
            float y = item.Input.AnchorY - item.Input.Height + smoothed;
            output.Add(new BadgePlacement(id, x, y, item.Lod));
        }

        Prune(_smoothedOffsetY);
        Prune(_lodState);
        Prune(_lastStableRank);
        Prune(_lastAnchorY);
    }

    private int CompareStable(WorkItem a, WorkItem b)
    {
        bool hasA = _lastStableRank.TryGetValue(a.Input.Id, out int rankA);
        bool hasB = _lastStableRank.TryGetValue(b.Input.Id, out int rankB);
        float dy = a.Input.AnchorY - b.Input.AnchorY;

        if (hasA && hasB && MathF.Abs(dy) < ReorderThresholdPx && rankA != rankB)
            return rankA.CompareTo(rankB);

        if (MathF.Abs(dy) > 1e-4f)
            return dy < 0f ? -1 : 1;

        return string.CompareOrdinal(a.Input.Id, b.Input.Id);
    }

    public int ResolveLod(string id, float dist)
    {
        if (!_lodState.TryGetValue(id, out int prev))
        {
            int init = dist < 34f ? 0 : (dist <= 76f ? 1 : 2);
            _lodState[id] = init;
            return init;
        }

        int next = prev switch
        {
            0 => dist > 36f ? (dist > 78f ? 2 : 1) : 0,
            1 => dist < 32f ? 0 : (dist > 78f ? 2 : 1),
            _ => dist < 74f ? (dist < 32f ? 0 : 1) : 2,
        };
        _lodState[id] = next;
        return next;
    }

    private void Prune<T>(Dictionary<string, T> dict)
    {
        if (dict.Count == _seen.Count) return;
        _pruneBuf.Clear();
        foreach (var k in dict.Keys)
            if (!_seen.Contains(k)) _pruneBuf.Add(k);
        for (int i = 0; i < _pruneBuf.Count; i++)
            dict.Remove(_pruneBuf[i]);
    }
}
