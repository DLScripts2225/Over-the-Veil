using System;
using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Drawn-only motion for the single-model heavy units (Prague Golem, Mark IV). The simulation's facing
/// flickers by a few degrees tick to tick while steering, which a 4 m tall model turns into a visible
/// wobble, so the model turns towards its direction of travel through a damped spring instead. The golem
/// gets a heavy stomping gait; the tank gets a lagging suspension and surge pitch. Nothing here feeds back
/// into the simulation.
/// </summary>
public sealed class HeavyUnitMotion
{
    private readonly bool _golem;
    private readonly float _stepLength;
    private bool _init;
    private float _yaw, _yawVel;
    private float _y, _yVel;
    private float _pitch, _roll, _pitchVel, _rollVel;
    private float _gaitAmp, _phase, _prevSpeed, _surge;

    /// <summary>Raised on each golem footfall with the foot's world position and stride strength (0..1).</summary>
    public Action<Vector3, float>? OnFootfall;

    /// <summary>Distance the tracks have rolled, for scrolling the tread cleats.</summary>
    public float TrackTravel { get; private set; }

    /// <summary>The drawn heading, radians.</summary>
    public float Yaw => _yaw;

    /// <summary>Smoothed ground speed, m/s.</summary>
    public float Speed { get; private set; }

    public HeavyUnitMotion(bool golem)
    {
        _golem = golem;
        _stepLength = golem ? 1.7f : 0f;
    }

    /// <summary>The model's drawn transform for this frame.</summary>
    public Transform3D Step(SquadState squad, Vector2 pos, float simYaw, float dt, float t)
    {
        float groundY = TerrainTextures.SampleHeight(pos.X, pos.Y);
        float speed = squad.Velocity.Length;
        float targetYaw = speed > 0.45f ? MathF.Atan2(squad.Velocity.X, squad.Velocity.Z) : simYaw;
        if (!_init)
        {
            _init = true;
            _yaw = targetYaw;
            _y = groundY;
            Speed = speed;
            _prevSpeed = speed;
        }

        if (dt > 0f)
        {
            Speed += (speed - Speed) * (1f - MathF.Exp(-5f * dt));
            float err = Mathf.Wrap(targetYaw - _yaw, -Mathf.Pi, Mathf.Pi);
            float maxTurn = _golem ? 1.6f : 1.1f; // rad/s
            float from = _yaw;
            Spring(ref _yaw, ref _yawVel, _yaw + err, _golem ? 5f : 3.6f, dt);
            _yaw = from + Math.Clamp(_yaw - from, -maxTurn * dt, maxTurn * dt);
            _yawVel = Math.Clamp(_yawVel, -maxTurn, maxTurn);
            _yaw = Mathf.Wrap(_yaw, -Mathf.Pi, Mathf.Pi);
            Spring(ref _y, ref _yVel, groundY, _golem ? 9f : 6.5f, dt);
        }

        return _golem ? Golem(squad, pos, dt, t) : Tank(pos, dt, t);
    }

    private Transform3D Golem(SquadState squad, Vector2 pos, float dt, float t)
    {
        float ratio = Math.Clamp(Speed / Math.Max(1f, squad.Def.Speed), 0f, 1.2f);
        if (dt > 0f)
        {
            _gaitAmp += (ratio - _gaitAmp) * (1f - MathF.Exp(-3f * dt));
            int before = (int)MathF.Floor(_phase / Mathf.Pi);
            _phase += Speed * dt / _stepLength * Mathf.Pi;
            int after = (int)MathF.Floor(_phase / Mathf.Pi);
            if (after != before && _gaitAmp > 0.25f)
            {
                float side = (after & 1) == 0 ? -1f : 1f;
                var footSide = new Vector3(MathF.Cos(_yaw), 0f, -MathF.Sin(_yaw));
                var foot = new Vector3(pos.X, _y, pos.Y) + footSide * (0.55f * side);
                OnFootfall?.Invoke(foot, Math.Min(1f, _gaitAmp));
            }
        }

        float a = _gaitAmp;
        float u = _phase % Mathf.Pi;                    // 0 at a footfall, π at the next
        float lift = MathF.Pow(MathF.Sin(u), 0.8f);     // body rises over the planted leg
        float impact = MathF.Exp(-u * 7f);              // and sags as the next foot lands
        float bob = (0.16f * lift - 0.07f * impact) * a;
        float sway = MathF.Sin(_phase);                 // weight onto the stance leg, alternating
        float roll = 0.075f * a * sway;
        float twist = 0.05f * a * MathF.Sin(_phase + 0.6f);
        float pitch = 0.07f * a + 0.03f * a * impact;   // leans into the march, nods on impact
        float lateral = 0.12f * a * sway;

        float idle = 1f - Math.Clamp(a * 3f, 0f, 1f);   // slow heaving breath when standing
        bob += idle * 0.035f * MathF.Sin(t * 0.9f);
        roll += idle * 0.018f * MathF.Sin(t * 0.55f + 1.1f);

        float yaw = _yaw + twist;
        var basis = Basis.FromEuler(new Vector3(pitch, yaw, roll));
        var right = new Vector3(MathF.Cos(_yaw), 0f, -MathF.Sin(_yaw));
        var origin = new Vector3(pos.X, _y + bob, pos.Y) + right * lateral;
        return new Transform3D(basis, origin);
    }

    private Transform3D Tank(Vector2 pos, float dt, float t)
    {
        var (tPitch, tRoll) = MarkIvTankVisuals.ComputeTerrainPitchRoll(pos.X, pos.Y, _yaw);
        if (dt > 0f)
        {
            TrackTravel += Speed * dt;
            float accel = (Speed - _prevSpeed) / dt;
            _prevSpeed = Speed;
            _surge += (Math.Clamp(accel, -3f, 3f) * -0.018f - _surge) * (1f - MathF.Exp(-4f * dt)); // nose lifts pulling away, dips braking
            Spring(ref _pitch, ref _pitchVel, tPitch + _surge, 5.5f, dt, 0.75f);
            Spring(ref _roll, ref _rollVel, tRoll, 6f, dt, 0.7f);
        }
        float moving = Math.Clamp(Speed / 1.2f, 0f, 1f);
        float rumble = (0.004f + 0.006f * moving) * MathF.Sin(t * 41f) + 0.003f * moving * MathF.Sin(t * 23f + 0.7f);
        float rock = 0.012f * moving * MathF.Sin(TrackTravel * 2.3f); // track plates rolling under the hull
        var basis = Basis.FromEuler(new Vector3(_pitch + rock, _yaw, _roll + rumble * 0.6f));
        return new Transform3D(basis, new Vector3(pos.X, _y + rumble, pos.Y));
    }

    /// <summary>Damped spring towards <paramref name="target"/> (zeta 1 = critically damped).</summary>
    private static void Spring(ref float x, ref float v, float target, float omega, float dt, float zeta = 1f)
    {
        float f = 1f + 2f * dt * zeta * omega;
        float oo = omega * omega, hoo = dt * oo, hhoo = dt * hoo;
        float det = 1f / (f + hhoo);
        float nx = (f * x + dt * v + hhoo * target) * det;
        v = (v + hoo * (target - x)) * det;
        x = nx;
    }
}
