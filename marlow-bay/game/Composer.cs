using System;
using System.Collections.Generic;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Compose et joue les morceaux des radios : tout est écrit par ce programme (accords, basse, mélodie, batterie), donc original et libre de droits.
    /// Aucun type Godot ici : le calcul se fait sur un fil à part.
    /// </summary>
    public sealed class Composer
    {
        public const int Rate = 24000; readonly float[] l, r, sl, sr, el, er; readonly int n; readonly Rng rng; readonly float beat; readonly float swing; float pumpDepth; readonly List<int> kicks = new();
        public sealed record Style(string Id, float Bpm, float Swing, int[][] Chords, int[][] Bridge, int Root, bool Minor);
        const int Bars = 44;

        Composer(Style s, int seed) { rng = new Rng(seed); beat = 60 / (s.Bpm + rng.Range(-3, 4)); swing = s.Swing; n = (int)((Bars * 4 * beat + 2.5f) * Rate); l = new float[n]; r = new float[n]; sl = new float[n]; sr = new float[n]; el = new float[n]; er = new float[n]; }

        // ---- Styles ------------------------------------------------------------------------------------
        // Accords en demi-tons depuis la tonique.
        static readonly Dictionary<string, Style[]> styles = new()
        {
            ["wave"] = new[] { new Style("wave", 104, 0, new[] { new[] { 0, 3, 7 }, new[] { -4, 0, 3 }, new[] { 3, 7, 10 }, new[] { -2, 2, 5 } }, new[] { new[] { 5, 8, 12 }, new[] { -4, 0, 3 }, new[] { -2, 2, 5 }, new[] { 0, 3, 7 } }, 57, true) },
            ["lofi"] = new[] { new Style("lofi", 78, .16f, new[] { new[] { 2, 5, 9, 12 }, new[] { -5, -1, 2, 5 }, new[] { 0, 4, 7, 11 }, new[] { -3, 0, 4, 7 } }, new[] { new[] { 5, 9, 12, 16 }, new[] { 4, 7, 11, 14 }, new[] { 2, 5, 9, 12 }, new[] { -5, -1, 2, 5 } }, 60, false) },
            ["house"] = new[] { new Style("house", 123, 0, new[] { new[] { 0, 3, 7, 10 }, new[] { 5, 8, 12, 15 }, new[] { -2, 2, 5, 9 }, new[] { 3, 7, 10, 14 } }, new[] { new[] { -4, 0, 3, 7 }, new[] { -2, 2, 5, 9 }, new[] { 0, 3, 7, 10 }, new[] { 0, 3, 7, 10 } }, 57, true) },
            ["palm"] = new[] { new Style("palm", 88, .08f, new[] { new[] { 0, 4, 7 }, new[] { -3, 0, 4 }, new[] { 5, 9, 12 }, new[] { -5, -1, 2 } }, new[] { new[] { 5, 9, 12 }, new[] { -5, -1, 2 }, new[] { 4, 7, 11 }, new[] { -3, 0, 4 } }, 62, false) },
            ["jazz"] = new[] { new Style("jazz", 118, .17f, new[] { new[] { 2, 5, 9, 12 }, new[] { -5, -1, 2, 5 }, new[] { 0, 4, 7, 11 }, new[] { -3, 1, 4, 7 } }, new[] { new[] { 5, 8, 12, 15 }, new[] { -2, 2, 5, 8 }, new[] { 3, 7, 10, 14 }, new[] { -5, -1, 2, 5 } }, 58, false) },
            ["phonk"] = new[] { new Style("phonk", 138, 0, new[] { new[] { 0, 3, 7 }, new[] { 0, 3, 7 }, new[] { -4, 0, 3 }, new[] { -2, 1, 5 } }, new[] { new[] { 0, 3, 7 }, new[] { 1, 5, 8 }, new[] { 0, 3, 7 }, new[] { -2, 1, 5 } }, 54, true) }
        };
        static readonly int[] Major = { 0, 2, 4, 7, 9 }, Minor5 = { 0, 3, 5, 7, 10 };

        /// <summary>Écrit un morceau entier ; rend des échantillons 16 bits, gauche et droite alternées.</summary>
        public static byte[] Write(string style, int seed)
        {
            var all = styles[style]; var c = new Composer(all[seed % all.Length], seed * 7919 + style.Length * 131 + style[0]); c.Play(all[seed % all.Length], style); return c.Master();
        }
        public static float Seconds(byte[] d) => d.Length / 4f / Rate;

        int At(float bar, float b) { float whole = MathF.Floor(b), part = b - whole; if (swing > 0 && part > .4f && part < .6f) part += swing; return (int)((bar * 4 + whole + part) * beat * Rate); }
        static float Hz(int note) => 440 * MathF.Pow(2, (note - 69) / 12f);

        // ---- Forme du morceau --------------------------------------------------------------------------
        void Play(Style s, string id)
        {
            int root = s.Root + rng.Range(-3, 3); var hook = Motif(8); var answer = Motif(7); pumpDepth = id == "house" ? .62f : id == "wave" ? .4f : id == "phonk" ? .5f : 0;
            for (int bar = 0; bar < Bars; bar++)
            {
                // 0-3 entrée ; 4-11 couplet ; 12-19 refrain ; 20-27 couplet ; 28-31 pause ; 32-39 refrain ; 40-43 sortie.
                bool intro = bar < 4, rest = bar is >= 28 and < 32, outro = bar >= 40, chorus = bar is >= 12 and < 20 or >= 32 and < 40, last = bar % 8 == 7; var set = chorus ? s.Bridge : s.Chords; var chord = Array.ConvertAll(set[bar % 4], x => x + root); float full = intro || outro ? .75f : 1;
                switch (id)
                {
                    case "wave": Pads(bar, chord, .05f, .16f); Arp(bar, chord, .06f * full, chorus ? 24 : 12); if (!intro) BassLine(bar, chord[0] - 24, "eighth", .2f); if (!rest) Drums(bar, "four", intro, last); if (!intro && !rest && !outro) Lead(bar, chorus ? hook : answer, root, s.Minor, "saw", .085f); break;
                    case "lofi": Keys(bar, chord, .085f, false); if (!intro) BassLine(bar, chord[0] - 24, "lazy", .22f); if (!intro && !rest) Drums(bar, "boom", false, last); if (chorus || rest) Lead(bar, hook, root, s.Minor, "bell", .06f); else if (!intro && bar % 4 >= 2) Lead(bar, answer, root, s.Minor, "pluck", .1f); break;
                    case "house": if (!intro) Stabs(bar, chord, .075f); Pads(bar, chord, rest ? .06f : .028f, .1f); if (!intro && !rest) BassLine(bar, chord[0] - 24, "off", .24f); if (!rest) Drums(bar, "house", intro, last); if (chorus) Lead(bar, hook, root, s.Minor, "bell", .07f); break;
                    case "palm": Skank(bar, chord, .11f); if (!intro) BassLine(bar, chord[0] - 24, "dub", .26f); if (!rest) Drums(bar, "drop", intro, last); if (!intro && !outro) Lead(bar, chorus ? hook : answer, root, s.Minor, chorus ? "marimba" : "pluck", .11f); break;
                    case "jazz": Keys(bar, chord, .07f, true); if (!intro) BassLine(bar, chord[0] - 24, "walk", .24f, set[(bar + 1) % 4][0] + root - 24); Drums(bar, "ride", intro || rest, last); if (!intro && !outro) Lead(bar, chorus ? hook : answer, root, s.Minor, chorus ? "vibes" : "horn", .085f); break;
                    default: if (!intro) BassLine(bar, chord[0] - 24, "slide", .3f); if (!rest) Drums(bar, "trap", intro, last); Pads(bar, chord, .025f, .08f); if (!rest) Lead(bar, chorus ? hook : answer, root, true, "cow", .1f); break;
                }
            }
            if (id == "lofi") for (int i = 0; i < n; i++) if (rng.Chance(.00035f)) { float v = rng.Range(.01f, .045f); for (int k = 0; k < 30 && i + k < n; k++) { l[i + k] += v * MathF.Exp(-k * .2f) * (k % 2 == 0 ? 1 : -1); r[i + k] += v * .7f * MathF.Exp(-k * .2f) * (k % 2 == 0 ? 1 : -1); } }
        }
        /// <summary>Motif de deux mesures : rythme et contour, repris puis varié pour que l'oreille le retienne.</summary>
        (float at, float hold, int step)[] Motif(int notes)
        {
            var l2 = new List<(float, float, int)>(); int step = rng.Range(2, 6); float t = rng.Chance(.5f) ? 0 : .5f; for (int i = 0; i < notes && t < 7.6f; i++) { float hold = rng.Pick(new[] { .5f, .5f, 1, 1, 1.5f, 2 }); l2.Add((t, hold, step)); t += hold; if (i == notes / 2 - 1 && t < 4) t = 4; step = Math.Clamp(step + rng.Pick(new[] { -2, -1, -1, 1, 1, 2, 0 }), 0, 9); } return l2.ToArray();
        }
        void Lead(int bar, (float at, float hold, int step)[] m, int root, bool minor, string voice, float v)
        {
            var scale = minor ? Minor5 : Major; int half = bar % 2; bool varied = bar % 8 >= 6; foreach (var (at, hold, step0) in m)
            {
                if ((int)(at / 4) != half) continue; int step = step0 + (varied && at > 5 ? 2 : 0) - (bar % 4 >= 2 && at < 2 ? 1 : 0); step = Math.Max(0, step); int note = root + (voice is "horn" or "cow" ? 0 : 12) + scale[step % 5] + 12 * (step / 5) - 12 * (voice == "pluck" ? 1 : 0); int a = At(bar, at - half * 4); float len = hold * beat * .95f, pan = .12f * MathF.Sin(step); switch (voice)
                {
                    case "saw": Saw(a, len + .1f, note, v, .012f, 2.2f, 2600, 1400, pan, .35f, .3f); break; case "bell": Fm(a, 1.4f, note, v, 3.5f, 1.6f, 2.4f, pan, .4f); break; case "vibes": Fm(a, 1.8f, note, v, 4, .5f, 2, pan, .35f); break; case "marimba": Fm(a, .5f, note, v * 1.2f, 4, 1.1f, 9, pan, .25f); break;
                    case "pluck": String(a, MathF.Max(.7f, len), note, v * 1.5f, pan, .25f); break; case "horn": Horn(a, len, note, v, pan); break; default: Cow(a, note + 12, v, pan); break;
                }
            }
        }
        void Pads(int bar, int[] c, float v, float echo) { for (int i = 0; i < c.Length; i++) Saw(At(bar, 0), 4 * beat + .25f, c[i], v, .3f, .15f, 900, 500, (i - 1) * .5f, echo, .5f, true); }
        void Arp(int bar, int[] c, float v, int up) { for (int i = 0; i < 16; i++) { int k = new[] { 0, 1, 2, 1 }[i % 4]; Saw(At(bar, i * .25f), beat * .3f, c[k] + up + (i % 8 >= 4 ? 12 : 0) - 12, v * (i % 4 == 0 ? 1 : .75f), .004f, 9, 2400, 900, i % 2 == 0 ? -.45f : .45f, .3f, .2f); } }
        void Stabs(int bar, int[] c, float v) { foreach (float b in new[] { .5f, 1.5f, 2.25f, 3.5f }) foreach (int x in c) Fm(At(bar, b), .32f, x, v, 1, 1.2f, 8, (x % 3 - 1) * .3f, .25f); }
        void Skank(int bar, int[] c, float v) { foreach (float b in new[] { 1f, 3 }) foreach (float e in new[] { 0, .5f }) foreach (int x in c) Organ(At(bar, b + e), .11f, x, v * (e > 0 ? .55f : 1), .2f); }
        void Keys(int bar, int[] c, float v, bool comp) { foreach (float b in comp ? bar % 2 == 0 ? new[] { .5f, 2.5f } : new[] { 0f, 1.5f, 3 } : bar % 2 == 0 ? new[] { 0f, 2.5f } : new[] { 0f, 1.5f }) for (int i = 0; i < c.Length; i++) Fm(At(bar, b) + i * 160, comp ? .9f : 2.1f, c[i], v * rng.Range(.8f, 1.05f), 1, .55f, comp ? 2.6f : 1.3f, (i - 1.5f) * .25f, .22f); }
        void BassLine(int bar, int note, string how, float v, int next = 0)
        {
            while (note < 28) note += 12; switch (how)
            {
                case "eighth": for (int i = 0; i < 8; i++) Saw(At(bar, i * .5f), beat * .42f, note, v, .004f, 4, 700, 250, 0, 0, 0); break; case "lazy": Round(At(bar, 0), beat * 1.6f, note, v); Round(At(bar, 2.5f), beat * 1.2f, note + (rng.Chance(.4f) ? 7 : 0), v * .85f); break;
                case "off": for (int i = 0; i < 4; i++) { Saw(At(bar, i + .5f), beat * .36f, note + (i == 3 ? 12 : 0), v, .003f, 6, 900, 250, 0, 0, 0); if (i % 2 == 1) Saw(At(bar, i + .75f), beat * .2f, note, v * .7f, .003f, 8, 700, 250, 0, 0, 0); } break;
                case "dub": Round(At(bar, 0), beat * .9f, note, v); Round(At(bar, 1.5f), beat * .45f, note + 7, v * .8f); Round(At(bar, 2), beat * .9f, note + 12, v * .9f); Round(At(bar, 3.5f), beat * .45f, note + 7, v * .75f); break;
                case "walk": { while (next < 28) next += 12; int[] w = { note, note + 4, note + 7, next + (next > note ? -1 : 1) }; for (int i = 0; i < 4; i++) Round(At(bar, i), beat * .85f, w[i], v * (i % 2 == 0 ? 1 : .85f)); break; }
                default: Sub(At(bar, 0), beat * 1.4f, note, v, 0); Sub(At(bar, 1.75f), beat * .7f, note, v * .8f, 0); Sub(At(bar, 2.5f), beat * 1.3f, note + (bar % 2 == 1 ? 3 : 0), v, bar % 4 == 3 ? 5 : 0); break;
            }
        }
        void Drums(int bar, string how, bool thin, bool fill)
        {
            void K(float b, float v = 1) { int a = At(bar, b); kicks.Add(a); Kick(a, .55f * v, how is "trap" or "house" ? 52 : how == "boom" || how == "ride" ? 58 : 48); } void S(float b, float v = 1) => Snare(At(bar, b), (how == "boom" ? .24f : .3f) * v, how == "house"); void H(float b, float v, bool open = false) => Hat(At(bar, b), v, open);
            switch (how)
            {
                case "four": for (int i = 0; i < 4; i++) { K(i); if (!thin && i % 2 == 1) S(i); } for (int i = 0; i < 8; i++) H(i * .5f, i % 2 == 1 ? .09f : .05f); break; case "house": for (int i = 0; i < 4; i++) { K(i); H(i + .5f, .11f, true); if (!thin && i % 2 == 1) S(i, .8f); } if (!thin) for (int i = 0; i < 16; i++) if (i % 4 != 2) H(i * .25f, .03f); break;
                case "boom": K(0); K(2.5f, .8f); if (bar % 2 == 1) K(1.75f, .5f); S(1); S(3); for (int i = 0; i < 8; i++) H(i * .5f, i % 2 == 0 ? .055f : .035f); break; case "drop": K(2, .9f); if (!thin) Rim(At(bar, 2), .16f); for (int i = 0; i < 8; i++) H(i * .5f, i % 2 == 1 ? .07f : .035f); if (bar % 4 == 3) Rim(At(bar, 3.5f), .12f); break;
                case "ride": foreach (float b in new[] { 0, 1, 1.5f, 2, 3, 3.5f }) Ride(At(bar, b), b % 1 == 0 ? .06f : .04f); H(1, .05f); H(3, .05f); if (!thin && rng.Chance(.6f)) S(rng.Pick(new[] { 1.5f, 2.5f, 3.5f }), .28f); if (!thin) K(0, .35f); break;
                default: K(0); K(1.75f, .8f); K(2.5f, .9f); if (!thin) { S(1); S(3); } for (int i = 0; i < 16; i++) H(i * .25f, i % 2 == 0 ? .06f : .035f); if (bar % 2 == 1) for (int i = 0; i < 6; i++) H(3.5f + i / 12f, .04f + i * .006f); break;
            }
            if (fill && !thin && how != "ride") for (int i = 0; i < 4; i++) S(3 + i * .25f, .35f + i * .15f);
        }

        // ---- Instruments -------------------------------------------------------------------------------
        void Put(int i, float v, float pan, float echo) { if ((uint)i >= (uint)n) return; float a = v * (1 - pan) * .5f * 1.41f, b = v * (1 + pan) * .5f * 1.41f; l[i] += a; r[i] += b; if (echo > 0) { sl[i] += a * echo; sr[i] += b * echo; } }
        static float Edge(float t, float len, float attack) => MathF.Min(1, t / attack) * MathF.Min(1, MathF.Max(0, (len - t) * 40));
        /// <summary>Dent de scie sans repliement, deux voix légèrement désaccordées, filtre passe-bas qui se referme.</summary>
        void Saw(int at, float len, int note, float v, float attack, float decay, float open, float close, float pan, float echo, float wide, bool pad = false)
        {
            float f = Hz(note), d1 = f * (1 - .0035f) / Rate, d2 = f * (1 + .0035f) / Rate, p1 = rng.Range(0f, 1f), p2 = rng.Range(0f, 1f), y1 = 0, y2 = 0, z1 = 0, z2 = 0; int c = (int)(len * Rate); float fall = pad ? 1.2f : 7; for (int i = 0; i < c; i++)
            {
                float t = i / (float)Rate, e = pad ? MathF.Min(1, t / attack) * MathF.Min(1, (len - t) * 4) : Edge(t, len, attack) * MathF.Exp(-t * decay), cut = MathF.Min(.7f, (close + (open - close) * MathF.Exp(-t * fall)) * 6.283f / Rate); p1 += d1; if (p1 >= 1) p1--; p2 += d2; if (p2 >= 1) p2--;
                y1 += (2 * p1 - 1 - Blep(p1, d1) - y1) * cut; z1 += (y1 - z1) * cut; y2 += (2 * p2 - 1 - Blep(p2, d2) - y2) * cut; z2 += (y2 - z2) * cut; float m = (z1 + z2) * v * e, s = (z1 - z2) * v * e * wide; int k = at + i; if (k >= n) return; Put(k, m, pan, echo); l[k] += s; r[k] -= s;
            }
        }
        static float Blep(float t, float d) { if (t < d) { t /= d; return t + t - t * t - 1; } if (t > 1 - d) { t = (t - 1) / d; return t * t + t + t + 1; } return 0; }
        void Fm(int at, float len, int note, float v, float ratio, float index, float decay, float pan, float echo) { float w = Hz(note) * MathF.Tau / Rate; int c = (int)(len * Rate); for (int i = 0; i < c; i++) { float t = i / (float)Rate, e = Edge(t, len, .003f) * MathF.Exp(-t * decay); Put(at + i, v * e * (MathF.Sin(w * i + index * MathF.Exp(-t * decay * 2) * MathF.Sin(w * ratio * i)) + .25f * MathF.Sin(w * .5f * i) * MathF.Exp(-t * 4)), pan, echo); } }
        void Organ(int at, float len, int note, float v, float echo) { float w = Hz(note) * MathF.Tau / Rate; int c = (int)(len * Rate); for (int i = 0; i < c; i++) { float t = i / (float)Rate; Put(at + i, v * .5f * Edge(t, len, .004f) * (MathF.Sin(w * i) + .6f * MathF.Sin(2 * w * i) + .35f * MathF.Sin(3 * w * i) + .2f * MathF.Sin(4 * w * i)), .3f, echo); } }
        /// <summary>Corde pincée : un bruit court qui tourne dans une ligne à retard.</summary>
        void String(int at, float len, int note, float v, float pan, float echo) { int size = Math.Max(8, (int)(Rate / Hz(note))); var q = new float[size]; float y = 0; for (int i = 0; i < size; i++) { y += (rng.Range(-1f, 1f) - y) * .55f; q[i] = y; } int c = (int)(len * Rate); float prev = 0; for (int i = 0; i < c; i++) { int k = i % size; float x = q[k]; q[k] = (x + prev) * .4982f; prev = x; Put(at + i, x * v * MathF.Min(1, (c - i) / 900f), pan, echo); } }
        void Horn(int at, float len, int note, float v, float pan) { float f = Hz(note), ph = 0, y = 0; int c = (int)(len * Rate); for (int i = 0; i < c; i++) { float t = i / (float)Rate, vib = 1 + .006f * MathF.Sin(t * 33) * MathF.Min(1, t * 3); ph += f * vib / Rate; if (ph >= 1) ph--; float cut = MathF.Min(.6f, (500 + 1500 * MathF.Min(1, t * 9)) * 6.283f / Rate); y += (2 * ph - 1 - Blep(ph, f / Rate) - y) * cut; Put(at + i, v * 1.1f * y * Edge(t, len, .035f), pan, .3f); } }
        void Cow(int at, int note, float v, float pan) { float a = Hz(note), b = a * 1.48f, pa = 0, pb = 0, y = 0; int c = (int)(.42f * Rate); for (int i = 0; i < c; i++) { float t = i / (float)Rate; pa += a / Rate; pb += b / Rate; pa -= MathF.Floor(pa); pb -= MathF.Floor(pb); float s = (pa < .5f ? 1 : -1) + .6f * (pb < .5f ? 1 : -1); y += (s - y) * .5f; Put(at + i, v * .55f * y * MathF.Exp(-t * 9) * MathF.Min(1, (c - i) / 400f), pan, .3f); } }
        void Round(int at, float len, int note, float v) { float w = Hz(note) * MathF.Tau / Rate; int c = (int)(len * Rate); for (int i = 0; i < c; i++) { float t = i / (float)Rate; Put(at + i, v * Edge(t, len, .006f) * MathF.Exp(-t * 1.6f) * (MathF.Sin(w * i) + .35f * MathF.Sin(2 * w * i) * MathF.Exp(-t * 5) + .12f * MathF.Sin(3 * w * i) * MathF.Exp(-t * 9)), 0, 0); } }
        void Sub(int at, float len, int note, float v, float slide) { float ph = 0; int c = (int)(len * Rate); for (int i = 0; i < c; i++) { float t = i / (float)Rate, f = Hz(note) * MathF.Pow(2, slide / 12 * Math.Clamp((t / len - .4f) * 3, 0, 1)); ph += f * MathF.Tau / Rate; Put(at + i, v * MathF.Tanh(2.4f * MathF.Sin(ph)) * Edge(t, len, .004f) * MathF.Exp(-t * 1.1f), 0, 0); } }
        void Kick(int at, float v, float low) { float ph = 0; int c = Rate / 3; for (int i = 0; i < c; i++) { float t = i / (float)Rate; ph += (low + 130 * MathF.Exp(-t * 38)) * MathF.Tau / Rate; Put(at + i, v * MathF.Sin(ph) * MathF.Exp(-t * 11) * MathF.Min(1, (c - i) / 500f), 0, 0); } }
        void Snare(int at, float v, bool clap) { float y = 0; int c = Rate / 5; for (int i = 0; i < c; i++) { float t = i / (float)Rate, w = rng.Range(-1f, 1f); y += (w - y) * .35f; float e = clap ? (t < .024f ? MathF.Exp(-(t % .012f) * 180) : MathF.Exp(-(t - .024f) * 24)) : MathF.Exp(-t * 22); Put(at + i, v * ((clap ? (w - y) * .7f : (w - y) * .5f + y * .7f) * e + (clap ? 0 : .5f * MathF.Sin(MathF.Tau * 190 * t) * MathF.Exp(-t * 30))) * MathF.Min(1, (c - i) / 300f), .04f, .12f); } }
        void Hat(int at, float v, bool open) { float y = 0; int c = (int)((open ? .2f : .06f) * Rate); for (int i = 0; i < c; i++) { float w = rng.Range(-1f, 1f); y += (w - y) * .6f; Put(at + i, v * (w - y) * 1.6f * MathF.Exp(-i / (float)Rate * (open ? 16 : 65)) * MathF.Min(1, (c - i) / 120f), -.25f, 0); } }
        void Ride(int at, float v) { float y = 0; int c = (int)(.5f * Rate); for (int i = 0; i < c; i++) { float t = i / (float)Rate, w = rng.Range(-1f, 1f); y += (w - y) * .7f; Put(at + i, v * ((w - y) * 1.1f * MathF.Exp(-t * 14) + .22f * (MathF.Sin(t * 21300) + MathF.Sin(t * 27700)) * MathF.Exp(-t * 7)) * MathF.Min(1, (c - i) / 300f), .3f, 0); } }
        void Rim(int at, float v) { int c = Rate / 14; for (int i = 0; i < c; i++) { float t = i / (float)Rate; Put(at + i, v * (MathF.Sin(t * 10700) + .6f * MathF.Sin(t * 4300)) * MathF.Exp(-t * 85), .15f, .5f); } }

        // ---- Finition : écho, salle, respiration avec la grosse caisse, niveau --------------------------
        byte[] Master()
        {
            int d = (int)(beat * .75f * Rate); for (int i = d; i < n; i++) { el[i] = sl[i - d] * .75f + er[i - d] * .38f; er[i] = sr[i - d] * .75f + el[i - d] * .38f; }
            Room(el, sl, l, new[] { 1051, 1249, 1399, 1553 }); Room(er, sr, r, new[] { 1087, 1283, 1427, 1601 });
            if (pumpDepth > 0) { var duck = new float[n]; Array.Fill(duck, 1f); int len = (int)(beat * .8f * Rate); foreach (int k in kicks) for (int i = 0; i < len && k + i < n; i++) duck[k + i] = MathF.Min(duck[k + i], 1 - pumpDepth * .5f * MathF.Exp(-i / (float)len * 5)); for (int i = 0; i < n; i++) { l[i] *= duck[i]; r[i] *= duck[i]; } }
            double sum = 0; for (int i = 0; i < n; i++) sum += l[i] * l[i] + r[i] * r[i]; float gain = .17f / MathF.Max(.001f, (float)Math.Sqrt(sum / (2.0 * n))), end = 2.4f * Rate; float hl = 0, hr = 0; var b = new byte[n * 4]; for (int i = 0; i < n; i++)
            {
                hl += (l[i] - hl) * .006f; hr += (r[i] - hr) * .006f; float fade = MathF.Min(1, (n - i) / end); void Out(int at, float x) { short s = (short)(MathF.Tanh(x * gain * 1.15f) * fade * 30000); b[at] = (byte)s; b[at + 1] = (byte)(s >> 8); } Out(i * 4, l[i] - hl); Out(i * 4 + 2, r[i] - hr);
            } return b;
        }
        /// <summary>Écho sec plus réverbération légère, ajoutés à la voie `to`.</summary>
        void Room(float[] echo, float[] send, float[] to, int[] sizes) { var lines = Array.ConvertAll(sizes, s => new float[s]); var low = new float[sizes.Length]; for (int i = 0; i < n; i++) { float x = send[i] * .6f + echo[i] * .4f, y = 0; for (int k = 0; k < lines.Length; k++) { var q = lines[k]; int at = i % q.Length; float v = q[at]; low[k] += (v - low[k]) * .45f; q[at] = x + low[k] * .8f; y += v; } to[i] += echo[i] * .55f + y * .16f; } }
    }
}
