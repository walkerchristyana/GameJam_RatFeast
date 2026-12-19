/*
ALGORITHM: RatSynth (makes every sound in the game out of maths, so no sound files are needed)

1. A sound is a list of simple parts added together:
   1.1 A tone: a wave (sine, square, sawtooth or triangle) at a pitch, that can slide to a second pitch.
       It fades in very fast (8 thousandths of a second) and then fades out smoothly until it ends.
   1.2 A hiss: random noise that gets quieter until it ends, with a high-pass filter (removes low rumble)
       and maybe a low-pass filter (removes sharp fizz).
2. Make(name) builds the parts for that sound name (the same recipes as the browser game),
   works out how long the sound is, adds every part into one list of numbers (samples), and turns it into an AudioClip.
3. Clips are kept in a dictionary so each sound is only built once.
   Sounds with a random pitch (talk, bubble) get three versions and one is picked at random each time.
4. Music(): builds the four-bar soul loop (Dm9, G13, Cmaj9, A7 at 84 beats a minute):
   4.1 Each bar has 8 half-beats. Chords on steps 0 and 5, bass on 0, 3, 4 and 7, a soft kick on 0 and 5,
       a snare-like hiss on 2 and 6, and a tiny hi-hat on every step. Off-beats are pushed a little late (swing).
   4.2 Notes that run past the end wrap round to the start, so the loop joins up with no gap.
5. Hum(): a one-second loop of a low buzzing fridge.
*/
using System.Collections.Generic;
using UnityEngine;

public static class RatSynth
{
    const int RATE = 44100;
    static Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    static AudioClip musicClip;
    static AudioClip humClip;
    static System.Random rng = new System.Random(7);

    class Part
    {
        public bool noise;
        public float f, d, vol, f2, delay, hp, lp;
        public string type = "sine";
    }

    static List<Part> parts;

    static void Tone(float f, float d, string type, float vol, float f2, float delay)
    {
        Part p = new Part();
        p.f = f;
        p.d = d;
        p.type = type;
        p.vol = vol;
        p.f2 = f2;
        p.delay = delay;
        parts.Add(p);
    }

    static void Hiss(float d, float vol, float hp, float delay, float lp)
    {
        Part p = new Part();
        p.noise = true;
        p.d = d;
        p.vol = vol;
        p.hp = hp;
        p.delay = delay;
        p.lp = lp;
        parts.Add(p);
    }

    static float R()
    {
        return (float)rng.NextDouble();
    }

    static bool Recipe(string name)
    {
        switch (name)
        {
            case "task": Tone(660, 0.12f, "triangle", 0.05f, 0, 0); Tone(880, 0.12f, "triangle", 0.05f, 0, 0.09f); Tone(1175, 0.22f, "triangle", 0.05f, 0, 0.18f); return true;
            case "ding": Tone(880, 0.12f, "triangle", 0.05f, 0, 0); Tone(1320, 0.2f, "triangle", 0.05f, 0, 0.09f); return true;
            case "talk": Tone(600 + R() * 200, 0.05f, "square", 0.015f, 0, 0); return true;
            case "pick": Tone(520, 0.09f, "square", 0.025f, 800, 0); return true;
            case "drop": Tone(420, 0.1f, "triangle", 0.04f, 260, 0); return true;
            case "stash": Tone(660, 0.1f, "triangle", 0.05f, 0, 0); Tone(990, 0.16f, "triangle", 0.05f, 0, 0.08f); return true;
            case "step": Hiss(0.035f, 0.05f, 2500, 0, 6000); return true;
            case "jump": Tone(420, 0.07f, "sine", 0.025f, 620, 0); return true;
            case "land": Hiss(0.05f, 0.06f, 400, 0, 1500); return true;
            case "crunch": Hiss(0.12f, 0.13f, 1400, 0, 0); return true;
            case "shake": Hiss(0.08f, 0.05f, 4500, 0, 0); Hiss(0.08f, 0.05f, 4500, 0.11f, 0); return true;
            case "magic":
                for (int i = 0; i < 4; i++) Tone(700 + i * 230, 0.28f, "sine", 0.035f, 0, i * 0.08f);
                return true;
            case "transform":
                for (int i = 0; i < 10; i++) Tone(500 + i * 120, 0.18f, "sine", 0.025f, 0, i * 0.12f);
                Tone(180, 0.3f, "triangle", 0.08f, 900, 1.3f);
                Hiss(0.2f, 0.06f, 3000, 1.3f, 0);
                return true;
            case "sus": Tone(330, 0.22f, "triangle", 0.04f, 440, 0); return true;
            case "search": Tone(260, 0.3f, "sawtooth", 0.03f, 390, 0); return true;
            case "spotted": Tone(240, 0.55f, "sawtooth", 0.06f, 110, 0); return true;
            case "meow": Tone(720, 0.45f, "sawtooth", 0.025f, 380, 0); return true;
            case "sneeze": Hiss(0.28f, 0.1f, 700, 0, 0); return true;
            case "eat": Hiss(0.05f, 0.05f, 1200, 0, 0); Hiss(0.05f, 0.05f, 1200, 0.12f, 0); return true;
            case "purr": Tone(28, 0.9f, "sawtooth", 0.02f, 26, 0); return true;
            case "ball": Hiss(0.12f, 0.05f, 300, 0, 900); return true;
            case "drip": Tone(1400, 0.08f, "sine", 0.03f, 700, 0); return true;
            case "tick": Tone(2400, 0.02f, "square", 0.012f, 0, 0); return true;
            case "bubble": Tone(180 + R() * 160, 0.06f, "sine", 0.02f, 320, 0); return true;
            case "lid":
                for (int i = 0; i < 5; i++) Tone(900 + R() * 300, 0.03f, "square", 0.012f, 0, i * 0.07f);
                return true;
            case "door": Hiss(0.5f, 0.05f, 200, 0, 800); return true;
            case "cough": Hiss(0.12f, 0.09f, 300, 0, 1200); Hiss(0.1f, 0.07f, 300, 0.18f, 1200); return true;
            case "yelp": Tone(500, 0.35f, "sawtooth", 0.04f, 1100, 0); return true;
            case "drink": Tone(300, 0.08f, "sine", 0.04f, 180, 0); Tone(300, 0.08f, "sine", 0.04f, 180, 0.15f); return true;
            case "wobble": Tone(900, 0.6f, "sine", 0.035f, 300, 0); return true;
            case "sniff": Hiss(0.06f, 0.05f, 2500, 0, 0); Hiss(0.06f, 0.05f, 2500, 0.1f, 0); return true;
            case "hey": Tone(220, 0.25f, "triangle", 0.05f, 300, 0); return true;
            case "climb": Hiss(0.04f, 0.04f, 1500, 0, 5000); return true;
            case "hide": Hiss(0.15f, 0.06f, 800, 0, 3000); return true;
            case "bell": Tone(2637, 0.18f, "sine", 0.018f, 0, 0); Tone(3520, 0.12f, "sine", 0.012f, 0, 0.03f); return true;
            case "creak": Tone(140, 0.4f, "sawtooth", 0.03f, 95, 0); Tone(190, 0.25f, "sawtooth", 0.02f, 130, 0.12f); return true;
            case "snap": Hiss(0.06f, 0.25f, 2500, 0, 0); Tone(1600, 0.08f, "square", 0.06f, 300, 0); return true;
            case "ahh": Tone(900, 0.25f, "sine", 0.025f, 1300, 0); Tone(950, 0.3f, "sine", 0.025f, 1450, 0.35f); return true;
            case "sneezeR": Hiss(0.18f, 0.16f, 1800, 0, 0); Tone(1300, 0.12f, "square", 0.03f, 600, 0); return true;
            case "backfire": Tone(196, 0.5f, "sawtooth", 0.05f, 98, 0); Tone(147, 0.7f, "sawtooth", 0.04f, 73, 0.2f); return true;
            case "page": Hiss(0.18f, 0.05f, 2500, 0, 7000); return true;
        }
        return false;
    }

    public static AudioClip Get(string name)
    {
        string key = name;
        if (name == "talk" || name == "bubble")
        {
            key = name + rng.Next(3);
        }
        if (clips.ContainsKey(key))
        {
            return clips[key];
        }
        parts = new List<Part>();
        if (!Recipe(name))
        {
            clips[key] = null;
            return null;
        }
        float length = 0f;
        foreach (Part p in parts)
        {
            length = Mathf.Max(length, p.delay + p.d + 0.04f);
        }
        float[] buf = new float[Mathf.CeilToInt(length * RATE) + 1];
        foreach (Part p in parts)
        {
            if (p.noise) AddHiss(buf, p, false);
            else AddTone(buf, p, false);
        }
        AudioClip clip = AudioClip.Create("rf_" + key, buf.Length, 1, RATE, false);
        clip.SetData(buf, 0);
        clips[key] = clip;
        return clip;
    }

    static float Wave(string type, float phase)
    {
        float x = phase - Mathf.Floor(phase);
        if (type == "square") return x < 0.5f ? 1f : -1f;
        if (type == "sawtooth") return 2f * x - 1f;
        if (type == "triangle") return x < 0.5f ? 4f * x - 1f : 3f - 4f * x;
        return Mathf.Sin(x * Mathf.PI * 2f);
    }

    static void AddTone(float[] buf, Part p, bool wrap)
    {
        int start = Mathf.RoundToInt(p.delay * RATE);
        int n = Mathf.RoundToInt(p.d * RATE);
        float phase = 0f;
        float attack = 0.008f;
        float peak = Mathf.Max(p.vol, 0.0002f);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / RATE;
            float f = p.f;
            if (p.f2 > 0)
            {
                f = p.f * Mathf.Pow(p.f2 / p.f, Mathf.Clamp01(t / p.d));
            }
            phase += f / RATE;
            float g;
            if (t < attack)
            {
                g = 0.0001f * Mathf.Pow(peak / 0.0001f, t / attack);
            }
            else
            {
                g = peak * Mathf.Pow(0.0001f / peak, (t - attack) / Mathf.Max(0.001f, p.d - attack));
            }
            int at = start + i;
            if (wrap) at %= buf.Length;
            if (at >= 0 && at < buf.Length) buf[at] += Wave(p.type, phase) * g;
        }
    }

    static void AddHiss(float[] buf, Part p, bool wrap)
    {
        int start = Mathf.RoundToInt(p.delay * RATE);
        int n = Mathf.RoundToInt(p.d * RATE);
        Biquad high = new Biquad(p.hp, true);
        Biquad low = p.lp > 0 ? new Biquad(p.lp, false) : null;
        for (int i = 0; i < n; i++)
        {
            float s = (R() * 2f - 1f) * (1f - (float)i / n);
            s = high.Run(s);
            if (low != null) s = low.Run(s);
            int at = start + i;
            if (wrap) at %= buf.Length;
            if (at >= 0 && at < buf.Length) buf[at] += s * p.vol;
        }
    }

    class Biquad
    {
        float b0, b1, b2, a1, a2, x1, x2, y1, y2;

        public Biquad(float freq, bool highPass)
        {
            float w = 2f * Mathf.PI * Mathf.Min(freq, RATE * 0.45f) / RATE;
            float cs = Mathf.Cos(w), alpha = Mathf.Sin(w) / (2f * 0.707f);
            float a0 = 1f + alpha;
            if (highPass)
            {
                b0 = (1f + cs) / 2f / a0;
                b1 = -(1f + cs) / a0;
                b2 = (1f + cs) / 2f / a0;
            }
            else
            {
                b0 = (1f - cs) / 2f / a0;
                b1 = (1f - cs) / a0;
                b2 = (1f - cs) / 2f / a0;
            }
            a1 = -2f * cs / a0;
            a2 = (1f - alpha) / a0;
        }

        public float Run(float x)
        {
            float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1;
            x1 = x;
            y2 = y1;
            y1 = y;
            return y;
        }
    }

    static float Midi(int n)
    {
        return 440f * Mathf.Pow(2f, (n - 69) / 12f);
    }

    static void Note(float[] buf, float f, float t, float d, float vol, string type, float f2)
    {
        int start = Mathf.RoundToInt(t * RATE);
        int n = Mathf.RoundToInt(d * RATE);
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float tt = (float)i / RATE;
            float freq = f;
            if (f2 > 0)
            {
                freq = f * Mathf.Pow(f2 / f, Mathf.Clamp01(tt / (d * 0.6f)));
            }
            phase += freq / RATE;
            float g = tt < 0.012f ? vol * tt / 0.012f : vol * Mathf.Pow(0.0008f / vol, (tt - 0.012f) / Mathf.Max(0.001f, d - 0.012f));
            buf[(start + i) % buf.Length] += Wave(type, phase) * g;
        }
    }

    public static AudioClip Music()
    {
        if (musicClip != null)
        {
            return musicClip;
        }
        int[][] prog = new int[][] { new int[] { 50, 53, 57, 60, 64 }, new int[] { 43, 53, 59, 64 }, new int[] { 48, 52, 55, 59, 62 }, new int[] { 45, 55, 61, 65 } };
        int[] bass = new int[] { 38, 43, 36, 45 };
        float beat = 60f / 84f / 2f;
        int steps = 32;
        float[] buf = new float[Mathf.RoundToInt(steps * beat * RATE)];
        for (int step = 0; step < steps; step++)
        {
            int s = step % 8, bar = step / 8;
            int[] ch = prog[bar];
            float t = step * beat + (s % 2 == 1 ? beat * 0.2f : 0f);
            if (s == 0 || s == 5)
            {
                foreach (int n in ch)
                {
                    Note(buf, Midi(n + 12), t, s == 0 ? 1.7f : 0.7f, 0.16f / ch.Length, "sine", 0);
                    Note(buf, Midi(n + 24), t, 0.45f, 0.012f, "triangle", 0);
                }
            }
            if (s == 0 || s == 3 || s == 4 || s == 7)
            {
                Note(buf, Midi(bass[bar] + (s == 3 ? 7 : s == 7 ? 12 : 0)), t, beat * 1.7f, 0.22f, "triangle", 0);
            }
            if (s == 0 || s == 5)
            {
                Note(buf, 120f, t, 0.22f, 0.35f, "sine", 45f);
            }
            if (s == 2 || s == 6)
            {
                Part p = new Part();
                p.noise = true;
                p.d = 0.16f;
                p.vol = 0.09f;
                p.hp = 900;
                p.lp = 5000;
                p.delay = t;
                AddHiss(buf, p, true);
            }
            Part h = new Part();
            h.noise = true;
            h.d = 0.035f;
            h.vol = s % 2 == 1 ? 0.02f : 0.035f;
            h.hp = 7000;
            h.delay = t;
            AddHiss(buf, h, true);
        }
        musicClip = AudioClip.Create("rf_music", buf.Length, 1, RATE, false);
        musicClip.SetData(buf, 0);
        return musicClip;
    }

    public static AudioClip Hum()
    {
        if (humClip != null)
        {
            return humClip;
        }
        float[] buf = new float[RATE];
        Biquad low = new Biquad(180, false);
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < buf.Length; i++)
            {
                float t = (float)i / RATE;
                float s = Wave("sawtooth", 55f * t) + Wave("sine", 110f * t);
                float y = low.Run(s);
                if (pass == 1) buf[i] = y;
            }
        }
        humClip = AudioClip.Create("rf_hum", buf.Length, 1, RATE, false);
        humClip.SetData(buf, 0);
        return humClip;
    }
}
