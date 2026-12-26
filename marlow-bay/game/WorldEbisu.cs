using System;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Ebisu Minami : bitume posé sur le vrai relief, vibreurs bleu et blanc, mur de béton, tribune, tour des juges, garages à toit bleu.
    /// Emplacements et proportions relevés sur la vue aérienne et des photos du lieu ; les enseignes sont celles du jeu. Repère du site : x est, z nord.
    /// </summary>
    public sealed partial class World3D
    {
        static Ink Goudron => new(0x2B2C30, Surf.Asphalt, 1.1f); static Ink ToitBleu => new(0x2F6C93, Surf.Corrugated, 1); static Ink Tole => new(0x8A6A58, Surf.Corrugated, 1); static Ink Beton => new(0x8E8C86, Surf.Concrete, 1.2f); static Ink Alu => new(0xB4BABD, Surf.Steel, 1.1f, .4f);
        static P2 L(float x, float z) => Map.Ebisu + new P2(x, z);
        static float Sol(P2 p) => Map.Bed(p).Y;
        static Vector3 Bank(P2 p) { const float e = 1.2f; return new Vector3(Map.Relief(p + new P2(-e, 0)) - Map.Relief(p + new P2(e, 0)), 2 * e, Map.Relief(p + new P2(0, -e)) - Map.Relief(p + new P2(0, e))).Normalized(); }

        /// <summary>Bande posée sur le relief, le long d'une boucle. `lift` : hauteur au-dessus du sol ; `cols` : découpe en travers.</summary>
        static void Drape(Draft d, Road r, float s0, float s1, float left, float right, float lift, Ink ink, float step = 2.5f, int cols = 1, float left1 = float.NaN, float right1 = float.NaN)
        {
            if (!d.Net.Fine) { lift += .5f; step = Math.Max(step, 8); } if (float.IsNaN(left1)) left1 = left; if (float.IsNaN(right1)) right1 = right; int n = Math.Max(1, Mathf.CeilToInt((s1 - s0) / step)); float L = r.Length; for (int i = 0; i < n; i++)
            {
                float t = i / (float)n, u = (i + 1f) / n, a = Map.Wrap(Mathf.Lerp(s0, s1, t), L), b = Map.Wrap(Mathf.Lerp(s0, s1, u), L); if (d.Away(r.At(a, left)) > 24) continue;
                MeshKit.Pin P(float s, float o) { var p = r.At(s, o); return new(V3(p, Sol(p) + lift), Bank(p), ink.Rgb); }
                for (int k = 0; k < cols; k++) { float f = k / (float)cols, g = (k + 1f) / cols; d.Sheet(ink, P(a, Mathf.Lerp(Mathf.Lerp(left, left1, t), Mathf.Lerp(right, right1, t), f)), P(b, Mathf.Lerp(Mathf.Lerp(left, left1, u), Mathf.Lerp(right, right1, u), f)), P(b, Mathf.Lerp(Mathf.Lerp(left, left1, u), Mathf.Lerp(right, right1, u), g)), P(a, Mathf.Lerp(Mathf.Lerp(left, left1, t), Mathf.Lerp(right, right1, t), g)), true, false); }
            }
        }
        /// <summary>Surface quelconque posée sur le relief, par petits carreaux.</summary>
        static void Pave(Draft d, Func<P2, float> edge, P2 lo, P2 hi, float lift, Ink ink)
        {
            float g = d.Net.Fine ? 2 : 7; if (!d.Net.Fine) lift += .5f; float x0 = Math.Max(lo.X, d.B.Center.X - 63), x1 = Math.Min(hi.X, d.B.Center.X + 63), z0 = Math.Max(lo.Z, d.B.Center.Z - 63), z1 = Math.Min(hi.Z, d.B.Center.Z + 63);
            for (float z = MathF.Floor(z0 / g) * g; z < z1; z += g) for (float x = MathF.Floor(x0 / g) * g; x < x1; x += g)
                {
                    var c = new[] { new P2(x, z), new P2(x, z + g), new P2(x + g, z + g), new P2(x + g, z) }; var e = Array.ConvertAll(c, q => edge(q)); int into = 0; foreach (float v in e) if (v <= 0) into++; if (into == 0) continue;
                    // Carreau de bord : on garde la partie qui est dedans.
                    var p = new System.Collections.Generic.List<P2>(); for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; if (e[i] <= 0) p.Add(c[i]); if (e[i] <= 0 != e[j] <= 0) p.Add(c[i] + (c[j] - c[i]) * (e[i] / (e[i] - e[j]))); }
                    MeshKit.Pin P(P2 q) => new(V3(q, Sol(q) + lift), Bank(q), ink.Rgb); for (int i = 1; i + 1 < p.Count; i++) d.Sheet(ink, P(p[0]), P(p[i]), P(p[i + 1]), null, true, false);
                }
        }
        void EbisuGround(Draft d, Field f)
        {
            var r = Map.Minami; float L = r.Length, H = Map.MinamiHalf; bool fine = d.Net.Fine;
            Pave(d, Map.PaddockEdge, L2(-100, -120), L2(62, -8), .02f, new Ink(0x4A4B4D, Surf.Asphalt, 1)); Pave(d, UpperLot, L2(-112, -24), L2(-50, 24), .015f, Gravier); Drape(d, r, 0, L, -H, H, .03f, Goudron, 2.5f, fine ? 5 : 2); Pave(d, Forecourt, L2(-108, -68), L2(-82, -45), .018f, new Ink(0x505154, Surf.Asphalt, 1));
            if (!fine) return; var blanc = new Ink(0xDAD8CF, Surf.Concrete, 1); var bleu = new Ink(0x2766B0, Surf.Concrete, 1); var vert = new Ink(0x3E7A66, Surf.Concrete, 1.1f); foreach (int e in new[] { -1, 1 }) Drape(d, r, 0, L, e * (H - .34f), e * (H - .16f), .045f, blanc);
            // Vibreurs larges à l'intérieur des virages, et bandes peintes en vert derrière.
            const float P = 1.35f; int n = (int)(L / P); for (int i = 0; i < n; i++) { float s = i * L / n, k = Map.Bend(r, s + .7f, 10); if (Math.Abs(k) < .014f || d.Away(r.At(s)) > 16) continue; int e = Math.Sign(k); float wide = 1.1f + Mathf.Clamp(Math.Abs(k) * 45, 0, 1.6f); if (r.Project(r.At(Map.Wrap(s, L), e * (H + wide)), out _, out _) < H + wide - .8f) continue; Drape(d, r, s, s + L / n, e * (H - .1f), e * (H + wide), .05f, i % 2 == 0 ? bleu : blanc, P); Drape(d, r, s, s + L / n, e * (H + wide), e * (H + wide + 1.7f), .02f, vert, P); }
            // Gomme : longues traînées sombres là où les voitures glissent.
            var rubber = new Ink(0x1C1C1F, Surf.Asphalt, 1.3f); var g = new Rng(733); for (int i = 0; i < 90; i++) { float s = g.Range(0, L), len = g.Range(9f, 34f), k = Map.Bend(r, Map.Wrap(s + len * .5f, L), 12), o = g.Range(-4.4f, 4.4f), shift = -Math.Sign(k) * g.Range(.4f, 2.4f); if (Math.Abs(k) < .006f && g.Chance(.6f)) continue; if (d.Away(r.At(s)) > 60) continue; foreach (float w in new[] { 0, 1.5f }) { float a = Mathf.Clamp(o + w, -H + .7f, H - .9f), b = Mathf.Clamp(a + shift, -H + .7f, H - .9f); Drape(d, r, s, s + len, a, a + .24f, .038f, rubber, 2.5f, 1, b, b + .2f); } }
            // Places peintes des voitures de drift, devant le portail.
            foreach (var (at, yaw, _) in Map.Showcase) { var fw = new P2(Mathf.Sin(Mathf.DegToRad(yaw)), Mathf.Cos(Mathf.DegToRad(yaw))); var g2 = new P2(fw.Z, -fw.X); foreach (int e in new[] { -1, 1 }) { var a = at + g2 * (e * 1.55f) - fw * 2.5f; if (d.Away(a) > 8) continue; var u = fw * 5f; var t = g2 * .06f; MeshKit.Pin P2D(P2 q) => new(V3(q, Sol(q) + .04f), Bank(q), blanc.Rgb); for (int q = 0; q < 4; q++) { var a0 = a + u * (q / 4f); var a1 = a + u * ((q + 1) / 4f); d.Sheet(blanc, P2D(a0 - t), P2D(a1 - t), P2D(a1 + t), P2D(a0 + t), true, false); } } }
            // Damier de l'arrivée.
            for (int i = 0; i < 13; i++) for (int j = 0; j < 2; j++) Drape(d, r, Map.MinamiLine + j, Map.MinamiLine + j + 1, -H + .4f + i * .94f, -H + .4f + (i + 1) * .94f, .05f, (i + j) % 2 == 0 ? blanc : new Ink(0x17181A, Surf.Concrete, 1), 1);
        }
        static P2 L2(float x, float z) => L(x, z);
        /// <summary>Esplanade devant le portail, où attendent les voitures de drift du club.</summary>
        static float Forecourt(P2 p) { float x = p.X - Map.Ebisu.X, z = p.Z - Map.Ebisu.Z; float a = Math.Max(Math.Abs(x + 95) - 11.5f, Math.Abs(z + 51) - 4.6f), b = Math.Max(Math.Abs(x + 100) - 4.5f, Math.Abs(z + 58) - 8); return Math.Min(a, b); }
        /// <summary>Rien ne pousse sur le bitume ni sous les constructions.</summary>
        static readonly (P2 at, float r)[] built = { (L(10, -68), 15), (L(34, -82), 15), (L(52, -94), 13), (L(75, -108), 17), (L(132, -97), 11), (L(150, -84), 14), (L(161, -62), 11), (L(-32, -27), 15), (L(-58, -50), 10), (L(-66, -36), 9), (L(-44, -66), 10), (L(-34, -76), 8), (L(-66, -73), 10), (L(-54, -84), 10), (L(-42, -95), 10), (L(-31, -104), 9), (L(-74, 24), 13), (L(-92, 46), 9), (L(20, -88), 15), (L(-95, -51), 13), (L(-102, -61), 7) };
        internal static bool EbisuBare(P2 p, float m) { if (Map.MinamiEdge(p) < 6 + m || UpperLot(p) < 3 + m) return true; foreach (var (at, r) in built) if (P2.Distance(at, p) < r + m) return true; return false; }
        static readonly P2[] upper = { L(-108, -8), L(-88, 20), L(-74, 14), L(-62, -4), L(-58, -14), L(-76, -20), L(-100, -18) };
        static float UpperLot(P2 p) { float best = -99; for (int i = 0; i < upper.Length; i++) { var a = upper[i]; var e = upper[(i + 1) % upper.Length] - a; var w = p - a; best = Math.Max(best, (w.Z * e.X - w.X * e.Z) / e.Length); } return best; }

        // ---- Constructions ----------------------------------------------------------------------
        static int[] Tones => new[] { 0xC23A2B, 0x1F6FA8, 0xE0A030, 0x2F6F73, 0x26282E, 0xD9552B }; static readonly string[] Brands = { "DORSEY", "TANARO", "ORLAN", "HOLT PARTS", "PELL OIL", "GANNET TYRES" };
        /// <summary>Repère local posé au sol, z vers `face`.</summary>
        static void Base(Draft d, P2 p, float y, P2 face) => d.K.Stand(V3(p, y), new Vector3(face.X, 0, face.Z));
        static void Affiche(Draft d, Vector3 at, float w, float h, int tone, string text, bool dark = true) { var k = d.K; k.Box(at, new Vector3(w, h, .07f), new Ink(tone, Surf.Cotton, .6f)); if (text != null) d.Signs.Add((text, k.M * (at + new Vector3(0, 0, .06f)) + k.O, k.M * Vector3.Back, w * .86f, dark)); }
        static void Banner(Draft d, Vector3 at, int tone, string text) { var k = d.K; k.Tube(at, at + Vector3.Up * 4.2f, .03f, .025f, Posts, 5); k.Box(at + new Vector3(.36f, 2.6f, 0), new Vector3(.66f, 3, .02f), new Ink(tone, Surf.Cotton, 1)); if (text != null) d.Signs.Add((string.Join("\n", text.ToCharArray()), k.M * (at + new Vector3(.36f, 2.6f, .04f)) + k.O, k.M * Vector3.Back, .62f, true)); }
        void Pile(Draft d, P2 p, P2 face, int n, bool blue) { var k = d.K; Base(d, p, Sol(p), face); for (int i = 0; i < n; i++) { float x = (i - (n - 1) * .5f) * .7f; int rows = 3 + (i * 7 + n) % 2; for (int q = 0; q < rows; q++) k.Tube(new Vector3(x, q * .25f - .1f, 0), new Vector3(x, q * .25f + .13f, 0), .34f, .34f, blue && i % 3 == 0 ? new Ink(0x3F9BD0, Surf.Rubber, 1) : new Ink(0x1B1C1E, Surf.Rubber, 1.3f), 9); } d.Solid(0, .45f, 0, n * .7f, 1, .75f); k.Rest(); }

        void EbisuWall(Draft d, float y0)
        {
            var k = d.K; var r = Map.Minami; float H = Map.MinamiHalf, L = r.Length;
            // Mur de béton à droite de la ligne droite, écaillé, un reste de bleu en haut ; il continue autour du premier virage.
            for (float s = Map.WallFrom; s < Map.WallTo + 96; s += 3) { float o = H + 1.25f; P2 a = r.At(s, o), b = r.At(s + 3, o), m = (a + b) * .5f; if (r.Project(m, out _, out _) < H + .6f) continue; var dir = b - a; float ya = Sol(a), yb = Sol(b), len = dir.Length; k.Rest(); var u = V3(dir * (1 / len), 0); var across = new Vector3(u.Z, 0, -u.X) * .17f; Vector3 A = V3(a, ya - .4f), B = V3(b, yb - .4f), up = Vector3.Up * 1.45f; var c = Beton; k.Quad(A - across, A - across + up, B - across + up, B - across, c); k.Quad(B + across, B + across + up, A + across + up, A + across, c); k.Quad(A - across + up, A + across + up, B + across + up, B - across + up, c); var paint = new Ink(0x5E83A8, Surf.Concrete, 1.4f); if ((int)(s / 3) % 5 != 2) { var lo = Vector3.Up * 1.1f; var off = -across * 1.04f; k.Quad(A + off + lo, A + off + up, B + off + up, B + off + lo, paint); } k.Stand(V3(m, (ya + yb) * .5f), u); d.Solid(0, .45f, 0, .36f, 1.5f, len + .05f); k.Rest(); }
            // Rails là où le terrain tombe ; piles de pneus au bout des virages ; blocs de béton entre les deux lignes droites.
            for (float s = 0; s < L; s += 4) foreach (int e in new[] { -1, 1 })
                {
                    if (e > 0 && s > Map.WallFrom - 5 && s < Map.WallTo + 98) continue; float o = e * (H + 3.6f); P2 a = r.At(s, o), b = r.At(Map.Wrap(s + 4, L), o), m = (a + b) * .5f; if (r.Project(m, out _, out _) < H + 2.8f || Map.PaddockEdge(m) < 2.5f || Sol(r.At(s, e * (H + 13))) > Sol(m) - 1.6f && Sol(r.At(s, e * (H + 13))) < Sol(m) + 2.2f) continue; float len = P2.Distance(a, b); if (len < 1) continue;
                    var u = V3((b - a) * (1 / len), 0); float ya = Sol(a), yb = Sol(b); for (int q = 0; q < 2; q++) k.Tube(V3(a, ya + .42f + q * .24f), V3(b, yb + .42f + q * .24f), .085f, .085f, Alu, 5, false); k.Tube(V3(a, ya - .3f), V3(a, ya + .74f), .05f, .05f, Posts, 5); k.Stand(V3(m, (ya + yb) * .5f), u); d.Solid(0, .45f, 0, .22f, .9f, len); k.Rest();
                }
            for (float s = 0; s < L; s += 9) { float b = Map.Bend(r, s, 9); if (Math.Abs(b) < .024f) continue; int e = -Math.Sign(b); var p = r.At(s, e * (H + 2.4f)); if (e > 0 && s > Map.WallFrom - 8 && s < Map.WallTo + 98 || r.Project(p, out _, out _) < H + 1.6f || Map.PaddockEdge(p) < 2) continue; var n = r.At(s) - p; Pile(d, p, n * (1 / n.Length), 6, (int)(s / 9) % 3 == 0); }
            for (int i = 0; i < 26; i++) { var a = L2(8, -52); var e = L2(82, -82) - a; var dir = e * (1 / e.Length); var p = a + dir * (i * 3f + 1); if (r.Project(p, out _, out _) < H + 1.2f) continue; Base(d, p, Sol(p), new P2(-dir.Z, dir.X)); k.Box(new Vector3(0, .35f, 0), new Vector3(2.7f, .95f, .7f), Beton); d.Solid(0, .35f, 0, 2.7f, .95f, .7f); k.Rest(); }
            for (int i = 0; i < 20; i++) { float a = i * Mathf.Tau / 20; var p = L2(118 + Mathf.Cos(a) * 13 + Mathf.Sin(a) * 5, -64 + Mathf.Sin(a) * 10); if (r.Project(p, out _, out _) < H + 1.5f) continue; Pile(d, p, new P2(Mathf.Cos(a), Mathf.Sin(a)), 4, i % 4 == 0); }
            // Panneaux de virage, bornes, cônes de corde.
            foreach (var (s, e) in new[] { (398f, 1), (424f, 1), (578f, -1), (655f, 1), (28f, 1), (945f, 1), (965f, 1) }) { var p = r.At(s, e * (H + 4.6f)); if (r.Project(p, out _, out _) < H + 2 || e > 0 && s > 390 && s < 430) p = r.At(s, e * (H + 2.6f)); var n = r.At(Map.Wrap(s - 24, L)) - p; Base(d, p, Sol(p), n * (1 / n.Length)); foreach (int q in new[] { -1, 1 }) k.Tube(new Vector3(q * 1.1f, -.3f, 0), new Vector3(q * 1.1f, 1.9f, 0), .05f, .05f, Posts, 5); k.Box(new Vector3(0, 1.45f, .02f), new Vector3(2.8f, .8f, .06f), 0xE8E5DA); for (int q = 0; q < 3; q++) { float x = -.9f + q * .9f; k.Box(new Vector3(x, 1.45f, .06f), new Vector3(.42f, .66f, .03f), 0xC23A2B); } k.Rest(); }
        }

        /// <summary>Travées de la grande tribune : centre, côté piste, niveau du sol (pour les essais).</summary>
        public static P2 Shop4; public static readonly (P2 At, P2 Face, float Y)[] MainStand = new (P2, P2, float)[7];
        void EbisuStands(Draft d, float y0)
        {
            var k = d.K; var r = Map.Minami; var axis = L(62, -98) - L(-9, -55); float total = axis.Length; axis = axis * (1 / total); var face = new P2(-axis.Z, axis.X); if (face.Z < 0) face = face * -1f; int kinds = 0; const int M = 7; float w = total / M; var bench = new Ink(0x2E5C96, Surf.Planks, 1); var rust = new Ink(0x7C4B3A, Surf.Rust, 1); var white = new Ink(0xDDDAD0, Surf.Corrugated, 1);
            // Tribune principale : sept travées en escalier dans la pente, bancs bleus sur une charpente rouillée, bandeau, auvent, drapeaux.
            for (int i = 0; i < M; i++)
            {
                var c = L(-9, -55) + axis * ((i + .5f) * w) - face * 5.2f; float lo = 99, hi = -99; foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { float h = Sol(c + axis * (a * w * .5f) + face * (b * 4.6f)); lo = Math.Min(lo, h); hi = Math.Max(hi, h); } float y = hi + .2f; Base(d, c, y, face); float R(float z) => 1.2f + (4 - z) * .46f; MainStand[i] = (c, face, y); float under = y - lo + .6f;
                foreach (int e in new[] { -1, 1 }) foreach (float z in new[] { 4.2f, 0, -4.4f }) { k.Tube(new Vector3(e * (w * .5f - .15f), -under, z), new Vector3(e * (w * .5f - .15f), R(z), z), .1f, .1f, rust, 6); } foreach (int e in new[] { -1, 1 }) k.Tube(new Vector3(e * (w * .5f - .15f), R(4.2f) - .1f, 4.2f), new Vector3(e * (w * .5f - .15f), R(-4.4f) - .1f, -4.4f), .12f, .12f, rust, 6);
                for (int q = 0; q < 8; q++) { float z = 3.8f - q * 1.05f, h = R(z); k.Box(new Vector3(0, h - .06f, z), new Vector3(w, .1f, 1.05f), new Ink(0x6B5D50, Surf.Planks, 1)); k.Box(new Vector3(0, h + .4f, z - .25f), new Vector3(w - 1.3f, .08f, .36f), bench); k.Box(new Vector3(0, h + .2f, z - .25f), new Vector3(w - 1.4f, .32f, .06f), rust); for (float s = -w * .5f + 1; s < w * .5f - .8f; s += .74f) if (d.R.Chance(.5f)) Seats.Add((k.M * new Vector3(s, h + .46f, z - .25f) + k.O, Mathf.Atan2(face.X, -face.Z))); }
                // Dessous ouvert : un plancher en pente, un garde-corps, un fond en hauteur et des poteaux.
                Slope3(d, new Vector3(0, R(0) - .2f, -.1f), w, 9.2f, .46f); d.Solid(0, .7f, 4.55f, w, 2.2f, .2f); d.Solid(0, R(-4.4f) + 1.2f, -4.75f, w, 2.6f, .2f); foreach (float z in new[] { 4.2f, 0, -4.4f }) d.Solid(-w * .5f + .15f, (R(z) - under) * .5f, z, .24f, R(z) + under, .24f); k.Box(new Vector3(0, 1.65f, 4.5f), new Vector3(w, .05f, .05f), Posts); Affiche(d, new Vector3(0, 1.35f, 4.62f), w - .1f, .95f, 0xECEAE2, i % 2 == 0 ? "EBISU MINAMI" : "ドリフトスタジアム", false); for (int q = 0; q < 3; q++) { int b = (i * 3 + q) % 6; Affiche(d, new Vector3((q - 1) * w / 3, .28f, 4.58f), w / 3 - .15f, .9f, Tones[b], Brands[b]); }
                k.Box(new Vector3(0, R(-4.4f) + 1.2f, -4.7f), new Vector3(w, 2.6f, .12f), white); if (i is >= 1 and <= 4) { float h = R(-4.4f) + 3; foreach (int e in new[] { -1, 1 }) k.Tube(new Vector3(e * w * .42f, R(-1.6f), -1.6f), new Vector3(e * w * .42f, h, -1.6f), .08f, .08f, rust, 6); k.Quad(new Vector3(-w * .5f, h - .3f, -5.6f), new Vector3(-w * .5f, h + .35f, 0), new Vector3(w * .5f, h + .35f, 0), new Vector3(w * .5f, h - .3f, -5.6f), i < 3 ? Tole : ToitBleu); k.Quad(new Vector3(-w * .5f, h - .36f, -5.6f), new Vector3(w * .5f, h - .36f, -5.6f), new Vector3(w * .5f, h + .29f, 0), new Vector3(-w * .5f, h + .29f, 0), rust); }
                for (int q = 0; q < 3; q++) Banner(d, new Vector3((q - 1) * w * .33f, R(-4.4f) + 1.6f, -4.9f), Tones[(i + q * 2) % 6], (kinds++ % 3) switch { 0 => "ドリフト", 1 => null, _ => "エビス" }); k.Rest();
            }
            // Gradins en aluminium autour du premier virage.
            foreach (var (x, z, tx, tz, len, rows) in new[] { (75f, -108f, 82f, -92f, 26f, 7), (132f, -97f, 122f, -80f, 12f, 6), (150f, -84f, 134f, -76f, 22f, 6), (161f, -62f, 144f, -58f, 13f, 6) }) { var p = L(x, z); var f = L(tx, tz) - p; f = f * (1 / f.Length); float w2 = len * .5f; float y = -99; var side = new P2(-f.Z, f.X); foreach (float a in new[] { -w2, 0, w2 }) y = Math.Max(y, Sol(p + side * a)); Terrace(d, p, y, f, len, rows); }
            Terrace(d, L(-74, 24), Sol(L(-74, 24)) + .1f, new P2(.86f, .5f), 24, 4); Terrace(d, L(-92, 46), Sol(L(-92, 46)) + .1f, new P2(.5f, .86f), 14, 3);
        }
        /// <summary>Plancher incliné des gradins : on s'y tient dessus, on passe dessous. `climb` : montée par mètre vers l'arrière.</summary>
        static void Slope3(Draft d, Vector3 c, float w, float deep, float climb) { float a = Mathf.Atan(climb); d.Boxes.Add((d.K.M * c + d.K.O, new Vector3(w, .22f, deep / Mathf.Cos(a)), d.K.M * new Basis(Vector3.Right, a))); }
        /// <summary>Fondation : un soubassement de béton descend jusque sous le point le plus bas du terrain, pour qu'aucun mur ne flotte sur la pente. `c` : centre, `y` : niveau du bas des murs.</summary>
        static void Footing(Draft d, Vector3 c, float w, float deep, float y)
        {
            var k = d.K; float lo = y; for (int i = 0; i <= 4; i++) for (int j = 0; j <= 4; j++) { var q = k.M * (c + new Vector3((i / 4f - .5f) * w, 0, (j / 4f - .5f) * deep)) + k.O; lo = Math.Min(lo, Sol(new P2(q.X, q.Z)) - k.O.Y); } lo -= .9f; if (lo > y - .05f) return; k.Box(new Vector3(c.X, (lo + y) * .5f + .05f, c.Z), new Vector3(w + .16f, y - lo + .1f, deep + .16f), Beton); d.Solid(c.X, (lo + y) * .5f, c.Z, w + .16f, y - lo, deep + .16f);
        }
        void Terrace(Draft d, P2 p, float y, P2 f, float w, int rows)
        {
            var k = d.K; Base(d, p, y, f); float dep = rows * .8f; for (int i = 0; i < rows; i++) { float h = .55f + i * .42f, z = dep * .5f - (i + .5f) * .8f; k.Box(new Vector3(0, h, z), new Vector3(w, .06f, .34f), Alu); k.Box(new Vector3(0, h - .32f, z + .38f), new Vector3(w, .05f, .42f), Alu); for (float s = -w * .5f + .5f; s < w * .5f - .4f; s += .74f) if (d.R.Chance(.42f)) Seats.Add((k.M * new Vector3(s, h + .05f, z) + k.O, Mathf.Atan2(f.X, -f.Z))); }
            for (float s = -w * .5f + .2f; s <= w * .5f; s += (w - .4f) / Mathf.Ceil(w / 2.6f)) { k.Tube(new Vector3(s, .3f, dep * .5f), new Vector3(s, .5f + rows * .42f, -dep * .5f), .035f, .035f, Alu, 5, false); k.Tube(new Vector3(s, -1.4f, -dep * .5f), new Vector3(s, 1.4f + rows * .42f, -dep * .5f), .035f, .035f, Alu, 5, false); k.Tube(new Vector3(s, -1, dep * .4f), new Vector3(s, .5f, dep * .4f), .035f, .035f, Alu, 5, false); } foreach (float h in new[] { .9f, 1.4f }) k.Tube(new Vector3(-w * .5f, h + rows * .42f, -dep * .5f), new Vector3(w * .5f, h + rows * .42f, -dep * .5f), .03f, .03f, Alu, 5); Slope3(d, new Vector3(0, .3f + rows * .21f, 0), w, dep, .525f); for (float s = -w * .5f + .2f; s <= w * .5f; s += (w - .4f) / Mathf.Ceil(w / 2.6f)) d.Solid(s, rows * .21f, -dep * .5f, .12f, rows * .42f + 2.8f, .12f); k.Rest();
        }
        void EbisuGarages(Draft d, float y0)
        {
            var k = d.K; var wall = new Ink(0xC9C6BA, Surf.Corrugated, 1); var frame = new Ink(0x6E6A62, Surf.PaintMetal, 1.2f); int bay = 0;
            // Deux rangées de garages à toit bleu, le long du paddock et de la route du bas. Un sur trois est fermé.
            void Row(P2 a, P2 b, P2 toward, float deep)
            {
                var e = b - a; float len = e.Length; e = e * (1 / len); var f = new P2(-e.Z, e.X); if ((toward - a).X * f.X + (toward - a).Z * f.Z < 0) f = f * -1f; int n = Math.Max(1, Mathf.RoundToInt(len / 4)); float w = len / n; for (int i = 0; i < n; i++, bay++)
                {
                    var c = a + e * ((i + .5f) * w); float y = Math.Max(Sol(c + f * (deep * .5f + .3f)), Sol(c)) + .06f; Base(d, c, y, f); float z = deep * .5f; const float H = 2.7f; Footing(d, Vector3.Zero, w, deep, 0); k.Box(new Vector3(0, H * .5f, -z + .06f), new Vector3(w, H, .1f), wall); foreach (int s in new[] { -1, 1 }) k.Box(new Vector3(s * (w * .5f - .05f), H * .5f, 0), new Vector3(.1f, H, deep), wall); k.Quad(new Vector3(-w * .5f, H - .15f, -z - .3f), new Vector3(-w * .5f, H + .45f, z + .7f), new Vector3(w * .5f, H + .45f, z + .7f), new Vector3(w * .5f, H - .15f, -z - .3f), ToitBleu); k.Quad(new Vector3(-w * .5f, H - .2f, -z - .3f), new Vector3(w * .5f, H - .2f, -z - .3f), new Vector3(w * .5f, H + .4f, z + .7f), new Vector3(-w * .5f, H + .4f, z + .7f), frame); k.Box(new Vector3(0, H + .12f, z), new Vector3(w, .55f, .08f), frame); d.Signs.Add(((bay + 1).ToString(), k.M * new Vector3(-w * .5f + .5f, H + .12f, z + .06f) + k.O, k.M * Vector3.Back, .5f, true));
                    d.Solid(0, H * .5f, -z + .1f, w, H, .25f); foreach (int s in new[] { -1, 1 }) d.Solid(s * w * .5f, H * .5f, 0, .15f, H, deep); d.Solid(0, H + .2f, 0, w, .3f, deep);
                    if (bay % 3 == 1) { k.Box(new Vector3(0, H * .5f - .05f, z - .05f), new Vector3(w - .2f, H - .1f, .07f), new Ink(Art.Mix(0x9AA3A6, 0x4A7391, bay % 2), Surf.Corrugated, 1.2f)); d.Solid(0, H * .5f, z - .05f, w, H, .15f); k.Rest(); continue; }
                    // Atelier ouvert : établi, panneau d'outils, servante, pneus, voiture ou moteur sur chandelles.
                    k.Box(new Vector3(0, .85f, -z + .5f), new Vector3(w - .7f, .07f, .65f), new Ink(0x7A5F45, Surf.Planks, 1)); k.Box(new Vector3(0, .42f, -z + .5f), new Vector3(w - .8f, .8f, .5f), new Ink(0x3A4450, Surf.PaintMetal, 1)); k.Box(new Vector3(0, 1.65f, -z + .15f), new Vector3(w - 1.2f, .95f, .04f), 0x2C5C7E); for (int q = 0; q < 7; q++) k.Box(new Vector3(-w * .5f + 1 + q * (w - 2) / 6, 1.65f + (q % 2) * .16f, -z + .2f), new Vector3(.05f, .28f + q % 3 * .08f, .02f), 0xB9BEC0);
                    k.Box(new Vector3(w * .5f - .5f, .5f, -z + 1.6f), new Vector3(.5f, .95f, .7f), Tones[bay % 6]); for (int q = 0; q < 4; q++) k.Tube(new Vector3(-w * .5f + .5f, q * .22f, -z + 1.7f), new Vector3(-w * .5f + .5f, q * .22f + .2f, -z + 1.7f), .32f, .32f, new Ink(0x1B1C1E, Surf.Rubber, 1.3f), 10); k.Box(new Vector3(0, H - .1f, 0), new Vector3(1.3f, .05f, .12f), 0xFFF6E4, true);
                    k.Rest();
                }
            }
            var paddock = L(-20, -60); Row(L(-70, -29), L(-62, -42), paddock, 4.4f); Row(L(-61, -43), L(-46, -61), paddock, 4.4f); Row(L(-45, -62), L(-33, -76), paddock, 4.4f); var low = L(-55, -62); Row(L(-73, -66), L(-53, -84), low, 6.4f); Row(L(-52, -85), L(-29, -105), low, 6.4f);
            // Grand atelier derrière la tribune.
            {
                var c = L(20, -86); var axis = L(62, -98) - L(-9, -55); axis = axis * (1 / axis.Length); var f = new P2(axis.Z, -axis.X); if (f.Z > 0) f = f * -1f; c = Shop4 = c + f * 5; /* passage libre derrière la tribune */ float y = -99, lo = 99; foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { float h = Sol(c + axis * (a * 11.5f) + f * (b * 4.6f)); y = Math.Max(y, h); lo = Math.Min(lo, h); } y = (y * 2 + lo) / 3; Base(d, c, y, f); k.Box(new Vector3(0, 2.2f, 0), new Vector3(23, 4.4f, 9), wall); Footing(d, Vector3.Zero, 23, 9, 0); d.Solid(0, 1.5f, 0, 23, 7, 9); k.Loft(new Vector3(0, 4.4f, 0), new Vector2(24, 10), new Vector2(24, .4f), 1.7f, Vector2.Zero, ToitBleu); for (int i = 0; i < 4; i++) { float x = -8.4f + i * 5.6f; k.Box(new Vector3(x, 1.5f, 4.53f), new Vector3(4.4f, 3.2f, .08f), new Ink(i == 2 ? 0x2C5C7E : 0xA8ADAF, Surf.Corrugated, 1.3f)); } Affiche(d, new Vector3(-3, 3.85f, 4.6f), 11, .9f, 0x1F4E7E, "エビスサーキット"); Affiche(d, new Vector3(7, 3.85f, 4.6f), 6, .9f, 0xC23A2B, "DRIFT SCHOOL"); k.Rest();
            }
            // Tour des juges, au-dessus du dernier virage : étage vitré, terrasse, bandeaux.
            {
                var c = L(-32, -27); var f = new P2(.72f, -.69f); float y = -99; foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) y = Math.Max(y, Sol(c + new P2(a * 5, b * 4))); Base(d, c, y, f); var w2 = new Ink(0xE4E1D6, Surf.Plaster, 1); k.Box(new Vector3(0, 3.1f, 0), new Vector3(8.6f, 6.6f, 6.6f), w2); Footing(d, Vector3.Zero, 8.6f, 6.6f, -.2f); d.Solid(0, 2.8f, 0, 8.6f, 8, 6.6f); k.Box(new Vector3(0, 3.3f, 3.32f), new Vector3(8, 1.15f, .06f), new Ink(0x1E2C34, Surf.Plain, .2f, .3f)); for (int i = 0; i < 5; i++) k.Box(new Vector3(-4 + i * 2, 3.3f, 3.36f), new Vector3(.09f, 1.2f, .06f), 0xE8E5DA); Affiche(d, new Vector3(-2.1f, 4.75f, 3.36f), 4, 1.1f, 0xF1EFE6, "TANARO", false); Affiche(d, new Vector3(2.1f, 4.75f, 3.36f), 4, 1.1f, 0x1F6FA8, "ORLAN"); Affiche(d, new Vector3(0, 1.9f, 3.36f), 8.2f, 1, 0x26282E, "JUDGES  審査員"); Affiche(d, new Vector3(0, 6.9f, 3.4f), 8.4f, 1, 0x1F4E7E, "EBISU MINAMI");
                k.Box(new Vector3(0, 6.45f, 0), new Vector3(9, .16f, 7), Tole); foreach (int s in new[] { -1, 1 }) { k.Tube(new Vector3(s * 4.3f, 7.4f, 3.2f), new Vector3(s * 4.3f, 7.4f, -3.2f), .04f, .04f, Posts, 5); foreach (float z in new[] { -3.2f, 0, 3.2f }) k.Tube(new Vector3(s * 4.3f, 6.4f, z), new Vector3(s * 4.3f, 7.4f, z), .04f, .04f, Posts, 5); } k.Box(new Vector3(-9, 1.85f, -.6f), new Vector3(9, 4.1f, 7), wall); Footing(d, new Vector3(-9, 0, -.6f), 9, 7, -.2f); d.Solid(-9, 1.4f, -.6f, 9, 5, 7); k.Loft(new Vector3(-9, 3.9f, -.6f), new Vector2(10, 8), new Vector2(10, .4f), 1.3f, Vector2.Zero, ToitBleu); for (int i = 0; i < 3; i++) Banner(d, new Vector3(-3 + i * 3, 6.5f, -2.8f), Tones[i * 2], null); k.Rest();
            }
            // Talus de blocs sous la tour, distributeurs, cônes, remorques, panneau d'entrée, engins du terre-plein.
            for (int i = 0; i < 7; i++) { var p = L(-26 + i * 1.1f, -11 - i * 2.4f); var f = new P2(.91f, .41f); if (Map.Minami.Project(p, out _, out _) < Map.MinamiHalf + 1.6f) continue; Base(d, p, Sol(p), f); for (int q = 0; q < 2; q++) k.Box(new Vector3(0, .35f + q * .8f, -q * .3f), new Vector3(2.5f, .78f, .8f), Beton); d.Solid(0, .7f, 0, 2.5f, 1.7f, 1); k.Rest(); }
            for (int i = 0; i < 4; i++) { var p = L(-38 + i * 1.3f, -46.5f); Base(d, p, Sol(p), new P2(-.3f, -.95f)); k.Box(new Vector3(0, .92f, 0), new Vector3(1.05f, 1.86f, .75f), new[] { 0xC23A2B, 0xECEAE2, 0x1F6FA8, 0xECEAE2 }[i]); k.Box(new Vector3(0, 1.3f, .39f), new Vector3(.85f, .8f, .03f), 0xDDF2FF, true); for (int q = 0; q < 12; q++) k.Tube(new Vector3(-.33f + q % 6 * .13f, 1.12f + q / 6 * .34f, .41f), new Vector3(-.33f + q % 6 * .13f, 1.34f + q / 6 * .34f, .41f), .04f, .04f, Tones[(q + i) % 6], 6); k.Box(new Vector3(0, .35f, .39f), new Vector3(.6f, .16f, .03f), 0x17181A); d.Solid(0, .92f, 0, 1.05f, 1.86f, .75f); k.Rest(); }
            foreach (var (x, z, a) in new[] { (30f, -105f, .5f), (42f, -110f, .5f), (-3f, -84f, 2f) }) { var p = L(x, z); Base(d, p, Sol(p), new P2(Mathf.Cos(a), Mathf.Sin(a))); k.Box(new Vector3(0, .62f, 0), new Vector3(2.2f, .14f, 5.2f), new Ink(0x5B6066, Surf.Steel, 1.2f)); foreach (int s in new[] { -1, 1 }) { foreach (float q in new[] { -.5f, .5f }) k.Tube(new Vector3(s * 1.12f, .34f, q), new Vector3(s * 1.34f, .34f, q), .34f, .34f, 0x17181A, 12); k.Box(new Vector3(s * 1.05f, .8f, 0), new Vector3(.06f, .24f, 5.2f), 0xC23A2B); } k.Box(new Vector3(0, .5f, 3.4f), new Vector3(.12f, .12f, 1.8f), Posts); d.Solid(0, .6f, 0, 2.3f, 1, 5.2f); k.Rest(); }
            { var p = L(-84, -46); Base(d, p, Sol(p), new P2(.1f, -.99f)); foreach (int s in new[] { -1, 1 }) { k.Tube(new Vector3(s * 3.4f, -.8f, 0), new Vector3(s * 3.4f, 4.6f, 0), .14f, .12f, new Ink(0xB4392B, Surf.PaintMetal, 1), 8); d.Solid(s * 3.4f, 2, 0, .4f, 4, .4f); } Affiche(d, new Vector3(0, 3.9f, .1f), 7.6f, 1.5f, 0x1F4E7E, "エビスサーキット 南コース"); Affiche(d, new Vector3(0, 2.7f, .1f), 7.6f, .8f, 0xECEAE2, "EBISU MINAMI  -  PADDOCK", false); k.Rest(); }
            { var p = L(-95, -45.6f); Base(d, p, Sol(p), new P2(0, -1)); foreach (int s in new[] { -1, 1 }) { k.Tube(new Vector3(s * 3.4f, -.8f, 0), new Vector3(s * 3.4f, 2.9f, 0), .09f, .08f, Posts, 8); d.Solid(s * 3.4f, 1.4f, 0, .25f, 2.8f, .25f); Banner(d, new Vector3(s * 7.2f, 0, 0), Tones[s > 0 ? 0 : 2], "ドリフト"); } Affiche(d, new Vector3(0, 2.35f, .1f), 7.4f, 1.1f, 0xC23A2B, "DRIFT CARS  -  TAKE ONE FOR A SPIN"); k.Rest(); }
            foreach (var (x, z, a) in new[] { (-86f, 2f, .6f), (-92f, -3f, 2.2f) }) { var p = L(x, z); Base(d, p, Sol(p), new P2(Mathf.Cos(a), Mathf.Sin(a))); var y2 = new Ink(0xE0A030, Surf.PaintMetal, 1.1f); foreach (int s in new[] { -1, 1 }) k.Box(new Vector3(s * .95f, .42f, 0), new Vector3(.5f, .8f, 3.2f), new Ink(0x26282B, Surf.Rubber, 1)); k.Box(new Vector3(0, 1.3f, -.4f), new Vector3(2.2f, .9f, 2.2f), y2); k.Box(new Vector3(-.5f, 2.2f, .3f), new Vector3(1.1f, 1.3f, 1.3f), new Ink(0x2A3A42, Surf.Plain, .3f, .2f)); k.Tube(new Vector3(.5f, 1.6f, .6f), new Vector3(.5f, 3.6f, 2.6f), .18f, .15f, y2, 6); k.Tube(new Vector3(.5f, 3.6f, 2.6f), new Vector3(.5f, 1.4f, 4.4f), .14f, .11f, y2, 6); k.Box(new Vector3(.5f, 1, 4.5f), new Vector3(.8f, .6f, .6f), 0x3A3B3E); d.Solid(0, 1.2f, 0, 2.4f, 2.4f, 3.4f); k.Rest(); }
        }
        /// <summary>Mâts d'éclairage du circuit, tournés vers la piste : on roule aussi la nuit.</summary>
        void EbisuLamps()
        {
            var r = Map.Minami; for (float s = 10; s < r.Length; s += 33) { int e = s > Map.WallFrom - 4 && s < Map.WallTo + 100 ? -1 : (int)(s / 33) % 2 == 0 ? 1 : -1; for (int t = 0; t < 2; t++, e = -e) { var p = r.At(s, e * (Map.MinamiHalf + 5.2f)); if (r.Project(p, out _, out _) < Map.MinamiHalf + 3 || Map.PaddockEdge(p) < 1.2f) continue; lamps.Add(new LampPost { Foot = V3(p, Map.Relief(p)), Dir = V3(r.At(s) - p, 0).Normalized(), Tall = true }); break; } }
            foreach (var p in new[] { L(-52, -14), L(-24, -52), L(4, -100), L(50, -115) }) lamps.Add(new LampPost { Foot = V3(p, Map.Relief(p)), Dir = V3(L(-10, -78) - p, 0).Normalized(), Tall = true });
        }
    }
}
