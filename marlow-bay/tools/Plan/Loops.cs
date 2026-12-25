using System;
using MarlowBay.Core;
/// <summary>Contrôle des circuits et des quais : longueur, rayon, écart entre deux tronçons, bosses.</summary>
static class Loops
{
    public static void Report()
    {
        foreach (var (r, half, f) in new[] { (Map.Lap, Map.LapHalf, Map.Speedway), (Map.Dirt, Map.DirtHalf, Map.Quarry) })
        {
            float tight = 0, near = 1e9f, out0 = -1e9f; P2 at = default, wh = default; for (float s = 0; s < r.Length; s += 2) { float b = Math.Abs(Map.Bend(r, s, 5)); if (b > tight) { tight = b; at = r.At(s); } out0 = Math.Max(out0, f.Edge(r.At(s))); for (float t = s + half * 6; t < r.Length - half * 6 + s && t < r.Length; t += 2) { if (r.Length - t + s < half * 6) continue; float d = P2.Distance(r.At(s), r.At(t)); if (d < near) { near = d; wh = r.At(s); } } }
            Console.WriteLine($"{r.Name} : {r.Length:0} m, rayon mini {1 / tight:0.0} m en {at}, tronçons les plus proches {near:0.0} m en {wh}, bord du terrain {-out0:0} m, raccord {P2.Distance(r.At(0), r.At(r.Length)):0.00} m");
        }
        foreach (var f in Map.Fields) Console.WriteLine($"{f.Name} : sol {Map.Look(f.Center).Y:0.000} (prévu {f.Y})"); float top = 0, steep = 0; for (float s = 0; s < Map.Dirt.Length; s += .5f) { float y = Map.Bump(Map.Dirt.At(s)), z = Map.Bump(Map.Dirt.At(Math.Min(Map.Dirt.Length, s + 1))); top = Math.Max(top, y); steep = Math.Max(steep, Math.Abs(z - y)); } Console.WriteLine($"bosses : {top:0.0} m, pente {steep * 100:0} %"); var l = new System.Text.StringBuilder(); for (float s = 0; s < Map.Dirt.Length; s += 40) l.Append($"{s:0}:{Map.Dirt.At(s)} "); Console.WriteLine(l);
    }
}
