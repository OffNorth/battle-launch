using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Voiture venue d'un modèle 3D (tools/assets/cars.py) : tôle et vitres du modèle, avec notre habitacle, nos roues, nos plaques et nos feux.
    /// Le moulage de la tôle remplace les courbes de Hull : les pièces de préparation se posent dessus comme sur les autres voitures.
    /// </summary>
    public sealed class Mold
    {
        public sealed class Shell { public Vector3[] P, N; public Vector2[] U; public byte[] K; public int[] Near, Far; }
        public string Id; public float Zb1, Zt1, Zt0, Zb0, Ab, At, Yb, Yt, CfB, CfT, Back, Corner; public Shell Body, Glass; public byte[] Plain; int nu, nh, nt; Vector3[] skin, lid;
        static Dictionary<string, Mold> all;
        public static Mold Of(string id) { all ??= Read(); return all.GetValueOrDefault(id); }
        static Dictionary<string, Mold> Read()
        {
            var b = FileAccess.GetFileAsBytes("res://assets/cars.bin"); int o = 0; int I() { int v = BitConverter.ToInt32(b, o); o += 4; return v; } float F() { float v = BitConverter.ToSingle(b, o); o += 4; return v; } Vector3 V() => new(F(), F(), F()); Vector3[] Vs(int n) { var r = new Vector3[n]; for (int i = 0; i < n; i++) r[i] = V(); return r; } int[] Ix() { var r = new int[I()]; for (int i = 0; i < r.Length; i++) { r[i] = b[o] | b[o + 1] << 8; o += 2; } return r; }
            Shell M() { int n = I(); var s = new Shell { P = Vs(n), N = new Vector3[n], U = new Vector2[n], K = new byte[n] }; for (int i = 0; i < n; i++) { s.N[i] = new Vector3((sbyte)b[o], (sbyte)b[o + 1], (sbyte)b[o + 2]).Normalized(); o += 3; } for (int i = 0; i < n; i++) s.U[i] = new Vector2(F(), F()); for (int i = 0; i < n; i++) s.K[i] = b[o++]; I(); s.Near = Ix(); s.Far = Ix(); return s; }
            var d = new Dictionary<string, Mold>(); int count = I(); for (int c = 0; c < count; c++)
            {
                int l = b[o++]; var m = new Mold { Id = System.Text.Encoding.ASCII.GetString(b, o, l) }; o += l; m.Zb1 = F(); m.Zt1 = F(); m.Zt0 = F(); m.Zb0 = F(); m.Ab = F(); m.At = F(); m.Yb = F(); m.Yt = F(); m.CfB = F(); m.CfT = F(); m.Back = F(); m.Corner = F(); m.nu = I(); m.nh = I(); m.nt = I(); m.skin = Vs(m.nu * m.nh); m.lid = Vs(m.nu * m.nt); m.Body = M(); m.Glass = M(); m.Plain = new byte[I()]; Array.Copy(b, o, m.Plain, 0, m.Plain.Length); o += m.Plain.Length; d[m.Id] = m;
            }
            return d;
        }
        static Vector3 At2(Vector3[] g, int n, int w, float a, float b) { a = Mathf.Clamp(a, 0, 1) * (n - 1); b = Mathf.Clamp(b, 0, 1) * (w - 1); int i = Math.Min((int)a, n - 2), j = Math.Min((int)b, w - 2); return g[i * w + j].Lerp(g[i * w + j + 1], b - j).Lerp(g[(i + 1) * w + j].Lerp(g[(i + 1) * w + j + 1], b - j), a - i); }
        public Vector3 Skin(float u, float h) => At2(skin, nu, nh, u / 3, h); public Vector3 Lid(float u, float t) => At2(lid, nu, nt, u / 3, t);
        /// <summary>Volant : assez loin du pare-brise, qui est presque droit sur les tout-terrain.</summary>
        public float Dash => Zb1 - Zt1 < .5f ? Zb1 - .30f : Mathf.Min(Zb1 - .50f, Zt1 + .42f);
        /// <summary>Place du conducteur (z vers l'avant) : à portée du volant, sans dépasser la porte.</summary>
        public float Seat => Mathf.Max(Dash - .26f - .36f, Back + .16f);
    }

    public sealed partial class Vehicle
    {
        static Model Molded(VehicleSpec s, Mold m)
        {
            var k = new Kit(s); float L = k.L, W = k.W, H = k.H; bool cab = s.Id == "cab", law = s.Class == VehicleClass.Police, tall = H > 1.6f, super = s.Class == VehicleClass.Super; k.Col = law ? Tone(0xF1F1EC, 2, .09f) : cab ? Tone(0xF0B429, 2, .09f) : Coat; int own = law ? 0xF1F1EC : cab ? 0xF0B429 : 0xFFFFFF, fam = law || cab ? 18 : 17;
            var h = k.Hull = Base(k); h.Cast = m; h.CornerF = h.CornerR = m.Corner; h.Low = m.Skin(1.5f, 0).Y; h.Top = m.Skin(1.5f, 1).Y; float belt = m.Yb - .015f; k.Cab = new House { Zb1 = m.Zb1, Zt1 = m.Zt1, Zt0 = m.Zt0, Zb0 = m.Zb0, Ab = m.Ab - .02f, At = m.At - .02f, Yb = belt, Yt = m.Yt, CfB = m.CfB, CfT = m.CfT, CrB = .25f, CrT = .2f, Bulge = 0, Crown = Mathf.Max(.02f, H - .03f - m.Yt) }; Kit.Cabs[s.Id] = k.Cab;
            Ink Of(byte t) => t switch { 5 => Tone(0xFFF1D6, 5, .6f), 6 => Tone(0xC01008, 6, .6f), 7 => Tone(0xD07010, 7, .6f), 2 => Tone(0xD8DCDD, 2, .1f), _ => Tone(own, fam, .09f) };
            k.B.Pour(m.Body, m.Body.Near, m.Body.Far, Of); k.F.Pour(m.Body, m.Body.Far, null, Of); k.F.Pour(m.Glass, m.Glass.Far, null, _ => Tint4); k.C.Glaze2(m.Glass, Shade(.42f));
            // Fond des passages de roue : le modèle n'en a pas partout.
            float floor = s.WheelRadius > .36f ? .46f : super ? .20f : .30f, dash = m.Dash, seat = m.Seat, rear = Mathf.Max(m.Zb0 + .74f, m.Back - .52f); bool back = !super && rear - .55f > m.Zb0 && m.Back - m.Zb0 > .75f;
            k.Deep = m.Zb1 - dash; k.Inside(belt, floor, super ? Tone(0x2B1A17, 10, .8f) : Seat10, back, Mathf.Max(floor + (super ? .055f : .10f), H - 1.03f - (tall ? .12f : 0)), seat + .02f, rear); k.Plate(1, .30f); k.Plate(-1, m.Zb1 - m.Zt1 < .5f ? .06f : .62f); var c = k.C; float zr = (m.Zt1 + m.Zt0) * .5f;
            if (cab) foreach (var q in new[] { c, k.F }) { q.Box(new Vector3(0, H + .008f, zr), new Vector3(.62f, .03f, .24f), Matte); q.Box(new Vector3(0, H + .08f, zr), new Vector3(.55f, .13f, .18f), Tone(0xFFF0CC, 13)); }
            if (law)
            {
                k.Stripe(Tone(0x24476B, 2, .12f), 1.10f, 1.90f, .50f, .68f, .006f); k.Stripe(Tone(0xE8C24A, 2, .2f), 1.10f, 1.90f, .47f, .49f, .006f, false); foreach (var q in new[] { c, k.F }) { q.Box(new Vector3(0, H + .008f, zr), new Vector3(1.12f, .03f, .20f), Matte); q.Box(new Vector3(0, H + .058f, zr), new Vector3(.16f, .075f, .22f), Tone(0xD8DCDE, 2, .3f)); q.Box(new Vector3(-.32f, H + .061f, zr), new Vector3(.46f, .085f, .22f), Tone(0xD01810, 11, .12f)); q.Box(new Vector3(.32f, H + .061f, zr), new Vector3(.46f, .085f, .22f), Tone(0x1848D0, 12, .12f)); }
            }
            k.Rolling(L * .31f, -L * .31f); return k.Done(Tyre(s, s.Id switch { "vesper" or "sable" or "consul" => Rim.Five, "minnow" or "pip" => Rim.Steel, "ridgeback" or "drover" or "sentry" or "badger" => Rim.Six, _ => Rim.Ten }));
        }
        /// <summary>Qualité la plus basse : la version lointaine du modèle, une teinte unie par facette.</summary>
        static (ArrayMesh, ArrayMesh, ArrayMesh) MoldedLow(VehicleSpec s, Mold m, int paint)
        {
            const int Glass = 0x1B2A33; var k = new MeshKit(); var b = m.Body; int body = s.Class == VehicleClass.Police ? 0xF1F1EC : s.Id == "cab" ? 0xF0B429 : paint; int f = b.Far.Length / 3; Vector3 hd = Vector3.Zero, tl = Vector3.Zero; int nh = 0, nt = 0; var pin = new MeshKit.Pin[3]; for (int i = 0; i < f; i++)
            {
                int t = m.Plain[i]; for (int j = 0; j < 3; j++) { int v = b.Far[i * 3 + j]; pin[j] = new MeshKit.Pin(b.P[v], b.N[v], 0); } var c = (pin[0].P + pin[1].P + pin[2].P) / 3; if (t == 5) { hd += new Vector3(Mathf.Abs(c.X), c.Y, -c.Z); nh++; } if (t == 6) { tl += new Vector3(Mathf.Abs(c.X), c.Y, -c.Z); nt++; }
                int rgb = t switch { 1 => 0x1A1D20, 2 => 0xAEB4B8, 5 => 0xFFF1CF, 6 => 0xE02A1E, 7 => 0xD07010, _ => body }; for (int j = 0; j < 3; j++) pin[j].Rgb = rgb; k.Poly(new Ink(rgb, lit: t is 5 or 6), pin, false);
            }
            for (int i = 0; i < m.Glass.Far.Length; i += 3) { for (int j = 0; j < 3; j++) { int v = m.Glass.Far[i + j]; pin[j] = new MeshKit.Pin(m.Glass.P[v] + m.Glass.N[v] * .004f, m.Glass.N[v], Glass); } k.Poly(new Ink(Glass), pin, false); }
            Note(s.Id, nh > 0 ? hd / nh : new Vector3(s.Width * .35f, .6f, -s.Length * .5f), nt > 0 ? tl / nt : new Vector3(s.Width * .35f, .7f, s.Length * .5f)); float zr = (m.Zt1 + m.Zt0) * .5f, H = s.Height; if (s.Id == "cab") k.Box(new Vector3(0, H + .08f, zr), new Vector3(.55f, .16f, .2f), 0xFFF0CC, true); if (s.Class == VehicleClass.Police) { k.Box(new Vector3(-.3f, H + .05f, zr), new Vector3(.5f, .11f, .22f), 0xD01810, true); k.Box(new Vector3(.3f, H + .05f, zr), new Vector3(.5f, .11f, .22f), 0x1848D0, true); }
            return (k.Build(), null, null);
        }
    }

    public sealed partial class MeshKit
    {
        /// <summary>Verse un maillage tout fait : la matière dépend de la famille de chaque sommet. `far` : indices des vues lointaines.</summary>
        public void Pour(Mold.Shell m, int[] near, int[] far, Func<byte, Ink> ink)
        {
            var inks = new Dictionary<byte, Ink>(); var map = new int[m.P.Length]; Array.Fill(map, -1); int At(int i) { if (map[i] >= 0) return map[i]; if (!inks.TryGetValue(m.K[i], out var u)) inks[m.K[i]] = u = ink(m.K[i]); return map[i] = Add(m.P[i], m.N[i], u, m.U[i] + (m.K[i] < 17 ? Vector2.Right * 0 : Vector2.Zero)); }
            foreach (int i in near) At(i); var s = Of(Kind.Solid); foreach (int i in near) s.I.Add(map[i]); foreach (int i in near) s.J.Add(map[i]); foreach (int i in far ?? near) s.K.Add(map[i]);
        }
        /// <summary>Vitres d'un maillage tout fait ; `ao` porte l'opacité.</summary>
        public void Glaze2(Mold.Shell m, float tint) { var s = Of(Kind.Glass); var u = new Ink(0xFFFFFF); int o = s.V.Count; for (int i = 0; i < m.P.Length; i++) Add(m.P[i], m.N[i], u, Vector2.Zero, Kind.Glass, tint); foreach (int i in m.Near) { s.I.Add(o + i); s.J.Add(o + i); s.K.Add(o + i); } }
    }
}
