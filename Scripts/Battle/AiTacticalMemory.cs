namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

public sealed class AiTacticalMemory
{
    private readonly Dictionary<Alliance, float> _lastPrepFire = new();
    private readonly Dictionary<Alliance, int> _initialCounts = new();
    private readonly Dictionary<Alliance, AiSidePlanState> _plans = new();

    public AiSidePlanState GetPlan(Alliance side)
    {
        if (!_plans.TryGetValue(side, out var p))
            _plans[side] = p = new AiSidePlanState();
        return p;
    }

    public void RecordInitialCount(Alliance side, int count)
    {
        if (!_initialCounts.ContainsKey(side)) _initialCounts[side] = count;
    }

    public int GetInitialCount(Alliance side) => _initialCounts.GetValueOrDefault(side);

    public void MarkPrepFired(Alliance side, float time) => _lastPrepFire[side] = time;

    public bool HasRecentPrep(Alliance side, float now, float window = 24f) =>
        _lastPrepFire.TryGetValue(side, out float t) && (now - t) <= window;
}
