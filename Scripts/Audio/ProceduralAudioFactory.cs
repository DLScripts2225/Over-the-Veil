using Godot;

namespace OverTheVeil.Audio;

/// <summary>Loads Assets/Audio/&lt;id&gt;.{ogg,wav} if present, otherwise synthesizes 16-bit PCM placeholders.</summary>
public static class ProceduralAudioFactory
{
    private const int SampleRate = 22050;

    public static AudioStream LoadOrSynthesize(string id) =>
        LoadFile(id) ?? (SoundIds.Cues.Contains(id) ? FromPcm(Score.Cue(id), stereo: false, loop: false) : Synthesize(id));

    public static AudioStreamWav FromPcm(byte[] pcm, bool stereo, bool loop) => new()
    {
        Format = AudioStreamWav.FormatEnum.Format16Bits,
        MixRate = SynthTrack.SampleRate,
        Stereo = stereo,
        Data = pcm,
        LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled,
        LoopEnd = loop ? pcm.Length / (stereo ? 4 : 2) : 0,
    };

    /// <summary>A recording in Assets/Audio takes the place of the synthesized sound.</summary>
    public static AudioStream? LoadFile(string id)
    {
        try
        {
            string ogg = ProjectSettings.GlobalizePath("res://" + SoundIds.RelativeOggPath(id));
            if (System.IO.File.Exists(ogg))
                return AudioStreamOggVorbis.LoadFromFile(ogg);

            string wav = ProjectSettings.GlobalizePath("res://" + SoundIds.RelativeWavPath(id));
            if (System.IO.File.Exists(wav))
                return AudioStreamWav.LoadFromFile(wav);
        }
        catch
        {
            // Fall back to synthesized placeholder if an external file fails to load
        }
        return null;
    }

    private static AudioStreamWav Synthesize(string id)
    {
        float duration = id switch
        {
            SoundIds.UiClick => 0.05f,
            SoundIds.RifleVolley => 0.18f,
            SoundIds.MgBurst => 0.32f,
            SoundIds.ArtilleryFire => 0.65f,
            SoundIds.ArtilleryImpact => 0.85f,
            SoundIds.AmbientWarRoom => 3.0f,
            SoundIds.AmbientTrench => 4.0f,
            _ => 0.70f,
        };

        int count = Math.Max(1, (int)(SampleRate * duration));
        var pcm = new byte[count * 2];
        var rng = new Random(id.GetHashCode());
        float lp = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / SampleRate;
            float u = (float)i / count;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            float sample = id switch
            {
                SoundIds.UiClick => (MathF.Sin(2f * MathF.PI * 900f * t) + 0.5f * MathF.Sin(2f * MathF.PI * 1800f * t)) * MathF.Exp(-t * 95f) * 0.45f,
                SoundIds.RifleVolley => (noise * 0.65f + MathF.Sin(2f * MathF.PI * 160f * t) * 0.4f) * MathF.Exp(-t * 24f) * 0.7f,
                SoundIds.MgBurst => SynthesizeMg(t, noise),
                SoundIds.ArtilleryFire => SynthesizeArtilleryFire(t, noise, ref lp),
                SoundIds.ArtilleryImpact => SynthesizeImpact(t, noise, ref lp),
                SoundIds.AmbientWarRoom => SynthesizeWarRoom(t, u),
                SoundIds.AmbientTrench => SynthesizeTrenchWind(t, u, noise, ref lp),
                _ => SynthesizeSpell(id, t, u, noise, ref lp),
            };

            short s = (short)Math.Clamp(sample * 32767f, short.MinValue, short.MaxValue);
            pcm[i * 2] = (byte)(s & 0xFF);
            pcm[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
        }

        bool loop = id is SoundIds.AmbientWarRoom or SoundIds.AmbientTrench;
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            Stereo = false,
            Data = pcm,
            LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled,
            LoopBegin = 0,
            LoopEnd = loop ? count : 0,
        };
    }

    private static float SynthesizeMg(float t, float noise)
    {
        float local = t % 0.075f;
        float env = MathF.Exp(-local * 45f);
        return (noise * 0.7f + MathF.Sin(2f * MathF.PI * 210f * local) * 0.35f) * env * 0.65f;
    }

    private static float SynthesizeArtilleryFire(float t, float noise, ref float lp)
    {
        lp = lp * 0.88f + noise * 0.12f;
        float freq = Mathf.Lerp(65f, 32f, Math.Min(1f, t / 0.5f));
        float boom = MathF.Sin(2f * MathF.PI * freq * t) * MathF.Exp(-t * 4.5f);
        return (boom * 0.75f + lp * MathF.Exp(-t * 6f) * 0.8f) * 0.8f;
    }

    private static float SynthesizeImpact(float t, float noise, ref float lp)
    {
        lp = lp * 0.85f + noise * 0.15f;
        float sub = MathF.Sin(2f * MathF.PI * 48f * t) * MathF.Exp(-t * 3.8f);
        float crackle = noise * MathF.Exp(-t * 9f) * 0.45f;
        return (sub * 0.65f + lp * MathF.Exp(-t * 3.2f) * 0.7f + crackle) * 0.8f;
    }

    private static float SynthesizeWarRoom(float t, float u)
    {
        float fade = MathF.Sin(MathF.PI * Math.Clamp(u, 0f, 1f)); // smooth loop envelope
        float hum = MathF.Sin(2f * MathF.PI * 55f * t) * 0.08f + MathF.Sin(2f * MathF.PI * 110f * t) * 0.04f;
        float tickPhase = t % 1.0f;
        float tick = tickPhase < 0.02f ? MathF.Sin(2f * MathF.PI * 1200f * tickPhase) * MathF.Exp(-tickPhase * 180f) * 0.09f : 0f;
        return (hum * (0.6f + 0.4f * fade) + tick) * 0.65f;
    }

    private static float SynthesizeTrenchWind(float t, float u, float noise, ref float lp)
    {
        lp = lp * 0.96f + noise * 0.04f;
        float gust = 0.55f + 0.45f * MathF.Sin(2f * MathF.PI * 0.25f * t);
        float rumble = MathF.Sin(2f * MathF.PI * 42f * t) * 0.05f * (0.5f + 0.5f * MathF.Sin(2f * MathF.PI * 0.5f * t));
        float seam = MathF.Sin(MathF.PI * u);
        return (lp * 1.4f * gust * (0.4f + 0.6f * seam) + rumble) * 0.7f;
    }

    private static float SynthesizeSpell(string id, float t, float u, float noise, ref float lp)
    {
        float env = MathF.Sin(MathF.PI * Math.Min(1f, u / 0.15f)) * MathF.Exp(-t * 3.2f);
        lp = lp * 0.90f + noise * 0.10f;
        return id switch
        {
            SoundIds.SpellAegis or SoundIds.SpellFlare =>
                (MathF.Sin(2f * MathF.PI * 440f * t) + 0.6f * MathF.Sin(2f * MathF.PI * 660f * t) + 0.35f * MathF.Sin(2f * MathF.PI * 880f * t)) * env * 0.28f,
            SoundIds.SpellMist or SoundIds.SpellArc =>
                (lp * 0.9f + MathF.Sin(2f * MathF.PI * (600f + 420f * u) * t) * 0.35f) * env * 0.55f,
            SoundIds.SpellViridian or SoundIds.SpellHex =>
                (MathF.Sin(2f * MathF.PI * (180f - 70f * u) * t) * 0.5f + lp * 0.7f) * env * 0.55f,
            _ =>
                (MathF.Sin(2f * MathF.PI * 110f * t) * 0.6f + MathF.Sin(2f * MathF.PI * 165f * t) * 0.4f) * env * 0.55f,
        };
    }
}
