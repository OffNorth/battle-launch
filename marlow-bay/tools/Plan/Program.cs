using System;
using System.Collections.Generic;
using System.IO;
using MarlowBay.Core;

/// <summary>Dessine la carte vue du dessus : `dotnet run -c Release -- sortie.ppm [x0 z0 x1 z1 mètres-par-pixel]`.</summary>
static class Program
{
    static int w, h; static byte[] px; static float x0, z0, mpp;
    static void Put(int x, int y, int c, float a = 1) { if (x < 0 || y < 0 || x >= w || y >= h) return; int o = (x + y * w) * 3; for (int k = 0; k < 3; k++) { int v = c >> 16 - 8 * k & 255; px[o + k] = (byte)(px[o + k] + (v - px[o + k]) * a); } }
    static void Fill(IReadOnlyList<P2> p, int c, float a = 1)
    {
        float lo = float.MaxValue, hi = float.MinValue; foreach (var q in p) { lo = Math.Min(lo, q.Z); hi = Math.Max(hi, q.Z); }
        int y0 = Math.Max(0, (int)(h - 1 - (hi - z0) / mpp)), y1 = Math.Min(h - 1, (int)Math.Ceiling(h - 1 - (lo - z0) / mpp)); var xs = new List<float>();
        for (int y = y0; y <= y1; y++) { float z = z0 + (h - 1 - y) * mpp; xs.Clear(); for (int i = 0; i < p.Count; i++) { var s = p[i]; var t = p[(i + 1) % p.Count]; if (s.Z <= z != t.Z <= z) xs.Add(s.X + (z - s.Z) / (t.Z - s.Z) * (t.X - s.X)); } xs.Sort(); for (int k = 0; k + 1 < xs.Count; k += 2) for (int x = (int)Math.Ceiling((xs[k] - x0) / mpp); x <= (xs[k + 1] - x0) / mpp; x++) Put(x, y, c, a); }
    }
    static void Strip(Road r, float a, float b, int c) { float s0 = r.TrimA, s1 = r.Length - r.TrimB; for (float s = s0; s < s1 - .01f; s += r.Step) { float t = Math.Min(s1, s + r.Step); Fill(new[] { r.At(s, a), r.At(t, a), r.At(t, b), r.At(s, b) }, c); } }

    static float Height(Road r, float s) { var p = r.At(s); return r.Surface(s, p, Map.Terrain(p)); }
    static void Main(string[] a)
    {
        float F(int i, float d) => a.Length > i ? float.Parse(a[i], System.Globalization.CultureInfo.InvariantCulture) : d; x0 = F(1, Map.MinX); z0 = F(2, Map.MinZ); float x1 = F(3, Map.MaxX), z1 = F(4, Map.MaxZ); mpp = F(5, 2.5f); w = (int)((x1 - x0) / mpp); h = (int)((z1 - z0) / mpp); px = new byte[w * h * 3];
        var t = System.Diagnostics.Stopwatch.StartNew(); Map.Ready(); foreach (var f in Map.Fields) { float lo = 999, hi = -999, sum = 0; int n = 0; for (int i = 0; i <= 10; i++) for (int j = 0; j <= 10; j++) { var p = new P2(f.Center.X + (i / 10f - .5f) * (f.W + 2 * (f.Flat + f.Blend)), f.Center.Z + (j / 10f - .5f) * (f.D + 2 * (f.Flat + f.Blend))); float y = Map.Relief(p); if (Math.Abs(p.X - f.Center.X) < f.W * .5f && Math.Abs(p.Z - f.Center.Z) < f.D * .5f) continue; lo = Math.Min(lo, y); hi = Math.Max(hi, y); sum += y; n++; } Console.WriteLine($"{f.Name} : Y {f.Y}, alentours {lo:0.0} à {hi:0.0}, moyenne {sum / n:0.0}"); } Console.WriteLine($"carte : {t.ElapsedMilliseconds} ms, {Map.Nodes.Count} carrefours, {Map.Roads.Count} tronçons"); float km = 0, min = 999, bend = 999; Road worst = null; float slope = 0; Road steep = null;
        foreach (var r in Map.Roads) { km += r.Length / 1000; float free = r.Length - r.TrimA - r.TrimB; min = Math.Min(min, free); for (int i = 1; i + 1 < r.P.Length; i++) { var d0 = r.P[i] - r.P[i - 1]; var d1 = r.P[i + 1] - r.P[i]; float ang = (float)Math.Abs(Math.Atan2(d0.X * d1.Z - d0.Z * d1.X, d0.X * d1.X + d0.Z * d1.Z)), rad = r.Step / Math.Max(1e-4f, ang); if (rad < bend) { bend = rad; worst = r; } } for (int i = 1; i < r.P.Length; i++) { float g = Math.Abs(Map.Relief(r.P[i]) - Map.Relief(r.P[i - 1])) / r.Step; if (g > slope) { slope = g; steep = r; } } }
        Console.WriteLine($"{km:0.0} km, partie droite minimale {min:0} m, rayon minimal {bend:0} m ({worst?.Name} {worst?.P[0]})"); foreach (var f in Map.Faults) Console.WriteLine("  ! " + f);
        var steepest = new SortedDictionary<RoadClass, (float g, string where)>(); foreach (var r in Map.Roads) for (float s = r.TrimA; s + 9 < r.Length - r.TrimB; s += 4.5f) { float g = Math.Abs(Height(r, s + 9) - Height(r, s)) / 9; if (!steepest.TryGetValue(r.Class, out var q) || g > q.g) steepest[r.Class] = (g, r.Name + " " + r.At(s)); } foreach (var kv in steepest) Console.WriteLine($"  pente max {kv.Key} : {kv.Value.g * 100:0.0} % {kv.Value.where}");
        if (Map.Motorway != null) foreach (var r in new[] { Map.Motorway, Map.Bay }) { var l = new System.Text.StringBuilder(r.Name + " :"); for (float s = 0; s < r.Length; s += 150) l.Append($" {r.Level(s):0.0}/{Map.Relief(r.At(s)):0}"); Console.WriteLine(l); }
        t.Restart(); int hits = 0; for (int i = 0; i < 1000000; i++) { var p = new P2(200 + i % 1900, i / 1000 * 1.5f); if (Map.Look(p).Zone == Zone.Road) hits++; } Console.WriteLine($"Look : {t.ElapsedMilliseconds / 1000f:0.00} µs, {hits / 10000f:0.0} % de chaussée");
        int gaps = 0; foreach (var n in Map.Nodes) foreach (var m in n.Arms) if (n.Corners.Length > 0) for (float q = -.9f; q <= .91f; q += .3f) for (float e = -.4f; e < .41f; e += .04f) { var p = m.At(m.Trim + e, q * m.R.Half); var k = Map.Look(p); if (k.Zone != Zone.Road && gaps++ < 12) Console.WriteLine($"  trou {k.Zone} {m.R.Name} bout {e:0.00} q {q:0.0} s {k.S:0.00} trim {m.R.TrimA:0.00}/{m.R.Length - m.R.TrimB:0.00} {(k.Node != null ? "noeud" : k.Road?.Name)}"); } Console.WriteLine($"trous aux raccords : {gaps}");
        Loops.Report(); bool zones = a.Length > 6;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            var p = new P2(x0 + x * mpp, z0 + (h - 1 - y) * mpp); var k0 = Map.Look(p); float g = k0.Y, lvl = Map.WaterLevel(p); int c; if (g < lvl) c = g < lvl - 2 ? 0x2F6B86 : 0x3F86A0; else
            {
                float e = Map.Look(new P2(p.X + 3, p.Z)).Y - g, n = Map.Look(new P2(p.X, p.Z + 3)).Y - g, s = Math.Max(.35f, Math.Min(1.5f, 1 + (e - n) * .55f)); float k = Math.Min(1, Math.Max(0, g / 90)); int R = (int)((120 + 90 * k) * s), G = (int)((150 + 40 * k) * s), B = (int)((96 + 70 * k) * s); if (g < 1.2f && g < lvl + 2.2f) { R = 220; G = 204; B = 160; } bool line = (int)Math.Floor(g / 5) != (int)Math.Floor((g + e / 3 * mpp) / 5) || (int)Math.Floor(g / 5) != (int)Math.Floor((g + n / 3 * mpp) / 5); if (line) { R = R * 8 / 10; G = G * 8 / 10; B = B * 8 / 10; } c = Math.Min(255, R) << 16 | Math.Min(255, G) << 8 | Math.Min(255, B);
            }
            if (zones && k0.Zone != Zone.Ground) c = k0.Zone == Zone.Road ? k0.Deck ? 0x8A6A3A : 0x50545A : k0.Zone == Zone.Walk ? 0xC9C4B8 : g < lvl ? 0x2F6B86 : 0x9A8F80;
            Put(x, y, c);
        }
        if (!zones) {
        foreach (var r in Map.Roads) if (r.Paved) Strip(r, -r.Half - r.Walk, r.Half + r.Walk, 0xC9C4B8);
        foreach (var n in Map.Nodes) if (n.Corners.Length > 0) { var o = new List<P2>(); foreach (var c in n.Corners) if (c.Back != null) o.AddRange(c.Back); if (o.Count > 2) Fill(o, 0xC9C4B8); }
        foreach (var r in Map.Roads) Strip(r, -r.Half, r.Half, r.Class == RoadClass.Highway ? 0xD08A2A : r.Class == RoadClass.Ramp ? 0xD8A050 : r.Class == RoadClass.Boulevard ? 0x3A3D42 : r.Class == RoadClass.Avenue ? 0x4A4E55 : 0x5E636B);
        foreach (var n in Map.Nodes) if (n.Corners.Length > 0) { var o = new List<P2>(); foreach (var c in n.Corners) if (c.Kerb != null) o.AddRange(c.Kerb); if (o.Count > 2) Fill(o, n.Kind == NodeKind.Lights ? 0x54404A : 0x50545A); if (n.Ri > 0) { var i = new List<P2>(); for (int k = 0; k < 40; k++) i.Add(n.Pos + new P2((float)Math.Cos(k * .157), (float)Math.Sin(k * .157)) * n.Ri); Fill(i, 0x6FA050); } }
        foreach (var r in Map.Roads) if (r.Class == RoadClass.Boulevard) Strip(r, -2, 2, 0x6FA050);
        }
        t.Restart(); var city = new City(); Console.WriteLine($"ville : {t.ElapsedMilliseconds} ms, {city.Lots.Count} terrains"); var kinds = new SortedDictionary<string, int>(); foreach (var l in city.Lots) { kinds.TryGetValue(l.Kind.ToString(), out int n); kinds[l.Kind.ToString()] = n + 1; kinds.TryGetValue("  " + l.District, out n); kinds["  " + l.District] = n + 1; } Console.WriteLine(string.Join(", ", kinds));
        foreach (var l in city.Lots) { int c = l.Kind switch { LotKind.Park => 0x4F9A46, LotKind.Beach => 0xF0C060, LotKind.House or LotKind.Farm or LotKind.Villa => 0xD9A07A, LotKind.Apartment or LotKind.Hotel => 0xC97F5E, LotKind.Tower or LotKind.Office => 0x8FA6C4, LotKind.Warehouse or LotKind.Factory => 0x9A8878, LotKind.Police => 0x3A62C8, LotKind.Hospital => 0xE05050, LotKind.Stadium or LotKind.Museum or LotKind.Mall or LotKind.Market => 0xD8C060, LotKind.School or LotKind.Library => 0xB06FB8, _ => 0xE8C89A }; Fill(new[] { l.At(-l.W / 2, -l.D / 2), l.At(l.W / 2, -l.D / 2), l.At(l.W / 2, l.D / 2), l.At(-l.W / 2, l.D / 2) }, c); if (mpp < 1.2f) { Fill(new[] { l.At(-1, l.D / 2 - 2), l.At(1, l.D / 2 - 2), l.At(1, l.D / 2 + 1), l.At(-1, l.D / 2 + 1) }, 0x202020); } }
        if (mpp < 1.2f) foreach (var b in city.Blocks) foreach (var q in b.Berths) { var rr = new P2(q.Dir.Z, -q.Dir.X); Fill(new[] { q.Pos + q.Dir * 2.2f + rr * .9f, q.Pos + q.Dir * 2.2f - rr * .9f, q.Pos - q.Dir * 2.2f - rr * .9f, q.Pos - q.Dir * 2.2f + rr * .9f }, 0x7A2A2A); }
        foreach (var d in city.Docks) { var rr = new P2(d.Dir.Z, -d.Dir.X) * Dock.Half; Fill(new[] { d.Root + rr, d.Root - rr, d.Root + d.Dir * d.Length - rr, d.Root + d.Dir * d.Length + rr }, 0xA07840); } foreach (var m in city.TideMarkers) Fill(new[] { m + new P2(3, 0), m + new P2(0, 3), m + new P2(-3, 0), m + new P2(0, -3) }, 0xFF20FF);
        void Line(IReadOnlyList<P2> l, int c, float thick) { for (int i = 1; i < l.Count; i++) { float n = Math.Max(1, P2.Distance(l[i - 1], l[i]) / mpp * 1.5f); for (int k = 0; k <= n; k++) { var p = l[i - 1] + (l[i] - l[i - 1]) * (k / n); int x = (int)((p.X - x0) / mpp), y = (int)(h - 1 - (p.Z - z0) / mpp); for (int q = 0; q < thick; q++) for (int w2 = 0; w2 < thick; w2++) Put(x + q, y + w2, c); } } }
        if (Environment.GetEnvironmentVariable("ROUTES") is { Length: > 0 } rn) { var g = new Rng(int.Parse(rn)); for (int k = 0; k < 26; k++) { Lot from = null, to = null; for (int q = 0; q < 400 && (from == null || to == null); q++) { var l = g.Pick(city.Lots); if (l.Center.X > x0 && l.Center.X < x1 && l.Center.Z > z0 && l.Center.Z < z1) { if (from == null) from = l; else if (l != from) to = l; } } if (to == null) break; var drive = Routes.Drive(from, to); Line(drive.Points, 0x30E0F0, mpp < .5f ? 2 : 1); foreach (var m in drive.Marks) { var p = drive.Points[m.Index]; Fill(new[] { p + new P2(.7f, 0), p + new P2(0, .7f), p + new P2(-.7f, 0), p + new P2(0, -.7f) }, 0xFF3030); } Line(Routes.Walk(from, to), 0xFFF060, 1); } }
        foreach (var m in Story.Build(city)) { var at = m.Start; Fill(new[] { at + new P2(4, 0), at + new P2(0, 4), at + new P2(-4, 0), at + new P2(0, -4) }, 0xFFFFFF); if (Environment.GetEnvironmentVariable("STORY") == "1") Console.WriteLine($"{m.Id} {m.Title} {at} : " + string.Join(" | ", m.Steps.ConvertAll(q => $"{q.Kind} {q.At} {(q.TimeLimit > 0 ? q.TimeLimit + " s" : "")}{(q.Gates != null ? " " + string.Join(" ", q.Gates) : "")}"))); foreach (var q in m.Steps) if (q.Gates != null) foreach (var e in q.Gates) Fill(new[] { e + new P2(6, 0), e + new P2(0, 6), e + new P2(-6, 0), e + new P2(0, -6) }, 0xFFB020); }
        using var f2 = File.Create(a.Length > 0 ? a[0] : "plan.ppm"); f2.Write(System.Text.Encoding.ASCII.GetBytes($"P6\n{w} {h}\n255\n")); f2.Write(px);
    }
}
