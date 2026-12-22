namespace OverTheVeil.Battle;

/// <summary>
/// Per-soldier recoil and hit-flinch timers so only the soldiers actually firing or taking hits react,
/// driven strictly by battle time (frozen while paused). Pure C# (no Godot types).
/// </summary>
public sealed class SoldierMotionFeedback
{
    private readonly float[] _recoil;
    private readonly float[] _flinch;
    private readonly float[] _recoilMax;
    private readonly float[] _flinchMax;
    private readonly float[] _stab;
    private readonly Random _rng;
    private int _fireCursor;
    private float _meleeTimer;

    public int Capacity => _recoil.Length;

    public SoldierMotionFeedback(string squadId, int modelCount)
    {
        int n = Math.Max(0, modelCount);
        _recoil = new float[n];
        _flinch = new float[n];
        _recoilMax = new float[n];
        _flinchMax = new float[n];
        _stab = new float[n];
        unchecked
        {
            _rng = new Random((int)FormationLayout.Seed(squadId));
        }
    }

    public void TriggerRecoil(int soldierIndex, float duration = 0.20f)
    {
        if (soldierIndex < 0 || soldierIndex >= _recoil.Length || duration <= 0f) return;
        _recoil[soldierIndex] = duration;
        _recoilMax[soldierIndex] = duration;
    }

    public void TriggerFlinch(int soldierIndex, float duration = 0.22f)
    {
        if (soldierIndex < 0 || soldierIndex >= _flinch.Length || duration <= 0f) return;
        _flinch[soldierIndex] = duration;
        _flinchMax[soldierIndex] = duration;
    }

    /// <summary>
    /// Selects up to <paramref name="requestedCount"/> distinct alive soldiers, preferring men not
    /// currently recoiling, and advances a jittered round-robin cursor so firing ripples across the squad.
    /// </summary>
    public int PickFiringIndices(int aliveCount, int requestedCount, Span<int> outIndices)
    {
        int live = Math.Min(aliveCount, _recoil.Length);
        int target = Math.Min(live, Math.Min(requestedCount, outIndices.Length));
        if (target <= 0) return 0;

        int picked = 0;
        // Pass 1: prefer soldiers whose recoil timer is nearly finished.
        for (int attempt = 0; attempt < live && picked < target; attempt++)
        {
            int idx = (_fireCursor + attempt) % live;
            if (_recoil[idx] > 0.01f) continue;
            outIndices[picked++] = idx;
        }

        // Pass 2: if everyone is still mid-recoil, fill the remaining slots without duplicates.
        for (int attempt = 0; attempt < live && picked < target; attempt++)
        {
            int idx = (_fireCursor + attempt) % live;
            bool duplicate = false;
            for (int k = 0; k < picked; k++)
            {
                if (outIndices[k] == idx) { duplicate = true; break; }
            }
            if (!duplicate) outIndices[picked++] = idx;
        }

        int advance = Math.Max(1, picked + _rng.Next(0, Math.Max(1, Math.Min(3, live))));
        _fireCursor = (_fireCursor + advance) % live;
        return picked;
    }

    /// <summary>
    /// Triggers hit flinch on a small subset of alive soldiers scaled to HP lost (1..3 men, never the
    /// entire squad unless aliveCount &lt;= 3).
    /// </summary>
    public void TriggerDamageFlinches(int aliveCount, float hpLostFraction, float duration = 0.22f)
    {
        int live = Math.Min(aliveCount, _flinch.Length);
        if (live <= 0 || hpLostFraction <= 0f) return;

        int count = Math.Clamp((int)MathF.Ceiling(hpLostFraction * live * 1.5f), 1, Math.Min(3, live));
        int start = _rng.Next(live);
        for (int i = 0; i < count; i++)
        {
            int idx = (start + (i * Math.Max(1, live / count))) % live;
            TriggerFlinch(idx, duration);
        }
    }

    /// <summary>Sends men in close combat into a full bayonet thrust, a few at a time; each finishes his before the next.</summary>
    public void UpdateStabs(float simDt, bool isMeleeFiring, float duration = 1.5f)
    {
        if (simDt <= 0f) return;
        for (int i = 0; i < _stab.Length; i++)
        {
            if (_stab[i] > 0f) _stab[i] = Math.Max(0f, _stab[i] - simDt / duration);
            else if (isMeleeFiring && _rng.NextDouble() < simDt * 1.1) _stab[i] = 1f;
        }
    }

    /// <summary>How far through his thrust a man is, 0..1; 0 when he is not thrusting.</summary>
    public float GetStab01(int i) => i < 0 || i >= _stab.Length || _stab[i] <= 0f ? 0f : 1f - _stab[i];

    /// <summary>Staggers melee swing/recoil pulses across 1-2 soldiers during close combat.</summary>
    public void UpdateMeleeCadence(float simDt, bool isMeleeFiring, int aliveCount)
    {
        if (!isMeleeFiring || simDt <= 0f || aliveCount <= 0) return;
        _meleeTimer -= simDt;
        if (_meleeTimer > 0f) return;

        _meleeTimer = 0.12f + (float)_rng.NextDouble() * 0.12f;
        Span<int> buf = stackalloc int[2];
        int req = aliveCount > 4 ? 2 : 1;
        int n = PickFiringIndices(aliveCount, req, buf);
        for (int i = 0; i < n; i++)
            TriggerRecoil(buf[i], 0.22f);
    }

    /// <summary>Advances all recoil/flinch timers by battle time; freezes when simDt &lt;= 0.</summary>
    public void Step(float simDt)
    {
        if (simDt <= 0f) return;
        for (int i = 0; i < _recoil.Length; i++)
        {
            if (_recoil[i] > 0f) _recoil[i] = Math.Max(0f, _recoil[i] - simDt);
            if (_flinch[i] > 0f) _flinch[i] = Math.Max(0f, _flinch[i] - simDt);
        }
    }

    public float GetRecoil01(int i)
    {
        if (i < 0 || i >= _recoil.Length || _recoil[i] <= 0f || _recoilMax[i] <= 0f) return 0f;
        return Math.Clamp(_recoil[i] / _recoilMax[i], 0f, 1f);
    }

    public float GetFlinch01(int i)
    {
        if (i < 0 || i >= _flinch.Length || _flinch[i] <= 0f || _flinchMax[i] <= 0f) return 0f;
        return Math.Clamp(_flinch[i] / _flinchMax[i], 0f, 1f);
    }
}
