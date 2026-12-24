namespace OverTheVeil.Battle;

using OverTheVeil.Core;

public enum AiSquadRole
{
    HoldTrench,
    PlugGap,
    CounterAttack,
    Withdraw,
    Assault,
    Support,
    Reserve,
    TakeCover,
    Artillery,
    Flank,
}

/// <summary>Lasting tactical assignment bound to a specific squad ID so other squads never shift its sector.</summary>
public sealed class AiSquadAssignment
{
    public string SquadId { get; }
    public AiSquadRole Role { get; set; }
    public AiSquadRole ResumeRole { get; set; }
    public string? SectorId { get; set; }
    public string? ResumeSectorId { get; set; }
    public Vec2 ReservedSpot { get; set; }
    public Vec2 CraterPos { get; set; }
    public bool HasCraterTarget { get; set; }
    public float AssignedAt { get; set; }
    public float MinHoldUntil { get; set; }
    public float NextThinkAt { get; set; }
    public float CounterAttackEndAt { get; set; }
    public bool UrgentPending { get; set; }
    /// <summary>The garrison this squad has gone round to (AiFlanking).</summary>
    public string? FlankTargetId { get; set; }

    public AiSquadAssignment(string squadId) => SquadId = squadId;
}

/// <summary>Per-side tactical state owned by <see cref="AiTacticalMemory"/> (no static globals).</summary>
public sealed class AiSidePlanState
{
    public bool WaveLaunched { get; set; }
    public float NextRoleSwapAt { get; set; } = 18f;
    public readonly Dictionary<string, Alliance?> LastSectorOwners = new();
    public readonly HashSet<string> KnownDestroyedTrenches = new();
    public readonly Dictionary<string, AiSquadAssignment> Assignments = new();
    public bool HasAnyUrgent { get; set; }
    public string? ActivePlugGapSquadId { get; set; }
    /// <summary>Salvos already spent on cutting wire.</summary>
    public int WireSalvos { get; set; }
    public int PillboxSalvos { get; set; }
    public string? ActiveCounterSectorId { get; set; }
    public readonly HashSet<string> ActiveCounterSquadIds = new();
}

/// <summary>
/// Pure C# stateful tactical AI director:
/// - Staggered ~0.5s decision cadence per squad with urgent event interrupts.
/// - Lasting squad assignments (no modulo-index drift when a squad is suppressed or digging).
/// - Hysteresis for crater cover (enter >= 42 suppression, leave <= 18 or <= 25 under smoke).
/// - Coordinated Assault / Support / Reserve attacker waves capped at &lt;= 3 squads per sector.
/// - Disciplined defender garrisons, single gap-plugger, bounded counter-attacks, and comm-trench withdrawal.
/// Zero hidden bonuses: issues only standard <see cref="BattleSim"/> orders.
/// </summary>
public static class AiSquadDirector
{
    public const float DecisionInterval = 0.5f;
    public const float DefaultMinHoldSeconds = 10.5f;
    public const int MaxAssaultPerSector = 3;
    public const float EnterCoverSuppression = 42f;
    public const float LeaveCoverSuppression = 18f;
    public const float LeaveCoverSmokeSuppression = 25f;

    public static void UpdateSide(BattleSim sim, Alliance aiSide)
    {
        var plan = sim.AiMemory.GetPlan(aiSide);
        float now = sim.ElapsedTime;
        bool isDefender = aiSide == sim.Setup.DefenderAlliance;

        bool urgentEvent = plan.HasAnyUrgent || DetectUrgentEvents(sim, aiSide, plan);
        EnsureAssignmentsSeeded(sim, aiSide, plan, isDefender, now);

        if (isDefender)
            StepDefender(sim, aiSide, plan, now, urgentEvent);
        else
            StepAttacker(sim, aiSide, plan, now, urgentEvent);

        plan.HasAnyUrgent = false;
    }

    private static bool DetectUrgentEvents(BattleSim sim, Alliance aiSide, AiSidePlanState plan)
    {
        bool urgent = false;
        for (int i = 0; i < sim.Objectives.Count; i++)
        {
            var o = sim.Objectives[i];
            if (plan.LastSectorOwners.TryGetValue(o.Id, out var prev))
            {
                if (prev != o.Controller)
                {
                    urgent = true;
                    plan.LastSectorOwners[o.Id] = o.Controller;
                }
            }
            else
            {
                plan.LastSectorOwners[o.Id] = o.Controller;
            }
        }
        for (int i = 0; i < sim.Trenches.Count; i++)
        {
            var tr = sim.Trenches[i];
            if (tr.Side == aiSide && tr.IsDestroyed && plan.KnownDestroyedTrenches.Add(tr.Id))
                urgent = true;
        }
        return urgent;
    }

    private static bool ShouldThinkNow(SquadState s, AiSquadAssignment a, float now, bool globalUrgent)
    {
        if (a.NextThinkAt <= 0f) return true;
        if (globalUrgent || a.UrgentPending) return true;

        float hpRatio = s.TotalHp / MathF.Max(1f, s.Def.TotalHp);
        if (!s.Def.IsUnbreakable && (hpRatio < 0.28f || s.Morale < 24f) && a.Role != AiSquadRole.Withdraw)
            return true;
        if (a.Role != AiSquadRole.TakeCover && !s.HasGarrisonOrder && s.CurrentCover == CoverState.Open
            && !s.IsDiggingHastyTrench && s.Suppression >= EnterCoverSuppression)
            return true;
        if (s.Order == OrderKind.Hold && a.Role is AiSquadRole.Assault or AiSquadRole.CounterAttack or AiSquadRole.PlugGap)
            return now >= a.NextThinkAt;
        return now >= a.NextThinkAt;
    }

    private static void ScheduleNextThink(SquadState s, AiSquadAssignment a, float now)
    {
        float stagger = (Math.Abs(s.SpecIndex) % 5) * 0.10f;
        // Keep cadence roughly 0.5s with fixed per-squad stagger.
        float next = now + DecisionInterval;
        if (now <= 0.001f) next = DecisionInterval + stagger;
        a.NextThinkAt = next;
        a.UrgentPending = false;
    }

    private static void EnsureAssignmentsSeeded(BattleSim sim, Alliance aiSide, AiSidePlanState plan, bool isDefender, float now)
    {
        // Prune dead/routed squads from active counters.
        plan.ActiveCounterSquadIds.RemoveWhere(id =>
        {
            var sq = sim.GetSquad(id);
            return sq is null || !sq.IsCombatEffective;
        });
        if (plan.ActivePlugGapSquadId is not null)
        {
            var pg = sim.GetSquad(plan.ActivePlugGapSquadId);
            if (pg is null || !pg.IsCombatEffective) plan.ActivePlugGapSquadId = null;
        }

        // Seed any new/reinforcement squads deterministically.
        for (int i = 0; i < sim.Squads.Count; i++)
        {
            var s = sim.Squads[i];
            if (s.Side != aiSide || !s.IsCombatEffective) continue;
            if (plan.Assignments.ContainsKey(s.Id)) continue;

            var a = new AiSquadAssignment(s.Id)
            {
                AssignedAt = now,
                MinHoldUntil = now + DefaultMinHoldSeconds,
                NextThinkAt = 0f, // think immediately on first sight
            };
            if (s.Def.Has(UnitTrait.Artillery))
            {
                a.Role = AiSquadRole.Artillery;
                a.ResumeRole = AiSquadRole.Artillery;
            }
            else if (isDefender)
            {
                a.Role = s.HasGarrisonOrder ? AiSquadRole.HoldTrench : AiSquadRole.Reserve;
                a.ResumeRole = a.Role;
            }
            else
            {
                a.Role = AiSquadRole.Reserve;
                a.ResumeRole = AiSquadRole.Reserve;
            }
            plan.Assignments[s.Id] = a;
        }

        if (!isDefender)
            AssignInitialAttackerGroups(sim, aiSide, plan, now);
    }

    private static void AssignInitialAttackerGroups(BattleSim sim, Alliance aiSide, AiSidePlanState plan, float now)
    {
        // Collect unassigned mobile squads in deterministic order (never re-shuffling existing valid assignments!).
        var needRole = new List<SquadState>();
        for (int i = 0; i < sim.Squads.Count; i++)
        {
            var s = sim.Squads[i];
            if (s.Side != aiSide || !s.IsCombatEffective || s.Def.Has(UnitTrait.Artillery)) continue;
            var a = plan.Assignments[s.Id];
            if (a.Role == AiSquadRole.TakeCover) continue;
            bool sectorValid = false;
            if (a.SectorId is not null)
            {
                var obj = FindObjective(sim, a.SectorId);
                if (obj is not null && (obj.Controller != aiSide || obj.Kind == ObjectiveKind.CommandTrench))
                    sectorValid = true;
            }
            if (!sectorValid)
                needRole.Add(s);
        }
        if (needRole.Count == 0) return;

        // Sort weakest-defended uncaptured front sectors first; unlock Command Trench once >=1 front sector is held and undefended.
        var frontTargets = sim.Objectives
            .Where(o => o.Kind == ObjectiveKind.FrontSector && o.Controller != aiSide)
            .OrderBy(o => CountEnemiesNear(sim, aiSide, o.Position, 14f))
            .ThenByDescending(o => o.CaptureProgress)
            .ThenBy(o => o.Id, StringComparer.Ordinal)
            .ToList();

        var cmdObj = sim.Objectives.FirstOrDefault(o => o.Kind == ObjectiveKind.CommandTrench);
        int heldFront = sim.Objectives.Count(o => o.Kind == ObjectiveKind.FrontSector && o.Controller == aiSide);
        bool cmdOpen = cmdObj is not null && heldFront >= 1 && CountEnemiesNear(sim, aiSide, cmdObj.Position, 14f) == 0;

        var candidates = new List<BattleObjective>(3);
        if (cmdOpen && cmdObj is not null) candidates.Add(cmdObj);
        for (int i = 0; i < frontTargets.Count && candidates.Count < 2; i++)
            candidates.Add(frontTargets[i]);
        if (candidates.Count == 0 && cmdObj is not null) candidates.Add(cmdObj);
        if (candidates.Count == 0) return;

        // Count how many active squads already hold each sector (respecting <= MaxAssaultPerSector).
        var sectorCounts = new Dictionary<string, int>();
        foreach (var o in candidates) sectorCounts[o.Id] = 0;
        foreach (var a in plan.Assignments.Values)
        {
            var sq = sim.GetSquad(a.SquadId);
            if (sq is null || !sq.IsCombatEffective || sq.Def.Has(UnitTrait.Artillery)) continue;
            string? secId = a.Role == AiSquadRole.TakeCover ? a.ResumeSectorId : a.SectorId;
            if (secId is not null && sectorCounts.ContainsKey(secId))
                sectorCounts[secId]++;
        }

        var atkFacing = aiSide == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);
        needRole.Sort((x, y) => x.SpecIndex.CompareTo(y.SpecIndex));

        for (int i = 0; i < needRole.Count; i++)
        {
            var s = needRole[i];
            var a = plan.Assignments[s.Id];

            // Pick first candidate sector still below MaxAssaultPerSector (3).
            BattleObjective? chosen = null;
            for (int c = 0; c < candidates.Count; c++)
            {
                var obj = candidates[c];
                if (sectorCounts[obj.Id] < MaxAssaultPerSector)
                {
                    chosen = obj;
                    break;
                }
            }

            if (chosen is null)
            {
                // Overflow beyond 2 sectors x 3 squads stays in Reserve behind the primary assault line.
                var primary = candidates[0];
                a.Role = AiSquadRole.Reserve;
                a.ResumeRole = AiSquadRole.Reserve;
                a.SectorId = primary.Id;
                a.ResumeSectorId = primary.Id;
                Vec2 reserveAnchor = primary.Position - atkFacing * 18f;
                a.ReservedSpot = sim.SlotPlanner.ReserveSpot(
                    s.Id, reserveAnchor, atkFacing, s.FootprintHalfWidth, s.FootprintHalfDepth, sim, $"atk_res_{primary.Id}");
                a.AssignedAt = now;
                a.MinHoldUntil = now + DefaultMinHoldSeconds;
                continue;
            }

            int countInSector = sectorCounts[chosen.Id]++;
            // Within a sector group, first 2 squads Assault while 3rd squad starts as Support (covering fire).
            bool isSupport = countInSector == 2 && s.Def.HasRanged && !s.Def.Has(UnitTrait.Armored) && !s.Def.Has(UnitTrait.TrenchRaiders);
            // One squad goes round the garrison's side while the first keeps it busy in front.
            bool isFlanker = countInSector >= 1 && AiFlanking.Suits(s.Def) && CountRole(sim, plan, chosen.Id, AiSquadRole.Flank) < sim.Rules.AiFlankersPerSector
                && AiFlanking.GarrisonOf(sim, chosen, aiSide) is not null;
            if (isFlanker) isSupport = false;
            a.FlankTargetId = null;
            a.Role = isFlanker ? AiSquadRole.Flank : isSupport ? AiSquadRole.Support : AiSquadRole.Assault;
            a.ResumeRole = a.Role;
            a.SectorId = chosen.Id;
            a.ResumeSectorId = chosen.Id;
            a.AssignedAt = now;
            a.MinHoldUntil = now + DefaultMinHoldSeconds;
            if (isFlanker) { a.ReservedSpot = s.Position; continue; } // AiFlanking picks the spot
            Vec2 anchor = isSupport ? chosen.Position - atkFacing * 12f : chosen.Position;
            a.ReservedSpot = sim.SlotPlanner.ReserveSpot(
                s.Id, anchor, atkFacing, s.FootprintHalfWidth, s.FootprintHalfDepth, sim, $"atk_{chosen.Id}");
        }
    }

    private static void StepAttacker(BattleSim sim, Alliance aiSide, AiSidePlanState plan, float now, bool globalUrgent)
    {
        bool hasSmokeScreen = sim.Artillery.SmokeClouds.Any(c => MathF.Abs(c.Center.Z) < 18f && (c.Owner is null || c.Owner == aiSide));
        bool hasPrep = sim.AiMemory.HasRecentPrep(aiSide, now) || hasSmokeScreen;
        var atkFacing = aiSide == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);

        // Launch wave together once prep fire/smoke is active or after the opening 6s barrage window.
        if (!plan.WaveLaunched && (hasPrep || now >= 6f))
        {
            plan.WaveLaunched = true;
            plan.NextRoleSwapAt = now + 18f;
        }

        // Periodic coordinated Assault <-> Support leapfrog swap within each sector group.
        if (plan.WaveLaunched && now >= plan.NextRoleSwapAt)
        {
            plan.NextRoleSwapAt = now + 18f;
            foreach (var a in plan.Assignments.Values)
            {
                var sq = sim.GetSquad(a.SquadId);
                if (sq is null || !sq.IsCombatEffective || a.SectorId is null) continue;
                if (a.Role == AiSquadRole.Assault && sq.Suppression >= 35f && sq.Def.HasRanged)
                    a.Role = AiSquadRole.Support;
                else if (a.Role == AiSquadRole.Support && sq.Suppression <= 20f)
                    a.Role = AiSquadRole.Assault;
            }
        }

        for (int i = 0; i < sim.Squads.Count; i++)
        {
            var s = sim.Squads[i];
            if (s.Side != aiSide || !s.IsCombatEffective) continue;
            var a = plan.Assignments[s.Id];
            if (!ShouldThinkNow(s, a, now, globalUrgent)) continue;
            ScheduleNextThink(s, a, now);

            // 1. Artillery fires preparatory barrages on defenders guarding target sectors.
            if (s.Def.Has(UnitTrait.Artillery))
            {
                BattleAi.UpdateArtillery(sim, s, aiSide, prioritizeThreatenedObjectives: false);
                continue;
            }

            // 1b. Keep digging squads focused on finishing their hasty forward trench unless critically wounded.
            if (s.IsDiggingHastyTrench)
            {
                float hpRatioDig = s.TotalHp / MathF.Max(1f, s.Def.TotalHp);
                if (hpRatioDig < 0.30f && !s.Def.IsUnbreakable)
                    sim.CancelDigHastyTrench(s);
                else
                    continue;
            }

            // 2. Crater cover hysteresis: enter at >= 42 suppression, stay until <= 18 (or <= 25 under smoke).
            if (a.Role == AiSquadRole.TakeCover)
            {
                float leaveThreshold = hasSmokeScreen ? LeaveCoverSmokeSuppression : LeaveCoverSuppression;
                if (s.Suppression <= leaveThreshold)
                {
                    a.Role = a.ResumeRole == AiSquadRole.TakeCover ? AiSquadRole.Assault : a.ResumeRole;
                    a.SectorId = a.ResumeSectorId ?? a.SectorId;
                    a.HasCraterTarget = false;
                    if (s.Stance == UnitStance.DugIn) s.Stance = UnitStance.Standard;
                }
                else
                {
                    if (a.HasCraterTarget && s.Position.DistanceTo(a.CraterPos) > 1.8f && s.Order == OrderKind.Hold)
                        sim.IssueMove(s.Id, a.CraterPos);
                    if (s.Stance != UnitStance.DugIn) sim.IssueStance(s.Id, UnitStance.DugIn);
                    continue;
                }
            }
            else if (s.CurrentCover == CoverState.Open && !s.HasGarrisonOrder && s.Suppression >= EnterCoverSuppression)
            {
                if (FindCover(sim, s) is { } cover)
                {
                    a.ResumeRole = a.Role;
                    a.ResumeSectorId = a.SectorId;
                    a.Role = AiSquadRole.TakeCover;
                    a.CraterPos = cover;
                    a.HasCraterTarget = true;
                    if (s.Position.DistanceTo(a.CraterPos) > 1.8f)
                        sim.IssueMove(s.Id, a.CraterPos);
                    sim.IssueStance(s.Id, UnitStance.DugIn);
                    continue;
                }
                if (s.Suppression >= 72f && !s.Def.IsUnbreakable)
                {
                    a.ResumeRole = a.Role;
                    a.ResumeSectorId = a.SectorId;
                    a.Role = AiSquadRole.TakeCover;
                    a.HasCraterTarget = false;
                    sim.IssueStance(s.Id, UnitStance.DugIn);
                    continue;
                }
            }

            if (s.Stance == UnitStance.DugIn && a.Role != AiSquadRole.TakeCover)
                s.Stance = UnitStance.Standard;

            var objTarget = a.SectorId is not null ? FindObjective(sim, a.SectorId) : null;
            if (objTarget is null) continue;

            // 3. Smoke mortar screen before closing across No Man's Land.
            if (!hasSmokeScreen && s.HasFrontlineMortar && s.SmokeMortarAmmo > 0 && s.MortarCooldown <= 0f)
            {
                Vec2 smokePos = new((s.Position.X + objTarget.Position.X) * 0.5f, (s.Position.Z + objTarget.Position.Z) * 0.5f);
                if (s.Position.DistanceTo(smokePos) <= BattleSim.FrontlineMortarRange)
                    sim.TryOrderSquadMortar(s.Id, SquadMortarKind.Smoke, smokePos);
            }

            if (hasSmokeScreen || s.SmokeMortarAmmo == 0) TryMortarBestTarget(sim, s, aiSide);

            // 3b. Anchor a stalled No Man's Land push with a hasty forward trench when charges remain.
            if (sim.HastyTrenchesAvailableToOrder > 0 && now >= 10f
                && s.CanDigHastyTrench && !s.IsInTrench && !s.IsDiggingHastyTrench)
            {
                float zMin = aiSide == Alliance.Entente ? -13.5f : -8.5f;
                float zMax = aiSide == Alliance.Entente ? 8.5f : 13.5f;
                bool inNml = s.Position.Z >= zMin && s.Position.Z <= zMax;
                bool nearDefendedObj = objTarget.Position.DistanceTo(s.Position) <= 18f && objTarget.DefendersInZone > 0;
                bool moderateSup = s.Suppression >= 28f && s.Suppression < 75f;
                bool crowded = sim.Trenches.Any(t => t.IsHasty && !t.IsDestroyed && t.Side == aiSide && t.Center.DistanceTo(s.Position) < 14f)
                    || sim.Squads.Any(o => o.Side == aiSide && o.Id != s.Id && o.IsDiggingHastyTrench && o.DigTargetPos.DistanceTo(s.Position) < 14f);

                if (inNml && !crowded && (moderateSup || nearDefendedObj))
                {
                    var dir = (objTarget.Position - s.Position).Normalized();
                    if (sim.TryOrderDigHastyTrench(s.Id, s.Position + dir * 2.0f, out _) || sim.TryOrderDigHastyTrench(s.Id, s.Position, out _))
                        continue;
                }
            }

            // 3c. Hold and fire briefly from a completed hasty trench before advancing on smoke/allied push.
            if (s.CurrentCover == CoverState.HastyTrench)
            {
                bool allyAdvancing = sim.Squads.Any(x => x.Side == aiSide && x.Id != s.Id && x.IsCombatEffective
                    && !x.Def.Has(UnitTrait.Artillery)
                    && x.Position.DistanceTo(objTarget.Position) < s.Position.DistanceTo(objTarget.Position) - 3f);
                if (s.Suppression >= 25f || (!hasSmokeScreen && !allyAdvancing))
                {
                    var fireTarget = BattleAi.SelectBestTarget(sim, s);
                    if (fireTarget is not null && s.Position.DistanceTo(fireTarget.Position) <= s.Def.Range)
                        s.TargetSquadId = fireTarget.Id;
                    continue;
                }
            }

            // 4. Launch coordinated wave together once prep fired or 6s elapsed (armored/raiders can lead).
            bool readyToPush = plan.WaveLaunched || s.Def.Has(UnitTrait.Armored) || s.Def.Has(UnitTrait.TrenchRaiders);
            if (!readyToPush) continue;

            if (a.Role == AiSquadRole.Reserve)
            {
                // Keep reserve staged behind the line until assault group suffers losses or takes objective.
                bool needsReinforce = CountRole(sim, plan, objTarget.Id, AiSquadRole.Assault) + CountRole(sim, plan, objTarget.Id, AiSquadRole.Flank) < 2;
                if (needsReinforce)
                {
                    a.Role = AiSquadRole.Assault;
                    a.ResumeRole = AiSquadRole.Assault;
                    a.ReservedSpot = sim.SlotPlanner.ReserveSpot(
                        s.Id, objTarget.Position, atkFacing, s.FootprintHalfWidth, s.FootprintHalfDepth, sim, $"atk_{objTarget.Id}");
                    a.MinHoldUntil = now + DefaultMinHoldSeconds;
                }
                else
                {
                    if (s.Position.DistanceTo(a.ReservedSpot) > 2.0f && s.Order == OrderKind.Hold)
                        sim.IssueMove(s.Id, a.ReservedSpot, keepSlotReservation: true);
                    continue;
                }
            }

            if (a.Role == AiSquadRole.Support)
            {
                // Support fires from stand-off cover while Assault pushes in.
                var fireTarget = BattleAi.SelectBestTarget(sim, s);
                if (fireTarget is not null && s.Position.DistanceTo(fireTarget.Position) <= s.Def.Range)
                {
                    s.TargetSquadId = fireTarget.Id;
                    if (s.Order == OrderKind.Move && s.Position.DistanceTo(a.ReservedSpot) <= 3.0f)
                        s.Order = OrderKind.Hold;
                }
                else if (s.Position.DistanceTo(a.ReservedSpot) > 2.0f && s.Order == OrderKind.Hold)
                {
                    sim.IssueMove(s.Id, a.ReservedSpot, keepSlotReservation: true);
                }
                continue;
            }

            AiSquadSmoke.TryScreenAssault(sim, s);

            if (a.Role == AiSquadRole.Flank)
            {
                if (AiFlanking.Step(sim, s, a, objTarget)) continue;
                a.Role = a.ResumeRole = AiSquadRole.Assault; // the way in is open
            }

            // Assault role: move cleanly to reserved non-overlapping spot inside sector capture zone.
            var spot = sim.SlotPlanner.ReserveSpot(
                s.Id, objTarget.Position, atkFacing, s.FootprintHalfWidth, s.FootprintHalfDepth, sim, $"atk_{objTarget.Id}");
            a.ReservedSpot = spot;
            float distToSpot = s.Position.DistanceTo(spot);
            if (distToSpot > 1.8f)
            {
                if (s.Order == OrderKind.Hold || s.TargetPos.DistanceTo(spot) > 1.5f)
                    sim.IssueMove(s.Id, spot, keepSlotReservation: true);
            }
            else
            {
                var nearbyEnemy = BattleAi.SelectBestTarget(sim, s);
                if (nearbyEnemy is not null && nearbyEnemy.Position.DistanceTo(objTarget.Position) <= 10f)
                    sim.IssueAttack(s.Id, nearbyEnemy.Id);
            }
        }
    }

    private static void StepDefender(BattleSim sim, Alliance aiSide, AiSidePlanState plan, float now, bool globalUrgent)
    {
        float defSign = aiSide == Alliance.Entente ? -1f : 1f;
        var defFacing = aiSide == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);
        bool hasSmokeScreen = sim.Artillery.SmokeClouds.Any(c => MathF.Abs(c.Center.Z) < 18f);

        var threatenedSectors = sim.Objectives
            .Where(o => o.CaptureState is ObjectiveCaptureState.Capturing or ObjectiveCaptureState.Contested
                || sim.Squads.Any(e => e.Side != aiSide && e.IsCombatEffective && e.Position.DistanceTo(o.Position) <= 16f))
            .OrderByDescending(o => o.Kind == ObjectiveKind.CommandTrench ? 1 : 0)
            .ThenByDescending(o => o.CaptureProgress)
            .ToList();

        var lostSectors = sim.Objectives
            .Where(o => o.Position.Z * defSign > 0f && (o.Controller != aiSide
                || (o.AttackersInZone > o.DefendersInZone && o.CaptureProgress > 0.1f)))
            .OrderByDescending(o => o.Kind == ObjectiveKind.CommandTrench ? 1 : 0)
            .ThenBy(o => o.DefendersInZone)
            .ToList();

        // At most ONE nearby reserve plugs an empty threatened defender trench.
        if (plan.ActivePlugGapSquadId is null && threatenedSectors.Count > 0)
        {
            foreach (var sec in threatenedSectors)
            {
                var openGuard = sim.Trenches
                    .Where(t => t.Side == aiSide && !t.IsDestroyed && t.OccupantSquadId is null && t.Center.DistanceTo(sec.Position) <= 10f)
                    .OrderBy(t => t.Center.DistanceTo(sec.Position))
                    .FirstOrDefault();
                if (openGuard is null) continue;

                var reserve = sim.Squads
                    .Where(s => s.Side == aiSide && s.IsCombatEffective && s.Def.CanGarrison && s.Def.HasRanged
                        && !s.HasGarrisonOrder
                        && plan.Assignments[s.Id].Role != AiSquadRole.Withdraw
                        && !plan.ActiveCounterSquadIds.Contains(s.Id))
                    .OrderBy(s => s.Position.DistanceTo(openGuard.Center))
                    .FirstOrDefault();
                if (reserve is not null)
                {
                    plan.ActivePlugGapSquadId = reserve.Id;
                    var a = plan.Assignments[reserve.Id];
                    a.Role = AiSquadRole.PlugGap;
                    a.SectorId = sec.Id;
                    a.AssignedAt = now;
                    a.MinHoldUntil = now + DefaultMinHoldSeconds;
                    sim.IssueGarrison(reserve.Id, openGuard.Id);
                    break;
                }
            }
        }

        // Bounded group counter-attack (up to 2 healthy squads) with a clear end condition.
        if (lostSectors.Count > 0 && plan.ActiveCounterSquadIds.Count == 0)
        {
            var reclaim = lostSectors[0];
            bool alreadyLost = reclaim.Controller != aiSide;
            var candidates = sim.Squads
                .Where(s => s.Side == aiSide && s.IsCombatEffective && !s.Def.Has(UnitTrait.Artillery)
                    && s.Id != plan.ActivePlugGapSquadId
                    && (alreadyLost || !s.HasGarrisonOrder) // men in a trench stay there until the ground is actually lost
                    && s.Suppression < 45f
                    && s.TotalHp / MathF.Max(1f, s.Def.TotalHp) > 0.45f
                    && s.Position.Z * defSign > 0f)
                .OrderBy(s => s.HasGarrisonOrder ? 1 : 0)
                .ThenBy(s => s.Position.DistanceTo(reclaim.Position))
                .Take(2)
                .ToList();
            if (candidates.Count > 0) plan.ActiveCounterSectorId = reclaim.Id;

            foreach (var c in candidates)
            {
                plan.ActiveCounterSquadIds.Add(c.Id);
                var a = plan.Assignments[c.Id];
                a.Role = AiSquadRole.CounterAttack;
                a.SectorId = reclaim.Id;
                a.AssignedAt = now;
                a.CounterAttackEndAt = now + 22f;
                a.ReservedSpot = sim.SlotPlanner.ReserveSpot(
                    c.Id, reclaim.Position, defFacing, c.FootprintHalfWidth, c.FootprintHalfDepth, sim, $"def_cp_{reclaim.Id}");
                sim.IssueMove(c.Id, a.ReservedSpot, keepSlotReservation: true);
            }
        }
        else if (plan.ActiveCounterSectorId is not null)
        {
            var reclaimObj = FindObjective(sim, plan.ActiveCounterSectorId);
            bool done = reclaimObj is null || (reclaimObj.Controller == aiSide && reclaimObj.AttackersInZone == 0)
                || !plan.ActiveCounterSquadIds.Any(id => sim.GetSquad(id) is { IsCombatEffective: true });
            if (done)
            {
                plan.ActiveCounterSquadIds.Clear();
                plan.ActiveCounterSectorId = null;
            }
        }

        for (int i = 0; i < sim.Squads.Count; i++)
        {
            var s = sim.Squads[i];
            if (s.Side != aiSide || !s.IsCombatEffective) continue;
            var a = plan.Assignments[s.Id];
            if (!ShouldThinkNow(s, a, now, globalUrgent)) continue;
            ScheduleNextThink(s, a, now);

            // 1. Critically wounded defenders withdraw to rear trenches (routing via comm trench if nearby).
            if (TryWithdrawViaCommTrench(sim, s, a, aiSide)) continue;

            // 2. Artillery pounds attackers (prioritizing squads digging hasty trenches).
            if (s.Def.Has(UnitTrait.Artillery))
            {
                BattleAi.UpdateArtillery(sim, s, aiSide, prioritizeThreatenedObjectives: true);
                continue;
            }

            // 2b. Inflict HE mortars on exposed diggers.
            if (s.HasFrontlineMortar && s.HeMortarAmmo > 0 && s.MortarCooldown <= 0f)
            {
                var digger = sim.Squads
                    .Where(e => e.Side != aiSide && e.IsCombatEffective && e.IsDiggingHastyTrench
                        && s.Position.DistanceTo(e.Position) <= BattleSim.FrontlineMortarRange)
                    .OrderBy(e => s.Position.DistanceTo(e.Position))
                    .FirstOrDefault();
                if (digger is not null)
                    sim.TryOrderSquadMortar(s.Id, SquadMortarKind.HighExplosive, digger.Position);
                else
                    TryMortarBestTarget(sim, s, aiSide);
            }

            // 3. Active counter-attack group checks its end condition then returns to trenches.
            if (a.Role == AiSquadRole.CounterAttack)
            {
                var reclaim = a.SectorId is not null ? FindObjective(sim, a.SectorId) : null;
                bool endCounter = reclaim is null
                    || reclaim.Controller == aiSide
                    || now >= a.CounterAttackEndAt
                    || s.Suppression >= 65f
                    || (s.TotalHp / MathF.Max(1f, s.Def.TotalHp)) < 0.40f;
                if (endCounter)
                {
                    plan.ActiveCounterSquadIds.Remove(s.Id);
                    a.Role = AiSquadRole.HoldTrench;
                    a.SectorId = null;
                    AssignNearestOpenTrench(sim, s, aiSide);
                }
                else if (s.Position.DistanceTo(a.ReservedSpot) > 1.8f && s.Order == OrderKind.Hold)
                {
                    sim.IssueMove(s.Id, a.ReservedSpot, keepSlotReservation: true);
                }
                continue;
            }

            // 3b. Close-combat troops cannot shoot from a parapet: they charge attackers who reach the line, then go back.
            if (!s.Def.HasRanged)
            {
                var raider = sim.Squads
                    .Where(e => e.Side != aiSide && e.IsCombatEffective && e.Position.Z * defSign > 4f && e.Position.DistanceTo(s.Position) <= 26f)
                    .OrderBy(e => e.Position.DistanceTo(s.Position))
                    .FirstOrDefault();
                if (raider is not null)
                {
                    if (s.Order != OrderKind.Attack || s.TargetSquadId != raider.Id) sim.IssueAttack(s.Id, raider.Id);
                    continue;
                }
                if (s.Order == OrderKind.Attack) s.Order = OrderKind.Hold;
            }

            // 4. Garrisoned defenders (and PlugGap squads moving to trench) hold position and fire.
            if (s.HasGarrisonOrder)
            {
                if (s.IsInTrench)
                {
                    var target = AiFlanking.EnemyOnAFlank(sim, s, s.Def.Range) ?? BattleAi.SelectBestTarget(sim, s);
                    if (target is not null && s.Position.DistanceTo(target.Position) <= s.Def.Range)
                        s.TargetSquadId = target.Id;
                    if (s.Id == plan.ActivePlugGapSquadId) plan.ActivePlugGapSquadId = null;
                    a.Role = AiSquadRole.HoldTrench;
                }
                continue;
            }

            // 5. Crater cover hysteresis for defenders caught in the open.
            if (a.Role == AiSquadRole.TakeCover)
            {
                float leaveThreshold = hasSmokeScreen ? LeaveCoverSmokeSuppression : LeaveCoverSuppression;
                if (s.Suppression <= leaveThreshold)
                {
                    a.Role = AiSquadRole.Reserve;
                    a.HasCraterTarget = false;
                    if (s.Stance == UnitStance.DugIn) s.Stance = UnitStance.Standard;
                }
                else
                {
                    if (a.HasCraterTarget && s.Position.DistanceTo(a.CraterPos) > 1.8f && s.Order == OrderKind.Hold)
                        sim.IssueMove(s.Id, a.CraterPos);
                    if (s.Stance != UnitStance.DugIn) sim.IssueStance(s.Id, UnitStance.DugIn);
                    continue;
                }
            }
            else if (TryDefenderSeekCover(sim, s, a, aiSide))
            {
                continue;
            }

            if (AiFlanking.TryGuardFlank(sim, s)) continue;
            if (s.Order == OrderKind.Attack && s.Def.HasRanged) s.Order = OrderKind.Hold; // the flank is safe again

            // 6. Ungarrisoned infantry take the nearest open friendly trench (front first, then Command).
            if (s.Order == OrderKind.Hold && s.Def.CanGarrison)
            {
                if (AssignNearestOpenTrench(sim, s, aiSide))
                {
                    a.Role = AiSquadRole.HoldTrench;
                    continue;
                }
            }

            // 7. Armored/support defenders guard the most threatened sector behind the parapet.
            if (s.Order == OrderKind.Hold && threatenedSectors.Count > 0)
            {
                var focus = threatenedSectors[0];
                if (focus.Position.Z * defSign > 0f && s.Position.DistanceTo(focus.Position) > 10f)
                {
                    var spot = sim.SlotPlanner.ReserveSpot(
                        s.Id, new Vec2(focus.Position.X, focus.Position.Z + defSign * 5f),
                        defFacing, s.FootprintHalfWidth, s.FootprintHalfDepth, sim, $"def_sup_{focus.Id}");
                    sim.IssueMove(s.Id, spot, keepSlotReservation: true);
                }
            }
        }
    }

    private static bool TryWithdrawViaCommTrench(BattleSim sim, SquadState s, AiSquadAssignment a, Alliance aiSide)
    {
        if (s.Def.IsUnbreakable) return false;
        float hpRatio = s.TotalHp / MathF.Max(1f, s.Def.TotalHp);
        if (hpRatio >= 0.28f && s.Morale >= 24f) return false;

        a.Role = AiSquadRole.Withdraw;
        if (s.HasGarrisonOrder && MathF.Abs(s.TargetPos.Z) >= 24f) return true;

        var rearTrench = sim.Trenches
            .Where(t => t.Side == aiSide && !t.IsDestroyed && t.OccupantSquadId is null && MathF.Abs(t.Center.Z) >= 24f)
            .OrderBy(t => s.Position.DistanceTo(t.Center))
            .FirstOrDefault();

        if (rearTrench is not null)
        {
            // Issue garrison to the rear trench, walking through a nearby communication trench when one starts within 14m.
            sim.IssueGarrison(s.Id, rearTrench.Id);
            if (s.Position.DistanceTo(rearTrench.Center) > 8f
                && FindNearestCommTrench(s.Position, rearTrench.Center, sim.Layout) is { } commTrench)
                sim.RouteThrough(s.Id, commTrench);
        }
        else
        {
            float rearZ = aiSide == Alliance.Entente ? -38f : 38f;
            if (MathF.Abs(s.Position.Z) < 35f)
                sim.IssueMove(s.Id, new Vec2(s.Position.X, rearZ));
        }
        return true;
    }

    private static TrenchLine? FindNearestCommTrench(Vec2 from, Vec2 to, BattlefieldLayout? layout)
    {
        if (layout?.AuxLines is null) return null;
        TrenchLine? best = null;
        float bestDist = 14f;
        for (int i = 0; i < layout.AuxLines.Length; i++)
        {
            var line = layout.AuxLines[i];
            if (line.Kind != TrenchKind.Communication || line.Segments.Count == 0) continue;
            var s0 = line.Segments[0];
            var s1 = line.Segments[^1];
            Vec2 endA = new(s0.AX, s0.AZ);
            Vec2 endB = new(s1.BX, s1.BZ);
            Vec2 entry = from.DistanceTo(endA) <= from.DistanceTo(endB) ? endA : endB;
            Vec2 exit = from.DistanceTo(endA) <= from.DistanceTo(endB) ? endB : endA;
            if (exit.DistanceTo(to) > from.DistanceTo(to) + 4f) continue;
            float d = from.DistanceTo(entry);
            if (d < bestDist)
            {
                bestDist = d;
                best = line;
            }
        }
        return best;
    }

    /// <summary>Lob high explosive at what rifles cannot deal with: tanks and the Golem first, then squads that are stuck or dug in. Never close to friends.</summary>
    private static void TryMortarBestTarget(BattleSim sim, SquadState s, Alliance aiSide)
    {
        if (!s.HasFrontlineMortar || s.HeMortarAmmo <= 0 || s.MortarCooldown > 0f) return;
        SquadState? best = null;
        float bestScore = 0f;
        foreach (var e in sim.Squads)
        {
            if (e.Side == aiSide || !e.IsCombatEffective) continue;
            float d = s.Position.DistanceTo(e.Position);
            if (d > BattleSim.FrontlineMortarRange - 2f || d < 8f || sim.IsHiddenBattery(e)) continue;
            float score = e.Def.Armor >= 50 ? 3f : 0f;
            if (e.CurrentSpeed < 0.6f || e.IsPinned) score += 1.5f;
            if (e.CurrentCover == CoverState.Open && !e.IsInGunPit) score += 0.5f;
            if (e.IsInWoods && !e.IsInTrench) score += 0.75f; // the shell takes their trees away too
            if (score < 1.5f || score <= bestScore) continue;
            Vec2 aim = e.Position + e.Velocity * 1.15f; // lead it by the flight time
            if (sim.Squads.Any(f => f.Side == aiSide && f.IsCombatEffective && f.Position.DistanceTo(aim) < 7f)) continue;
            best = e;
            bestScore = score;
        }
        if (best is not null)
            sim.TryOrderSquadMortar(s.Id, SquadMortarKind.HighExplosive, best.Position + best.Velocity * 1.15f);
    }

    /// <summary>The nearest crater, or woods when those are clearly closer: a crater also protects from shells.</summary>
    private static Vec2? FindCover(BattleSim sim, SquadState s)
    {
        const float reach = 12f, craterAdvantage = 4f;
        Vec2? crater = TerrainField.FindNearestCrater(s.Position.X, s.Position.Z, reach) is { } c ? new Vec2(c.X, c.Z) : null;
        float woodsReach = crater is { } hole ? s.Position.DistanceTo(hole) - craterAdvantage : reach;
        return (woodsReach > 0f ? sim.NearestWoods(s.Position, woodsReach) : null) ?? crater;
    }

    private static bool TryDefenderSeekCover(BattleSim sim, SquadState s, AiSquadAssignment a, Alliance aiSide)
    {
        if (s.Def.Has(UnitTrait.Artillery) || s.HasGarrisonOrder || s.CurrentCover != CoverState.Open) return false;
        float hpRatio = s.TotalHp / MathF.Max(1f, s.Def.TotalHp);
        if (!s.Def.IsUnbreakable && (s.Suppression >= 78f || hpRatio < 0.38f))
        {
            if (AssignNearestOpenTrench(sim, s, aiSide))
                a.Role = AiSquadRole.HoldTrench;
            else
                sim.IssueStance(s.Id, UnitStance.FallBack);
            return true;
        }
        if (s.Suppression >= EnterCoverSuppression - 4f)
        {
            if (FindCover(sim, s) is { } cover)
            {
                a.ResumeRole = a.Role;
                a.Role = AiSquadRole.TakeCover;
                a.CraterPos = cover;
                a.HasCraterTarget = true;
                sim.IssueMove(s.Id, a.CraterPos);
                sim.IssueStance(s.Id, UnitStance.DugIn);
                return true;
            }
            if (!s.Def.IsUnbreakable && (s.Suppression >= 65f || hpRatio < 0.45f))
            {
                a.ResumeRole = a.Role;
                a.Role = AiSquadRole.TakeCover;
                a.HasCraterTarget = false;
                sim.IssueStance(s.Id, UnitStance.DugIn);
                return true;
            }
        }
        return false;
    }

    private static bool AssignNearestOpenTrench(BattleSim sim, SquadState s, Alliance aiSide)
    {
        var openTrench = sim.Trenches
            .Where(t => t.Side == aiSide && !t.IsDestroyed && t.OccupantSquadId is null && t.Suits(s.Def))
            .OrderBy(t => MathF.Abs(t.Center.Z) < 22f ? 0 : 1)
            .ThenBy(t => s.Position.DistanceTo(t.Center))
            .FirstOrDefault();
        if (openTrench is null) return false;
        sim.IssueGarrison(s.Id, openTrench.Id);
        return true;
    }

    private static BattleObjective? FindObjective(BattleSim sim, string id)
    {
        for (int i = 0; i < sim.Objectives.Count; i++)
            if (sim.Objectives[i].Id == id) return sim.Objectives[i];
        return null;
    }

    private static int CountEnemiesNear(BattleSim sim, Alliance mySide, Vec2 pos, float radius)
    {
        int count = 0;
        float rSq = radius * radius;
        for (int i = 0; i < sim.Squads.Count; i++)
        {
            var e = sim.Squads[i];
            if (e.Side == mySide || !e.IsCombatEffective) continue;
            float dx = e.Position.X - pos.X;
            float dz = e.Position.Z - pos.Z;
            if (dx * dx + dz * dz <= rSq) count++;
        }
        return count;
    }

    private static int CountRole(BattleSim sim, AiSidePlanState plan, string sectorId, AiSquadRole role)
    {
        int count = 0;
        foreach (var a in plan.Assignments.Values)
        {
            if (a.SectorId != sectorId || a.Role != role) continue;
            var sq = sim.GetSquad(a.SquadId);
            if (sq is not null && sq.IsCombatEffective) count++;
        }
        return count;
    }
}
