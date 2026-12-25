using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Musique d'ambiance et petits bruits de table, calculés à la première écoute.</summary>
    public static partial class Sfx
    {
        static readonly Dictionary<string, AudioStreamWav> tunes = new(); static AudioStreamWav gulp, munch, card, chip, spin;
        static float Hz(int note) => 440 * Mathf.Pow(2, (note - 69) / 12f);
        /// <summary>Boucle de quatre mesures : accords, basse, et une boîte à rythmes pour le club.</summary>
        public static AudioStreamWav Tune(string id)
        {
            if (tunes.TryGetValue(id, out var w)) return w; bool club = id == "club", zen = id == "zen"; float bpm = club ? 124 : zen ? 60 : id == "lounge" ? 84 : 72, beat = 60 / bpm, len = beat * 16; int[][] chords = club ? new[] { new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 59, 62 }, new[] { 52, 55, 59 } } : zen ? new[] { new[] { 62, 67, 69 }, new[] { 60, 65, 69 }, new[] { 62, 67, 72 }, new[] { 57, 62, 69 } } : new[] { new[] { 60, 64, 67, 71 }, new[] { 57, 60, 64, 67 }, new[] { 62, 65, 69, 72 }, new[] { 55, 59, 62, 65 } };
            var d = new float[(int)(len * Rate)]; var r = new Rng(id.Length * 7 + 3); void Note(float at, float hold, int n, float v, float decay, float soft) { int a = (int)(at * Rate), c = (int)(hold * Rate); float f = Hz(n) * Mathf.Tau / Rate; for (int i = 0; i < c; i++) { float t = i / (float)Rate, e = Mathf.Min(1, t * (soft > 0 ? 1 / soft : 200)) * Mathf.Exp(-t * decay) * Mathf.Min(1, (hold - t) * 20); d[(a + i) % d.Length] += v * e * (Mathf.Sin(i * f) + .35f * Mathf.Sin(i * f * 2) + .12f * Mathf.Sin(i * f * 3)); } }
            for (int bar = 0; bar < 4; bar++)
            {
                float b0 = bar * 4 * beat; var c = chords[bar]; foreach (int n in c) if (club) { for (int s = 0; s < 4; s++) Note(b0 + (s + .5f) * beat, beat * .3f, n, .06f, 7, 0); } else Note(b0, beat * 3.9f, n, zen ? .05f : .055f, zen ? 1.1f : .7f, .03f);
                if (club) { for (int s = 0; s < 8; s++) Note(b0 + s * beat * .5f, beat * .4f, c[0] - 24, .2f, 6, 0); for (int s = 0; s < 4; s++) { int a = (int)((b0 + s * beat) * Rate); for (int i = 0; i < Rate / 4; i++) { float t = i / (float)Rate; d[a + i] += .62f * Mathf.Sin(Mathf.Tau * (46 + 90 * Mathf.Exp(-t * 34)) * t) * Mathf.Exp(-t * 13); } int h = (int)((b0 + (s + .5f) * beat) * Rate); for (int i = 0; i < Rate / 14; i++) d[(h + i) % d.Length] += .11f * Hiss(i / (float)Rate, 20000) * Mathf.Exp(-i * 70f / Rate); if (s % 2 == 1) for (int i = 0; i < Rate / 7; i++) d[a + i] += .17f * Hiss(i / (float)Rate, 9000) * Mathf.Exp(-i * 26f / Rate); } }
                else { Note(b0, beat * 1.8f, c[0] - 12, .1f, 1.6f, .01f); if (!zen) Note(b0 + 2 * beat, beat * 1.8f, c[2] - 24, .1f, 1.6f, .01f); int last = r.Range(0, c.Length); for (float s = 0; s < 4; s += zen ? 1 : .5f) if (r.Chance(zen ? .7f : .55f)) { last = Mathf.Clamp(last + r.Range(-1, 2), 0, c.Length - 1); Note(b0 + s * beat, beat * 1.4f, c[last] + 12, .055f, 3.2f, .005f); } }
            }
            return tunes[id] = Wav(d, true);
        }
        public static void Gulp() => Once(gulp ??= Make(.18f, false, t => Mathf.Sin(Mathf.Tau * (180 + t * 900) * t) * Mathf.Exp(-t * 18) * .4f), .5f);
        public static void Munch() => Once(munch ??= Make(.2f, false, t => Hiss(t, 3000) * (Mathf.Exp(-t * 40) + (t > .1f ? Mathf.Exp(-(t - .1f) * 50) : 0)) * .25f), .5f);
        public static void Flick() => Once(card ??= Make(.09f, false, t => Hiss(t, 12000) * Mathf.Exp(-t * 60) * .3f), .6f);
        public static void Chip() => Once(chip ??= Make(.12f, false, t => (Mathf.Sin(t * 19000) + Mathf.Sin(t * 26000)) * (Mathf.Exp(-t * 70) + (t > .05f ? Mathf.Exp(-(t - .05f) * 80) : 0)) * .18f), .6f);
        public static void Tick() => Once(spin ??= Make(.04f, false, t => Mathf.Sin(t * 12000) * Mathf.Exp(-t * 160) * .4f), .4f);
    }
}
