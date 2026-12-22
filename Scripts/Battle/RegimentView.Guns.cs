using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>Squads that are more than men on foot: artillery with its crews, machine guns and cavalry.</summary>
public partial class RegimentView
{
    private const int MenPerMachineGun = 3;
    private const float WalkStep = 0.9f, GallopStep = 2.2f; // half a horse's stride, as in mounted.py
    private GunBatteryView? _guns;
    private MachineGunView? _machineGuns;
    private float[] _ridePhase = Array.Empty<float>();

    private bool IsGunner(int man) => _machineGuns is not null && man % MenPerMachineGun == 0;

    /// <summary>Sets up the guns, if this squad has any, and gives each room for its crew.</summary>
    private void SpaceOutGuns(UnitDefinition def)
    {
        _ridePhase = new float[def.ModelCount];
        for (int i = 0; i < _ridePhase.Length; i++) _ridePhase[i] = i * 0.37f;
        if (def.VisualTag == "gb_mg" && SkinnedSoldiers.Has(def) && MachineModels.Piece("vickers", "body") is not null)
            AddChild(_machineGuns = new MachineGunView((def.ModelCount + MenPerMachineGun - 1) / MenPerMachineGun));
        _guns = def.Has(UnitTrait.Artillery) ? GunBatteryView.For(def) : null;
        if (_guns is null) return;
        AddChild(_guns);
        for (int i = 0; i < _openSlots.Length; i++)
            _openSlots[i] = _openSlots[i] with { X = _openSlots[i].X * 1.45f, Z = _openSlots[i].Z * 1.7f, Yaw = _openSlots[i].Yaw * 0.4f };
    }

    private void SyncGuns(float dt, int alive, float yaw, float speed, Basis facing, bool sampleHeights)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            if (i < alive)
            {
                var offset = facing * new Vector3(_interpSlotX[i], 0f, _interpSlotZ[i]);
                float x = _visualPos.X + offset.X, z = _visualPos.Y + offset.Z;
                if (sampleHeights) _slotY[i] = TerrainTextures.SampleHeight(x, z);
                _soldierWorldPos[i] = new Vector3(x, _slotY[i], z);
                _guns!.Serve(i, _soldierWorldPos[i], yaw + _slots[i].Yaw, speed, _feedback.GetRecoil01(i), dt);
                if (_shadowStart >= 0)
                {
                    _shadowPool?.SetShadow(_shadowStart + i, _soldierWorldPos[i], 1.25f, 1.45f, yaw, 0.72f);
                    _shadowVisible[i] = true;
                }
            }
            else if (_fallen[i])
            {
                _guns!.Wreck(i, _fallenPos[i], _fallenYaw[i], dt);
            }
            else
            {
                _guns!.Hide(i);
            }
        }
    }

    /// <summary>Shader values for a man in a skinned squad, moving the machine gun along with its gunner.</summary>
    private Color PoseOfMan(int i, in DrawnSoldier pose, IndividualSoldier sol, float recoil, float flinch, float dt)
    {
        if (_isMounted)
        {
            sol.DownWeight = sol.CrouchWeight = 0f; // riders neither kneel nor hide
            if (sol.Speed > 0.4f) sol.AimWeight = 0f;
        }
        else if (IsGunner(i))
        {
            bool still = sol.Speed < 0.3f;
            _machineGuns!.Follow(i / MenPerMachineGun, _soldierWorldPos[i], pose.Heading, still, Squad.IsInTrench, recoil, dt);
            if (still && !Squad.IsInTrench)
            {
                sol.DownWeight = MachineGunView.GunnerPosture;
                sol.AimWeight = 1f;
            }
            return SkinnedSoldiers.LivingPose(pose, sol, recoil * 0.4f, flinch);
        }
        return SkinnedSoldiers.LivingPose(pose, sol, recoil, flinch, _feedback.GetStab01(i));
    }

    /// <summary>Horses need more room than men and take far longer strides. Moves the rider's place and returns his gait.</summary>
    private DrawnSoldier Ride(int i, in DrawnSoldier pose, float speed, float dt)
    {
        float sin = MathF.Sin(_visualYaw), cos = MathF.Cos(_visualYaw);
        float dx = pose.X - _visualPos.X, dz = pose.Z - _visualPos.Y;
        float ahead = (dx * sin + dz * cos) * 2.6f, aside = (dx * cos - dz * sin) * 1.35f;
        float x = _visualPos.X + ahead * sin + aside * cos, z = _visualPos.Y + ahead * cos - aside * sin;
        _soldierWorldPos[i] = new Vector3(x, TerrainTextures.SampleHeight(x, z), z);

        float step = speed <= 2.2f ? WalkStep * Math.Clamp(speed / 0.8f, 0f, 1f) : Mathf.Lerp(WalkStep, GallopStep, Math.Clamp((speed - 2.2f) / 2.4f, 0f, 1f));
        _ridePhase[i] = Mathf.PosMod(_ridePhase[i] + speed * dt / (2f * MathF.Max(step, 0.5f)), 1f);
        return pose with { X = x, Y = _soldierWorldPos[i].Y, Z = z, StridePhase = _ridePhase[i] * Mathf.Tau, StepLength = step };
    }
}
