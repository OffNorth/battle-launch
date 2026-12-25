using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Végétation : ramures et palmes découpées dans des feuilles scannées, réparties en volume. Tailles d'origine conservées.</summary>
    public sealed partial class MeshKit
    {
        // Cases de la planche assets/leaves.png (voir tools/assets/foliage.py) ; pied de la feuille en bas, sauf la palme (pied à gauche).
        static Rect2 Cut(float x, float y, float w, float h) => new((x + 2) / 2048, (y + 2) / 2048, (w - 4) / 2048, (h - 4) / 2048);
        static readonly Rect2 Frond = Cut(0, 0, 2048, 512), Shady = Cut(0, 512, 1024, 1024), Sunny = Cut(1024, 512, 1024, 1024), Pine = Cut(0, 1536, 512, 512), Blades = Cut(512, 1536, 512, 512), Bloom = Cut(1024, 1536, 512, 512), Hedge = Cut(1536, 1536, 512, 512);

        int Leaf(Vector3 p, Vector3 nor, Vector2 uv, int tint, float ao, float sway, float phase)
        {
            var s = Of(Kind.Leaf); s.V.Add(M * p + O); s.N.Add((M * nor).Normalized()); s.U.Add(uv); var c = Art.Rgb(tint); c.A = Mathf.Clamp(ao * Ao, 0, 1); s.C.Add(c); s.D.Add(Mathf.Floor(Mathf.Clamp(sway, 0, 1) * 255) + 256 * Mathf.Floor(Mathf.PosMod(phase, 1) * 255)); return s.V.Count - 1;
        }
        /// <summary>Rameau : deux rectangles pliés, du pied vers la pointe. `round` : part de la normale en boule, qui donne le volume de la couronne.</summary>
        void Spray(Vector3 foot, Vector3 tip, Vector3 side, float bend, Rect2 r, int tint, Vector3 heart, Vector3 size, float ao0, float ao1, float sway, float phase, float round = .75f)
        {
            var axis = tip - foot; var nor = side.Cross(axis).Normalized(); var mid = foot + axis * .5f; if (nor.Dot(mid - heart) < 0) nor = -nor; mid += nor * bend; var t = Of(Kind.Leaf); int o = 0;
            for (int i = 0; i < 3; i++)
            {
                var c = i == 0 ? foot : i == 1 ? mid : tip; float f = i * .5f;
                for (int e = 0; e < 2; e++) { var p = c + side * (e == 0 ? -.5f : .5f); var ball = ((p - heart) / size).Normalized(); int k = Leaf(p, nor.Lerp(ball, round), new Vector2(r.Position.X + r.Size.X * e, r.Position.Y + r.Size.Y * (1 - f)), tint, Mathf.Lerp(ao0, ao1, f), sway * (.3f + .7f * f), phase); if (i == 0 && e == 0) o = k; }
            }
            Two(t.I, o, o + 2, o + 3, o + 1); Two(t.I, o + 2, o + 4, o + 5, o + 3); Two(t.J, o, o + 2, o + 3, o + 1); Two(t.J, o + 2, o + 4, o + 5, o + 3); if (Lod == 0) Two(t.K, o, o + 4, o + 5, o + 1);
        }

        void Broadleaf(Vector3 p, float h, bool dark, Rng r)
        {
            var rect = dark ? Shady : Sunny; int lod = Lod; var heart = p + Vector3.Up * (h + .55f); var size = new Vector3(1.95f, 1.75f, 1.95f); var bark = new Ink(dark ? 0x5E4C3C : 0x75695A, Surf.Bark, 1.1f); int tint = Art.Mix(dark ? 0x888B98 : 0x92949A, 0xA89A88, r.Range(0f, .35f));
            // Tronc évasé au pied, légèrement tordu, puis charpentières.
            var a = p + new Vector3(r.Range(-.1f, .1f), h * .5f, r.Range(-.1f, .1f)); var top = p + new Vector3(r.Range(-.16f, .16f), h * .93f, r.Range(-.16f, .16f)); float bevel = Bevel; Bevel = 0; Tube(p - Vector3.Up * .05f, p + Vector3.Up * .28f, .27f, .19f, bark, 11, false); Tube(p + Vector3.Up * .28f, a, .19f, .16f, bark, 11, false); Tube(a, top, .16f, .12f, bark, 9, false); Tube(top, heart + Vector3.Up * .5f, .12f, .03f, bark, 6, false);
            Lod = Mathf.Max(lod, 1); for (int i = 0; i < 5; i++) { float g = i * 1.257f + r.Range(0f, .7f), e = r.Range(.5f, 1.05f); var d = new Vector3(Mathf.Cos(g) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(g) * Mathf.Cos(e)); var b = p + (top - p) * r.Range(.74f, .98f); Tube(b, b + d * 1.5f, .07f, .02f, bark, 5, false); } Bevel = bevel;
            // Couronne : d'abord de grands rameaux visibles de loin, puis des petits qui donnent la densité de près.
            for (int pass = 0; pass < 2; pass++)
            {
                Lod = pass == 0 ? lod : Mathf.Max(lod, 1); int n = pass == 0 ? 20 : 30;
                for (int i = 0; i < n; i++)
                {
                    float y = 1 - (i + .5f) / n * 1.72f, g = i * 2.39996f + r.Range(0f, .5f) + pass, s = Mathf.Sqrt(Mathf.Max(0, 1 - y * y)); var d = new Vector3(Mathf.Cos(g) * s, y, Mathf.Sin(g) * s); var t = d.Cross(new Vector3(r.Range(-1f, 1f), r.Range(-.4f, .4f), r.Range(-1f, 1f))).Normalized();
                    var along = (d * r.Range(.35f, .8f) + t * .7f + Vector3.Down * .12f).Normalized(); d *= r.Range(.82f, 1.13f); float len = pass == 0 ? r.Range(1.75f, 2.15f) : r.Range(1.15f, 1.5f); var at = heart + d * size * (pass == 0 ? .52f : .66f); var side = along.Cross(d).Normalized() * len;
                    Spray(at - along * len * .5f, at + along * len * .5f, side, len * .12f, rect, Art.Mix(tint, 0x6E6E78, r.Range(0f, .45f)), heart - Vector3.Up * .3f, size, .22f, Mathf.Clamp(.72f + .3f * d.Y, .45f, 1), pass == 0 ? .35f : .6f, r.Value(), .6f);
                }
            }
            Lod = lod;
        }
        void Palm(Vector3 p, float h, Vector3 lean, Rng r)
        {
            int lod = Lod; Vector3 P(float t) => p + Vector3.Up * h * t + lean * Mathf.Pow(t, 1.7f); var bark = new Ink(0x94816A, Surf.Bark, 1.15f); float bevel = Bevel; Bevel = 0; const int N = 5;
            for (int i = 0; i < N; i++) { float a = i / (float)N, b = (i + 1f) / N; Tube(P(a), P(b), Mathf.Lerp(.21f, .125f, a) + (i == 0 ? .07f : 0), Mathf.Lerp(.21f, .125f, b), bark, 11, false); }
            var top = P(1); Tube(top - Vector3.Up * .15f, top + Vector3.Up * .42f, .135f, .06f, new Ink(0x7E8A4C, Surf.Bark, .8f), 9, false); Bevel = bevel; int tint = Art.Mix(0xA8ACB4, 0xB8AC94, r.Range(0f, .35f));
            for (int i = 0; i < 21; i++)
            {
                Lod = i % 2 == 0 ? lod : Mathf.Max(lod, 1); float age = i / 20f, g = i * 2.39996f + r.Range(-.15f, .15f), e = Mathf.Lerp(1.3f, -.35f, age) + r.Range(-.1f, .1f), len = Mathf.Lerp(2.5f, 3.35f, Mathf.Min(1, age * 1.6f)) * r.Range(.94f, 1.06f), droop = Mathf.Lerp(.75f, 1.25f, age) * r.Range(.85f, 1.15f), wide = i % 2 == 0 ? .5f : .42f;
                var o = new Vector3(Mathf.Cos(g), 0, Mathf.Sin(g)); var side = new Vector3(-o.Z, 0, o.X); var c = top + Vector3.Up * Mathf.Lerp(.36f, .1f, age) + o * .05f; const int K = 5; int first = 0; float phase = r.Value(); int col = age > .9f ? Art.Mix(tint, 0xB59A62, .6f) : tint; var t = Of(Kind.Leaf);
                for (int s = 0; s <= K; s++)
                {
                    float f = s / (float)K, a = e - droop * f * (.45f + .75f * f); var dir = o * Mathf.Cos(a) + Vector3.Up * Mathf.Sin(a); var up = -o * Mathf.Sin(a) + Vector3.Up * Mathf.Cos(a); if (s > 0) c += dir * len / K; float w = wide, fold = Mathf.Lerp(.25f, .62f, f);
                    for (int q = -1; q <= 1; q++) { var pt = c + side * (q * w * Mathf.Cos(fold)) - up * (Mathf.Abs(q) * w * Mathf.Sin(fold)); int k = Leaf(pt, (up + side * q * .45f + o * .1f).Normalized(), new Vector2(Frond.Position.X + Frond.Size.X * f, Frond.Position.Y + Frond.Size.Y * (.5f + .5f * q)), col, Mathf.Lerp(.35f, 1, Mathf.Min(1, f * 1.8f)) * Mathf.Lerp(1, .72f, age), f * f * .95f, phase); if (s == 0 && q == -1) first = k; }
                }
                for (int s = 0; s < K; s++) for (int q = 0; q < 2; q++) { int k = first + s * 3 + q; Two(t.I, k, k + 3, k + 4, k + 1); } int[] cut = { 0, 1, 3, 5 }; for (int s = 0; s < 3; s++) for (int q = 0; q < 2; q++) { int k = first + cut[s] * 3 + q, n = first + cut[s + 1] * 3 + q; Two(t.J, k, n, n + 1, k + 1); } if (Lod == 0) { Two(t.K, first, first + 6, first + 8, first + 2); Two(t.K, first + 6, first + 15, first + 17, first + 8); }
            }
            Lod = lod;
        }
        /// <summary>Conifère : étages de rameaux qui tombent, plus courts vers la cime (4,4 m sur le tronc d'origine).</summary>
        public void Conifer(Vector3 p, Rng r)
        {
            if (Grove != null) { Plant(p, 2, r); return; }
            int lod = Lod; float bevel = Bevel; Bevel = 0; Tube(p, p + Vector3.Up * 6.1f, .17f, .03f, new Ink(0x5B4636, Surf.Bark, 1.2f), 7, false); Bevel = bevel; var heart = p + Vector3.Up * 2.6f; int tint = Art.Mix(0xAE9CC4, 0xB8A8A0, r.Range(0f, .3f)); const int N = 34;
            for (int i = 0; i < N; i++)
            {
                Lod = i % 2 == 0 ? lod : Mathf.Max(lod, 1); float f = (i + .5f) / N, y = Mathf.Lerp(1.05f, 6.05f, f), g = i * 2.39996f + r.Range(-.2f, .2f), len = Mathf.Lerp(2.15f, .55f, f) * r.Range(.88f, 1.1f); var o = new Vector3(Mathf.Cos(g), 0, Mathf.Sin(g)); var foot = p + Vector3.Up * y; var tip = foot + o * len + Vector3.Up * Mathf.Lerp(-.55f, .5f, f * f);
                Spray(foot, tip, new Vector3(-o.Z, 0, o.X) * len * (i % 2 == 0 ? 1.15f : .9f), .1f, Pine, tint, heart, new Vector3(1.5f, 3.2f, 1.5f), .4f, .95f, .35f, r.Value(), .6f);
            }
            Lod = lod;
        }
        /// <summary>Buisson ou arbuste taillé en boule ; dans la version d'origine, une simple boule.</summary>
        public void Bush(Vector3 c, Vector3 r, int rgb, int seg = 6)
        {
            if (!Rich) { Ball(c, r, rgb, seg); return; } var q = new Rng((int)(c.X * 31 + c.Z * 17) & 0xFFFF); float big = Mathf.Max(r.X, r.Z); { float v = Bevel; Bevel = 0; Ball(c, r * .74f, new Ink(0x2C3A20, Surf.Lawn, 1.2f), 7); Bevel = v; } int n = big > .5f ? 20 : 13, tint = rgb == 0x4C7F3C ? 0x90939C : 0xA2A298;
            for (int i = 0; i < n; i++) { float y = 1 - (i + .5f) / n * 1.55f, g = i * 2.39996f, s = Mathf.Sqrt(Mathf.Max(0, 1 - y * y)); var d = new Vector3(Mathf.Cos(g) * s, y, Mathf.Sin(g) * s); var t = d.Cross(new Vector3(q.Range(-1f, 1f), .3f, q.Range(-1f, 1f))).Normalized(); var along = (d * .35f + t).Normalized() * big * 1.15f; var at = c + d * r * .86f; Spray(at - along * .5f, at + along * .5f, along.Cross(d).Normalized() * big * 1.15f, big * .12f, Hedge, tint, c, r, .6f + .3f * y, .75f + .25f * y, .12f, q.Value()); }
        }
        /// <summary>Fleurs en massif : feuillage vert et têtes colorées ; une boule de couleur dans la version d'origine.</summary>
        public void Flowers(Vector3 c, Vector3 r, int rgb, int seg = 6)
        {
            if (!Rich) { Ball(c, r, rgb, seg); return; } Bush(c - Vector3.Up * r.Y * .25f, r * .92f, 0x4C7F3C); var q = new Rng((int)(c.X * 13 + c.Z * 29) & 0xFFFF); int tint = Art.Mix(rgb, 0xFFFFFF, .12f);
            for (int i = 0; i < 7; i++) { float g = i * 2.39996f, s = i == 0 ? 0 : .78f, y = i == 0 ? 1 : .62f; var d = new Vector3(Mathf.Cos(g) * s, y, Mathf.Sin(g) * s); var t = d.Cross(new Vector3(q.Range(-1f, 1f), .1f, q.Range(-1f, 1f))).Normalized() * r.X * 1.25f; var at = c + d * r * 1.02f; Spray(at - t * .5f, at + t * .5f, t.Cross(d).Normalized() * r.X * 1.25f, .02f, Bloom, tint, c, r, .95f, 1, .2f, q.Value()); }
        }
        /// <summary>Touffe d'herbe : deux plans croisés, visible de près seulement.</summary>
        public void Tuft(Vector3 p, float h, int tint, Rng r)
        {
            if (!Rich) return; float g = r.Range(0f, 3.14f); for (int i = 0; i < 2; i++) { var s = new Vector3(Mathf.Cos(g + i * 1.5f), 0, Mathf.Sin(g + i * 1.5f)) * h * 1.25f; var t = Of(Kind.Leaf); float ph = r.Value(); int o = Leaf(p - s * .5f, Vector3.Up, Blades.Position + new Vector2(0, Blades.Size.Y), tint, .85f, 0, ph); Leaf(p - s * .5f + Vector3.Up * h, Vector3.Up, Blades.Position, tint, 1, .3f, ph); Leaf(p + s * .5f + Vector3.Up * h, Vector3.Up, Blades.Position + new Vector2(Blades.Size.X, 0), tint, 1, .3f, ph); Leaf(p + s * .5f, Vector3.Up, Blades.End, tint, .85f, 0, ph); Two(t.I, o, o + 1, o + 2, o + 3); Two(t.J, o, o + 1, o + 2, o + 3); }
        }
        /// <summary>Haie taillée le long d'un segment horizontal.</summary>
        public void HedgeRow(Vector3 a, Vector3 b, float w, float h)
        {
            if (!Rich) return; var ax = b - a; float len = ax.Length(); ax /= len; var side = new Vector3(-ax.Z, 0, ax.X); var q = new Rng((int)(a.X * 7 + a.Z * 3) & 0xFFFF); var mid = (a + b) * .5f; bool along = Mathf.Abs(ax.X) > .5f; Box(mid + Vector3.Up * h * .46f, along ? new Vector3(len, h * .86f, w * .74f) : new Vector3(w * .74f, h * .86f, len), new Ink(0x2C3A20, Surf.Lawn, 1.2f));
            for (float s = .3f; s < len; s += .62f) foreach (int f in new[] { -1, 0, 1 }) for (int l = 0; l < (f == 0 ? 1 : 2); l++) { var n = f == 0 ? Vector3.Up : side * f; var up = f == 0 ? side : Vector3.Up; var at = a + ax * (s + q.Range(-.1f, .1f)) + (f == 0 ? Vector3.Up * h : side * f * w * .46f + Vector3.Up * h * (l == 0 ? .28f : .72f)) + n * q.Range(-.02f, .06f); float z = q.Range(.8f, 1f); Spray(at - up * z * .5f, at + up * z * .5f, ax * z * (f < 0 ? -1 : 1), .05f, Hedge, 0x9092A0, at - n, Vector3.One, f == 0 ? .9f : l == 0 ? .5f : .75f, f == 0 ? .95f : l == 0 ? .7f : 1, .06f, q.Value(), .3f); }
        }
    }
}
