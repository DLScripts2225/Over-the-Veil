namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

// Capture points, victory checks and the battle outcome.
public sealed partial class BattleSim
{
    public const float AetherPerSectorPerSecond = 0.15f;

    private float _attackersBrokenFor;

    private void UpdateObjectives(float dt)
    {
        int atkHeld = 0, defHeld = 0;
        float radius = Rules.CaptureZoneRadius;

        foreach (var obj in Objectives)
        {
            // Routing squads have IsCombatEffective == false and never contest or hold a sector.
            int atk = 0, def = 0;
            float radiusSq = radius * radius;
            for (int j = 0; j < Squads.Count; j++)
            {
                var s = Squads[j];
                bool defends = s.Side == Setup.DefenderAlliance;
                if (!s.IsCombatEffective || !(defends ? s.BarsGround : s.Def.CanHoldGround)) continue;
                float odx = s.Position.X - obj.Position.X;
                float odz = s.Position.Z - obj.Position.Z;
                if (odx * odx + odz * odz > radiusSq) continue;
                if (s.Side == Setup.AttackerAlliance) atk++;
                else if (defends) def++;
            }
            obj.AttackersInZone = atk;
            obj.DefendersInZone = def;

            float duration = Math.Max(1f, obj.Kind == ObjectiveKind.CommandTrench
                ? Rules.CommandTrenchCaptureSeconds
                : Rules.FrontSectorCaptureSeconds);

            if (atk > def)
            {
                if (obj.CaptureProgress < 1f || obj.Controller != Setup.AttackerAlliance)
                {
                    obj.CaptureProgress = Math.Min(1f, obj.CaptureProgress + dt / duration);
                    if (obj.CaptureProgress >= 1f)
                    {
                        if (obj.Controller != Setup.AttackerAlliance)
                        {
                            obj.Controller = Setup.AttackerAlliance;
                            if (obj.Kind == ObjectiveKind.FrontSector && !obj.BreakthroughRefundClaimed)
                            {
                                obj.BreakthroughRefundClaimed = true;
                                float refund = StartingAssaultMomentum * Rules.BreakthroughRefundRatio;
                                AssaultMomentum = Math.Min(StartingAssaultMomentum, AssaultMomentum + refund);
                                BreakthroughRefundTriggered?.Invoke(obj, refund);
                            }
                        }
                        obj.CaptureState = ObjectiveCaptureState.Held;
                    }
                    else
                    {
                        obj.CaptureState = ObjectiveCaptureState.Capturing;
                    }
                }
                else
                {
                    obj.CaptureState = ObjectiveCaptureState.Held;
                }
            }
            else if (atk > 0 && def >= atk)
            {
                // Equal or greater defender presence pauses capture progress without resetting it.
                obj.CaptureState = ObjectiveCaptureState.Contested;
            }
            else if (atk == 0 && def > 0 && obj.Controller == Setup.AttackerAlliance)
            {
                obj.CaptureProgress = Math.Max(0f, obj.CaptureProgress - dt / duration);
                if (obj.CaptureProgress <= 0f)
                {
                    obj.Controller = Setup.DefenderAlliance;
                    obj.CaptureState = ObjectiveCaptureState.Held;
                }
                else
                {
                    obj.CaptureState = ObjectiveCaptureState.Reclaiming;
                }
            }
            else
            {
                obj.CaptureState = ObjectiveCaptureState.Held;
            }

            if (obj.Controller == Setup.AttackerAlliance) atkHeld++;
            else if (obj.Controller == Setup.DefenderAlliance) defHeld++;
        }

        if (atkHeld > 0) Aether.Add(Setup.AttackerAlliance, atkHeld * AetherPerSectorPerSecond * dt);
        if (defHeld > 0) Aether.Add(Setup.DefenderAlliance, defHeld * AetherPerSectorPerSecond * dt);
    }

    private void CheckVictory(float dt)
    {
        bool cmdCaptured = false;
        int atkFrontSectors = 0;
        for (int i = 0; i < Objectives.Count; i++)
        {
            var o = Objectives[i];
            if (o.Controller != Setup.AttackerAlliance) continue;
            if (o.Kind == ObjectiveKind.CommandTrench) cmdCaptured = true;
            else if (o.Kind == ObjectiveKind.FrontSector) atkFrontSectors++;
        }

        // Attacker victory conditions
        if (cmdCaptured)
        {
            IsFinished = true;
            Winner = Setup.AttackerAlliance;
            WinReason = "Command Trench Captured";
            return;
        }

        if (atkFrontSectors >= 2)
        {
            IsFinished = true;
            Winner = Setup.AttackerAlliance;
            WinReason = "Trench Sectors Captured";
            return;
        }

        // A side with fresh men still behind it is not broken yet.
        bool defAlive = Reserves.Exists(r => r.Side == Setup.DefenderAlliance && !r.Deployed);
        bool atkAlive = Reserves.Exists(r => r.Side == Setup.AttackerAlliance && !r.Deployed);
        for (int i = 0; i < Squads.Count; i++)
        {
            var s = Squads[i];
            if (!s.IsCombatEffective) continue;
            if (s.Side == Setup.DefenderAlliance) defAlive = true;
            else if (s.Side == Setup.AttackerAlliance && !s.Def.Has(UnitTrait.Artillery)) atkAlive = true;
            if (defAlive && atkAlive) break;
        }

        if (!defAlive)
        {
            IsFinished = true;
            Winner = Setup.AttackerAlliance;
            WinReason = "Defenders Broken";
            return;
        }

        // Defender victory conditions
        if (AssaultMomentum <= 0f)
        {
            IsFinished = true;
            Winner = Setup.DefenderAlliance;
            WinReason = "Assault Momentum Exhausted";
            return;
        }

        _attackersBrokenFor = atkAlive ? 0f : _attackersBrokenFor + dt;
        if (!atkAlive && _attackersBrokenFor >= Rules.RallyGraceSeconds)
        {
            IsFinished = true;
            Winner = Setup.DefenderAlliance;
            WinReason = "Attackers Broken";
            return;
        }

        if (ElapsedTime >= Rules.StalemateTimerSeconds)
        {
            IsFinished = true;
            Winner = Setup.DefenderAlliance;
            WinReason = "Time Expired — Line Held";
        }
    }

    public BattleOutcome BuildOutcome()
    {
        var atkSurv = Squads.Where(s => s.Side == Setup.AttackerAlliance && s.SpecIndex >= 0).OrderBy(s => s.SpecIndex).Select(s => s.AliveModels).ToList();
        var defSurv = Squads.Where(s => s.Side == Setup.DefenderAlliance && s.SpecIndex >= 0).OrderBy(s => s.SpecIndex).Select(s => s.AliveModels).ToList();
        if (Setup.AttackerReserves is not null) atkSurv.AddRange(Reserves.Where(r => r.Side == Setup.AttackerAlliance).Select(r => r.MenLeft));
        if (Setup.DefenderReserves is not null) defSurv.AddRange(Reserves.Where(r => r.Side == Setup.DefenderAlliance).Select(r => r.MenLeft));
        int startingModels = Setup.AttackerMen + Setup.DefenderMen;
        int survivingModels = atkSurv.Sum() + defSurv.Sum();
        int totalModelsLost = Math.Max(0, startingModels - survivingModels);
        bool atkWon = Winner == Setup.AttackerAlliance;
        int winHarvest = Math.Min(20, totalModelsLost / 15);
        int loseHarvest = Math.Min(10, totalModelsLost / 25);
        return new BattleOutcome(
            atkWon,
            atkSurv,
            defSurv,
            Artillery.GetMunitions(Setup.AttackerAlliance),
            Artillery.GetMunitions(Setup.DefenderAlliance),
            WinReason,
            AttackerAetherHarvest: atkWon ? winHarvest : loseHarvest,
            DefenderAetherHarvest: atkWon ? loseHarvest : winHarvest,
            DefenderWorksDamage: DefenderWorksDamage());
    }

    /// <summary>How much of the defender's prepared line is gone, 0 to 1. Trenches dug during the battle do not count.</summary>
    private float DefenderWorksDamage()
    {
        float lost = 0f;
        int count = 0;
        foreach (var t in Trenches)
        {
            if (t.Side != Setup.DefenderAlliance || t.IsHasty) continue;
            count++;
            lost += t.IsDestroyed ? 1f : 1f - Math.Clamp(t.Pillbox?.Integrity ?? t.Integrity, 0f, 1f);
        }
        return count == 0 ? 0f : lost / count;
    }
}
