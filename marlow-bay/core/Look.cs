using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    public enum Zone : byte { Ground, Walk, Road, River }
    /// <summary>Ce qu'il y a sous un point : nature du sol, hauteur, et la route avec l'abscisse et l'écart à l'axe.</summary>
    public struct Spot { public Zone Zone; public float Y, S, D, Edge; public Road Road; public Junction Node; public bool Deck; }

    public static partial class Map
    {
        const float Tile = 24; static int tx, tz; static int[] tileAt, tileItems, nodeAt, nodeItems;
        /// <summary>Portée des remblais de part et d'autre d'une route qui a son propre profil.</summary>
        const float Bank = 15;
        static void Index()
        {
            tx = (int)((MaxX - MinX) / Tile) + 1; tz = (int)((MaxZ - MinZ) / Tile) + 1; var segs = new List<int>[tx * tz]; var nods = new List<int>[tx * tz];
            void Put(List<int>[] l, P2 lo, P2 hi, float m, int item) { int a = Math.Max(0, (int)((lo.X - m - MinX) / Tile)), b = Math.Min(tx - 1, (int)((hi.X + m - MinX) / Tile)), c = Math.Max(0, (int)((lo.Z - m - MinZ) / Tile)), d = Math.Min(tz - 1, (int)((hi.Z + m - MinZ) / Tile)); for (int j = c; j <= d; j++) for (int i = a; i <= b; i++) (l[i + j * tx] ??= new List<int>()).Add(item); }
            void Line(Road r, int id, Func<int, float> m) { for (int i = 0; i + 1 < r.P.Length; i++) { P2 a = r.P[i], b = r.P[i + 1]; Put(segs, new P2(Math.Min(a.X, b.X), Math.Min(a.Z, b.Z)), new P2(Math.Max(a.X, b.X), Math.Max(a.Z, b.Z)), m(i), id << 10 | i); } }
            foreach (var r in Roads) Line(r, r.Id, _ => r.Half + r.Walk + (r.Y != null ? Bank + 1 : 5)); Line(River, Roads.Count, i => RiverHalf(i * River.Step) + 4); foreach (var n in Nodes) if (n.Corners.Length > 0) Put(nods, n.Pos, n.Pos, n.Reach + (float.IsNaN(n.Level) ? 5 : Bank + 1), n.Id);
            (int[], int[]) Pack(List<int>[] l) { var at = new int[l.Length + 1]; var all = new List<int>(); for (int i = 0; i < l.Length; i++) { at[i] = all.Count; if (l[i] != null) all.AddRange(l[i]); } at[l.Length] = all.Count; return (at, all.ToArray()); }
            (tileAt, tileItems) = Pack(segs); (nodeAt, nodeItems) = Pack(nods);
        }
        static int TileOf(P2 p) { int i = (int)((p.X - MinX) / Tile), j = (int)((p.Z - MinZ) / Tile); return p.X < MinX || p.Z < MinZ || i >= tx || j >= tz ? -1 : i + j * tx; }
        static bool Inside(P2[] o, P2 p) { bool r = false; for (int i = 0, j = o.Length - 1; i < o.Length; j = i++) { var a = o[i]; var b = o[j]; if (a.Z > p.Z != b.Z > p.Z && p.X < (b.X - a.X) * (p.Z - a.Z) / (b.Z - a.Z) + a.X) r = !r; } return r; }

        /// <summary>Terrain naturel et terrassements, sans trottoir ni bâtiment ; suit les remblais et déblais des routes.</summary>
        public static float Terrain(P2 p) { Ready(); return Terrain(p, TileOf(p), out _); }
        static float Terrain(P2 p, int t, out float river)
        {
            float y = Relief(p), sum = 0, top = 0, own = 0; river = -1; if (t < 0) return y; int last = -1;
            for (int k = tileAt[t]; k < tileAt[t + 1]; k++)
            {
                int item = tileItems[k], id = item >> 10, i = item & 1023; if (id == Roads.Count) { float f = River.Project(i, p, out float a, out _), w = RiverHalf(a); if (f < w) river = Math.Max(river, w - f); continue; }
                var r = Roads[id]; if (r.Y == null || id == last) continue; last = id; float far = float.MaxValue, s = 0; for (int q = k; q < tileAt[t + 1] && tileItems[q] >> 10 == id; q++) { float f = r.Project(tileItems[q] & 1023, p, out float a, out _); if (f < far) { far = f; s = a; } }
                float g = r.Own(s) * r.Land(s); if (g <= 0) continue; float lv = r.Level(s), e = far - r.Half - r.Walk; if (e > 0) { float reach = Math.Min(Bank, 3 + Math.Abs(lv - y) * 2.1f), q = e / reach; if (q >= 1) continue; g *= 1 - q * q * (3 - 2 * q); } top = Math.Max(top, g); g *= Near(e); sum += g; own += g * lv;
            }
            for (int k = nodeAt[t]; k < nodeAt[t + 1]; k++) { var n = Nodes[nodeItems[k]]; if (float.IsNaN(n.Level)) continue; float e = P2.Distance(p, n.Pos) - n.Reach, g = 1; if (e > 0) { e /= Math.Min(Bank, 3 + Math.Abs(n.Level - y) * 2.1f); if (e >= 1) continue; g = 1 - e * e * (3 - 2 * e); } top = Math.Max(top, g); g *= Near(P2.Distance(p, n.Pos) - n.Reach); sum += g; own += g * n.Level; }
            return top > 0 ? y + (own / sum - y) * top : y;
        }
        /// <summary>Poids d'une route dans le mélange des talus : sur sa propre chaussée, elle l'emporte sur ses voisines.</summary>
        static float Near(float e) { e = Math.Max(0, e) / 4; return 1 / (.02f + e * e); }
        static float Channel(float ground, float inner, P2 p) { River.Project(p, out float s, out _); float stone = RiverStone(s), k = .36f + .46f * stone; return Math.Min(ground, Math.Max(Sea - 3.4f, ground - inner * k)); }

        /// <summary>
        /// Sol sous un point. Sans hauteur, la surface principale : le tablier au-dessus de l'eau, sinon le terrain.
        /// Avec une hauteur, la plus haute surface qui ne dépasse pas ce niveau : on roule sur le viaduc ou dessous.
        /// </summary>
        public static Spot Look(P2 p, float y = float.NaN) => Look(p, y, false);
        /// <summary>Ce qui est posé sur le terrain, sous les ponts éventuels.</summary>
        public static Spot Bed(P2 p) => Look(p, float.NaN, true);
        static Spot Look(P2 p, float y, bool bed)
        {
            Ready(); int t = TileOf(p); var g = new Spot { Zone = Zone.Ground, Edge = 5 }; float land = Terrain(p, t, out float river); if (t < 0) { g.Y = land; return g; } var deck = new Spot { Y = float.MinValue }; float best = float.MaxValue;
            for (int k = nodeAt[t]; k < nodeAt[t + 1]; k++) { var n = Nodes[nodeItems[k]]; float o = P2.Distance(p, n.Pos) - n.Reach; if (o > 4) continue; if (o < g.Edge) g.Edge = Math.Min(g.Edge, Rim(n.Back, p)); if (o > .1f) continue; if (Inside(n.Kerb, p)) { g.Zone = Zone.Road; g.Node = n; break; } if (g.Zone == Zone.Ground && Inside(n.Back, p)) { g.Zone = Zone.Walk; g.Node = n; } }
            for (int k = tileAt[t], end = tileAt[t + 1]; k < end;)
            {
                int id = tileItems[k] >> 10; if (id == Roads.Count) { k++; continue; } var r = Roads[id]; float far = float.MaxValue, s = 0, d = 0; for (; k < end && tileItems[k] >> 10 == id; k++) { float f = r.Project(tileItems[k] & 1023, p, out float a, out float b); if (f < far) { far = f; s = a; d = b; } }
                if (s < r.TrimA - .02f || s > r.Length - r.TrimB + .02f || Past(r, s, p, far)) continue; float rim2 = far - r.Half - r.Walk; if (rim2 > 0) { if (!r.Bridge(s)) g.Edge = Math.Min(g.Edge, rim2); continue; } var zone = far <= r.Half ? Zone.Road : Zone.Walk;
                if (r.Bridge(s)) { if (bed) continue; float l = r.Surface(s, p, land); if ((float.IsNaN(y) || l < y + 1.3f) && (l > deck.Y + .5f || l > deck.Y - .5f && (zone > deck.Zone || zone == deck.Zone && l > deck.Y))) deck = new Spot { Zone = zone, Y = l, S = s, D = d, Road = r, Deck = true }; continue; }
                if (g.Node != null && g.Zone >= zone) continue; float rank = far - r.Half - (r.Class == RoadClass.Highway ? 100 : 0); if (g.Road != null && (g.Zone > zone || g.Zone == zone && rank >= best)) continue; best = rank; g.Zone = zone; g.Road = r; g.S = s; g.D = d; g.Node = null;
            }
            if (g.Zone == Zone.Ground && river > 0) { g.Zone = Zone.River; g.Y = Channel(land + Curb, river, p); } else if (g.Road != null) { float f = g.Road.Surface(g.S, p, land), rim = Math.Abs(g.D) - g.Road.Half; g.Y = g.Zone == Zone.Road ? f : f + g.Road.Kerb * (g.Road.Paved ? 1 : Math.Min(1, rim / g.Road.Walk)); } else g.Y = g.Zone == Zone.Road ? land : land + (g.Node?.Kerbs ?? Curb);
            if (!bed && deck.Road != null && !(deck.Zone == Zone.Walk && g.Zone == Zone.Road && Math.Abs(deck.Y - g.Y) < .5f)) { if (deck.Zone == Zone.Walk) deck.Y += Curb * (deck.Road.Paved ? 1 : 0); if (!float.IsNaN(y) ? deck.Y > g.Y - 1.5f : deck.Road.Class < RoadClass.Ramp || g.Y < WaterLevel(p)) return deck; } return g;
        }
        /// <summary>Au-delà du bout d'un tronçon : le suivant prend le relais, sinon le premier s'y prolongerait à plat.</summary>
        static bool Past(Road r, float s, P2 p, float far) { int e = s <= 1e-3f ? 0 : s >= r.Length - 1e-3f ? r.P.Length - 1 : -1; if (e < 0) return false; var d = e == 0 ? r.P[0] - r.P[1] : r.P[e] - r.P[e - 1]; var q = p - r.P[e]; return (q.X * d.X + q.Z * d.Z) / Math.Max(1e-4f, d.Length) > .05f + .03f * far; }
        /// <summary>Niveau de l'eau à cet endroit, qu'il y en ait ou non.</summary>
        public static float WaterLevel(P2 p) { foreach (var l in Lakes) if (l.Level != Sea && l.Rho(p) < 1.12f) return l.Level; return Sea; }
        static float Rim(P2[] o, P2 p) { float best = 99; for (int q = 0; q < o.Length; q++) { var a = o[q]; var e = o[q + 1 < o.Length ? q + 1 : 0] - a; var w = p - a; float u = Math.Max(0, Math.Min(1, (w.X * e.X + w.Z * e.Z) / Math.Max(1e-4f, e.X * e.X + e.Z * e.Z))); w -= e * u; best = Math.Min(best, w.X * w.X + w.Z * w.Z); } return (float)Math.Sqrt(best); }
        /// <summary>Distance au bord de la voirie (trottoir compris), jusqu'à `max` mètres ; négative dessus.</summary>
        public static float Clear(P2 p, float max, bool decks = true)
        {
            Ready(); int reach = (int)Math.Ceiling(max / Tile), ci = (int)((p.X - MinX) / Tile), cj = (int)((p.Z - MinZ) / Tile); float best = max;
            for (int j = Math.Max(0, cj - reach); j <= Math.Min(tz - 1, cj + reach); j++) for (int i = Math.Max(0, ci - reach); i <= Math.Min(tx - 1, ci + reach); i++)
                {
                    int t = i + j * tx; for (int k = tileAt[t]; k < tileAt[t + 1]; k++) { int item = tileItems[k], id = item >> 10; if (id == Roads.Count) continue; var r = Roads[id]; float far = r.Project(item & 1023, p, out float s, out _); if (!decks && r.Bridge(s)) continue; best = Math.Min(best, far - r.Half - r.Walk); }
                    for (int k = nodeAt[t]; k < nodeAt[t + 1]; k++) { var n = Nodes[nodeItems[k]]; if (P2.Distance(p, n.Pos) - n.Reach > best) continue; if (Inside(n.Back, p)) return -1; best = Math.Min(best, Rim(n.Back, p)); }
                }
            return best;
        }
        /// <summary>Route la plus proche, avec l'abscisse et l'écart. Une voie rapide ne compte que si l'on est dessus ; la hauteur `y` tranche quand elle en croise une autre.</summary>
        public static Road Nearest(P2 p, out float s, out float d, bool foot = false, float y = float.NaN)
        {
            Ready(); Road best = null; s = d = 0; float bd = float.MaxValue; int ci = Math.Max(0, Math.Min(tx - 1, (int)((p.X - MinX) / Tile))), cj = Math.Max(0, Math.Min(tz - 1, (int)((p.Z - MinZ) / Tile)));
            for (int ring = 0; ring < Math.Max(tx, tz); ring++)
            {
                if (best != null && (ring - 1.6f) * Tile > bd) break;
                for (int j = cj - ring; j <= cj + ring; j++) for (int i = ci - ring; i <= ci + ring; i++) { if (i < 0 || j < 0 || i >= tx || j >= tz || Math.Max(Math.Abs(i - ci), Math.Abs(j - cj)) != ring) continue; int t = i + j * tx; for (int k = tileAt[t]; k < tileAt[t + 1]; k++) { int item = tileItems[k], id = item >> 10; if (id == Roads.Count) continue; var r = Roads[id]; bool fast = r.Class >= RoadClass.Ramp; if (fast && foot) continue; float f = r.Project(item & 1023, p, out float a, out float b); if (fast && f > r.Half + 1.5f || !float.IsNaN(y) && Math.Abs((r.Y != null ? r.Level(a) : Relief(p)) - y) > 3.5f) continue; if (!foot) f = fast && float.IsNaN(y) ? 1 + f * .01f : Math.Max(f * .01f, f - r.Half); if (f < bd) { bd = f; best = r; s = a; d = b; } } }
            }
            return best;
        }
    }
}
