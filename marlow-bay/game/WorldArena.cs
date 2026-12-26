using System;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Stade ouvert : un tunnel mène de la rue à la pelouse, entourée d'un muret et de gradins. Cages, lignes et tableau d'affichage.</summary>
    public sealed partial class World3D
    {
        /// <summary>Tableau d'affichage : centre, dans le repère du dessin. Les chiffres sont posés par Football.</summary>
        public static Vector3 Board(Pitch p) => new(0, Plate + 6.6f, -p.EdgeZ - 1.1f);
        public const float BoardW = 9.4f, BoardH = 2.9f;

        /// <summary>`rows` : rangs de gradins ; `n` : pans de l'ovale (multiple de 4).</summary>
        static void Arena(MeshKit k, Site l, Vector3 c, int n, int rows, bool rich, int trim, Action<float, float, float, float, float, float> S)
        {
            var p = new Pitch(l.Lot); float ex = p.EdgeX, ez = p.EdgeZ, W = l.W * .5f, D = l.D * .5f; const float T = MarlowBay.Core.Pitch.Tunnel, Low = MarlowBay.Core.Pitch.Wall, Roof = MarlowBay.Core.Pitch.Roof;
            Ink Of(int rgb, Surf s, float rough) => rich ? new Ink(rgb, s, rough) : Art.Uv(rgb); var grey = Of(0xE6E0D2, Surf.Concrete, 1); var seats = new[] { Of(0x2F6F73, Surf.Plain, .9f), Of(0xD9552B, Surf.Plain, .9f), Of(0xE0A030, Surf.Plain, .9f) }; var shells = new[] { Of(0xD8D4C8, Surf.Concrete, 1), Of(0xC4BFB2, Surf.Concrete, 1) };
            // Contour : ovale dehors, rectangle dedans. Un pan tombe pile sur chaque coin, et deux encadrent le tunnel.
            var outer = new Vector3[n]; var inner = new Vector3[n]; var turn = new float[n]; int gate = n / 4; for (int q = 0; q < n; q++) turn[q] = q * Mathf.Tau / n;
            float corner = Mathf.Atan2(ez / D, ex / W); foreach (float a in new[] { corner, Mathf.Pi - corner, Mathf.Pi + corner, Mathf.Tau - corner }) turn[Mathf.RoundToInt(a / Mathf.Tau * n) % n] = a;
            for (int q = 0; q < n; q++) { float x = Mathf.Cos(turn[q]) * W, z = Mathf.Sin(turn[q]) * D, s = Mathf.Min(ex / Mathf.Max(.01f, Mathf.Abs(x)), ez / Mathf.Max(.01f, Mathf.Abs(z))); outer[q] = new Vector3(x, 0, z); inner[q] = new Vector3(x * s, 0, z * s); }
            float mouth = D * Mathf.Sqrt(1 - T * T / (W * W)); foreach (int e in new[] { -1, 1 }) { outer[gate - e] = new Vector3(e * T, 0, mouth); inner[gate - e] = new Vector3(e * T, 0, ez); }
            Vector3 P(int q, float s, float y) => c + inner[q].Lerp(outer[q], s) + Vector3.Up * y; float H = l.H - Plate, last = Mathf.Lerp(Low, H, (rows - 1f) / rows) - .1f;
            void Stand(int a, int b, int i, Ink seat, Ink shell)
            {
                float s0 = i / (float)rows, s1 = (i + 1f) / rows, y = Mathf.Lerp(Low, H, s0), foot = i == 0 ? 0 : Mathf.Lerp(Low, H, (i - 1f) / rows); bool over = a == gate - 1 && b == gate + 1, first = false; if (over) { if (y < Roof + .2f) return; if (first = foot < Roof + .2f) foot = Roof; }
                k.Quad(P(b, s0, foot), P(b, s0, y), P(a, s0, y), P(a, s0, foot), i == 0 ? shell : seat); k.Quad(P(a, s0, y), P(b, s0, y), P(b, s1, y), P(a, s1, y), seat);
                if (first) k.Quad(P(a, 1, Roof), P(b, 1, Roof), P(b, s0, Roof), P(a, s0, Roof), shells[1]);
            }
            for (int q = 0; q < n; q++)
            {
                if (q == gate) continue; int a = q, b = q == gate - 1 ? gate + 1 : (q + 1) % n; bool over = q == gate - 1; var shell = shells[q / 2 % 2]; var seat = seats[q * 14 / n % 3]; for (int i = 0; i < rows; i++) Stand(a, b, i, q % 7 == 0 ? shell : seat, shell);
                float low = over ? Roof : 0; Vector3 pa = P(a, 1, low), pb = P(b, 1, low); k.Quad(pa, P(a, 1, l.H + .8f), P(b, 1, l.H + .8f), pb, shell); k.Quad(P(b, .985f, last), P(b, .985f, l.H + .8f), P(a, .985f, l.H + .8f), P(a, .985f, last), shell); if (q % 2 == 0 && !over && q != gate + 1) k.Tube(P(a, 1.02f, 0), P(a, 1.05f, l.H + 1), .3f, .2f, grey, 5, false);
            }
            // Tunnel : deux murs, un cadre, un sol clair.
            foreach (int e in new[] { -1, 1 }) for (int i = 0; i < rows; i++) { float z0 = Mathf.Lerp(ez, mouth, i / (float)rows), z1 = Mathf.Lerp(ez, mouth, (i + 1f) / rows), y = Mathf.Lerp(Low, H, i / (float)rows); k.Box(c + new Vector3(e * (T + .1f), y * .5f, (z0 + z1) * .5f), new Vector3(.2f, y, z1 - z0), grey); }
            k.Flat(c.X - T, c.Z + ez, c.X + T, c.Z + D + 1, Plate + .03f, Of(0xB0AB9E, Surf.Concrete, 1)); foreach (int e in new[] { -1, 1 }) k.Box(c + new Vector3(e * (T + .25f), Roof * .5f, mouth + .2f), new Vector3(.5f, Roof, .6f), trim); k.Box(c + new Vector3(0, Roof + .25f, mouth + .2f), new Vector3(T * 2 + 1, .5f, .7f), trim);

            // Pelouse tondue en bandes, muret aux couleurs de l'équipe qui garde ce côté.
            const int B = 10; for (int i = 0; i < B; i++) k.Flat(c.X + Mathf.Lerp(-ex, ex, i / (float)B), c.Z - ez, c.X + Mathf.Lerp(-ex, ex, (i + 1f) / B), c.Z + ez, Plate + .02f, Of(rich ? i % 2 == 0 ? 0x3C6A33 : 0x457739 : i % 2 == 0 ? 0x4F8F3F : 0x5A9C48, Surf.Plain, 1.6f));
            foreach (int e in new[] { -1, 1 }) k.Box(c + new Vector3(e * (ex - .04f), Low * .5f, 0), new Vector3(.08f, Low - .04f, ez * 2), Of(e < 0 ? 0x2F8F8B : 0xD8962A, Surf.Plain, 1));
            var white = Of(0xF2F0E8, Surf.Plain, 1.2f); float gl = Plate + .035f, X = p.Long, Z = p.Wide; void Line(float x0, float z0, float x1, float z1) => k.Flat(c.X + x0, c.Z + z0, c.X + x1, c.Z + z1, gl, white); const float w = .1f;
            Line(-X, -Z, X, -Z + w); Line(-X, Z - w, X, Z); Line(-w / 2, -Z, w / 2, Z); foreach (int e in new[] { -1, 1 }) { float a = e * X, b = e * (X - w), i0 = e * (X - 5), i1 = e * (X - 5 + w); Line(Mathf.Min(a, b), -Z, Mathf.Max(a, b), Z); Line(Mathf.Min(i0, i1), -5, Mathf.Max(i0, i1), 5); foreach (int s in new[] { -1, 1 }) Line(Mathf.Min(a, i0), s * 5 - w / 2, Mathf.Max(a, i0), s * 5 + w / 2); }
            const int R = 32; for (int i = 0; i < R; i++) { float g0 = i * Mathf.Tau / R, g1 = (i + 1) * Mathf.Tau / R; Vector3 O(float g, float r) => new(c.X + Mathf.Cos(g) * r, gl, c.Z + Mathf.Sin(g) * r); k.Quad(O(g0, 3), O(g1, 3), O(g1, 3 + w), O(g0, 3 + w), white); k.Quad(O(g0, 0), O(g1, 0), O(g1, .16f), O(g0, .16f), white); }

            // Cages : poteaux, barre, filet.
            const float G = MarlowBay.Core.Pitch.Goal, U0 = MarlowBay.Core.Pitch.Bar, Dp = MarlowBay.Core.Pitch.Deep; var net = Of(0xDDE2E0, Surf.Plain, 1); foreach (int e in new[] { -1, 1 })
            {
                Vector3 At(float back, float y, float z) => c + new Vector3(e * (X + back), y, z); foreach (int s in new[] { -1, 1 }) { k.Tube(At(0, 0, s * G), At(0, U0, s * G), .06f, .06f, white, 8, false); k.Tube(At(0, U0, s * G), At(Dp, U0, s * G), .03f, .03f, white, 5, false); k.Tube(At(Dp, 0, s * G), At(Dp, U0, s * G), .03f, .03f, white, 5, false); } k.Tube(At(0, U0, -G - .06f), At(0, U0, G + .06f), .06f, .06f, white, 8); k.Tube(At(Dp, U0, -G), At(Dp, U0, G), .03f, .03f, white, 5, false);
                k.At(1, true, () => { const float M = .3f; for (float z = -G; z <= G + .01f; z += G / 9) { k.Tube(At(Dp, 0, z), At(Dp, U0, z), .009f, .009f, net, 3, false); k.Tube(At(0, U0, z), At(Dp, U0, z), .009f, .009f, net, 3, false); } for (float y = M; y < U0; y += M) { k.Tube(At(Dp, y, -G), At(Dp, y, G), .009f, .009f, net, 3, false); foreach (int s in new[] { -1, 1 }) k.Tube(At(0, y, s * G), At(Dp, y, s * G), .009f, .009f, net, 3, false); } for (float b = M; b < Dp; b += M) { k.Tube(At(b, U0, -G), At(b, U0, G), .009f, .009f, net, 3, false); foreach (int s in new[] { -1, 1 }) k.Tube(At(b, 0, s * G), At(b, U0, s * G), .009f, .009f, net, 3, false); } });
                foreach (int s in new[] { -1, 1 }) { S(c.X + e * X, Plate + U0 * .5f, c.Z + s * G, .13f, U0, .13f); S(c.X + e * (X + Dp * .5f), Plate + U0 * .5f, c.Z + s * (G + .06f), Dp, U0, .12f); } S(c.X + e * X, Plate + U0, c.Z, .13f, .13f, G * 2); S(c.X + e * (X + Dp + .06f), Plate + U0 * .5f, c.Z, .14f, U0, G * 2 + .2f); S(c.X + e * (X + Dp * .5f), Plate + U0 + .06f, c.Z, Dp, .08f, G * 2);
            }

            // Tableau d'affichage, au-dessus du muret du fond, face à l'entrée.
            var at = Board(p) + new Vector3(c.X, 0, c.Z); k.Box(at, new Vector3(BoardW + .4f, BoardH + .4f, .3f), 0x3A4147); k.Box(at + new Vector3(0, 0, .16f), new Vector3(BoardW, BoardH, .06f), 0x10181C); foreach (int e in new[] { -1, 1 }) k.Tube(new Vector3(at.X + e * 3.6f, Plate, at.Z - .1f), new Vector3(at.X + e * 3.6f, at.Y - BoardH * .5f, at.Z - .1f), .14f, .14f, 0x3A4147, 6, false);
            foreach (int a in new[] { -1, 1 }) foreach (int d in new[] { -1, 1 }) { var m = c + new Vector3(a * l.W * .42f, 0, d * l.D * .42f); k.Tube(m, m + Vector3.Up * (l.H + 14), .35f, .22f, 0x8E9AA0, 6); k.Box(m + Vector3.Up * (l.H + 14), new Vector3(4.5f, 2.4f, .4f), 0x3A4147); if (!rich) { k.Box(m + new Vector3(0, l.H + 14, -d * .22f), new Vector3(4.2f, 2.1f, .1f), 0xFFF6DC, true); continue; } k.At(1, true, () => { for (int q = 0; q < 8; q++) k.Tube(m + new Vector3(-1.6f + q % 4 * 1.07f, l.H + 13.45f + q / 4 * 1.1f, -d * .2f), m + new Vector3(-1.6f + q % 4 * 1.07f, l.H + 13.45f + q / 4 * 1.1f, -d * .34f), .4f, .46f, Art.Uv(0xFFF6DC, true), 12); }); }

            // Collisions : sol plan, puis gradins en quatre marches. Des marches étroites, pour qu'aucune ne serve à cacher ce qui est derrière (voir Solids).
            S(c.X, Plate - .25f, c.Z, l.W, .5f, l.D); const int N = 4; for (int i = 0; i < N; i++)
            {
                float t0 = i / (float)N, t1 = (i + 1f) / N, h = i == 0 ? Low : Mathf.Lerp(Low, H, t0 + .06f), x0 = Mathf.Lerp(ex, W, t0), x1 = Mathf.Lerp(ex, W, t1), z0 = Mathf.Lerp(ez, D, t0), z1 = Mathf.Lerp(ez, D, t1), half = (T + x1) * .5f, zm = c.Z + (z0 + z1) * .5f, zd = z1 - z0;
                foreach (int e in new[] { -1, 1 }) { S(c.X + e * (x0 + x1) * .5f, Plate + h * .5f, c.Z, x1 - x0, h, z1 * 2); S(c.X + e * half, Plate + h * .5f, zm, x1 - T, h, zd); } S(c.X, Plate + h * .5f, c.Z * 2 - zm, x1 * 2, h, zd); if (h > Roof + .3f) S(c.X, Plate + (Roof + h) * .5f, zm, T * 2, h - Roof, zd); else if (i == 1) S(c.X, Plate + Roof + .1f, zm, T * 2, .2f, zd);
            }
        }
    }
}
