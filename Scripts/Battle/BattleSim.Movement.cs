namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

// Squad movement: route following, steering, speed and turning.
public sealed partial class BattleSim
{
    private void UpdateMovement(float dt)
    {
        foreach (var s in Squads)
        {
            s.March.IsTravelling = false;
            s.IsEngaging = false;
            if (s.FireFlashTimer > 0f) s.FireFlashTimer = Math.Max(0f, s.FireFlashTimer - dt);
            if (!s.IsAlive)
            {
                SlotPlanner.Release(s.Id);
                s.CurrentSpeed = 0f;
                s.Velocity = default;
                continue;
            }

            if (s.BuriedTimer > 0f)
            {
                s.CurrentSpeed = 0f;
                s.Velocity = default;
                continue;
            }

            if (s.IsRouted)
            {
                SlotPlanner.Release(s.Id);
                Vec2 retreat = new(s.Position.X, s.Side == Alliance.Entente ? -FieldHalfDepth - 5f : FieldHalfDepth + 5f);
                if (s.March.RouteGoal is { } rear && rear.Z == retreat.Z) retreat = rear;
                FollowRoute(s, retreat, 1.25f, dt);
                continue;
            }

            if (s.Order == OrderKind.Attack && s.TargetSquadId is not null)
            {
                var target = GetSquad(s.TargetSquadId);
                if (target is null || !target.IsAlive)
                {
                    s.Order = OrderKind.Hold;
                    if (IsBridgingTrench(s))
                    {
                        // Nothing left to shoot at, but do not park across the trench: roll clear of it first.
                        s.Order = OrderKind.Move;
                        s.TargetPos = ClearOfTrenchAhead(s);
                    }
                    else Decelerate(s, dt);
                    continue;
                }
                float dist = s.Position.DistanceTo(target.Position);
                float desiredRange = s.Def.HasRanged ? s.Def.Range * EngageRangeShare : MeleeReach(target) - 0.6f;
                Vec2 toTarget = (target.Position - s.Position).Normalized();
                // Once in range, stay put until the target has clearly moved off.
                if (dist > desiredRange + (s.CurrentSpeed < 0.1f && s.March.RouteGoal is not null ? 0.5f : 0f))
                    FollowRoute(s, target.Position, 1f, dt);
                // A landship does not halt astride its own trench: it rolls straight off it first, firing on the move.
                else if (dist > MinCrossingRange && IsBridgingTrench(s))
                {
                    Vec2 clear = ClearOfTrenchAhead(s), off = clear - s.Position;
                    MoveToward(s, clear, EffectiveSpeed(s, off.Normalized()), dt, off.Length);
                }
                else
                {
                    Decelerate(s, dt);
                    TurnToward(s, toTarget, dt);
                }
            }
            else if (s.Order is OrderKind.Move or OrderKind.Garrison or OrderKind.Assault)
            {
                if (s.Order == OrderKind.Move && s.IsAttackMove && EngageOnTheWay(s, dt)) continue;
                float arriveRadius = s.Order == OrderKind.Garrison ? 0.75f : 0.35f;
                float toGoal = s.Position.DistanceTo(s.TargetPos);
                // A friend is standing on the spot: next to it will do.
                bool crowdedOut = s.March.StuckTime > 2f && toGoal < 4f && s.Order != OrderKind.Garrison && !s.IsDiggingHastyTrench;
                if (toGoal > arriveRadius && !crowdedOut)
                {
                    if (s.Order == OrderKind.Garrison) s.IsGarrisoned = false;
                    FollowRoute(s, s.TargetPos, 1f, dt);
                }
                else
                {
                    if (s.Order == OrderKind.Garrison)
                    {
                        s.IsGarrisoned = true;
                        s.Waypoints.Clear();
                        s.WaypointIndex = 0;
                    }
                    else if (s.Order is OrderKind.Move or OrderKind.Assault)
                    {
                        s.Order = OrderKind.Hold;
                        s.Waypoints.Clear();
                        s.WaypointIndex = 0;
                        if (s.Stance == UnitStance.Charge) s.Stance = UnitStance.Standard;
                    }
                    Decelerate(s, dt);
                }
            }
            else
            {
                Decelerate(s, dt);
            }
        }
    }

    private const float MinCrossingRange = 6f, HullHalfLength = 2.4f;

    /// <summary>True while a trench-crossing vehicle has one of its own side's fire trenches under any part of its hull.</summary>
    private static bool IsBridgingTrench(SquadState s) => s.Def.Has(UnitTrait.TrenchCrosser)
        && (s.Side == Alliance.Entente ? s.Position.Z < 0f : s.Position.Z > 0f) && HullOverTrench(s.Position, s.Facing);

    private static bool HullOverTrench(Vec2 at, Vec2 facing)
    {
        for (float z = -HullHalfLength; z <= HullHalfLength; z += 1.2f)
        {
            Vec2 p = at + facing * z;
            if (TerrainMovement.IsOverFireTrench(p.X, p.Z)) return true;
        }
        return false;
    }

    /// <summary>The first spot towards the enemy lines where the whole hull is off the trench.</summary>
    private Vec2 ClearOfTrenchAhead(SquadState s)
    {
        Vec2 front = new(0f, s.Side == Alliance.Entente ? 1f : -1f);
        for (float d = 1f; d <= 14f; d += 0.5f)
        {
            Vec2 p = ClampToField(s.Position + front * d);
            if (!HullOverTrench(p, front)) return p;
        }
        return s.Position;
    }

    /// <summary>Walks the squad along its route, planning a new one when the goal moves or it gets pushed off or stuck.</summary>
    private void FollowRoute(SquadState s, Vec2 goal, float speedScale, float dt, bool goalMoves = false)
    {
        goalMoves |= s.Order == OrderKind.Attack && !s.IsRouted;
        var march = s.March;
        march.IsTravelling = true;
        float moved = march.RouteGoal is { } planned ? planned.DistanceTo(goal) : float.MaxValue;
        bool mayReplan = march.SinceRoutePlanned > 1f;
        if (s.Waypoints.Count == 0 || moved > (goalMoves ? (mayReplan ? 3f : 12f) : 0.2f)
            || (mayReplan && (OffRoute(s) > 3.5f || march.StuckTime > 3f)))
            PlanRoute(s, goal);

        while (s.WaypointIndex < s.Waypoints.Count - 1 && HasPassed(s, s.WaypointIndex)) s.WaypointIndex++;
        Vec2 next = s.Waypoints[s.WaypointIndex];
        MoveToward(s, next, EffectiveSpeed(s, (next - s.Position).Normalized()) * speedScale, dt, SquadMarch.RouteLeft(s));
        march.StuckTime = s.CurrentSpeed < 0.25f && !s.IsPinned ? march.StuckTime + dt : 0f;
    }

    private static bool HasPassed(SquadState s, int index)
    {
        Vec2 point = s.Waypoints[index], off = s.Position - point;
        Vec2 into = point - (index > 0 ? s.Waypoints[index - 1] : s.March.RouteStart);
        return off.Length < 0.6f || (off.Length < 2.5f && off.X * into.X + off.Z * into.Z > 0f);
    }

    /// <summary>Distance from the squad to the stretch of route it should be on.</summary>
    private static float OffRoute(SquadState s)
    {
        if (s.WaypointIndex == 0) return 0f;
        Vec2 a = s.Waypoints[s.WaypointIndex - 1], b = s.Waypoints[s.WaypointIndex], ab = b - a, ap = s.Position - a;
        float t = ab.LengthSq < 1e-4f ? 0f : Math.Clamp((ap.X * ab.X + ap.Z * ab.Z) / ab.LengthSq, 0f, 1f);
        return (a + ab * t).DistanceTo(s.Position);
    }

    /// <summary>Keeps the squad's line or column up to date with its march.</summary>
    private static void UpdateFormation(SquadState s, float dt)
    {
        // Over the last steps the squad already turns to the front: the direction of a short step means little.
        bool travelling = s.March.IsTravelling && (s.Waypoints.Count == 0 || SquadMarch.RouteLeft(s) > 2.5f);
        s.March.Update(s, dt);
        if (s.March.InColumn && s.March.Blend < 1f) return; // the old line files straight off into column

        Vec2 front = s.HoldFacing ?? (s.Side == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f));
        Vec2 wanted = travelling ? s.Facing : front;
        float now = MathF.Atan2(s.FormationFacing.X, s.FormationFacing.Z);
        float delta = MathF.Atan2(wanted.X, wanted.Z) - now;
        delta = MathF.Atan2(MathF.Sin(delta), MathF.Cos(delta));
        // Wheel gently for small turns; for a sharp one the men simply take new places.
        bool atOnce = s.March.Blend >= 1f || (MathF.Abs(delta) > 1.3f && s.March.Blend <= 0f);
        float turn = atOnce ? delta : Math.Clamp(delta, -1.0f * dt, 1.0f * dt);
        s.FormationFacing = new Vec2(MathF.Sin(now + turn), MathF.Cos(now + turn));
    }

    public static float FootprintExtentAlong(SquadState sq, Vec2 dir)
    {
        var fwd = sq.Facing.LengthSq > 1e-4f ? sq.Facing.Normalized() : new Vec2(0f, 1f);
        var right = new Vec2(fwd.Z, -fwd.X);
        float dR = MathF.Abs(dir.X * right.X + dir.Z * right.Z);
        float dF = MathF.Abs(dir.X * fwd.X + dir.Z * fwd.Z);
        return dR * sq.FootprintHalfWidth + dF * sq.FootprintHalfDepth;
    }

    public static float RequiredPairSeparation(SquadState a, SquadState b, Vec2 unitDir, float gap = 0.5f)
        => FootprintExtentAlong(a, unitDir) + FootprintExtentAlong(b, unitDir) + gap;

    private Vec2 ComputeSteeringForce(SquadState s, Vec2 desiredDir, bool forIdle = false)
    {
        float sx = 0f, sz = 0f;
        if (!s.IsInTrench)
        {
            // 1. Keep clear of other squads; friends turn a marching squad aside but never stop it.
            Vec2 push = SquadSpacing.Push(s, Squads, desiredDir, forIdle);
            sx += push.X;
            sz += push.Z;

            // 2. Obstacle avoidance around pillboxes and buildings, but not the one being manned or stormed
            if (Layout?.Structures is { Length: > 0 } structures)
            {
                for (int p = 0; p < structures.Length; p++)
                {
                    var pb = structures[p];
                    float avoidR = MathF.Max(pb.Width, pb.Depth) * 0.58f + MathF.Min(s.FootprintHalfWidth, 2.0f) + 0.85f;
                    float dx = s.Position.X - pb.X;
                    float dz = s.Position.Z - pb.Z;
                    float dSq = dx * dx + dz * dz;
                    if (dSq >= avoidR * avoidR || dSq < 1e-5f || IsGoingInto(s, pb)) continue;
                    float d = MathF.Sqrt(dSq);
                    float strength = (avoidR - d) / avoidR;
                    Vec2 off = new(dx / d * strength * 2.2f, dz / d * strength * 2.2f);
                    float back = forIdle ? 0f : off.X * desiredDir.X + off.Z * desiredDir.Z;
                    if (back < 0f) off -= desiredDir * (back * 0.7f);
                    sx += off.X;
                    sz += off.Z;
                }
            }
        }
        return new Vec2(sx, sz);
    }

    private bool IsGoingInto(SquadState s, StructureDef box) => box.Kind == StructureKind.Pillbox
        && (s.HasGarrisonOrder ? box.Contains(s.TargetPos)
            : s.Order == OrderKind.Attack && s.TargetSquadId is { } id && GetSquad(id) is { } enemy && box.Contains(enemy.Position));

    /// <summary>How near hand-to-hand fighting starts: men in a pillbox are fought through its door and slits.</summary>
    private static float MeleeReach(SquadState target) =>
        target.CurrentCover is CoverState.Pillbox or CoverState.BreachedPillbox ? 4.4f : 2.8f;

    private float EffectiveSpeed(SquadState s, Vec2 moveDir)
    {
        float supMult = s.IsPinned ? 0.12f : (1f - 0.55f * (s.Suppression / 100f));
        bool heavyCrusher = s.Def.Has(UnitTrait.WireCrusher) || s.Def.Has(UnitTrait.ColossusTerror);
        bool inWireZone = !heavyCrusher && Layout.IsInWire(s.Position.X, s.Position.Z);
        float wireMult = !inWireZone ? 1f : (s.Def.Has(UnitTrait.TrenchRaiders) || s.Order == OrderKind.Assault ? 0.72f : 0.45f);
        float terrainMult = TerrainMovement.MovementSpeedMultiplier(
            s.Position.X, s.Position.Z, moveDir.X, moveDir.Z,
            s.Def.Has(UnitTrait.TrenchRaiders), heavyCrusher,
            s.Def.Has(UnitTrait.LightFoot), s.Def.Has(UnitTrait.TrenchCrosser));
        var fatigueTier = s.Side == Setup.AttackerAlliance ? Setup.AttackerFatigue : Setup.DefenderFatigue;
        float fatigueMult = fatigueTier switch
        {
            BattleFatigueTier.Winded => 0.90f,
            BattleFatigueTier.Exhausted => 0.80f,
            _ => 1f,
        };
        float stanceMult = s.Stance switch
        {
            UnitStance.DugIn => 0.5f,
            UnitStance.Charge => 1.25f,
            UnitStance.FallBack => 1.15f,
            _ => 1f,
        };
        float minFloor = s.IsPinned ? 0.15f : 0.4f;
        return Math.Max(minFloor, s.Def.Speed * supMult * wireMult * terrainMult * fatigueMult * stanceMult);
    }

    private void MoveToward(SquadState s, Vec2 dest, float targetMaxSpeed, float dt, float routeLeft)
    {
        Vec2 diff = dest - s.Position;
        float dist = diff.Length;
        if (dist < 1e-4f)
        {
            Decelerate(s, dt);
            return;
        }
        Vec2 dir = diff * (1f / dist);
        Vec2 steer = ComputeSteeringForce(s, dir, forIdle: false);
        float yieldFactor = SquadSpacing.Yield(s, Squads, dir);
        Vec2 combined = dir + steer;
        Vec2 steerDir = combined.Length > 1e-4f ? combined.Normalized() : dir;
        TurnToward(s, steerDir, dt);

        float dot = s.Facing.X * steerDir.X + s.Facing.Z * steerDir.Z;
        float turnFactor = Math.Clamp(0.35f + 0.65f * Math.Max(0f, dot), 0.35f, 1f);
        float arriveFactor = routeLeft < 1.35f ? Math.Clamp(routeLeft / 1.35f, 0.25f, 1f) : 1f;
        float desiredSpeed = targetMaxSpeed * turnFactor * arriveFactor * yieldFactor;
        Vec2 desiredVel = steerDir * desiredSpeed;

        float blend = 1f - MathF.Exp(-6.5f * dt);
        s.Velocity = new Vec2(
            s.Velocity.X + (desiredVel.X - s.Velocity.X) * blend,
            s.Velocity.Z + (desiredVel.Z - s.Velocity.Z) * blend);
        s.CurrentSpeed = s.Velocity.Length;
        if (s.CurrentSpeed < 0.03f && yieldFactor <= 0.05f)
        {
            s.Velocity = default;
            s.CurrentSpeed = 0f;
            return;
        }

        float maxStep = routeLeft + 0.15f;
        float stepLen = s.CurrentSpeed * dt;
        Vec2 moveVec = stepLen > maxStep && s.CurrentSpeed > 1e-4f
            ? s.Velocity * (maxStep / s.CurrentSpeed)
            : s.Velocity * dt;
        s.Position = ClampToField(s.Position + moveVec);
    }

    private void Decelerate(SquadState s, float dt)
    {
        Vec2 steer = ComputeSteeringForce(s, s.Facing, forIdle: true);
        float steerMag = steer.Length;
        Vec2 desiredVel = steerMag > 0.06f ? steer * MathF.Min(steerMag * 0.9f, 1.1f) * (1f / MathF.Max(steerMag, 1e-4f)) : default;
        float blend = 1f - MathF.Exp(-8.0f * dt);
        s.Velocity = new Vec2(
            s.Velocity.X + (desiredVel.X - s.Velocity.X) * blend,
            s.Velocity.Z + (desiredVel.Z - s.Velocity.Z) * blend);
        float spd = s.Velocity.Length;
        if (spd < 0.04f && steerMag <= 0.06f)
        {
            s.Velocity = default;
            s.CurrentSpeed = 0f;
            return;
        }
        s.CurrentSpeed = spd;
        if (steerMag > 0.06f && !s.IsInTrench)
            s.Position = ClampToField(s.Position + s.Velocity * dt);
    }

    private static void TurnToward(SquadState s, Vec2 targetDir, float dt)
    {
        float cur = MathF.Atan2(s.Facing.X, s.Facing.Z);
        float tgt = MathF.Atan2(targetDir.X, targetDir.Z);
        float delta = MathF.Atan2(MathF.Sin(tgt - cur), MathF.Cos(tgt - cur));
        bool slowTurn = s.Def.Has(UnitTrait.Armored) || s.Def.Has(UnitTrait.Artillery) || s.Def.Has(UnitTrait.ColossusTerror);
        float maxStep = (slowTurn ? 2.2f : 4.5f) * dt;
        delta = Math.Clamp(delta, -maxStep, maxStep);
        float next = cur + delta;
        s.Facing = new Vec2(MathF.Sin(next), MathF.Cos(next));
    }
}
