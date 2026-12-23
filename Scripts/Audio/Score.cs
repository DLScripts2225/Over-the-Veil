namespace OverTheVeil.Audio;

/// <summary>The written music and the event cues, played on <see cref="SynthTrack"/>. Pure C#.</summary>
public static class Score
{
    private const float D2 = 73.4f, F2 = 87.3f, G2 = 98f, A2 = 110f, Bb2 = 116.5f, C3 = 130.8f, D3 = 146.8f, E3 = 164.8f, F3 = 174.6f, Gb3 = 185f,
        G3 = 196f, A3 = 220f, Bb3 = 233.1f, C4 = 261.6f, Db4 = 277.2f, D4 = 293.7f, E4 = 329.6f, F4 = 349.2f, Gb4 = 370f, G4 = 392f, A4 = 440f, Bb4 = 466.2f, D5 = 587.3f;

    /// <summary>16-bit mono samples of an event cue.</summary>
    public static byte[] Cue(string id)
    {
        SynthTrack New(float seconds) => new(seconds, loops: false, seed: 1914);
        SynthTrack t;
        switch (id)
        {
            case SoundIds.Victory:
                t = New(4.4f);
                t.Drum(0f, 0.7f);
                t.Brass(0f, 0.35f, D4, 0.5f, attack: 0.03f);
                t.Brass(0.3f, 0.35f, Gb4, 0.5f, attack: 0.03f);
                t.Brass(0.6f, 0.4f, A4, 0.55f, attack: 0.03f);
                t.Drum(0.9f, 0.9f);
                foreach (float hz in new[] { D3, A3, D4, Gb4, A4, D5 }) t.Brass(0.9f, 3.4f, hz, 0.38f, attack: 0.05f);
                for (int i = 0; i < 6; i++) t.Snare(0.45f + i * 0.075f, 0.12f + i * 0.03f);
                return t.ToPcm16(false, 0.75f);
            case SoundIds.Defeat:
                t = New(4.8f);
                t.Boom(0f, 0.8f);
                t.Brass(0f, 1.3f, A3, 0.5f, attack: 0.2f);
                t.Brass(0f, 1.3f, F3, 0.45f, attack: 0.2f);
                t.Brass(1.1f, 1.3f, G3, 0.5f, attack: 0.2f);
                t.Brass(1.1f, 1.3f, E3, 0.45f, attack: 0.2f);
                foreach (float hz in new[] { D2, D3, F3 }) t.Brass(2.2f, 2.5f, hz, 0.55f, attack: 0.25f);
                t.Bell(2.2f, 2.5f, D3, 0.3f);
                return t.ToPcm16(false, 0.7f);
            case SoundIds.SectorTaken:
                t = New(1.7f);
                t.Drum(0f, 0.6f);
                t.Brass(0f, 0.32f, A3, 0.6f, attack: 0.03f);
                t.Brass(0.24f, 1.3f, D4, 0.6f, attack: 0.03f);
                t.Brass(0.24f, 1.3f, Gb3, 0.45f, attack: 0.03f);
                t.Drum(0.24f, 0.7f);
                return t.ToPcm16(false, 0.65f);
            case SoundIds.SectorLost:
                t = New(1.9f);
                t.Boom(0.3f, 0.6f);
                t.Brass(0f, 0.4f, F3, 0.6f, attack: 0.03f);
                t.Brass(0.3f, 1.4f, Bb2, 0.7f, attack: 0.04f);
                t.Brass(0.3f, 1.4f, Db4 / 2f, 0.5f, attack: 0.04f);
                return t.ToPcm16(false, 0.65f);
            case SoundIds.Rout: // a bugle falling away
                t = New(1.2f);
                t.Brass(0f, 0.22f, D4, 0.6f, attack: 0.02f);
                t.Brass(0.18f, 0.22f, Bb3, 0.55f, attack: 0.02f);
                t.Brass(0.36f, 0.75f, G3, 0.5f, attack: 0.02f);
                return t.ToPcm16(false, 0.5f);
            case SoundIds.Whistle:
                t = New(1.1f);
                t.Whistle(0f, 1.05f, 0.5f);
                return t.ToPcm16(false, 0.4f);
            case SoundIds.Melee: // blades, then the weight behind them
                t = New(0.7f);
                t.Bell(0f, 0.28f, 1330f, 0.35f);
                t.Drum(0.03f, 0.5f);
                t.Bell(0.19f, 0.32f, 1710f, 0.28f);
                t.Snare(0.2f, 0.3f);
                t.Bell(0.38f, 0.25f, 1120f, 0.22f);
                return t.ToPcm16(false, 0.5f);
            case SoundIds.NewTurn: // the mantel clock
                t = New(2.4f);
                t.Bell(0f, 1.6f, A4, 0.4f);
                t.Bell(0.38f, 2f, D4, 0.45f);
                return t.ToPcm16(false, 0.45f);
            case SoundIds.Warning: // the field telephone
                t = New(1.15f);
                for (int i = 0; i < 16; i++) t.Bell((i < 8 ? 0f : 0.55f) + i % 8 * 0.05f, 0.16f, i % 2 == 0 ? 1180f : 1420f, 0.4f);
                return t.ToPcm16(false, 0.45f);
            default:
                throw new ArgumentException($"No cue is written for '{id}'.");
        }
    }

    /// <summary>16-bit stereo samples of a piece of music. Takes a moment: call it off the main thread.</summary>
    public static byte[] Music(string id) => id switch
    {
        SoundIds.MusicMapRoom => MapRoom(),
        SoundIds.MusicLongRoad => LongRoad(),
        SoundIds.MusicBattle => Battle(),
        _ => throw new ArgumentException($"No music is written for '{id}'."),
    };

    /// <summary>Calm: strings in D minor under a few piano notes.</summary>
    private static byte[] MapRoom()
    {
        const float bar = 4f;
        var t = new SynthTrack(16 * bar + 3f, loops: false, seed: 1);
        float[][] chords = { new[] { D2, A2, F3, A3 }, new[] { Bb2 / 2f, Bb2, F3, D4 }, new[] { G2, D3, Bb3, D4 }, new[] { A2, E3, A3, C4 } };
        float[] tune = { D4, 0f, F4, E4, D4, 0f, A3, 0f, Bb3, 0f, D4, C4, A3, 0f, 0f, 0f, D4, 0f, F4, G4, A4, 0f, F4, 0f, G4, F4, D4, 0f, E4, 0f, 0f, 0f };
        for (int b = 0; b < 16; b++)
        {
            var chord = chords[b % 4];
            for (int k = 0; k < 4; k++) t.Strings(b * bar, bar * 1.25f, chord[k], 0.13f, (k - 1.5f) * 0.4f);
            if (b >= 2)
                for (int n = 0; n < 2; n++)
                    if (tune[((b - 2) * 2 + n) % tune.Length] is > 0f and var hz) t.Piano(b * bar + n * bar / 2f, hz, 0.2f, 0.2f);
            t.Piano(b * bar + bar * 0.75f, chord[1], 0.07f, -0.3f);
        }
        return t.ToPcm16(true, 0.6f);
    }

    /// <summary>Calm, a little warmer: a slow broken chord with a low line that walks.</summary>
    private static byte[] LongRoad()
    {
        const float bar = 4.8f;
        var t = new SynthTrack(14 * bar + 3f, loops: false, seed: 2);
        float[][] chords = { new[] { F2, C3, A3, C4 }, new[] { D2, D3, A3, F4 }, new[] { Bb2, F3, Bb3, D4 }, new[] { C3, G3, C4, E4 }, new[] { A2, E3, A3, C4 }, new[] { Bb2, D3, G3, Bb3 }, new[] { A2, E3, A3, Db4 } };
        float[] line = { 0f, 0f, A4, G4, F4, E4, D4, 0f, 0f, F4, G4, A4, Bb4, A4 };
        for (int b = 0; b < 14; b++)
        {
            var chord = chords[b % 7];
            t.Strings(b * bar, bar * 1.2f, chord[0], 0.2f);
            t.Strings(b * bar, bar * 1.2f, chord[2], 0.09f, 0.3f);
            for (int n = 0; n < 6; n++) t.Piano(b * bar + n * bar / 6f, chord[n switch { 0 => 0, 1 or 5 => 1, 2 or 4 => 2, _ => 3 }], 0.11f, -0.25f + 0.1f * n);
            if (line[b] > 0f) t.Strings(b * bar + bar * 0.1f, bar, line[b], 0.13f, -0.2f);
        }
        return t.ToPcm16(true, 0.6f);
    }

    /// <summary>War drums at a hundred beats a minute with low brass, sixteen bars that loop.</summary>
    private static byte[] Battle()
    {
        const float beat = 0.6f, bar = beat * 4f;
        var t = new SynthTrack(16 * bar, loops: true, seed: 3);
        float[][] chords = { new[] { D2, A2, D3 }, new[] { Bb2 / 2f, Bb2, F3 }, new[] { G2 / 2f, G2, D3 }, new[] { A2 / 2f, A2, E3 } };
        for (int b = 0; b < 16; b++)
        {
            float at = b * bar;
            t.Drum(at, 0.55f);
            t.Drum(at + beat * 1.5f, 0.32f, -0.35f);
            t.Drum(at + beat * 3f, 0.32f, 0.35f);
            if (b % 2 == 1) for (int n = 0; n < 4; n++) t.Snare(at + beat * (3f + n * 0.25f), 0.05f + 0.025f * n, 0.2f);
            if (b >= 8) t.Snare(at + beat * 2f, 0.12f, 0.2f);
            if (b % 2 != 0) continue;
            var chord = chords[b / 2 % 4];
            for (int k = 0; k < 3; k++) t.Brass(at, bar * 2.1f, chord[k], k == 0 ? 0.42f : 0.26f, (k - 1) * 0.4f, attack: 0.3f);
        }
        return t.ToPcm16(true, 0.6f);
    }
}
