namespace OverTheVeil.Audio;

/// <summary>
/// A stereo buffer with a few instruments that can be laid into it. Pure C#, and the same every time.
/// In a looping track whatever rings past the end carries on at the start, so the loop has no seam.
/// </summary>
public sealed class SynthTrack
{
    public const int SampleRate = 22050;
    private const float Tau = 2f * MathF.PI;

    private readonly float[] _left, _right;
    private readonly bool _loops;
    private readonly Random _rng;

    public SynthTrack(float seconds, bool loops, int seed)
    {
        int n = (int)(seconds * SampleRate);
        (_left, _right, _loops, _rng) = (new float[n], new float[n], loops, new Random(seed));
    }

    public int Length => _left.Length;

    private float Noise() => (float)_rng.NextDouble() * 2f - 1f;

    private void Add(float start, float seconds, float pan, Func<float, float, float> voice)
    {
        int s = (int)(start * SampleRate), n = (int)(seconds * SampleRate);
        float gl = MathF.Cos((pan + 1f) * MathF.PI / 4f), gr = MathF.Sin((pan + 1f) * MathF.PI / 4f);
        for (int i = 0; i < n; i++)
        {
            int k = s + i;
            if (_loops) k %= Length;
            else if (k >= Length) return;
            float v = voice((float)i / SampleRate, (float)i / n);
            _left[k] += v * gl;
            _right[k] += v * gr;
        }
    }

    /// <summary>A soft string note that swells and fades.</summary>
    public void Strings(float at, float seconds, float hz, float gain, float pan = 0f) => Add(at, seconds, pan, (t, p) =>
    {
        float env = MathF.Min(1f, p / 0.25f) * MathF.Min(1f, (1f - p) / 0.35f);
        float w = Tau * hz * t + 0.012f * hz / 5f * MathF.Sin(Tau * 4.6f * t);
        return gain * env * (MathF.Sin(w) + 0.5f * MathF.Sin(w * 1.004f) + 0.32f * MathF.Sin(2f * w) + 0.14f * MathF.Sin(3f * w)) * 0.5f;
    });

    /// <summary>A struck string, like an old upright piano.</summary>
    public void Piano(float at, float hz, float gain, float pan = 0f) => Add(at, 3.2f, pan, (t, p) =>
    {
        float w = Tau * hz * t;
        float tone = MathF.Sin(w) * MathF.Exp(-t * 1.5f) + 0.45f * MathF.Sin(2.002f * w) * MathF.Exp(-t * 2.6f) + 0.2f * MathF.Sin(3.006f * w) * MathF.Exp(-t * 4.5f);
        return gain * tone * MathF.Min(1f, t / 0.006f) * MathF.Min(1f, (1f - p) / 0.1f);
    });

    /// <summary>Detuned saws through a low-pass that opens with the note.</summary>
    public void Brass(float at, float seconds, float hz, float gain, float pan = 0f, float attack = 0.12f)
    {
        float a = 0f, b = 0.3f, c = 0.7f, l1 = 0f, l2 = 0f;
        Add(at, seconds, pan, (t, p) =>
        {
            a = (a + hz * 0.995f / SampleRate) % 1f;
            b = (b + hz / SampleRate) % 1f;
            c = (c + hz * 1.005f / SampleRate) % 1f;
            float saw = (2f * (a + b + c) - 3f) / 3f;
            float env = MathF.Min(1f, t / attack) * MathF.Pow(1f - p, 0.7f);
            float open = 0.05f + 0.24f * env;
            l1 += open * (saw - l1);
            l2 += open * (l1 - l2);
            return gain * l2 * env;
        });
    }

    public void Drum(float at, float gain, float pan = 0f)
    {
        float lp = 0f;
        Add(at, 0.9f, pan, (t, _) =>
        {
            lp += 0.22f * (Noise() - lp);
            return gain * (MathF.Sin(Tau * (46f * t - 2.5f * MathF.Exp(-t * 28f))) * MathF.Exp(-t * 5.5f) + lp * 1.3f * MathF.Exp(-t * 30f));
        });
    }

    /// <summary>A snare played with loose wires.</summary>
    public void Snare(float at, float gain, float pan = 0f)
    {
        float lp = 0f;
        Add(at, 0.22f, pan, (t, _) =>
        {
            float n = Noise();
            lp += 0.3f * (n - lp);
            return gain * ((n - lp) * 0.7f + MathF.Sin(Tau * 185f * t) * 0.4f) * MathF.Exp(-t * 26f);
        });
    }

    /// <summary>A deep hit with a long tail.</summary>
    public void Boom(float at, float gain)
    {
        float lp = 0f;
        Add(at, 2.6f, 0f, (t, p) =>
        {
            lp += 0.08f * (Noise() - lp);
            float w = Tau * (30f * t - 50f / 6f * MathF.Exp(-t * 6f));
            return gain * (MathF.Sin(w) * MathF.Exp(-t * 1.6f) + lp * 1.8f * MathF.Exp(-t * 2.4f)) * MathF.Min(1f, (1f - p) / 0.1f);
        });
    }

    /// <summary>A struck bell: partials that are not quite in tune with each other.</summary>
    public void Bell(float at, float seconds, float hz, float gain, float pan = 0f) => Add(at, seconds, pan, (t, p) =>
    {
        float w = Tau * hz * t, k = 4f / seconds;
        return gain * (MathF.Sin(w) * MathF.Exp(-t * k) + 0.5f * MathF.Sin(2.76f * w) * MathF.Exp(-t * k * 1.8f) + 0.25f * MathF.Sin(5.4f * w) * MathF.Exp(-t * k * 3f))
            * MathF.Min(1f, t / 0.003f) * MathF.Min(1f, (1f - p) / 0.08f);
    });

    /// <summary>An officer's whistle: two close tones and a rolling pea.</summary>
    public void Whistle(float at, float seconds, float gain)
    {
        float a = 0f, b = 0f;
        Add(at, seconds, 0f, (t, p) =>
        {
            float bend = 1f - 0.05f * MathF.Exp(-t * 18f), trill = 0.65f + 0.35f * MathF.Sin(Tau * 34f * t);
            a += Tau * 2350f * bend / SampleRate;
            b += Tau * 2510f * bend / SampleRate;
            return gain * (MathF.Sin(a) + 0.7f * MathF.Sin(b) + 0.15f * Noise()) * trill * MathF.Min(1f, t / 0.03f) * MathF.Min(1f, (1f - p) / 0.12f);
        });
    }

    /// <summary>Soft-clips, brings the loudest moment to <paramref name="peak"/> and writes 16-bit samples.</summary>
    public byte[] ToPcm16(bool stereo, float peak)
    {
        float max = 0.0001f;
        for (int i = 0; i < Length; i++)
        {
            (_left[i], _right[i]) = (MathF.Tanh(_left[i]), MathF.Tanh(_right[i]));
            if (!stereo) _left[i] = _right[i] = (_left[i] + _right[i]) * 0.5f;
            max = MathF.Max(max, MathF.Max(MathF.Abs(_left[i]), MathF.Abs(_right[i])));
        }
        var pcm = new byte[Length * (stereo ? 4 : 2)];
        int at = 0;
        void Write(float v)
        {
            short s = (short)(v / max * peak * short.MaxValue);
            pcm[at++] = (byte)s;
            pcm[at++] = (byte)(s >> 8);
        }
        for (int i = 0; i < Length; i++)
        {
            Write(_left[i]);
            if (stereo) Write(_right[i]);
        }
        return pcm;
    }
}
