namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

/// <summary>
/// Role-driven tactical battle AI:
/// - Defending AI holds fortified trenches, prioritizes cover/defensive fire, shifts reserves
///   to threatened sectors, and runs bounded local counter-pushes to reclaim lost sectors.
/// - Attacking AI splits forces across up to 2 front trench sectors, uses artillery/smoke prep,
///   takes crater cover under heavy suppression, and exploits breakthroughs into the Command Trench.
/// </summary>
public static class BattleAi
{
    public static void Update(BattleSim sim, Alliance aiSide, bool castSpells = true)
    {
        int aiEffectiveCount = sim.Squads.Count(s => s.Side == aiSide && s.IsCombatEffective);
        sim.AiMemory.RecordInitialCount(aiSide, aiEffectiveCount);

        bool isDefender = aiSide == sim.Setup.DefenderAlliance;
        AiSquadDirector.UpdateSide(sim, aiSide);

        // Deploy explicit reserves if available (Fixed-Army default has none unless provided).
        if (sim.ElapsedTime >= 8f && sim.GetReserveCooldown(aiSide) <= 0f)
        {
            var nextRes = sim.Reserves.FirstOrDefault(r => r.Side == aiSide && !r.Deployed);
            if (nextRes is not null)
            {
                int init = Math.Max(1, sim.AiMemory.GetInitialCount(aiSide));
                bool tookLosses = aiEffectiveCount < init;
                bool trenchThreatened = sim.Objectives.Any(o =>
                    o.CaptureState is ObjectiveCaptureState.Capturing or ObjectiveCaptureState.Contested);
                if (tookLosses || trenchThreatened || !isDefender)
                {
                    var openTrench = sim.Trenches.FirstOrDefault(t => t.Side == aiSide && !t.IsDestroyed && t.OccupantSquadId is null);
                    Vec2 rally = openTrench?.Center ?? new Vec2(0f, aiSide == Alliance.Entente ? -20f : 20f);
                    sim.TryDeployReserve(aiSide, nextRes.Id, rally);
                }
            }
        }

        if (castSpells) CastBestSpell(sim, aiSide);
    }

    private static void UpdateDefenderAi(BattleSim sim, Alliance aiSide)
    {
        float defSign = aiSide == Alliance.Entente ? -1f : 1f;
        var frontSectors = sim.Objectives.Where(o => o.Kind == ObjectiveKind.FrontSector).ToList();

        // Identify sectors that are under active attack or already lost.
        var lostSectors = frontSectors
            .Where(o => o.Controller != aiSide && o.Position.Z * defSign > 0f)
            .OrderBy(o => o.DefendersInZone)
            .ToList();

        var threatenedSectors = sim.Objectives
            .Where(o => o.CaptureState is ObjectiveCaptureState.Capturing or ObjectiveCaptureState.Contested
                || sim.Squads.Any(e => e.Side != aiSide && e.IsCombatEffective && e.Position.DistanceTo(o.Position) <= 16f))
            .OrderByDescending(o => o.Kind == ObjectiveKind.CommandTrench ? 1 : 0)
            .ThenByDescending(o => o.CaptureProgress)
            .ToList();

        // Reserve shifting: if a threatened sector has an empty nearby defender trench, pull an idle rear/quiet-sector defender in.
        var shiftedIds = new HashSet<string>();
        foreach (var sec in threatenedSectors)
        {
            var openGuardTrench = sim.Trenches
                .Where(t => t.Side == aiSide && !t.IsDestroyed && !t.IsPillbox && t.OccupantSquadId is null && t.Center.DistanceTo(sec.Position) <= 10f)
                .OrderBy(t => t.Center.DistanceTo(sec.Position))
                .FirstOrDefault();
            if (openGuardTrench is null) continue;

            var reserve = sim.Squads
                .Where(s => s.Side == aiSide && s.IsCombatEffective && !s.Def.Has(UnitTrait.Artillery)
                    && !s.Def.Has(UnitTrait.Armored) && !s.Def.Has(UnitTrait.ColossusTerror)
                    && !shiftedIds.Contains(s.Id))
                .Where(s => !threatenedSectors.Any(ts => s.Position.DistanceTo(ts.Position) <= 12f))
                .OrderBy(s => s.HasGarrisonOrder ? 1 : 0)
                .ThenBy(s => s.Position.DistanceTo(openGuardTrench.Center))
                .FirstOrDefault();

            if (reserve is not null)
            {
                sim.IssueGarrison(reserve.Id, openGuardTrench.Id);
                shiftedIds.Add(reserve.Id);
            }
        }

        // Bounded local counter-push: dispatch up to 2 healthy nearby defenders to contest/reclaim a lost front sector.
        var counterPushers = new HashSet<string>();
        if (lostSectors.Count > 0)
        {
            var reclaimTarget = lostSectors[0];
            var candidates = sim.Squads
                .Where(s => s.Side == aiSide && s.IsCombatEffective && !s.Def.Has(UnitTrait.Artillery)
                    && !shiftedIds.Contains(s.Id)
                    && s.Suppression < 50f
                    && s.TotalHp / Math.Max(1f, s.Def.TotalHp) > 0.45f
                    && s.Position.Z * defSign > 0f)
                .OrderBy(s => s.HasGarrisonOrder ? 1 : 0)
                .ThenBy(s => s.Position.DistanceTo(reclaimTarget.Position))
                .Take(2)
                .ToList();

            var defFacing = aiSide == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);
            foreach (var c in candidates)
            {
                counterPushers.Add(c.Id);
                var spot = sim.SlotPlanner.ReserveSpot(c.Id, reclaimTarget.Position, defFacing, c.FootprintHalfWidth, c.FootprintHalfDepth, sim, $"def_cp_{reclaimTarget.Id}");
                if (c.Position.DistanceTo(spot) > 1.8f && c.TargetPos.DistanceTo(spot) > 1.5f)
                    sim.IssueMove(c.Id, spot, keepSlotReservation: true);
            }
        }

        foreach (var s in sim.Squads)
        {
            if (s.Side != aiSide || !s.IsCombatEffective) continue;
            if (shiftedIds.Contains(s.Id) || counterPushers.Contains(s.Id)) continue;

            // 1. Critically wounded defenders fall back to the rear/Command Trench instead of breaking in the open.
            if (TryFallbackToRear(sim, s, aiSide)) continue;

            // 2. Artillery stays behind the rear line and pounds advancing attackers.
            if (s.Def.Has(UnitTrait.Artillery))
            {
                UpdateArtillery(sim, s, aiSide, prioritizeThreatenedObjectives: true);
                continue;
            }

            // 2b. Defending infantry punish exposed enemy squads digging hasty forward trenches with HE mortars.
            if (s.HasFrontlineMortar && s.HeMortarAmmo > 0 && s.MortarCooldown <= 0f)
            {
                var digger = sim.Squads
                    .Where(e => e.Side != aiSide && e.IsCombatEffective && e.IsDiggingHastyTrench
                        && s.Position.DistanceTo(e.Position) <= BattleSim.FrontlineMortarRange)
                    .OrderBy(e => s.Position.DistanceTo(e.Position))
                    .FirstOrDefault();
                if (digger is not null)
                    sim.TryOrderSquadMortar(s.Id, SquadMortarKind.HighExplosive, digger.Position);
            }

            // 3. Garrisoned defenders hold fortified trenches (and squads ordered to garrison keep walking in).
            if (s.HasGarrisonOrder)
            {
                if (s.IsInTrench)
                {
                    var target = SelectBestTarget(sim, s);
                    if (target is not null && s.Position.DistanceTo(target.Position) <= s.Def.Range)
                        s.TargetSquadId = target.Id;
                }
                continue;
            }

            // 4. Suppressed squads in the open seek nearby craters or open friendly trenches.
            if (TrySeekCoverWhenSuppressed(sim, s, aiSide)) continue;

            // 5. Ungarrisoned infantry grab the nearest open defender trench (front sectors first, then Command Trench).
            if (s.Order == OrderKind.Hold && !s.Def.Has(UnitTrait.Armored) && !s.Def.Has(UnitTrait.ColossusTerror))
            {
                var openTrench = sim.Trenches
                    .Where(t => t.Side == aiSide && !t.IsDestroyed && t.OccupantSquadId is null && t.Suits(s.Def))
                    .OrderBy(t => MathF.Abs(t.Center.Z) < 22f ? 0 : 1)
                    .ThenBy(t => s.Position.DistanceTo(t.Center))
                    .FirstOrDefault();
                if (openTrench is not null)
                {
                    sim.IssueGarrison(s.Id, openTrench.Id);
                    continue;
                }
            }

            // 6. Armored/support defenders stay on the defender's half guarding the most threatened sector.
            if (s.Order == OrderKind.Hold && threatenedSectors.Count > 0)
            {
                var focus = threatenedSectors[0];
                if (focus.Position.Z * defSign > 0f && s.Position.DistanceTo(focus.Position) > 10f)
                    sim.IssueMove(s.Id, new Vec2(focus.Position.X, focus.Position.Z + defSign * 5f));
            }
        }
    }

    private static void UpdateAttackerAi(BattleSim sim, Alliance aiSide)
    {
        bool hasSmokeScreen = sim.Artillery.SmokeClouds.Any(c => MathF.Abs(c.Center.Z) < 18f && (c.Owner is null || c.Owner == aiSide));
        bool hasPrep = sim.AiMemory.HasRecentPrep(aiSide, sim.ElapsedTime) || hasSmokeScreen;

        // Pick up to 2 weakest-defended uncaptured front sectors to avoid suicidally clumping.
        var uncapturedFront = sim.Objectives
            .Where(o => o.Kind == ObjectiveKind.FrontSector && o.Controller != aiSide)
            .OrderBy(o => sim.Squads.Count(e => e.Side != aiSide && e.IsCombatEffective && e.Position.DistanceTo(o.Position) <= 14f))
            .ThenByDescending(o => o.CaptureProgress)
            .Take(2)
            .ToList();

        var cmdObj = sim.Objectives.FirstOrDefault(o => o.Kind == ObjectiveKind.CommandTrench);
        int capturedFront = sim.Objectives.Count(o => o.Kind == ObjectiveKind.FrontSector && o.Controller == aiSide);
        bool cmdOpen = cmdObj is not null && capturedFront >= 1
            && sim.Squads.Count(e => e.Side != aiSide && e.IsCombatEffective && e.Position.DistanceTo(cmdObj.Position) <= 14f) == 0;

        var targets = new List<BattleObjective>();
        if (cmdOpen && cmdObj is not null) targets.Add(cmdObj);
        targets.AddRange(uncapturedFront);
        if (targets.Count == 0 && cmdObj is not null) targets.Add(cmdObj);

        int pushIdx = 0;
        foreach (var s in sim.Squads)
        {
            if (s.Side != aiSide || !s.IsCombatEffective) continue;

            // 1. Artillery fires preparatory barrages on defenders guarding target sectors.
            if (s.Def.Has(UnitTrait.Artillery))
            {
                UpdateArtillery(sim, s, aiSide, prioritizeThreatenedObjectives: false);
                continue;
            }

            // 1b. Keep digging squads focused on finishing their hasty forward trench unless critically wounded.
            if (s.IsDiggingHastyTrench)
            {
                float hpRatioDig = s.TotalHp / Math.Max(1f, s.Def.TotalHp);
                if (hpRatioDig < 0.30f && !s.Def.IsUnbreakable)
                    sim.CancelDigHastyTrench(s);
                else
                    continue;
            }

            // 2. Critically suppressed squads in the open drop into nearby craters briefly, then resume when clear.
            if (s.CurrentCover == CoverState.Open && !s.IsInTrench && s.Suppression >= 42f)
            {
                var crater = TerrainField.FindNearestCrater(s.Position.X, s.Position.Z, 12f);
                if (crater is { } c)
                {
                    if (s.Position.DistanceTo(new Vec2(c.X, c.Z)) > 2.2f)
                        sim.IssueMove(s.Id, new Vec2(c.X, c.Z));
                    sim.IssueStance(s.Id, UnitStance.DugIn);
                    continue;
                }
                if (s.Suppression >= 72f && !s.Def.IsUnbreakable)
                {
                    sim.IssueStance(s.Id, UnitStance.DugIn);
                    continue;
                }
            }
            if (s.Stance == UnitStance.DugIn && (s.Suppression < 28f || hasSmokeScreen))
                s.Stance = UnitStance.Standard;

            if (targets.Count == 0) continue;
            var objTarget = targets[pushIdx++ % targets.Count];

            // 3. Drop smoke halfway toward the target trench sector before closing across No Man's Land.
            if (!hasSmokeScreen && s.HasFrontlineMortar && s.SmokeMortarAmmo > 0 && s.MortarCooldown <= 0f)
            {
                Vec2 smokePos = new((s.Position.X + objTarget.Position.X) * 0.5f, (s.Position.Z + objTarget.Position.Z) * 0.5f);
                if (s.Position.DistanceTo(smokePos) <= BattleSim.FrontlineMortarRange)
                    sim.TryOrderSquadMortar(s.Id, SquadMortarKind.Smoke, smokePos);
            }

            // 3b. Anchor a stalled No Man's Land push with a hasty forward trench when charges remain.
            if (sim.HastyTrenchesAvailableToOrder > 0 && sim.ElapsedTime >= 10f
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
                    Vec2 digSpot = s.Position + dir * 2.0f;
                    if (sim.TryOrderDigHastyTrench(s.Id, digSpot, out _) || sim.TryOrderDigHastyTrench(s.Id, s.Position, out _))
                        continue;
                }
            }

            // 3c. Hold and fire briefly from a completed hasty trench before advancing on smoke or allied push.
            if (s.CurrentCover == CoverState.HastyTrench)
            {
                bool allyAdvancing = sim.Squads.Any(a => a.Side == aiSide && a.Id != s.Id && a.IsCombatEffective
                    && !a.Def.Has(UnitTrait.Artillery)
                    && a.Position.DistanceTo(objTarget.Position) < s.Position.DistanceTo(objTarget.Position) - 3f);
                if (s.Suppression >= 25f || (!hasSmokeScreen && !allyAdvancing))
                {
                    var fireTarget = SelectBestTarget(sim, s);
                    if (fireTarget is not null && s.Position.DistanceTo(fireTarget.Position) <= s.Def.Range)
                        s.TargetSquadId = fireTarget.Id;
                    continue;
                }
            }

            // 4. Wait briefly only during opening barrage (<= 6s), then advance purposefully into target sectors.
            bool readyToPush = hasPrep || sim.ElapsedTime >= 6f || s.Def.Has(UnitTrait.Armored) || s.Def.Has(UnitTrait.TrenchRaiders);
            if (!readyToPush) continue;

            // Keep squads pressing into their reserved non-overlapping spots inside the capture zone.
            var atkFacing = aiSide == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);
            var spot = sim.SlotPlanner.ReserveSpot(s.Id, objTarget.Position, atkFacing, s.FootprintHalfWidth, s.FootprintHalfDepth, sim, $"atk_{objTarget.Id}");
            float distToObj = s.Position.DistanceTo(spot);
            if (distToObj > 1.8f)
            {
                if (s.Order == OrderKind.Hold || s.TargetPos.DistanceTo(spot) > 1.5f)
                    sim.IssueMove(s.Id, spot, keepSlotReservation: true);
            }
            else
            {
                var nearbyEnemy = SelectBestTarget(sim, s);
                if (nearbyEnemy is not null && nearbyEnemy.Position.DistanceTo(objTarget.Position) <= 10f)
                    sim.IssueAttack(s.Id, nearbyEnemy.Id);
            }
        }
    }

    private static bool TryFallbackToRear(BattleSim sim, SquadState s, Alliance aiSide)
    {
        if (s.Def.IsUnbreakable) return false;
        float hpRatio = s.TotalHp / Math.Max(1f, s.Def.TotalHp);
        if (hpRatio >= 0.28f && s.Morale >= 24f) return false;

        if (s.HasGarrisonOrder && MathF.Abs(s.TargetPos.Z) >= 24f) return true;
        var rearTrench = sim.Trenches.FirstOrDefault(t =>
            t.Side == aiSide && !t.IsDestroyed && t.OccupantSquadId is null && MathF.Abs(t.Center.Z) >= 24f);
        if (rearTrench is not null)
            sim.IssueGarrison(s.Id, rearTrench.Id);
        else
        {
            float rearZ = aiSide == Alliance.Entente ? -38f : 38f;
            if (MathF.Abs(s.Position.Z) < 35f)
                sim.IssueMove(s.Id, new Vec2(s.Position.X, rearZ));
        }
        return true;
    }

    private static bool TrySeekCoverWhenSuppressed(BattleSim sim, SquadState s, Alliance aiSide)
    {
        if (s.Def.Has(UnitTrait.Artillery) || s.IsInTrench || s.CurrentCover != CoverState.Open) return false;
        float hpRatioOpen = s.TotalHp / Math.Max(1f, s.Def.TotalHp);
        if (!s.Def.IsUnbreakable && (s.Suppression >= 78f || hpRatioOpen < 0.38f))
        {
            var fallbackTrench = sim.Trenches
                .Where(t => t.Side == aiSide && !t.IsDestroyed && t.OccupantSquadId is null && t.Suits(s.Def))
                .OrderBy(t => s.Position.DistanceTo(t.Center))
                .FirstOrDefault();
            if (fallbackTrench is not null)
                sim.IssueGarrison(s.Id, fallbackTrench.Id);
            else
                sim.IssueStance(s.Id, UnitStance.FallBack);
            return true;
        }
        if (s.Suppression >= 38f)
        {
            var crater = TerrainField.FindNearestCrater(s.Position.X, s.Position.Z, 12f);
            if (crater is { } c)
            {
                sim.IssueMove(s.Id, new Vec2(c.X, c.Z));
                sim.IssueStance(s.Id, UnitStance.DugIn);
                return true;
            }
            if (!s.Def.IsUnbreakable && (s.Suppression >= 65f || hpRatioOpen < 0.45f))
            {
                sim.IssueStance(s.Id, UnitStance.DugIn);
                return true;
            }
        }
        if (s.Stance == UnitStance.DugIn && s.Suppression < 28f && s.Order == OrderKind.Hold)
            s.Stance = UnitStance.Standard;
        return false;
    }

    internal static void UpdateArtillery(BattleSim sim, SquadState s, Alliance aiSide, bool prioritizeThreatenedObjectives)
    {
        var spec = ArtillerySystem.SpecFor(s.Def);
        if (sim.Artillery.GetBatteryState(s.Id) != ArtilleryBatteryState.Ready) return;

        // An attacker's guns support the infantry: shell the sectors it is moving on.
        var assaultSectors = prioritizeThreatenedObjectives ? new List<Vec2>() : AssaultSectors(sim, aiSide);
        if (TryShellPillbox(sim, s, aiSide, spec, assaultSectors) || TryBreachWire(sim, s, aiSide, spec, assaultSectors)) return;

        var artTarget = sim.Squads
            .Where(e => e.Side != aiSide && e.IsCombatEffective)
            .Where(e =>
            {
                float d = s.Position.DistanceTo(e.Position);
                return d >= spec.MinRange && d <= spec.MaxRange;
            })
            .OrderByDescending(e =>
            {
                float bonus = MathF.Min(40f, e.TotalHp / 70f); // what a shell can kill, so tanks and the Golem count
                if (prioritizeThreatenedObjectives)
                {
                    if (e.IsDiggingHastyTrench) bonus += 40f;
                    if (e.IsInWoods) bonus += 15f; // brings the trees down as well
                    if (sim.Objectives.Any(o => o.Position.DistanceTo(e.Position) <= 12f)) bonus += 25f;
                }
                else
                {
                    if (e.CurrentCover == CoverState.Pillbox) bonus += spec.CanDestroyTrench ? 20f : -60f; // field guns only scratch concrete
                    else if (e.IsInTrench) bonus += 20f;
                    if (e.IsInWoods && !e.IsInTrench) bonus += 15f; // brings the trees down as well
                    if (assaultSectors.Any(p => p.DistanceTo(e.Position) <= 14f)) bonus += 60f; // outweighs a juicier target elsewhere
                }
                if (sim.Artillery.SalvosOnTarget(s, e.Position) > 0) bonus += 15f; // keep zeroing in on a ranged target
                return bonus;
            })
            .FirstOrDefault();

        if (artTarget is null) return;
        var spread = sim.Artillery.SpreadFor(s, artTarget.Position);
        bool friendlyNearTarget = sim.Squads.Any(f =>
            f.Side == aiSide && f.IsCombatEffective &&
            spread.Covers(artTarget.Position, f.Position, spec.ExplosionRadius, ArtillerySystem.AiDangerScale));
        if (friendlyNearTarget) return;

        var mode = artTarget.IsInTrench && artTarget.CurrentCover != CoverState.Pillbox && sim.Artillery.GetMunitions(aiSide) >= spec.MunitionsPerSalvo * 2
            ? ArtilleryFireMode.CreepingBarrage
            : ArtilleryFireMode.PointBombardment;
        var endPos = mode == ArtilleryFireMode.CreepingBarrage
            ? new Vec2(artTarget.Position.X, artTarget.Position.Z + (aiSide == Alliance.Entente ? 8f : -8f))
            : artTarget.Position;
        if (sim.Artillery.TryOrderFire(sim, s.Id, mode, artTarget.Position, endPos))
            sim.AiMemory.MarkPrepFired(aiSide, sim.ElapsedTime);
    }

    private const int MaxPillboxSalvos = 4;
    private const float PillboxReach = 16f; // how far to the side of the line of attack a slit still commands it

    /// <summary>Heavy guns work on a manned pillbox that covers the way to an attacked sector before the infantry gets there.</summary>
    private static bool TryShellPillbox(BattleSim sim, SquadState s, Alliance aiSide, ArtilleryBatterySpec spec, List<Vec2> assaultSectors)
    {
        var plan = sim.AiMemory.GetPlan(aiSide);
        if (!spec.CanDestroyTrench || assaultSectors.Count == 0 || plan.PillboxSalvos >= MaxPillboxSalvos || sim.Artillery.GetMunitions(aiSide) < spec.MunitionsPerSalvo * 2) return false;
        var target = sim.Trenches
            .Where(t => t.Side != aiSide && t.Pillbox is { IsCollapsed: false } && t.OccupantSquadId is not null)
            .Where(t => assaultSectors.Any(p => MathF.Abs(p.X - t.Center.X) < PillboxReach))
            .Where(t => s.Position.DistanceTo(t.Center) is var range && range >= spec.MinRange && range <= spec.MaxRange)
            .OrderBy(t => t.Pillbox!.Integrity).ThenBy(t => assaultSectors.Min(p => p.DistanceTo(t.Center))).FirstOrDefault();
        if (target is null) return false;
        var spread = sim.Artillery.SpreadFor(s, target.Center);
        if (sim.Squads.Any(f => f.Side == aiSide && f.IsCombatEffective && spread.Covers(target.Center, f.Position, spec.ExplosionRadius, ArtillerySystem.AiDangerScale))) return false;
        if (!sim.Artillery.TryOrderFire(sim, s.Id, ArtilleryFireMode.PointBombardment, target.Center, target.Center)) return false;
        plan.PillboxSalvos++;
        sim.AiMemory.MarkPrepFired(aiSide, sim.ElapsedTime);
        return true;
    }

    private const int MaxWireSalvos = 2;
    private const float BreachDetour = 9f; // a gap this close to the line of attack will do

    /// <summary>Before the infantry goes over the top, guns with shells to spare open the wire in front of a sector that has no gap nearby.</summary>
    private static bool TryBreachWire(BattleSim sim, SquadState s, Alliance aiSide, ArtilleryBatterySpec spec, List<Vec2> assaultSectors)
    {
        var plan = sim.AiMemory.GetPlan(aiSide);
        if (assaultSectors.Count == 0 || plan.WireSalvos >= MaxWireSalvos || sim.Artillery.GetMunitions(aiSide) < spec.MunitionsPerSalvo * 4) return false;
        float front = aiSide == Alliance.Entente ? 1f : -1f;
        foreach (var sector in assaultSectors)
        {
            // The belt that covers this sector: the first one on the attacker's side of it.
            var wire = sim.Wire.Where(w => !w.IsCut && (sector.Z - w.Position.Z) * front is > 0f and < 12f && MathF.Abs(w.Position.X - sector.X) < BreachDetour)
                .OrderBy(w => MathF.Abs(w.Position.X - sector.X) - w.Hits * 6f).FirstOrDefault();
            if (wire is null) continue;
            if (sim.Layout.WireGaps.Any(g => MathF.Abs(g.X - sector.X) < BreachDetour && MathF.Abs(g.Z - wire.Position.Z) < 4f)) continue;
            float range = s.Position.DistanceTo(wire.Position);
            if (range < spec.MinRange || range > spec.MaxRange) continue;
            var spread = sim.Artillery.SpreadFor(s, wire.Position);
            if (sim.Squads.Any(f => f.Side == aiSide && f.IsCombatEffective && spread.Covers(wire.Position, f.Position, spec.ExplosionRadius, ArtillerySystem.AiDangerScale))) continue;
            if (!sim.Artillery.TryOrderFire(sim, s.Id, ArtilleryFireMode.PointBombardment, wire.Position, wire.Position)) continue;
            plan.WireSalvos++;
            sim.AiMemory.MarkPrepFired(aiSide, sim.ElapsedTime);
            return true;
        }
        return false;
    }

    /// <summary>Positions of the sectors this side's infantry is assigned to attack; squads held in reserve do not count.</summary>
    private static List<Vec2> AssaultSectors(BattleSim sim, Alliance aiSide)
    {
        var sectorIds = new HashSet<string>();
        foreach (var a in sim.AiMemory.GetPlan(aiSide).Assignments.Values)
        {
            if (a.SectorId is null || a.Role is AiSquadRole.Reserve or AiSquadRole.Artillery) continue;
            if (sim.GetSquad(a.SquadId) is { IsCombatEffective: true }) sectorIds.Add(a.SectorId);
        }
        return sim.Objectives.Where(o => sectorIds.Contains(o.Id)).Select(o => o.Position).ToList();
    }

    public static SquadState? SelectBestTarget(BattleSim sim, SquadState attacker)
    {
        bool hasAntiArmor = attacker.Def.Has(UnitTrait.ArmorPiercing)
            || attacker.Def.Has(UnitTrait.Artillery)
            || attacker.Def.Has(UnitTrait.ColossusTerror)
            || attacker.Def.Has(UnitTrait.ArcConduit);
        bool isFlanker = attacker.Def.Has(UnitTrait.Cavalry) || attacker.Def.Speed >= 4.8f;

        SquadState? best = null;
        float bestScore = float.NegativeInfinity;

        foreach (var e in sim.Squads)
        {
            if (e.Side == attacker.Side || !e.IsAlive) continue;
            float score = -attacker.Position.DistanceTo(e.Position) * 0.4f;

            bool targetArmored = e.Def.Has(UnitTrait.Armored) || e.Def.Armor >= 50;
            if (hasAntiArmor && targetArmored) score += 35f;
            else if (!hasAntiArmor && e.Def.Armor >= 60) score -= 40f;

            if (isFlanker && e.Def.Has(UnitTrait.Artillery)) score += 20f;
            if (!e.IsCombatEffective) score -= 25f;

            if (score > bestScore)
            {
                bestScore = score;
                best = e;
            }
        }
        return best;
    }

    public static void CastBestSpell(BattleSim sim, Alliance aiSide)
    {
        // Take the spells in turn, saving up for the next one instead of repeating the cheapest.
        var spells = SpellBook.ForAlliance(aiSide);
        var plan = sim.AiMemory.GetPlan(aiSide);
        for (int turn = 0; turn < spells.Count; turn++)
        {
            int spellIndex = (plan.NextSpellIndex + turn) % spells.Count;
            var sp = spells[spellIndex];
            if (sim.SpellCooldown(aiSide, sp.Id) > 0f) continue;

            SquadState? target = null;
            if (sp.Id == "ah_raise_muddead")
            {
                target = sim.Squads
                    .Where(s => s.Side == aiSide && s.IsCombatEffective && s.AliveModels < s.Def.ModelCount)
                    .OrderByDescending(s => s.Def.Has(UnitTrait.DreadUndying) ? 1 : 0)
                    .ThenBy(s => (float)s.AliveModels / s.Def.ModelCount)
                    .FirstOrDefault();
            }
            else if (sp.Id == "de_viridian_barrage")
            {
                target = sim.Squads
                    .Where(s => s.Side != aiSide && s.IsCombatEffective)
                    .OrderByDescending(s => (s.Def.Armor >= 40 ? 25 : 0) + sim.Squads.Count(o => o.Side != aiSide && o.IsCombatEffective && o.Position.DistanceTo(s.Position) <= sp.Radius) * 10)
                    .FirstOrDefault();
            }
            else if (sp.TargetKind == SpellTargetKind.FriendlyArea)
            {
                target = sim.Squads
                    .Where(s => s.Side == aiSide && s.IsCombatEffective && (s.TotalHp < s.Def.TotalHp * 0.9f || s.Suppression >= 25f))
                    .OrderByDescending(s => sim.Squads.Count(o => o.Side == aiSide && o.IsCombatEffective && o.Position.DistanceTo(s.Position) <= sp.Radius))
                    .FirstOrDefault();
            }
            else
            {
                target = sim.Squads
                    .Where(s => s.Side != aiSide && s.IsCombatEffective)
                    .OrderByDescending(s => sim.Squads.Count(o => o.Side != aiSide && o.IsCombatEffective && o.Position.DistanceTo(s.Position) <= sp.Radius) * 10 + s.AliveModels)
                    .FirstOrDefault();
            }

            if (target is not null)
            {
                if (sim.TryCastSpell(aiSide, sp.Id, target.Position)) plan.NextSpellIndex = spellIndex + 1;
                break;
            }
        }
    }
}
