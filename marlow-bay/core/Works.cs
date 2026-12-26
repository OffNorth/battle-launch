using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Ouvrages : autoroute et échangeurs, ponts, routes de montagne, et leurs profils en long.</summary>
    public static partial class Map
    {
        /// <summary>Axe de l'autoroute, d'un seul tenant, et sa hauteur à pas constant.</summary>
        public static Road Motorway, Bay; const float Off = 62, Gap = 225;
        /// <summary>Lit de la rivière : axe et demi-largeur le long du cours.</summary>
        public static readonly Road River = new Road { Name = "Silverrun" };
        public static float RiverHalf(float s) { float a = River.Length - s; return 27 + 14 * (float)Smooth(230, 60, a) + 9 * (float)Smooth(260, 120, s); }
        /// <summary>1 : berges de pierre en ville ; 0 : rives naturelles.</summary>
        public static float RiverStone(float s) => (float)(Smooth(215, 300, s) * Smooth(130, 175, River.Length - s));

        /// <summary>Nombre de routes avant le col : les tirages au sort d'avant ne regardent que celles-là.</summary>
        public static int Before => Roads.IndexOf(Raven) - 1; /* le col a aussi coupé Ridge Road, dont la seconde moitié le précède */
        static void Outskirts()
        {
            var bed = new List<P2>(); for (double u = -2.3; u <= 16.001; u += .02) bed.Add(At(u, 6.5)); var last = bed[bed.Count - 1]; for (int i = 1; i <= 40; i++) bed.Add(last + new P2(5.5f * i, .8f * i)); River.Shape(Even(bed));
            Motorway = new Road { Class = RoadClass.Highway, Name = "Bay Ring" };
            Motorway.Shape(Curve(Pairs(new double[] { 1770, -70, 1600, -118, 1350, -152, 1007, -205, 720, -252, 430, -228, 150, -118, -35, 70, -120, 290, -138, 520, -128, 790, -112, 1130, -60, 1420, 85, 1640, 330, 1775, 640, 1828, 975, 1826, 1290, 1770, 1540, 1712, 1720, 1672 }), true));
            const RoadClass A = RoadClass.Avenue, T = RoadClass.Track; var cuts = new List<(float s, Junction n)>();
            void Cross(P2 near, string road, string inner, P2[] city, P2[] wild, bool cityRight, RoadClass far, string farName)
            {
                Motorway.Project(near, out float s, out _); var c = Motorway.At(s); var nr = Motorway.At(s, 1) - c; float side = cityRight ? 1 : -1; P2 a = c + nr * (Off * side), b = c - nr * (Off * side);
                var p = new List<P2>(city) { a }; Lay(A, road, Curve(p.ToArray(), true)); Lay(A, inner, Curve(new[] { a, b }, true)); p = new List<P2> { b }; p.AddRange(wild); Lay(far, farName, Curve(p.ToArray(), true));
                var g1 = new Junction { Id = Nodes.Count, Pos = Motorway.At(s - Gap), Kind = NodeKind.Gore }; Nodes.Add(g1); var g2 = new Junction { Id = Nodes.Count, Pos = Motorway.At(s + Gap), Kind = NodeKind.Gore }; Nodes.Add(g2); cuts.Add((s - Gap, g1)); cuts.Add((s + Gap, g2));
                foreach (var q in new[] { a, b }) { var n = Nodes[Spot(q)]; n.Kind = NodeKind.Round; n.Ri = 12; n.Ro = 21; float w = q.X == a.X && q.Z == a.Z ? side : -side; Slip(s - Gap * w, s, w, w > 0 ? g1 : g2, n, true); Slip(s + Gap * w, s, w, w > 0 ? g2 : g1, n, false); }
            }
            // Bretelle : longe la voie de droite puis s'en écarte jusqu'au rond-point (ou l'inverse).
            void Slip(float from, float to, float side, Junction gore, Junction round, bool exit)
            {
                var d = new List<P2>(); for (int i = 0; i <= 90; i++) { float t = i / 90f; d.Add(Motorway.At(from + (to - from) * t, side * (7 + (Off - 7) * (float)Smooth(.08, .84, t)))); } d[d.Count - 1] = round.Pos; if (!exit) d.Reverse();
                var r = new Road { Class = RoadClass.Ramp, Name = exit ? "Exit" : "Entrance", Id = Roads.Count }; r.Shape(Even(d)); r.A = exit ? gore.Id : round.Id; r.B = exit ? round.Id : gore.Id; Roads.Add(r);
            }
            P2 E(double u, double v) => At(u, v); P2[] L(params double[] q) => Pairs(q);
            Cross(E(6, -1.7), "Marlow Boulevard", "South Interchange", new[] { E(6, 0) }, L(1124, -298, 1098, -345, 1010, -372, 905, -352), true, T, "Cape Road");
            Cross(new P2(-112, 1140), "Northgate Boulevard", "West Interchange", new[] { E(0, 10), new P2(90, 1128) }, L(-300, 1175, -395, 1275, -455, 1410, -545, 1480, -640, 1440, -655, 1335, -640, 1240, -705, 1165, -775, 1118, -850, 1140, -872, 1205, -838, 1262), true, T, "Ridge Road");
            Cross(new P2(975, 1826), "Marlow Boulevard", "North Interchange", new[] { E(6, 14) }, L(985, 1935, 900, 1990, 780, 1995, 640, 1965), true, T, "Northcape Road");
            // Sortie du circuit : l'avenue du Cape Speedway d'un côté, Southgate Boulevard de l'autre.
            int roads = Roads.Count, nodes = Nodes.Count; Cross(new P2(-62, 130), "Speedway Link", "Speedway Interchange", new[] { E(0, 3), new P2(105, 236) }, L(-222, 62), true, A, "Speedway Link"); for (int i = roads; i < Roads.Count; i++) Roads[i].Fresh = true; for (int i = nodes; i < Nodes.Count; i++) Nodes[i].Fresh = true;
            cuts.Sort((x, y) => x.s.CompareTo(y.s)); var ends = new[] { new Junction { Pos = Motorway.P[0] }, new Junction { Pos = Motorway.P[Motorway.P.Length - 1] } }; foreach (var n in ends) { n.Id = Nodes.Count; n.Kind = NodeKind.Round; n.Ri = 15; n.Ro = 27; Nodes.Add(n); }
            float at = 0; Junction prev = ends[0]; cuts.Add((Motorway.Length, ends[1])); foreach (var (s, n) in cuts) { var p = new List<P2> { Motorway.At(at) }; for (int i = 0; i < Motorway.P.Length; i++) if (i * Motorway.Step > at + .5f && i * Motorway.Step < s - .5f) p.Add(Motorway.P[i]); p.Add(Motorway.At(s)); var r = new Road { Class = RoadClass.Highway, Name = Motorway.Name, Id = Roads.Count, A = prev.Id, B = n.Id }; r.Shape(Even(p)); Roads.Add(r); at = s; prev = n; }
            Path(A, "Lantern Avenue", E(13, 0).X, E(13, 0).Z, ends[0].Pos.X, ends[0].Pos.Z); Path(A, "Lighthouse Road", ends[0].Pos.X, ends[0].Pos.Z, 1784, -150, 1840, -205, 1950, -224, 2060, -200, 2140, -148); var gate = E(12.55, 13.86); Path(A, "Heron Point Road", gate.X, gate.Z, ends[1].Pos.X, ends[1].Pos.Z); Path(A, "Seacliff Road", ends[1].Pos.X, ends[1].Pos.Z, 1745, 1790, 1860, 1856, 2010, 1856, 2100, 1838, 2165, 1835);
            // Le grand pont ferme la boucle au-dessus de la baie.
            var bay = Curve(Pairs(new double[] { ends[0].Pos.X, ends[0].Pos.Z, 2050, -82, 2320, -5, 2490, 220, 2560, 560, 2562, 900, 2505, 1230, 2370, 1480, 2180, 1640, 1960, 1705, ends[1].Pos.X, ends[1].Pos.Z }), true); Bay = new Road { Class = RoadClass.Highway, Name = "Bay Bridge", Id = Roads.Count, A = ends[0].Id, B = ends[1].Id }; Bay.Shape(bay); Roads.Add(Bay);
            // La boucle panoramique : le lac de montagne, puis la rive sud de Silver Lake, sous l'autoroute.
            // L'avenue du circuit passe d'abord : la route du lac s'y raccorde, le chemin de la carrière en part.
            Path(A, "Speedway Road", E(0, 4.5).X, E(0, 4.5).Z, 30, 470, -130, 440, -200, 390, -214, 300, -206, 180, -222, 60, -218, -45);
            Path(T, "Tarn Road", -705, 1165, -760, 1080, -800, 985, -775, 880, -735, 800, -790, 690, -760, 570, -660, 500, -560, 440, -450, 455, -360, 520, -250, 500, -158, 428); Path(T, "Quarry Track", -221, 20, -330, -30, -470, -78, -600, -130, -690, -185);
            // Accès au circuit de drift, posé en dernier : le reste de la carte garde ses numéros.
            roads = Roads.Count; nodes = Nodes.Count; Path(T, "Ebisu Road", -545, 1480, -592, 1510, -640, 1534, -680, 1562, Touge.Road.X, Touge.Road.Z); for (int i = roads; i < Roads.Count; i++) Roads[i].Fresh = true; for (int i = nodes; i < Nodes.Count; i++) Nodes[i].Fresh = true;
            // Pearl Cay : deux ponts depuis le front de mer, une rue qui fait le tour de l'île, une avenue au milieu.
            roads = Roads.Count; Path(A, "Pearl Causeway", E(16, 9).X, E(16, 9).Z, 2060, 1000, 2150, 986, 2222, 962); Path(A, "Pearl Causeway", E(16, 5).X, E(16, 5).Z, 2060, 607, 2150, 622, 2222, 640);
            Path(RoadClass.Street, "Oyster Drive", 2222, 962, 2262, 1026, 2316, 1052, 2370, 1022, 2404, 940, 2414, 800, 2404, 660, 2368, 582, 2312, 550, 2260, 578, 2222, 640); Path(RoadClass.Street, "Oyster Drive", 2222, 640, 2212, 720, 2208, 800, 2212, 882, 2222, 962);
            Path(A, "Pearl Avenue", 2316, 1052, 2322, 960, 2306, 880, 2304, 800, 2320, 710, 2318, 640, 2312, 550); Path(RoadClass.Street, "Coral Street", 2208, 800, 2304, 800, 2414, 800);
            // Rustwater, derrière la montagne : la route la contourne par le sud ; une rue, des ruelles de terre.
            const RoadClass N = RoadClass.Lane; Path(T, "Rustwater Road", -470, -78, -560, -52, -680, -48, -800, -10, -900, 60, -985, 130, -1062, 180); Path(RoadClass.Street, "Rustwater Street", -1062, 180, -1100, 250, -1114, 306, -1127, 375, -1132, 432);
            Path(N, "Tin Lane", -1100, 250, -1165, 236, -1222, 262, -1238, 312, -1226, 362, -1180, 384, -1127, 375); Path(N, "Cannery Lane", -1114, 306, -1175, 312, -1238, 312); Path(N, "Gravel Lane", -1100, 250, -1046, 256, -1012, 306, -1040, 364, -1127, 375);
            // Raven Pass : le col de touge. Du village de Rustwater à Ridge Road, par les lacets du versant ouest.
            Path(T, "Raven Pass", -1132, 432, -1141, 510, -1178, 566, -1152, 626, -1190, 686, -1158, 744, -1190, 806, -1140, 862, -1172, 926, -1150, 985, -1180, 1050, -1172, 1130, -1168, 1210, -1162, 1282, -1143, 1301, -1124, 1284, -1118, 1220, -1114, 1150, -1108, 1128, -1093, 1119, -1078, 1128, -1072, 1150, -1068, 1210, -1072, 1285, -1070, 1340, -1050, 1361, -1030, 1343, -1022, 1285, -1016, 1225, -988, 1178, -945, 1166, -910, 1190, -873, 1190);
            // L'accès au quartier néon part de la route de Northcape, juste après l'échangeur nord.
            Path(RoadClass.Street, "Neon Way", 985, 1935, 1030, 1931, 1090, 1932, 1184, 1932.6);
            for (int i = roads; i < Roads.Count; i++) { Roads[i].Late = true; Roads[i].Halo = Roads[i].Name == "Neon Way"; } VeronaRoads(); HaloRoads();
            // Les accès aux grands lieux sont goudronnés : aérodrome, base, circuits.
            foreach (var r in Roads) if (r.Class == T && r.Name is "Cape Road" or "Northcape Road" or "Ridge Road" or "Ebisu Road" or "Quarry Track" or "Rustwater Road" or "Raven Pass" or "Verona Road") r.Tar = true; else r.Raw = r.Class == RoadClass.Lane && !r.Halo;
        }

        // ---- Profils en long -----------------------------------------------------------------
        static float[] Even(Road r, Func<int, float> f) { var y = new float[r.P.Length]; for (int i = 0; i < y.Length; i++) y[i] = f(i); return y; }
        static float[] Soft(float[] y, int w) { var r = new float[y.Length]; for (int i = 0; i < y.Length; i++) { int k = Math.Min(w, Math.Min(i, y.Length - 1 - i)); float s = 0; for (int j = -k; j <= k; j++) s += y[i + j]; r[i] = s / (2 * k + 1); } return r; }
        static void Slopes(float[] y, float step, float max) { float d = max * step; for (int i = 1; i < y.Length; i++) y[i] = Math.Max(y[i], y[i - 1] - d); for (int i = y.Length - 2; i >= 0; i--) y[i] = Math.Max(y[i], y[i + 1] - d); }
        /// <summary>Pont bas au-dessus de la baie : il monte doucement, assez haut pour laisser passer les bateaux.</summary>
        static void Causeway(Road r)
        {
            float s0 = -1, s1 = -1; for (int i = 0; i < r.P.Length; i++) if (Relief(r.P[i]) < Sea + 2.2f) { if (s0 < 0) s0 = i * r.Step; s1 = i * r.Step; } if (s0 < 0) return; float a = Math.Max(r.TrimA + 1, s0 - 14), b = Math.Min(r.Length - r.TrimB - 1, s1 + 14), mid = (a + b) / 2, half = (b - a) / 2, ya = Relief(r.At(a)), yb = Relief(r.At(b));
            r.Y = Even(r, i => { float s = i * r.Step; if (s <= a || s >= b) return Relief(r.P[i]); return ya + (yb - ya) * (s - a) / (b - a) + 4.4f * (float)Smooth(0, 1, 1 - Math.Abs(s - mid) / half); });
        }
        static void Works()
        {
            // Autoroute : suit le relief adouci, franchit les eaux et les autres routes en viaduc.
            foreach (var h in new[] { Motorway, Bay })
            {
                var y = Soft(Even(h, i => Math.Max(Relief(h.P[i]), 1) + .7f), 14); int n = y.Length; float over = h == Bay ? 17 : 7.6f;
                for (int i = 0; i < n; i++) { var p = h.P[i]; if (Relief(p) < Sea + .4f || River.Project(p, out _, out _) < 45) y[i] = Math.Max(y[i], over); }
                foreach (var r in Roads) if (r.Class < RoadClass.Ramp && r.P.Length > 1) for (int i = 0; i + 1 < r.P.Length; i++) { var m = (r.P[i] + r.P[i + 1]) * .5f; if (!h.Box(m, 5)) continue; float d = h.Project(m, out float s, out _); if (d > 13 || s < 60 || s > h.Length - 60) continue; int k = (int)(s / h.Step); for (int j = Math.Max(0, k - 2); j <= Math.Min(n - 1, k + 3); j++) y[j] = Math.Max(y[j], Relief(m) + 7.3f); }
                Slopes(y, h.Step, .036f); y = Soft(Soft(y, 9), 7); for (int i = 0; i < n; i++) { float e = Math.Min(i, n - 1 - i) * h.Step; y[i] += (Relief(h.P[i]) - y[i]) * (1 - (float)Smooth(35, 130, e)); } h.Y = y;
            }
            foreach (var n in Nodes) if (n.Arms.Length > 0 && Array.TrueForAll(n.Arms, a => a.R.Class == RoadClass.Track)) { float sum = Relief(n.Pos); for (int i = 0; i < 12; i++) sum += Relief(n.Pos + new P2((float)Math.Cos(i * .5236), (float)Math.Sin(i * .5236)) * 13); n.Level = Math.Max(sum / 13, .8f); }
            foreach (var r in Roads)
            {
                if (r == Bay) { } else if (r.Class == RoadClass.Highway) r.Y = Even(r, i => { Motorway.Project(r.P[i], out float s, out _); return Motorway.Level(s); });
                else if (r.Class == RoadClass.Ramp) { bool exit = Nodes[r.A].Kind == NodeKind.Gore; float end = Relief(Nodes[exit ? r.B : r.A].Pos); int k = r.P.Length - 1; Motorway.Project(r.P[exit ? 0 : k], out float g, out _); double t0 = Motorway.Level(g) - end > 4.5f ? .24 : .12; /* de haut, la bretelle ne descend qu'une fois écartée de la voie */ r.Y = Even(r, i => { Motorway.Project(r.P[i], out float s, out _); float t = exit ? (float)i / k : 1 - (float)i / k; return Motorway.Level(s) + (end - Motorway.Level(s)) * (float)Smooth(t0, t0 > .2 ? .9 : .8, t); }); }
                else if (r.Class == RoadClass.Track)
                {
                    // Route de montagne : pente limitée, à parts égales de remblai et de déblai, raccordée aux plateformes des carrefours.
                    var g = Soft(Soft(Even(r, i => Math.Max(Relief(r.P[i]), .6f)), 7), 5); int n = g.Length; float y0 = float.IsNaN(Nodes[r.A].Level) ? g[0] : Nodes[r.A].Level, y1 = float.IsNaN(Nodes[r.B].Level) ? g[n - 1] : Nodes[r.B].Level;
                    for (int i = 0; i < n; i++) { float e = i * r.Step - r.TrimA, f = (n - 1 - i) * r.Step - r.TrimB; g[i] += (y0 - g[i]) * (1 - (float)Smooth(0, 70, e)); g[i] += (y1 - g[i]) * (1 - (float)Smooth(0, 70, f)); }
                    float ta = float.IsNaN(Nodes[r.A].Level) ? r.TrimA + (r.Name == "Raven Pass" ? 20 : 0) /* le raccord au sol du village se fait à plat */ : Nodes[r.A].Reach + 3 * r.Step, tb = float.IsNaN(Nodes[r.B].Level) ? r.TrimB : Nodes[r.B].Reach + 3 * r.Step, lim = Math.Max(.1f, Math.Abs(y1 - y0) * 1.06f / Math.Max(20, r.Length - ta - tb)); var up = (float[])g.Clone(); Slopes(up, r.Step, lim); var low = Array.ConvertAll(g, v => -v); Slopes(low, r.Step, lim); for (int i = 0; i < n; i++) { float e = Math.Max(0, i * r.Step - ta) * lim, f = Math.Max(0, (n - 1 - i) * r.Step - tb) * lim; g[i] = Math.Max(y0 - e, Math.Min(y0 + e, (up[i] - low[i]) / 2)); g[i] = Math.Max(y1 - f, Math.Min(y1 + f, g[i])); } r.Y = Soft(g, 3); r.FadeA &= float.IsNaN(Nodes[r.A].Level); r.FadeB &= float.IsNaN(Nodes[r.B].Level);
                }
                else
                {
                    if (r.Name == "Pearl Causeway") { Causeway(r); goto air; } float s0 = -1, s1 = -1; for (int i = 0; i < r.P.Length; i++) if (River.Project(r.P[i], out float s, out _) < RiverHalf(s)) { if (s0 < 0) s0 = i * r.Step; s1 = i * r.Step; } if (s0 < 0) continue; float a = Math.Max(r.TrimA + 1, s0 - 34), b = Math.Min(r.Length - r.TrimB - 1, s1 + 34), mid = (a + b) / 2, half = (b - a) / 2, h = r.Half > 11 ? 1.7f : 1.4f;
                    r.Y = Even(r, i => { float s = i * r.Step, t = Math.Max(0, 1 - Math.Abs(s - mid) / half); float bank = Relief(r.At(Math.Min(s, a))) + (Relief(r.At(Math.Max(s, b))) - Relief(r.At(Math.Min(s, a)))) * Math.Max(0, Math.Min(1, (s - a) / (b - a))); return bank + h * (float)Smooth(0, 1, t); });
                }
                air: if (r.Y != null) { r.Air = new bool[r.P.Length]; for (int i = 0; i < r.P.Length; i++) { var p = r.P[i]; bool wet = River.Project(p, out float s, out _) < RiverHalf(s) + 1.5f; float ground = Relief(p); r.Air[i] = wet || ground < Sea + .5f && r.Y[i] > Sea + 1 || r.Class >= RoadClass.Ramp && r.Y[i] - ground > 2.6f; } }
            }
        }
    }
}
