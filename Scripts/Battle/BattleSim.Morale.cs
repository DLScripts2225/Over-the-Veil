namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

// Casualty hooks, morale and suppression.
public sealed partial class BattleSim
{
    /// <summary>Unified casualty hook: updates Aether gain, morale shock, and attacker Assault Momentum drain.</summary>
    public void OnModelsLost(SquadState squad, int modelsLost)
    {
        if (modelsLost <= 0) return;
        Aether.OnModelsLost(squad.Side, modelsLost, squad.Def.Has(UnitTrait.MassConscription));
        ApplyCasualtyMoraleShock(squad, modelsLost);
        if (squad.Side == Setup.AttackerAlliance)
        {
            float drain = ((float)modelsLost / Math.Max(1, squad.Def.ModelCount))
                * Rules.MomentumPerRegiment
                * Rules.CasualtyDrainMultiplier;
            AssaultMomentum = Math.Max(0f, AssaultMomentum - drain);
        }
    }

    public void ApplyCasualtyMoraleShock(SquadState sq, int modelsLost)
    {
        if (modelsLost <= 0 || sq.Def.IsUnbreakable || sq.IsRouted) return;
        float mult = sq.Def.Has(UnitTrait.FierceResolve) ? 0.65f : 1f;
        sq.Morale = Math.Max(0f, sq.Morale - Rules.CasualtyMoraleShock * modelsLost / sq.StartingModels * mult);
        if (sq.Morale <= 0f)
        {
            sq.IsRouted = true;
            AiMemory.GetPlan(sq.Side).HasAnyUrgent = true;
            SlotPlanner.Release(sq.Id);
            CancelDigHastyTrench(sq);
            LeaveTrench(sq);
        }
    }

    private void UpdateMoraleAndSuppression(float dt)
    {
        foreach (var s in Squads)
        {
            if (!s.IsAlive) continue;
            float supDecay = s.CurrentCover switch
            {
                CoverState.Trench or CoverState.Pillbox or CoverState.BreachedPillbox => 9f,
                CoverState.HastyTrench => 7.5f,
                CoverState.Crater => 7f,
                _ => 5f,
            };
            s.Suppression = Math.Max(0f, s.Suppression - supDecay * dt);
            if (s.Def.IsUnbreakable) continue;

            // Routed units can rally when they reach rear safety or Aegis with low suppression
            if (s.IsRouted)
            {
                bool safeDistance = true;
                for (int j = 0; j < Squads.Count; j++)
                {
                    var e = Squads[j];
                    if (e.Side == s.Side || !e.IsCombatEffective) continue;
                    float edx = e.Position.X - s.Position.X;
                    float edz = e.Position.Z - s.Position.Z;
                    if (edx * edx + edz * edz < 256f)
                    {
                        safeDistance = false;
                        break;
                    }
                }
                if (s.Suppression < 25f && (safeDistance || s.AegisTimer > 0f))
                {
                    s.Morale = Math.Min(s.Def.Morale, s.Morale + 4.0f * dt);
                    if (s.Morale >= s.Def.Morale * 0.35f)
                        s.IsRouted = false;
                }
                continue;
            }

            float drain = s.Suppression * Rules.SuppressionMoraleDrain;
            float fear = 0f; // the worst thing in sight, not the sum of them
            foreach (var enemy in Squads)
            {
                if (enemy.Side == s.Side || !enemy.IsCombatEffective) continue;
                float d = s.Position.DistanceTo(enemy.Position);
                float auraRange = enemy.Def.Has(UnitTrait.ColossusTerror) ? 14f : 10f;
                if (d < auraRange)
                {
                    float f = enemy.Def.Has(UnitTrait.ColossusTerror) ? Rules.ColossusFear
                        : enemy.Def.Has(UnitTrait.Terror) || enemy.Def.Has(UnitTrait.DreadUndying) ? Rules.UndyingFear
                        : enemy.Def.Has(UnitTrait.Dread) ? Rules.DreadFear : 0f;
                    fear = MathF.Max(fear, f);
                }
            }
            drain += fear;
            if (s.Def.Has(UnitTrait.FierceResolve)) drain *= 0.65f;

            float recovery = s.IsInTrench ? 3.5f : Rules.OpenMoraleRecovery;
            s.Morale = Math.Clamp(s.Morale + (recovery - drain) * dt, 0f, s.Def.Morale);
            if (s.Morale <= 0f)
            {
                s.IsRouted = true;
                CancelDigHastyTrench(s);
                LeaveTrench(s);
            }
        }
    }
}
