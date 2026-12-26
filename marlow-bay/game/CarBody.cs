using System;
using System.Collections.Generic;
using Godot;

namespace MarlowBay
{
    /// <summary>
    /// Tôlerie d'un véhicule décrite par quelques courbes : ligne d'épaule, bas de caisse, profils du nez, de la poupe et des flancs.
    /// Repère : x droite, y haut, z avant. u parcourt la moitié droite : 0 milieu du nez, 1 aile avant, 2 aile arrière, 3 milieu de la poupe ; h monte de 0 à 1.
    /// </summary>
    public sealed class Hull
    {
        public float Front, Rear, Half, CornerF = .4f, CornerR = .4f, PowF = 2.6f, PowR = 3f, Radius, Arch, Flare = .014f, RoundTop = .09f, RoundF = .16f, RoundR = .08f, H0 = .86f; public float[] Axles = Array.Empty<float>();
        /// <summary>En fonction de z ramené à [-1, 1].</summary>
        public Curve Top = 1, Low = .2f, Crown = 0, CrownPow = 2, Wide = 1;
        /// <summary>Retraits en mètres, en fonction de h.</summary>
        public Curve Nose = 0, Tail = 0, Side = 0;
        /// <summary>Deux nervures sur le capot.</summary>
        public float Ridge; /// <summary>Moulage d'un modèle 3D : il remplace alors toutes les courbes.</summary>
        public Mold Cast;
        public float Z1 => Front - CornerF; public float Z0 => Rear + CornerR;
        public float N(float z) => (z - (Front + Rear) * .5f) / ((Front - Rear) * .5f); public float U(float z) => 1 + (Z1 - z) / (Z1 - Z0);
        float Round(float h) { if (h <= H0) return 0; float k = (h - H0) / (1 - H0); return 1 - Mathf.Sqrt(Mathf.Max(0, 1 - k * k)); }
        static float Pow(float a, float b) => Mathf.Pow(Mathf.Max(0, a), b);
        float Swell(float z, float y) { float s = 0; foreach (float w in Axles) { float dz = Mathf.Abs(z - w), d = (y > Radius ? Mathf.Sqrt(dz * dz + (y - Radius) * (y - Radius)) : dz) - Arch; s = Mathf.Max(s, Mathf.Exp(-d * d / .0055f)); } return s * Flare; }
        public Vector3 Skin(float u, float h)
        {
            if (Cast != null) return Cast.Skin(u, h);
            float r = Round(h), half = Half - Side.At(h) - RoundTop * r, x, z, k = 1; if (u < 1) { float g = (1 - u) * Mathf.Pi * .5f; z = Z1 + (CornerF - Nose.At(h) - RoundF * r) * Pow(Mathf.Sin(g), 2 / PowF); k = Pow(Mathf.Cos(g), 2 / PowF); x = half * Wide.At(N(Z1)) * k; }
            else if (u <= 2) { z = Mathf.Lerp(Z1, Z0, u - 1); x = half * Wide.At(N(z)); } else { float g = (u - 2) * Mathf.Pi * .5f; z = Z0 - (CornerR - Tail.At(h) - RoundR * r) * Pow(Mathf.Sin(g), 2 / PowR); k = Pow(Mathf.Cos(g), 2 / PowR); x = half * Wide.At(N(Z0)) * k; }
            float n = N(z), lo = Low.At(n), y = lo + (Top.At(n) - lo) * h; return new Vector3(x + Swell(z, y) * k * (1 - r), y, z);
        }
        public Vector3 Normal(float u, float h)
        {
            const float E = 1.2e-3f; var a = Skin(Mathf.Min(3, u + E), h) - Skin(Mathf.Max(0, u - E), h); var b = Skin(u, Mathf.Min(1, h + E * 1.5f)) - Skin(u, Mathf.Max(0, h - E * 1.5f)); var n = a.Cross(b); return n.LengthSquared() < 1e-18f ? Vector3.Up : n.Normalized();
        }
        /// <summary>Colonne du nez (ou de la poupe) située à x mètres de l'axe : près du milieu, u ne se mesure pas en mètres.</summary>
        public float Mid(float x, bool rear) { float p = rear ? PowR : PowF, g = Mathf.Acos(Mathf.Pow(Mathf.Clamp(x / Half, 0, 1), p * .5f)) / (Mathf.Pi * .5f); return rear ? 2 + g : 1 - g; }
        /// <summary>Hauteur relative d'un point du flanc situé à y mètres du sol.</summary>
        public float H(float u, float y) { if (Cast != null) { float a = Skin(u, 0).Y; return Mathf.Clamp((y - a) / (Skin(u, 1).Y - a), 0, 1); } float n = N(Skin(u, .5f).Z), lo = Low.At(n); return Mathf.Clamp((y - lo) / (Top.At(n) - lo), 0, 1); }
        /// <summary>Bas de la tôle : remonte au-dessus des roues.</summary>
        public float Foot(float u) { float z = Skin(u, .4f).Z, best = 0; foreach (float w in Axles) { float d = Mathf.Abs(z - w); if (d < Arch) { float n = N(z), lo = Cast != null ? Skin(u, 0).Y : Low.At(n), hi = Cast != null ? Skin(u, 1).Y : Top.At(n); best = Mathf.Max(best, (Radius + Mathf.Sqrt(Arch * Arch - d * d) - lo) / (hi - lo)); } } return Mathf.Min(best, .97f); }
        /// <summary>Capot, coffre : du sommet du flanc (t = 0) à l'axe de la voiture (t = 1).</summary>
        public Vector3 Lid(float u, float t)
        {
            if (Cast != null) return Cast.Lid(u, t);
            var p = Skin(u, 1); float n = N(p.Z), a = Half - RoundTop, x = p.X * (1 - t), e = CrownPow.At(n), y = p.Y + Crown.At(n) * (Pow(p.X / a, e) - Pow(x / a, e)); if (Ridge > 0 && n > .1f) { float q = (x / a - .56f) / .1f; y += Ridge * Mathf.Exp(-q * q) * Mathf.SmoothStep(0, .3f, p.X / a - .56f) * Mathf.SmoothStep(.1f, .35f, n); } return new Vector3(x, y, p.Z);
        }

        /// <summary>Colonnes de la nappe : serrées aux angles et autour des passages de roue.</summary>
        public float[] Columns(bool fine, out bool[] keep)
        {
            var l = new List<(float u, bool k)>(); int nf = fine ? 9 : 4; for (int i = 0; i <= nf; i++) l.Add((i / (float)nf, i == 0 || i == nf)); for (int i = 0; i <= nf; i++) l.Add((2 + i / (float)nf, i == 0 || i == nf));
            const float E = 2e-4f; int na = fine ? 14 : 6; foreach (float w in Axles)
            {
                for (int i = 0; i <= na; i++) { float z = w + Mathf.Cos(i * Mathf.Pi / na) * Arch * .9999f, u = U(z); if (u > 1 && u < 2) l.Add((u, i % 2 == 0)); }
                foreach (float e in new[] { -1f, 1 }) { float u = U(w + e * (Arch + .0004f)); if (u > 1 && u < 2) l.Add((u, true)); u = U(w + e * (Arch + .1f)); if (u > 1 && u < 2) l.Add((u, false)); }
            }
            int free = fine ? 12 : 4; for (int i = 1; i < free; i++) { float u = 1 + i / (float)free; bool ok = true; foreach (var q in l) if (Mathf.Abs(q.u - u) < .5f / free) ok = false; foreach (float w in Axles) if (Mathf.Abs(u - U(w)) * (Z1 - Z0) < Arch) ok = false; if (ok) l.Add((u, true)); }
            l.Sort((a, b) => a.u.CompareTo(b.u)); for (int i = l.Count - 1; i > 0; i--) if (l[i].u - l[i - 1].u < 1e-6f) l.RemoveAt(i); keep = new bool[l.Count]; var r = new float[l.Count]; for (int i = 0; i < r.Length; i++) { r[i] = l[i].u; keep[i] = l[i].k; } return r;
        }
        /// <summary>Flancs, nez et poupe, puis capot et coffre. `open` : z entre lesquels le dessus est ouvert (habitacle, benne) et demi-largeur relative de l'ouverture.</summary>
        public void Draw(MeshKit k, Ink paint, bool fine, float open0 = 0, float open1 = 0, float inset = .06f, Ink? top = null)
        {
            var us = Columns(fine, out var keep); float foot = 0; foreach (float u in us) foot = Mathf.Max(foot, Foot(u)); float mid = Mathf.Clamp(Mathf.Max(.66f, foot + .025f), 0, .985f), h0 = Mathf.Clamp(Mathf.Max(H0, mid + .01f), 0, .99f);
            float[] low = fine ? new[] { 0, .05f, .14f, .25f, .37f, .5f, .63f, .76f, .88f, 1 } : new[] { 0, .3f, 1 }; var up = new List<float>(); if (fine) { up.Add((mid + h0) * .5f); up.Add(h0); for (int i = 1; i <= 4; i++) up.Add(h0 + (1 - h0) * Mathf.Sin(i * Mathf.Pi / 8)); } else { up.Add(h0); up.Add(1); }
            int nl = low.Length; float At(float u, int j) => j < nl ? Mathf.Lerp(Foot(u), mid, low[j]) : up[j - nl]; var vs = new float[nl + up.Count]; for (int i = 0; i < vs.Length; i++) vs[i] = i; var kv = new bool[vs.Length]; kv[0] = kv[nl - 1] = kv[^1] = true; if (fine) kv[2] = kv[^4] = true;
            k.Sheet((u, v) => Skin(u, At(u, (int)v)), us, vs, paint, 0, true, 0, (u, v) => Normal(u, At(u, (int)v)), null, false, false, keep, kv, (u, v) => Mathf.Lerp(.55f, 1, Mathf.Min(1, v / 3)));
            float[] ts = fine ? new[] { 0, inset, .2f, .38f, .52f, .74f, 1 } : new[] { 0, inset, .45f, 1 }; if (open1 <= open0) ts[1] = .06f; var kt = new bool[ts.Length]; kt[1] = true; var cols = us; var kc = keep;
            if (open1 > open0) { var l = new List<float>(us) { U(open0), U(open1) }; l.Sort(); cols = l.ToArray(); kc = new bool[cols.Length]; for (int i = 0; i < cols.Length; i++) kc[i] = Mathf.Abs(cols[i] - U(open0)) < 1e-5f || Mathf.Abs(cols[i] - U(open1)) < 1e-5f || i % 3 == 0; }
            k.Sheet(Lid, cols, ts, top ?? paint, 0, true, 0, null, open1 <= open0 ? null : (i, j) => j >= 1 && cols[i] >= U(open1) - 1e-5f && cols[i] < U(open0) - 1e-5f, false, false, kc, kt);
        }
        /// <summary>Passages de roue et dessous, en noir mat.</summary>
        public void Under(MeshKit k, Ink dark, bool fine)
        {
            float w = Half - .02f; int n = fine ? 12 : 6; foreach (float z in Axles) { var a = new float[n + 1]; for (int i = 0; i <= n; i++) a[i] = i / (float)n; k.Sheet((u, v) => { float g = (u * 1.16f - .08f) * Mathf.Pi; return new Vector3(Mathf.Lerp(w - .30f, w, v), Radius + Mathf.Sin(g) * Arch, z + Mathf.Cos(g) * Arch); }, a, new[] { 0f, 1 }, dark, 0, true, 1, (u, v) => { float g = (u * 1.16f - .08f) * Mathf.Pi; return new Vector3(0, -Mathf.Sin(g), -Mathf.Cos(g)); }); foreach (int e in new[] { -1, 1 }) { float x = e * (w - .3f); k.Leaf2(new Vector3(x, .2f, z - Arch), new Vector3(x, .2f, z + Arch), new Vector3(x, Radius + Arch, z + Arch), new Vector3(x, Radius + Arch, z - Arch), dark); } }
            float y = Low.At(0) + .03f; k.Quad(new Vector3(-w + .04f, y, Front - .3f), new Vector3(-w + .04f, y, Rear + .3f), new Vector3(w - .04f, y, Rear + .3f), new Vector3(w - .04f, y, Front - .3f), dark); k.Quad(new Vector3(w - .04f, y, Front - .3f), new Vector3(w - .04f, y, Rear + .3f), new Vector3(-w + .04f, y, Rear + .3f), new Vector3(-w + .04f, y, Front - .3f), dark);
        }
        /// <summary>
        /// Pièce qui épouse la tôle (phare, calandre, bandeau) : de u0 à u1, entre deux hauteurs interpolées ; `soft` arrondit les bouts (0 = rectangle).
        /// </summary>
        public void Patch(MeshKit k, float u0, float u1, float lo0, float lo1, float hi0, float hi1, Ink ink, float lift, int nu = 8, int nv = 3, float soft = 0, int rank = 1, bool mirror = true, bool glass = false)
        {
            var a = new float[nu + 1]; var b = new float[nv + 1]; for (int i = 0; i <= nu; i++) a[i] = soft > 0 ? .5f - .5f * Mathf.Cos(i * Mathf.Pi / nu) : i / (float)nu; for (int i = 0; i <= nv; i++) b[i] = i / (float)nv;
            (float, float) Q(float s, float t) { float lo = Mathf.Lerp(lo0, lo1, s), hi = Mathf.Lerp(hi0, hi1, s); if (soft > 0) { float c = Pow(1 - Pow(Mathf.Abs(s * 2 - 1), 2 / soft), soft * .5f), m = (lo + hi) * .5f, d = (hi - lo) * .5f * c; lo = m - d; hi = m + d; } return (Mathf.Lerp(u0, u1, s), Mathf.Lerp(lo, hi, t)); }
            k.Sheet((s, t) => { var (u, h) = Q(s, t); return Skin(u, h); }, a, b, ink, lift, mirror, rank, (s, t) => { var (u, h) = Q(s, t); return Normal(u, h); }, null, false, glass);
        }
        /// <summary>Joint de carrosserie : fine rainure sombre le long d'une ligne (z, y) du flanc.</summary>
        public void Seam(MeshKit k, Ink ink, float width, params (float z, float y)[] path)
        {
            var pts = new List<Vector2>(); for (int i = 0; i + 1 < path.Length; i++) { var a = new Vector2(path[i].z, path[i].y); var b = new Vector2(path[i + 1].z, path[i + 1].y); int n = Math.Max(1, (int)(a.DistanceTo(b) / .13f)); for (int j = 0; j < n; j++) pts.Add(a.Lerp(b, j / (float)n)); } pts.Add(new Vector2(path[^1].z, path[^1].y));
            var us = new float[pts.Count]; for (int i = 0; i < us.Length; i++) us[i] = i; (float, float) Q(float s, float t) { int i = (int)s; var d = (pts[Math.Min(i + 1, pts.Count - 1)] - pts[Math.Max(i - 1, 0)]).Normalized(); var p = pts[i] + new Vector2(-d.Y, d.X) * (t - .5f) * width; float u = U(p.X); return (u, H(u, p.Y)); }
            bool back = false; if (pts.Count > 1) { var (u0, h0) = Q(0, 0); var (u1, h1) = Q(1, 0); var (u2, h2) = Q(0, 1); var c = (Skin(u1, h1) - Skin(u0, h0)).Cross(Skin(u2, h2) - Skin(u0, h0)); back = c.Dot(Normal(u0, h0)) < 0; }
            float sg = back ? -1 : 1; k.Sheet((s, t) => { var (u, h) = Q(s, t); return Skin(u, h); }, us, new[] { 0f, 1 }, ink, .0032f * sg, true, 2, (s, t) => { var (u, h) = Q(s, t); return Normal(u, h) * sg; }, null, back);
        }
    }

    /// <summary>Habitacle : montants, vitres et toit, posés sur la ligne d'épaule. Mêmes coordonnées u que la tôle ; v de 0 (ceinture) à 1 (bord du toit).</summary>
    public sealed class House
    {
        public float Zb1, Zb0, Zt1, Zt0, Ab, At, Yb, Yt, CfB = .42f, CfT = .3f, CrB = .4f, CrT = .3f, PowF = 2.3f, PowR = 2.5f, Bulge = .022f, Edge = .07f, Crown = .05f; public float E0 = .9f, Tint = .5f;
        /// <summary>Vitres : (u0, u1, v0, v1).</summary>
        public (float u0, float u1, float v0, float v1)[] Panes = Array.Empty<(float, float, float, float)>();
        static float Pow(float a, float b) => Mathf.Pow(Mathf.Max(0, a), b);
        public Vector3 Wall(float u, float v)
        {
            float r = 0; if (v > E0) { float q = (v - E0) / (1 - E0); r = 1 - Mathf.Sqrt(Mathf.Max(0, 1 - q * q)); } float b = Mathf.Sin(Mathf.Clamp(v, 0, 1) * Mathf.Pi) * Bulge, a = Mathf.Lerp(Ab, At, v) + b - Edge * r, f = Mathf.Lerp(Zb1, Zt1, v) + b * 1.6f - Edge * r * 1.4f, e = Mathf.Lerp(Zb0, Zt0, v) - b + Edge * r, cf = Mathf.Lerp(CfB, CfT, v), cr = Mathf.Lerp(CrB, CrT, v), y = Mathf.Lerp(Yb, Yt, v);
            if (u < 1) { float g = (1 - u) * Mathf.Pi * .5f; return new Vector3(a * Pow(Mathf.Cos(g), 2 / PowF), y, f - cf + cf * Pow(Mathf.Sin(g), 2 / PowF)); } if (u <= 2) return new Vector3(a, y, Mathf.Lerp(f - cf, e + cr, u - 1)); { float g = (u - 2) * Mathf.Pi * .5f; return new Vector3(a * Pow(Mathf.Cos(g), 2 / PowR), y, e + cr - cr * Pow(Mathf.Sin(g), 2 / PowR)); }
        }
        /// <summary>Colonne du flanc située à la position z, à une hauteur v donnée : les montants suivent alors une vraie verticale.</summary>
        public float U(float z, float v) { float a = Wall(1, v).Z, b = Wall(2, v).Z; return 1 + (a - z) / (a - b); }
        public float Mid(float x, bool rear) { float p = rear ? PowR : PowF, g = Mathf.Acos(Mathf.Pow(Mathf.Clamp(x / Ab, 0, 1), p * .5f)) / (Mathf.Pi * .5f); return rear ? 2 + g : 1 - g; }
        public Vector3 Roof(float u, float t) { var p = Wall(u, 1); float a = At - Edge, x = p.X * (1 - t); return new Vector3(x, p.Y + Crown * (p.X * p.X - x * x) / (a * a), p.Z); }
        public void Draw(MeshKit k, Ink paint, Ink rubber, Ink inside, Ink glass, bool fine, bool roof = true)
        {
            var bu = new SortedSet<float> { 0, 1, 2, 3 }; var bv = new SortedSet<float> { 0, E0, 1 }; foreach (var p in Panes) { bu.Add(p.u0); bu.Add(p.u1); bv.Add(p.v0); bv.Add(p.v1); }
            var us = new List<float>(); var keep = new List<bool>(); float last = -1; foreach (float b in bu) { if (last >= 0) { int n = fine ? Math.Max(1, (int)((b - last) * (last < 1 || last >= 2 ? 8 : 4) + .5f)) : Math.Max(1, (int)((b - last) * 3)); for (int i = 1; i < n; i++) { us.Add(Mathf.Lerp(last, b, i / (float)n)); keep.Add(false); } } us.Add(b); keep.Add(true); last = b; }
            var vs = new List<float>(bv); if (fine) for (int i = 1; i < 3; i++) vs.Add(E0 + (1 - E0) * Mathf.Sin(i * Mathf.Pi / 6)); vs.Sort(); var kv = new bool[vs.Count]; for (int i = 0; i < kv.Length; i++) kv[i] = bv.Contains(vs[i]);
            bool Hole(int i, int j) { float u = us[i] + 1e-4f, v = vs[j] + 1e-4f; foreach (var p in Panes) if (u > p.u0 && u < p.u1 && v > p.v0 && v < p.v1) return true; return false; }
            var U = us.ToArray(); var V = vs.ToArray(); if (roof) k.Sheet(Wall, U, V, paint, 0, true, 0, null, Hole, false, false, keep.ToArray(), kv);
            if (roof) { float[] ts = fine ? new[] { 0, .15f, .4f, .7f, 1 } : new[] { 0, .5f, 1 }; k.Sheet(Roof, U, ts, paint, 0, true, 0, null, null, false, false, keep.ToArray()); if (fine) { k.Sheet(Wall, U, V, inside, -.018f, true, 1, null, Hole, true, false, keep.ToArray(), kv); k.Sheet(Roof, U, new[] { 0, .5f, 1 }, inside, -.03f, true, 1, null, null, true, false, keep.ToArray()); } }
            foreach (var p in Panes)
            {
                int nu = Math.Max(1, (int)((p.u1 - p.u0) * (p.u0 < 1 || p.u0 >= 2 ? 8 : 3) + .5f)); var a = new float[nu + 1]; for (int i = 0; i <= nu; i++) a[i] = Mathf.Lerp(p.u0, p.u1, i / (float)nu); k.Sheet(Wall, a, new[] { p.v0, (p.v0 + p.v1) * .5f, p.v1 }, glass, fine ? -.006f : .002f, true, 0, null, null, false, fine, null, null, fine ? (_, _) => p.u0 < .01f ? Tint * .72f : Tint : null); if (!fine) continue;
                // Joint noir tout autour de la vitre.
                float dv = .02f / Mathf.Max(.1f, Yt - Yb) * 1.2f, du = .022f / Mathf.Max(.2f, (Wall(p.u1, .5f) - Wall(p.u0, .5f)).Length()) * (p.u1 - p.u0); void Rim(float u0, float u1, float v0, float v1, float[] q) { bool flat = q == null; k.Sheet(Wall, flat ? new[] { u0, u1 } : q, flat ? new[] { v0, (v0 + v1) * .5f, v1 } : new[] { v0, v1 }, rubber, -.003f, true, 1); }
                Rim(0, 0, p.v0, p.v0 + dv, a); Rim(0, 0, p.v1 - dv, p.v1, a); if (p.u0 > .01f) Rim(p.u0, p.u0 + du, p.v0, p.v1, null); if (p.u1 < 2.99f) Rim(p.u1 - du, p.u1, p.v0, p.v1, null);
            }
        }
        /// <summary>Tablette sombre sous le pare-brise ou la lunette, garnitures de portes : bande de la base des vitres vers l'intérieur.</summary>
        public void Shelf(MeshKit k, Ink ink, float u0, float u1, float inward, float y)
        {
            var a = new float[9]; for (int i = 0; i < 9; i++) a[i] = Mathf.Lerp(u0, u1, i / 8f); k.Sheet((u, t) => { var p = Wall(u, .01f); bool side = u0 >= 1 && u1 <= 2; return side ? new Vector3(Mathf.Lerp(p.X * .985f, p.X - inward, t), y, p.Z) : new Vector3(p.X * .985f, y, Mathf.Lerp(p.Z, u0 < 1 ? Zb1 - inward : Zb0 + inward, t)); }, a, new[] { 0f, 1 }, ink, 0, true, 1, (u, t) => Vector3.Up);
        }
    }
}
