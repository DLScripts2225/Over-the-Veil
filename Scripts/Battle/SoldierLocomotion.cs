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

    /// <summary>Computes personal-space push vector away from neighboring alive soldiers (same or other squads).</summary>
    public void ComputeSeparation(
        int selfSquadTag, int selfSoldierIdx, float x, float z, float selfRadius,
        out float pushX, out float pushZ)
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
                    if (_squadTag[id] == selfSquadTag && _soldierIdx[id] == selfSoldierIdx) continue;
                    float minDist = selfRadius + _radius[id];
                    float dx = x - _posX[id];
                    float dz = z - _posZ[id];
                    float dSq = dx * dx + dz * dz;
                    if (dSq >= minDist * minDist) continue;
                    if (dSq < 1e-6f)
                    {
                        float sign = ((selfSoldierIdx + selfSquadTag) & 1) == 0 ? 1f : -1f;
                        pushX += sign * 0.45f;
                        continue;
                    }
                    float d = MathF.Sqrt(dSq);
                    float w = (minDist - d) / minDist;
                    pushX += (dx / d) * w;
                    pushZ += (dz / d) * w;
                }
            }
        }
    }
}

/// <summary>Individual soldier state used for fluid, non-teleporting visual motion and shader limb animation.</summary>
public struct IndividualSoldier
{
    public float WorldX;
    public float WorldZ;
    public float VisualY;
    public float VelX;
    public float VelZ;
    public float Heading;
    public float Speed;
    public float StridePhase;
    public float PaceScale;       // 0.92..1.08
    public float ReactionDelay;   // 0..0.28s
    public float MoveOrderTimer;  // counts up while moving so line ripples into motion
    public int AssignedSlot;      // -1 if dead
    public bool Alive;
    public float WalkWeight;
    public float RunWeight;
    public float CrouchWeight;
    public float AimWeight;
    public bool HasInitializedY;
}

/// <summary>
/// Pure C# per-soldier locomotion engine. Each soldier walks independently toward his assigned slot
/// with bounded speed, acceleration, turn rate, personal-space separation, non-rear-rank casualties,
/// and stride phase strictly proportional to distance covered. Visual only.
/// </summary>
public sealed class SoldierLocomotion
{
    public const float MaxAccel = 14.0f;
    public const float MaxTurnRate = 7.5f;
    public const float MaxClimbRate = 2.8f;
    public const float StrideRadiansPerMeter = MathF.PI / 0.65f;

    public int Capacity { get; }
    public int SquadTag { get; }
    public IndividualSoldier[] Soldiers { get; }
    public FormationMode CurrentMode { get; private set; } = FormationMode.OpenLine;
    public float PersonalRadius { get; }

    private readonly uint _seed;
    private readonly float[] _targetX;
    private readonly float[] _targetZ;
    private readonly float[] _targetYaw;
    private float _lastAssignYaw;
    private int _aliveCount;
    private int _casualtySeedCounter;
    private bool _wasSquadMoving;

    public SoldierLocomotion(string squadId, int modelCount, float startX, float startZ, float startYaw, SoldierSlot[] initialSlots, float personalRadius = 0.34f)
    {
        Capacity = Math.Max(0, modelCount);
        _seed = FormationLayout.Seed(squadId);
        SquadTag = unchecked((int)_seed);
        PersonalRadius = personalRadius;
        Soldiers = new IndividualSoldier[Capacity];
        _targetX = new float[Capacity];
        _targetZ = new float[Capacity];
        _targetYaw = new float[Capacity];
        _aliveCount = Capacity;
        _lastAssignYaw = startYaw;

        float sin = MathF.Sin(startYaw), cos = MathF.Cos(startYaw);
        for (int i = 0; i < Capacity; i++)
        {
            float sx = initialSlots[i].X, sz = initialSlots[i].Z;
            float wx = startX + cos * sx + sin * sz;
            float wz = startZ - sin * sx + cos * sz;
            _targetX[i] = wx;
            _targetZ[i] = wz;
            _targetYaw[i] = startYaw + initialSlots[i].Yaw;
            Soldiers[i] = new IndividualSoldier
            {
                WorldX = wx,
                WorldZ = wz,
                Heading = startYaw + initialSlots[i].Yaw,
                PaceScale = 0.92f + FormationLayout.Hash01(_seed, i, 19) * 0.16f,
                ReactionDelay = FormationLayout.Hash01(_seed, i, 23) * 0.28f,
                StridePhase = FormationLayout.Hash01(_seed, i, 29) * MathF.Tau,
                AssignedSlot = i,
                Alive = true,
            };
        }
    }

    public int AliveCount => _aliveCount;

    /// <summary>Registers all living soldiers into the shared spatial grid.</summary>
    public void RegisterInGrid(SoldierSpatialGrid grid)
    {
        for (int i = 0; i < Capacity; i++)
        {
            if (Soldiers[i].Alive)
                grid.Insert(SquadTag, i, Soldiers[i].WorldX, Soldiers[i].WorldZ, PersonalRadius);
        }
    }

    /// <summary>
    /// Syncs living count with <paramref name="desiredAlive"/>. Casualties are chosen deterministically
    /// with front-rank exposure bias (not always the rear rank). Appends newly fallen indices to <paramref name="outDied"/>.
    /// </summary>
    public bool SyncAliveCount(int desiredAlive, float squadFacingX, float squadFacingZ, List<int>? outDied = null, List<int>? outRevived = null)
    {
        int target = Math.Clamp(desiredAlive, 0, Capacity);
        if (target == _aliveCount) return false;

        if (target < _aliveCount)
        {
            int toKill = _aliveCount - target;
            for (int k = 0; k < toKill; k++)
            {
                int victim = PickExposedCasualty(squadFacingX, squadFacingZ);
                if (victim < 0) break;
                Soldiers[victim].Alive = false;
                Soldiers[victim].AssignedSlot = -1;
                Soldiers[victim].VelX = 0f;
                Soldiers[victim].VelZ = 0f;
                Soldiers[victim].Speed = 0f;
                _aliveCount--;
                outDied?.Add(victim);
            }
            return true;
        }
        else
        {
            int toRevive = target - _aliveCount;
            for (int i = 0; i < Capacity && toRevive > 0; i++)
            {
                if (Soldiers[i].Alive) continue;
                Soldiers[i].Alive = true;
                Soldiers[i].AssignedSlot = i;
                _aliveCount++;
                toRevive--;
                outRevived?.Add(i);
            }
            return true;
        }
    }

    private int PickExposedCasualty(float fwdX, float fwdZ)
    {
        int bestIdx = -1;
        float bestScore = float.NegativeInfinity;
        _casualtySeedCounter++;
        for (int i = 0; i < Capacity; i++)
        {
            if (!Soldiers[i].Alive) continue;
            // Bias toward front/exposed soldiers plus deterministic jitter so losses spread across ranks.
            float exposure = Soldiers[i].WorldX * fwdX + Soldiers[i].WorldZ * fwdZ;
            float jitter = (FormationLayout.Hash01(_seed, i * 17 + _casualtySeedCounter, 31) - 0.5f) * 3.8f;
            float score = exposure + jitter;
            if (score > bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }
        return bestIdx;
    }

    /// <summary>Updates target slots from local formation slots (OpenLine or NarrowColumn) and reassigns minimally when needed.</summary>
    public void UpdateLocalTargets(
        FormationMode mode,
        float squadX, float squadZ, float squadYaw,
        SoldierSlot[] slots,
        bool forceReassign = false)
    {
        float sin = MathF.Sin(squadYaw), cos = MathF.Cos(squadYaw);
        int count = Math.Min(Capacity, slots.Length);
        for (int i = 0; i < count; i++)
        {
            float sx = slots[i].X, sz = slots[i].Z;
            _targetX[i] = squadX + cos * sx + sin * sz;
            _targetZ[i] = squadZ - sin * sx + cos * sz;
            _targetYaw[i] = squadYaw + slots[i].Yaw;
        }

        float yawDelta = MathF.Abs(AngleDelta(squadYaw, _lastAssignYaw));
        bool modeChanged = mode != CurrentMode;
        if (forceReassign || modeChanged || yawDelta > 0.61f) // ~35 deg
        {
            CurrentMode = mode;
            _lastAssignYaw = squadYaw;
            ReassignSlots(Math.Min(_aliveCount, count));
        }
    }

    /// <summary>Updates target slots from world-space zigzag trench floor coordinates.</summary>
    public void UpdateWorldTargets(WorldSoldierSlot[] slots, bool forceReassign = false)
    {
        int count = Math.Min(Capacity, slots.Length);
        for (int i = 0; i < count; i++)
        {
            _targetX[i] = slots[i].X;
            _targetZ[i] = slots[i].Z;
            _targetYaw[i] = slots[i].Yaw;
        }
        if (forceReassign || CurrentMode != FormationMode.TrenchGarrison)
        {
            CurrentMode = FormationMode.TrenchGarrison;
            ReassignSlots(Math.Min(_aliveCount, count));
        }
    }

    /// <summary>Greedy minimum-distance + 2-opt swap pass so soldiers never cross paths unnecessarily.</summary>
    public void ReassignSlots(int slotCount)
    {
        var aliveIndices = new List<int>(_aliveCount);
        for (int i = 0; i < Capacity; i++)
            if (Soldiers[i].Alive) aliveIndices.Add(i);

        int n = Math.Min(aliveIndices.Count, slotCount);
        var usedSlot = new bool[slotCount];
        for (int a = 0; a < n; a++)
        {
            int si = aliveIndices[a];
            int bestSlot = 0;
            float bestDistSq = float.MaxValue;
            for (int sl = 0; sl < slotCount; sl++)
            {
                if (usedSlot[sl]) continue;
                float dx = _targetX[sl] - Soldiers[si].WorldX;
                float dz = _targetZ[sl] - Soldiers[si].WorldZ;
                float dSq = dx * dx + dz * dz;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestSlot = sl;
                }
            }
            usedSlot[bestSlot] = true;
            Soldiers[si].AssignedSlot = bestSlot;
        }

        // Single 2-opt pass to eliminate crossing assignments.
        for (int a = 0; a < n; a++)
        {
            int ia = aliveIndices[a];
            int sa = Soldiers[ia].AssignedSlot;
            for (int b = a + 1; b < n; b++)
            {
                int ib = aliveIndices[b];
                int sb = Soldiers[ib].AssignedSlot;
                float curCost = DistSq(ia, sa) + DistSq(ib, sb);
                float swapCost = DistSq(ia, sb) + DistSq(ib, sa);
                if (swapCost + 0.02f < curCost)
                {
                    Soldiers[ia].AssignedSlot = sb;
                    Soldiers[ib].AssignedSlot = sa;
                    sa = sb;
                }
            }
        }
    }

    private float DistSq(int soldierIdx, int slotIdx)
    {
        float dx = _targetX[slotIdx] - Soldiers[soldierIdx].WorldX;
        float dz = _targetZ[slotIdx] - Soldiers[soldierIdx].WorldZ;
        return dx * dx + dz * dz;
    }

    /// <summary>Steps all living soldiers forward by <paramref name="dt"/>, strictly clamping speed and updating stride phase.</summary>
    public void Step(
        float dt,
        float baseMaxSpeed,
        bool squadMoving,
        bool isCrouched,
        bool isAiming,
        SoldierSpatialGrid? grid,
        Func<float, float, float> sampleHeight)
    {
        if (dt <= 0f)
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (!Soldiers[i].Alive) continue;
                if (!Soldiers[i].HasInitializedY)
                {
                    Soldiers[i].VisualY = sampleHeight(Soldiers[i].WorldX, Soldiers[i].WorldZ);
                    Soldiers[i].HasInitializedY = true;
                }
            }
            return;
        }

        if (squadMoving && !_wasSquadMoving)
        {
            for (int i = 0; i < Capacity; i++)
                Soldiers[i].MoveOrderTimer = 0f;
        }
        _wasSquadMoving = squadMoving;

        float weightBlend = 1f - MathF.Exp(-8.0f * dt);
        float maxClimbStep = MaxClimbRate * dt;

        for (int i = 0; i < Capacity; i++)
        {
            ref var sol = ref Soldiers[i];
            if (!sol.Alive) continue;

            int sl = sol.AssignedSlot;
            if (sl < 0 || sl >= Capacity) sl = Math.Clamp(i, 0, Math.Max(0, Capacity - 1));

            float tx = _targetX[sl];
            float tz = _targetZ[sl];
            float tyaw = _targetYaw[sl];

            float dx = tx - sol.WorldX;
            float dz = tz - sol.WorldZ;
            float dist = MathF.Sqrt(dx * dx + dz * dz);

            float maxSpeed = MathF.Max(0.4f, baseMaxSpeed * sol.PaceScale);
            if (dist > 0.08f && sol.MoveOrderTimer < sol.ReactionDelay && squadMoving)
                sol.MoveOrderTimer += dt;
            bool waitingReaction = squadMoving && sol.MoveOrderTimer < sol.ReactionDelay && dist < 4.0f;

            float desVx = 0f, desVz = 0f;
            if (!waitingReaction && dist > 0.04f)
            {
                float arriveScale = dist < 0.75f ? Math.Clamp(dist / 0.75f, 0.25f, 1f) : 1f;
                float spd = maxSpeed * arriveScale;
                desVx = (dx / dist) * spd;
                desVz = (dz / dist) * spd;
            }

            // Personal-space separation via spatial grid (scaled softly so settled trench men stay on the floor).
            if (grid is not null)
            {
                grid.ComputeSeparation(SquadTag, i, sol.WorldX, sol.WorldZ, PersonalRadius, out float px, out float pz);
                float sepScale = CurrentMode == FormationMode.TrenchGarrison ? 0.55f : 2.6f;
                desVx += px * sepScale;
                desVz += pz * sepScale;
            }

            // Clamp desired velocity magnitude to maxSpeed.
            float desMag = MathF.Sqrt(desVx * desVx + desVz * desVz);
            if (desMag > maxSpeed)
            {
                desVx *= maxSpeed / desMag;
                desVz *= maxSpeed / desMag;
            }

            // Limit acceleration.
            float dvx = desVx - sol.VelX;
            float dvz = desVz - sol.VelZ;
            float dvMag = MathF.Sqrt(dvx * dvx + dvz * dvz);
            float maxDv = MaxAccel * dt;
            if (dvMag > maxDv)
            {
                sol.VelX += dvx * (maxDv / dvMag);
                sol.VelZ += dvz * (maxDv / dvMag);
            }
            else
            {
                sol.VelX = desVx;
                sol.VelZ = desVz;
            }

            // Strict per-tick displacement clamp so no soldier ever exceeds maxSpeed even on formation swaps or deaths.
            float stepX = sol.VelX * dt;
            float stepZ = sol.VelZ * dt;
            float stepLen = MathF.Sqrt(stepX * stepX + stepZ * stepZ);
            float maxStep = maxSpeed * dt;
            if (stepLen > maxStep && stepLen > 1e-6f)
            {
                float s = maxStep / stepLen;
                stepX *= s;
                stepZ *= s;
                sol.VelX = stepX / dt;
                sol.VelZ = stepZ / dt;
                stepLen = maxStep;
            }

            if (stepLen < 0.0005f && dist < 0.045f)
            {
                sol.VelX = 0f;
                sol.VelZ = 0f;
                sol.Speed = 0f;
                stepLen = 0f;
            }
            else
            {
                sol.WorldX += stepX;
                sol.WorldZ += stepZ;
                sol.Speed = stepLen / dt;
                // Stride phase strictly tracks real ground distance moved so feet do not slide.
                sol.StridePhase += stepLen * StrideRadiansPerMeter;
            }

            // Smooth limited turn rate: face travel direction while moving, else target formation yaw.
            float targetHeading = sol.Speed > 0.25f ? MathF.Atan2(sol.VelX, sol.VelZ) : tyaw;
            float hDelta = AngleDelta(targetHeading, sol.Heading);
            float maxTurn = MaxTurnRate * dt;
            sol.Heading += Math.Clamp(hDelta, -maxTurn, maxTurn);

            // Smooth trench climb instead of instant height snapping.
            float groundY = sampleHeight(sol.WorldX, sol.WorldZ);
            if (!sol.HasInitializedY)
            {
                sol.VisualY = groundY;
                sol.HasInitializedY = true;
            }
            else
            {
                float dy = groundY - sol.VisualY;
                sol.VisualY += Math.Clamp(dy, -maxClimbStep, maxClimbStep);
            }

            // Smooth animation blend weights.
            float walkTarget = Math.Clamp(sol.Speed / 2.6f, 0f, 1.35f);
            float runTarget = sol.Speed > 3.2f ? Math.Clamp((sol.Speed - 3.0f) / 2.0f, 0f, 1f) : 0f;
            float crouchTarget = isCrouched ? 1f : 0f;
            float aimTarget = (isAiming && sol.Speed < 1.2f) ? 1f : 0f;

            sol.WalkWeight += (walkTarget - sol.WalkWeight) * weightBlend;
            sol.RunWeight += (runTarget - sol.RunWeight) * weightBlend;
            sol.CrouchWeight += (crouchTarget - sol.CrouchWeight) * weightBlend;
            sol.AimWeight += (aimTarget - sol.AimWeight) * weightBlend;
        }
    }

    private static float AngleDelta(float target, float current) =>
        MathF.Atan2(MathF.Sin(target - current), MathF.Cos(target - current));
}
