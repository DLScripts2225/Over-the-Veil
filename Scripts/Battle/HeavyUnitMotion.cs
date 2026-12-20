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
        _stepLength = golem ? 1.55f : 0f;
    }

    /// <summary>The model's drawn transform for this frame.</summary>
    public Transform3D Step(SquadState squad, Vector2 pos, float simYaw, float dt, float t)
    {
        float groundY = _golem ? TerrainTextures.SampleHeight(pos.X, pos.Y) : 0f;
        float speed = squad.Velocity.Length;
        float targetYaw = speed > 0.45f ? MathF.Atan2(squad.Velocity.X, squad.Velocity.Z) : simYaw;
        if (!_init)
        {
            _init = true;
            _yaw = targetYaw;
            _y = _golem ? groundY : TrackSupport(pos, targetYaw).Height;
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
            if (_golem) Spring(ref _y, ref _yVel, groundY, 9f, dt);
        }

        return _golem ? Golem(squad, pos, dt, t) : Tank(pos, dt, t);
    }

    /// <summary>The golem's limb angles for the frame <see cref="Step"/> just drew.</summary>
    public GolemPose Pose { get; private set; } = GolemPose.Rest;

    // A heavy biped: one stride (two steps) per 2π of phase. The body vaults over each planted leg like an
    // inverted pendulum (highest at mid-stance, lowest with both feet down), lists over the stance leg, and
    // the arms counter-swing a beat behind the legs, so it lumbers rather than hops.
    private Transform3D Golem(SquadState squad, Vector2 pos, float dt, float t)
    {
        float ratio = Math.Clamp(Speed / Math.Max(1f, squad.Def.Speed), 0f, 1.2f);
        if (dt > 0f)
        {
            _gaitAmp += (ratio - _gaitAmp) * (1f - MathF.Exp(-2.5f * dt));
            float before = _phase;
            // Cadence rises less than speed: a big creature lengthens its stride before it hurries.
            float stepLen = _stepLength * (0.8f + 0.25f * Math.Min(ratio, 1.2f));
            _phase += Speed * dt / (2f * stepLen) * Mathf.Tau;
            // Heel strikes: left at φ ≡ π/2, right at φ ≡ 3π/2.
            for (int k = (int)MathF.Floor((before - Mathf.Pi * 0.5f) / Mathf.Pi) + 1; k * Mathf.Pi + Mathf.Pi * 0.5f <= _phase; k++)
            {
                if (_gaitAmp < 0.25f) continue;
                float side = (k & 1) == 0 ? -1f : 1f;
                var right = new Vector3(MathF.Cos(_yaw), 0f, -MathF.Sin(_yaw));
                var fwd = new Vector3(MathF.Sin(_yaw), 0f, MathF.Cos(_yaw));
                OnFootfall?.Invoke(new Vector3(pos.X, _y, pos.Y) + right * (0.47f * side) + fwd * 0.6f, Math.Min(1f, _gaitAmp));
            }
            _phase %= Mathf.Tau * 64f;
        }

        float a = _gaitAmp;
        float ph = _phase;
        float s = MathF.Sin(ph), c = MathF.Cos(ph);
        float legSwing = 0.36f * a;                        // ±21° at the hip at full march
        float hipL = legSwing * s, hipR = -legSwing * s;
        // A leg folds its knee while it swings forward (its hip angle rising), and plants nearly straight.
        float kneeL = 0.07f + 0.62f * a * MathF.Pow(Math.Max(0f, c), 1.6f);
        float kneeR = 0.07f + 0.62f * a * MathF.Pow(Math.Max(0f, -c), 1.6f);
        float lag = ph - 0.45f;                            // arms trail the legs
        float armSwing = 0.24f * a;
        float shL = -armSwing * MathF.Sin(lag), shR = armSwing * MathF.Sin(lag);
        float elL = 0.14f + 0.22f * a * Math.Max(0f, MathF.Sin(lag - 0.5f));
        float elR = 0.14f + 0.22f * a * Math.Max(0f, -MathF.Sin(lag - 0.5f));

        float s2 = s * s;                                   // 0 at mid-stance, 1 with both feet down
        float bob = 0.075f * a * (0.5f - s2);
        float stanceL = -c;                                 // +1 while the left leg carries the weight
        float lateral = -0.13f * a * stanceL;               // shift over the stance foot (left is -X)
        float roll = 0.065f * a * stanceL;                  // and list towards it
        float twist = -0.06f * a * s;                       // shoulders turn against the striding hip
        float pitch = 0.09f * a + 0.03f * a * s2;           // leans into the march, nods as each foot lands

        float idle = 1f - Math.Clamp(a * 3f, 0f, 1f);       // slow heaving breath when standing
        float breath = MathF.Sin(t * 0.9f);
        bob += idle * 0.03f * breath;
        roll += idle * 0.015f * MathF.Sin(t * 0.55f + 1.1f);
        shL += idle * 0.03f * breath;
        shR += idle * 0.03f * MathF.Sin(t * 0.9f + 0.7f);

        Pose = new GolemPose(hipL, hipR, kneeL, kneeR, shL, shR, elL, elR);
        var right2 = new Vector3(MathF.Cos(_yaw), 0f, -MathF.Sin(_yaw));
        var basis = Basis.FromEuler(new Vector3(pitch, _yaw + twist, roll));
        return new Transform3D(basis, new Vector3(pos.X, _y + bob, pos.Y) + right2 * lateral);
    }

    private Transform3D Tank(Vector2 pos, float dt, float t)
    {
        var (supportY, tPitch, tRoll) = TrackSupport(pos, _yaw);
        if (dt > 0f)
        {
            Spring(ref _y, ref _yVel, supportY, 6.5f, dt, 0.8f);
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

    private const int TrackSamples = 9;
    private const float TrackHalfLength = 1.9f, TrackHalfGauge = 1.24f;
    private static readonly float[] Zs = new float[TrackSamples], Hs = new float[TrackSamples], Hl = new float[TrackSamples], Hr = new float[TrackSamples];

    /// <summary>
    /// How a rigid tracked hull rests on this ground: the tracks touch only the high points, so the hull lies on
    /// the upper convex hull of the ground under them. Over a trench it bridges the gap on the near and far
    /// lips; its nose only drops once its middle passes the lip, then tips up again as it climbs out.
    /// </summary>
    private static (float Height, float Pitch, float Roll) TrackSupport(Vector2 pos, float yaw)
    {
        float sin = MathF.Sin(yaw), cos = MathF.Cos(yaw);
        for (int i = 0; i < TrackSamples; i++)
        {
            float z = -TrackHalfLength + 2f * TrackHalfLength * i / (TrackSamples - 1);
            Zs[i] = z;
            float cx = pos.X + sin * z, cz = pos.Y + cos * z;
            Hl[i] = TerrainTextures.SampleHeight(cx - cos * TrackHalfGauge, cz + sin * TrackHalfGauge);
            Hr[i] = TerrainTextures.SampleHeight(cx + cos * TrackHalfGauge, cz - sin * TrackHalfGauge);
            Hs[i] = MathF.Max(Hl[i], Hr[i]);
        }
        var (h, slope) = RestingLine(Zs, Hs);
        float left = RestingLine(Zs, Hl).Height, right = RestingLine(Zs, Hr).Height;
        float pitch = Math.Clamp(-MathF.Atan(slope), -0.45f, 0.45f);
        float roll = Math.Clamp(MathF.Atan2(left - right, 2f * TrackHalfGauge), -0.32f, 0.32f);
        return (h, pitch, roll);
    }

    /// <summary>Height at z = 0 and slope of the upper-hull segment of (z, h) that spans the hull's middle.</summary>
    private static (float Height, float Slope) RestingLine(float[] z, float[] h)
    {
        // Upper convex hull (monotone chain, left to right).
        Span<int> hull = stackalloc int[TrackSamples];
        int n = 0;
        for (int i = 0; i < z.Length; i++)
        {
            while (n >= 2)
            {
                int a = hull[n - 2], b = hull[n - 1];
                float cross = (z[b] - z[a]) * (h[i] - h[a]) - (h[b] - h[a]) * (z[i] - z[a]);
                if (cross >= 0f) n--; else break;
            }
            hull[n++] = i;
        }
        for (int k = 0; k < n - 1; k++)
        {
            int a = hull[k], b = hull[k + 1];
            if (z[b] < 0f) continue;
            float slope = (h[b] - h[a]) / (z[b] - z[a]);
            return (h[a] + slope * (0f - z[a]), slope);
        }
        return (h[hull[n - 1]], 0f);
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
