namespace OverTheVeil.Battle;

/// <summary>Individual soldier state used for fluid, non-teleporting visual motion and shader limb animation.</summary>
public struct IndividualSoldier
{
    public float WorldX;
    public float WorldZ;
    public float VisualY;
    public float VelX;
    public float VelZ;
    public float Heading;
    public float TurnVel;         // rad/s, so turns ease in and out
    public float Speed;
    public float StridePhase;
    public float PaceScale;       // 0.92..1.08
    public float ReactionDelay;   // 0..0.28s
    public float MoveOrderTimer;  // counts up while moving so line ripples into motion
    public int AssignedSlot;      // -1 if dead
    public bool Alive;
    public float StepLength;      // metres per step, drives the leg swing
    public float CrouchWeight;
    public float DownWeight;      // 0 standing, 1 kneeling, 2 lying prone
    public float AimWeight;
    public bool HasInitializedY;
    public bool FacesTravel;      // facing his walking direction rather than his place's direction
    public bool Asleep;           // settled in his place until something moves him
    public float StillTimer;
    public float PrevX, PrevZ, PrevY, PrevHeading, PrevStridePhase, PrevStepLength; // last step, for interpolation
}

public enum GroundPosture { Standing, Mixed, AllProne }

/// <summary>
/// Pure C# per-soldier locomotion engine. Each soldier walks independently toward his assigned slot
/// with bounded speed, acceleration, turn rate, personal-space separation, non-rear-rank casualties,
/// and stride phase strictly tied to distance covered. Step it at a fixed rate. Visual only.
/// </summary>
public sealed class SoldierLocomotion
{
    public const float MaxAccel = 14.0f;
    public const float MaxTurnRate = 4.2f;      // rad/s: about 8 degrees a frame at 30 fps
    public const float MaxTurnAccel = 28f;      // rad/s², a turn reaches full rate in ~0.15 s
    public const float MaxClimbRate = 2.8f;
    public const float CloseRanksDelay = 0.8f;
    private const float ApproachRate = 3.0f;     // 1/s: a man closes the last metre without rushing or creeping
    private const float SettleDistance = 0.06f;
    private const float WakeSpeed = 0.30f;
    private const float RampSpeed = 3.2f;        // slow enough to turn on a trench floor without running up the far side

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
    private readonly float[] _prevTargetX;
    private readonly float[] _prevTargetZ;
    private bool _hasPrevTargets;
    private float _closeRanksTimer;

    /// <summary>When set, men who have stopped face this way (toward the enemy) instead of their place's direction.</summary>
    public float? FaceYaw { get; set; }
    /// <summary>How the squad has gone to ground: not at all, front men prone and the rest kneeling, or everyone prone.</summary>
    public GroundPosture Posture { get; set; }
    /// <summary>How far down the man in each place goes (1 kneeling, 2 lying) when the place decides it, as in a shell hole.</summary>
    public float[]? PlaceDown { get; set; }
    private const float GetDownRate = 1.6f, GetUpRate = 3.2f; // postures per second

    /// <summary>Men walk around trench walls and pillboxes instead of through them.</summary>
    public bool AvoidWalls { get; init; }

    /// <summary>Set while the squad is on the march: shows a man who has dropped behind the way it went.</summary>
    public SquadMarch? Trail { get; set; }
    /// <summary>In column men squeeze up instead of pushing each other out of the gap.</summary>
    public bool PackedTight { get; set; }

    /// <summary>Number of places in use since the ranks last closed.</summary>
    public int PlacesInUse { get; private set; }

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
        _prevTargetX = new float[Capacity];
        _prevTargetZ = new float[Capacity];
        _aliveCount = Capacity;
        PlacesInUse = Capacity;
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
                PrevX = wx,
                PrevZ = wz,
                PrevHeading = startYaw + initialSlots[i].Yaw,
            };
            Soldiers[i].PrevStridePhase = Soldiers[i].StridePhase;
        }
    }

    public int AliveCount => _aliveCount;

    /// <summary>Where soldier <paramref name="i"/> is currently meant to stand.</summary>
    public (float X, float Z) PlaceOf(int i)
    {
        int slot = Math.Clamp(Soldiers[i].AssignedSlot, 0, Capacity - 1);
        return (_targetX[slot], _targetZ[slot]);
    }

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
            if (_closeRanksTimer <= 0f) _closeRanksTimer = CloseRanksDelay;
            return true;
        }
        else
        {
            int toRevive = target - _aliveCount;
            for (int i = 0; i < Capacity && toRevive > 0; i++)
            {
                if (Soldiers[i].Alive) continue;
                Soldiers[i].Alive = true;
                Soldiers[i].AssignedSlot = Capacity; // given a free place when the ranks close
                Soldiers[i].Asleep = false;
                _aliveCount++;
                toRevive--;
                outRevived?.Add(i);
            }
            CloseRanks();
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

    /// <summary>Moves one place. Men keep their places; call <see cref="ReassignSlots"/> when the whole shape changes.</summary>
    public void SetPlace(int slot, float x, float z, float yaw)
    {
        _targetX[slot] = x;
        _targetZ[slot] = z;
        _targetYaw[slot] = yaw;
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

        for (int pass = 0; pass < 8 && UncrossPlaces(aliveIndices, n); pass++) { }
    }

    /// <summary>
    /// Fills places left by the fallen. Men already in a wanted place keep it; the rest step up from the rear
    /// as a chain of short moves rather than one man crossing the whole formation.
    /// </summary>
    public void CloseRanks()
    {
        int wanted = Math.Min(_aliveCount, Capacity);
        PlacesInUse = wanted;
        var taken = new bool[wanted];
        var alive = new List<int>(wanted);
        var loose = new List<int>();
        for (int i = 0; i < Capacity; i++)
        {
            if (!Soldiers[i].Alive) continue;
            alive.Add(i);
            int slot = Soldiers[i].AssignedSlot;
            if (slot >= 0 && slot < wanted && !taken[slot]) taken[slot] = true;
            else loose.Add(i);
        }
        if (loose.Count == 0) return;
        foreach (int man in loose)
        {
            int best = -1;
            for (int slot = 0; slot < wanted; slot++)
                if (!taken[slot] && (best < 0 || DistSq(man, slot) < DistSq(man, best))) best = slot;
            taken[best] = true;
            Soldiers[man].AssignedSlot = best;
        }
        for (int pass = 0; pass < 4 && UncrossPlaces(alive, alive.Count); pass++) { }
    }

    /// <summary>Swaps pairs of places whenever that shortens the walk. Returns true if anything changed.</summary>
    private bool UncrossPlaces(List<int> men, int count)
    {
        bool changed = false;
        for (int a = 0; a < count; a++)
        {
            int ia = men[a];
            int sa = Soldiers[ia].AssignedSlot;
            for (int b = a + 1; b < count; b++)
            {
                int ib = men[b];
                int sb = Soldiers[ib].AssignedSlot;
                if (DistSq(ia, sb) + DistSq(ib, sa) + 0.02f >= DistSq(ia, sa) + DistSq(ib, sb)) continue;
                Soldiers[ia].AssignedSlot = sb;
                Soldiers[ib].AssignedSlot = sa;
                sa = sb;
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>Puts every living man straight into his place (battle start only).</summary>
    public void SnapToPlaces(Func<float, float, float> sampleHeight)
    {
        for (int i = 0; i < Capacity; i++)
        {
            ref var m = ref Soldiers[i];
            if (!m.Alive) continue;
            int slot = Math.Clamp(m.AssignedSlot, 0, Capacity - 1);
            m.WorldX = m.PrevX = _targetX[slot];
            m.WorldZ = m.PrevZ = _targetZ[slot];
            m.Heading = m.PrevHeading = _targetYaw[slot];
            m.TurnVel = 0f;
            m.VisualY = m.PrevY = sampleHeight(m.WorldX, m.WorldZ);
            m.HasInitializedY = true;
        }
    }

    private float DistSq(int soldierIdx, int slotIdx)
    {
        float dx = _targetX[slotIdx] - Soldiers[soldierIdx].WorldX;
        float dz = _targetZ[slotIdx] - Soldiers[soldierIdx].WorldZ;
        return dx * dx + dz * dz;
    }

    /// <summary>
    /// Advances all living soldiers by one fixed step. A man matches the speed of his moving place, eases into it
    /// without a minimum speed, then stands still until his place moves or someone crowds him.
    /// </summary>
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
                ref var m = ref Soldiers[i];
                if (!m.Alive || m.HasInitializedY) continue;
                m.VisualY = m.PrevY = sampleHeight(m.WorldX, m.WorldZ);
                m.HasInitializedY = true;
            }
            return;
        }

        // Men who have gone to ground stay where they are; the gaps are filled once the squad is on its feet again.
        if (_closeRanksTimer > 0f && Posture == GroundPosture.Standing && (_closeRanksTimer -= dt) <= 0f) CloseRanks();
        if (squadMoving && !_wasSquadMoving)
            for (int i = 0; i < Capacity; i++) Soldiers[i].MoveOrderTimer = 0f;
        _wasSquadMoving = squadMoving;

        for (int i = 0; i < Capacity; i++)
        {
            ref var sol = ref Soldiers[i];
            if (!sol.Alive) continue;
            sol.PrevX = sol.WorldX;
            sol.PrevZ = sol.WorldZ;
            sol.PrevY = sol.VisualY;
            sol.PrevHeading = sol.Heading;
            sol.PrevStridePhase = sol.StridePhase;
            sol.PrevStepLength = sol.StepLength;

            int slot = Math.Clamp(sol.AssignedSlot, 0, Capacity - 1);
            float maxSpeed = MathF.Max(0.4f, baseMaxSpeed * sol.PaceScale);
            Walk(ref sol, i, slot, dt, maxSpeed, squadMoving, grid);
            Turn(ref sol, i, slot, dt);

            if (!sol.Asleep || !sol.HasInitializedY)
            {
                float groundY = sampleHeight(sol.WorldX, sol.WorldZ);
                if (!sol.HasInitializedY)
                {
                    sol.VisualY = sol.PrevY = groundY;
                    sol.HasInitializedY = true;
                }
                // Smooth trench climb instead of instant height snapping.
                sol.VisualY += Math.Clamp(groundY - sol.VisualY, -MaxClimbRate * dt, MaxClimbRate * dt);
            }

            float blend = 1f - MathF.Exp(-8.0f * dt);
            sol.CrouchWeight += ((isCrouched ? 1f : 0f) - sol.CrouchWeight) * blend;
            float down = sol.Speed > 0.35f ? 0f : Posture switch
            {
                GroundPosture.AllProne => 2f,
                GroundPosture.Mixed when PlaceDown is { } low && slot < low.Length => low[slot],
                GroundPosture.Mixed => slot < Capacity / 2 ? 2f : 1f, // the front ranks lie down so the men behind can fire over them
                _ => 0f,
            };
            sol.DownWeight += Math.Clamp(down - sol.DownWeight, -GetUpRate * dt, GetDownRate * sol.PaceScale * dt);
            sol.AimWeight += ((isAiming && sol.Speed < 1.2f ? 1f : 0f) - sol.AimWeight) * blend;
        }

        Array.Copy(_targetX, _prevTargetX, Capacity);
        Array.Copy(_targetZ, _prevTargetZ, Capacity);
        _hasPrevTargets = true;
    }

    private void Walk(ref IndividualSoldier sol, int i, int slot, float dt, float maxSpeed, bool squadMoving, SoldierSpatialGrid? grid)
    {
        float dx = _targetX[slot] - sol.WorldX, dz = _targetZ[slot] - sol.WorldZ;
        float dist = MathF.Sqrt(dx * dx + dz * dz);

        bool goingRound = false;
        if (AvoidWalls && dist > 0.05f)
        {
            var behind = dist > (PackedTight ? 1.5f : 5f) ? Trail?.CatchUpPoint(sol.WorldX, sol.WorldZ) : null;
            if (behind is { } b && !SoldierGround.InTheOpen(sol.WorldX, sol.WorldZ, b.X, b.Z)) behind = null;
            float toX = behind?.X ?? _targetX[slot], toZ = behind?.Z ?? _targetZ[slot];
            var (viaX, viaZ) = SoldierGround.StepToward(sol.WorldX, sol.WorldZ, toX, toZ, Trail?.CrossingXs);
            goingRound = behind is not null || viaX != toX || viaZ != toZ;
            if (goingRound)
            {
                dx = viaX - sol.WorldX;
                dz = viaZ - sol.WorldZ;
                if (viaX != toX || viaZ != toZ) maxSpeed = MathF.Min(maxSpeed, MathF.Max(RampSpeed, 3f * MathF.Sqrt(dx * dx + dz * dz)));
            }
        }

        // Speed of the place itself, ignored when the place jumped (new formation or new spot).
        float placeVx = 0f, placeVz = 0f;
        if (_hasPrevTargets && !goingRound)
        {
            placeVx = (_targetX[slot] - _prevTargetX[slot]) / dt;
            placeVz = (_targetZ[slot] - _prevTargetZ[slot]) / dt;
            if (placeVx * placeVx + placeVz * placeVz > maxSpeed * maxSpeed) placeVx = placeVz = 0f;
        }
        bool placeStill = placeVx * placeVx + placeVz * placeVz < 0.0025f;

        float pushX = 0f, pushZ = 0f;
        // Men in their places ignore their own neighbours; men on the move keep clear of everyone.
        grid?.ComputeSeparation(SquadTag, i, sol.WorldX, sol.WorldZ, PersonalRadius, out pushX, out pushZ,
            Math.Clamp((dist - 0.15f) / 0.35f, 0f, PackedTight ? 0.3f : 1f));

        float desVx = pushX * 2.0f, desVz = pushZ * 2.0f;
        if (squadMoving && sol.MoveOrderTimer < sol.ReactionDelay) sol.MoveOrderTimer += dt;
        if (!squadMoving || sol.MoveOrderTimer >= sol.ReactionDelay || dist >= 4f)
        {
            float reach = goingRound ? MathF.Sqrt(dx * dx + dz * dz) : dist;
            float pull = reach > 1e-4f ? MathF.Min(maxSpeed, ApproachRate * dist) / reach : 0f;
            desVx += placeVx + dx * pull;
            desVz += placeVz + dz * pull;
        }

        float desired = MathF.Sqrt(desVx * desVx + desVz * desVz);
        if (sol.Asleep)
        {
            if (placeStill && desired < WakeSpeed) return;
            sol.Asleep = false;
            sol.StillTimer = 0f;
        }
        if (desired > maxSpeed)
        {
            desVx *= maxSpeed / desired;
            desVz *= maxSpeed / desired;
        }

        float dvx = desVx - sol.VelX, dvz = desVz - sol.VelZ;
        float dv = MathF.Sqrt(dvx * dvx + dvz * dvz);
        float scale = dv > MaxAccel * dt ? MaxAccel * dt / dv : 1f;
        sol.VelX += dvx * scale;
        sol.VelZ += dvz * scale;
        sol.Speed = MathF.Sqrt(sol.VelX * sol.VelX + sol.VelZ * sol.VelZ);
        if (sol.Speed > maxSpeed)
        {
            sol.VelX *= maxSpeed / sol.Speed;
            sol.VelZ *= maxSpeed / sol.Speed;
            sol.Speed = maxSpeed;
        }

        sol.StillTimer = placeStill && sol.Speed < 0.08f ? sol.StillTimer + dt : 0f;
        bool arrived = placeStill && dist < SettleDistance && sol.Speed < 0.25f && desired < WakeSpeed;
        if (arrived || sol.StillTimer > 0.4f)
        {
            sol.VelX = sol.VelZ = sol.Speed = 0f;
            sol.Asleep = true;
        }
        if (sol.Speed <= 0f) return;
        sol.WorldX += sol.VelX * dt;
        sol.WorldZ += sol.VelZ * dt;
        if (!AvoidWalls || !SoldierGround.KeepOut(sol.PrevX, sol.PrevZ, ref sol.WorldX, ref sol.WorldZ)) return;
        // Pressed against a wall: walk at the speed he really makes along it.
        sol.VelX = (sol.WorldX - sol.PrevX) / dt;
        sol.VelZ = (sol.WorldZ - sol.PrevZ) / dt;
        sol.Speed = MathF.Min(maxSpeed, MathF.Sqrt(sol.VelX * sol.VelX + sol.VelZ * sol.VelZ));
    }

    private void Turn(ref IndividualSoldier sol, int i, int slot, float dt)
    {
        // Two thresholds, so a man hovering around one speed does not swing back and forth.
        if (sol.Speed > 0.7f) sol.FacesTravel = true;
        else if (sol.Speed < 0.35f) sol.FacesTravel = false;

        float wanted = sol.FacesTravel
            ? MathF.Atan2(sol.VelX, sol.VelZ)
            : FaceYaw is { } face ? face + (FormationLayout.Hash01(_seed, i, 37) - 0.5f) * 0.3f : _targetYaw[slot];
        float delta = AngleDelta(wanted, sol.Heading);
        // Turn rate eases towards what the remaining angle calls for, so a man winds up and settles into a turn.
        float wantVel = Math.Clamp(delta * 7f, -MaxTurnRate, MaxTurnRate);
        float maxDv = MaxTurnAccel * dt;
        sol.TurnVel += Math.Clamp(wantVel - sol.TurnVel, -maxDv, maxDv);
        float step = sol.TurnVel * dt;
        if (MathF.Abs(delta) < 0.01f || (step != 0f && MathF.Sign(step) == MathF.Sign(delta) && MathF.Abs(step) >= MathF.Abs(delta)))
        {
            sol.Heading += delta;
            sol.TurnVel = 0f;
        }
        else sol.Heading += step;

        float stepTarget = SoldierGait.StepLengthAt(sol.Speed);
        sol.StepLength += (stepTarget - sol.StepLength) * (1f - MathF.Exp(-12f * dt));
        if (sol.Speed <= 0f && sol.StepLength < 0.01f) sol.StepLength = 0f;
        sol.StridePhase += SoldierGait.PhaseAdvance(sol.Speed * dt, sol.StepLength);
    }

    private static float AngleDelta(float target, float current) =>
        MathF.Atan2(MathF.Sin(target - current), MathF.Cos(target - current));
}
