using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Suit une ligne brisée. Partagé par les simulations hors champ et les corps visibles.</summary>
    public sealed class RouteFollower
    {
        public readonly List<P2> Points;
        public int Index { get; private set; } = 1;
        public P2 Pos { get; private set; }
        public P2 Dir { get; private set; } = new P2(0, 1);
        public bool Done => Index >= Points.Count;
        public P2 Target => Points[Points.Count - 1];
        public float ToNext => Done ? 0 : P2.Distance(Pos, Points[Index]);

        public RouteFollower(List<P2> pts)
        {
            if (pts == null || pts.Count == 0) throw new ArgumentException("route vide");
            Points = pts; Pos = pts[0]; Aim();
        }
        void Aim() { if (Done) return; var d = Points[Index] - Pos; float l = d.Length; if (l > 1e-3f) Dir = d * (1f / l); }
        public void Advance(float dist)
        {
            while (dist > 0 && !Done)
            {
                float left = ToNext;
                if (dist >= left) { Pos = Points[Index]; Index++; dist -= left; Aim(); }
                else { Pos += Dir * dist; dist = 0; }
            }
        }
        /// <summary>Angle du prochain virage, en radians (0 = tout droit).</summary>
        public float NextTurn()
        {
            if (Index + 1 >= Points.Count) return 0;
            var n = Points[Index + 1] - Points[Index]; float l = n.Length; if (l < 1e-3f) return 0;
            float dot = (n.X * Dir.X + n.Z * Dir.Z) / l;
            return (float)Math.Acos(Math.Max(-1, Math.Min(1, dot)));
        }
    }

    public static class Routes
    {
        static float Snap(float v, int max) => Math.Max(0, Math.Min(max, (float)Math.Round(v / City.Pitch))) * City.Pitch;

        /// <summary>À pied : porte, trottoir de la rue, trottoir d'une avenue, trottoir d'arrivée, porte.</summary>
        public static List<P2> Walk(P2 from, float fromSidewalkZ, P2 to, float toSidewalkZ)
        {
            var r = new List<P2> { from, new P2(from.X, fromSidewalkZ) };
            if (Math.Abs(fromSidewalkZ - toSidewalkZ) > 0.5f)
            {
                float ave = Snap(to.X, City.BlocksX);
                float x = ave + (to.X >= ave ? 1 : -1) * City.SidewalkOffset;
                r.Add(new P2(x, fromSidewalkZ)); r.Add(new P2(x, toSidewalkZ));
            }
            r.Add(new P2(to.X, toSidewalkZ)); r.Add(to);
            return Clean(r);
        }
        public static List<P2> Walk(Lot a, Lot b) => Walk(a.Door, a.SidewalkZ, b.Door, b.SidewalkZ);

        /// <summary>Trottoir de rue le plus proche d'un point quelconque.</summary>
        public static float NearestSidewalkZ(P2 p)
        {
            float s = Snap(p.Z, City.BlocksZ); return s + (p.Z >= s ? 1 : -1) * City.SidewalkOffset;
        }

        /// <summary>En voiture, conduite à droite : rue, avenue, rue.</summary>
        public static List<P2> Drive(P2 from, P2 to)
        {
            float z1 = Snap(from.Z, City.BlocksZ), z2 = Snap(to.Z, City.BlocksZ);
            float x1 = Clamp(from.X), x2 = Clamp(to.X);
            if (Math.Abs(x2 - x1) < 1f) x2 = x1 > 20f ? x1 - 12f : x1 + 12f; // jamais de trajet nul
            var r = new List<P2>();
            if (z1 == z2)
            {
                float z = z1 - Math.Sign(x2 - x1) * City.Lane;
                r.Add(new P2(x1, z)); r.Add(new P2(x2, z));
                return Clean(r);
            }
            // Avenue la plus proche du milieu du trajet, pour éviter les demi-tours.
            float ax = Snap((x1 + x2) * 0.5f, City.BlocksX);
            float av = ax + Math.Sign(z2 - z1) * City.Lane;
            float d1 = Math.Sign(av - x1), d2 = Math.Sign(x2 - av);
            if (d1 == 0) d1 = 1; if (d2 == 0) d2 = 1;
            float l1 = z1 - d1 * City.Lane, l2 = z2 - d2 * City.Lane;
            r.Add(new P2(x1, l1)); r.Add(new P2(av, l1)); r.Add(new P2(av, l2)); r.Add(new P2(x2, l2));
            return Clean(r);
        }
        static float Clamp(float x) => Math.Max(0, Math.Min(City.EastEdge, x));
        static List<P2> Clean(List<P2> r)
        {
            for (int i = r.Count - 1; i > 0; i--) if (P2.Distance(r[i], r[i - 1]) < 0.05f && r.Count > 2) r.RemoveAt(i);
            return r;
        }

        /// <summary>Feux : 14 s par sens, décalés selon le carrefour. La voie rapide est prioritaire 2 fois sur 3.</summary>
        public static bool IsGreen(int i, int j, bool northSouth, double time)
        {
            double cycle = 28, t = (time + (i * 5 + j * 9)) % cycle, split = i == City.HighwayAvenue ? 19 : 14;
            return northSouth ? t < split - 2 : t >= split && t < cycle - 2;
        }

        /// <summary>Faut-il s'arrêter au feu devant ? Vrai seulement dans les derniers mètres avant la ligne.</summary>
        public static bool MustStop(P2 pos, P2 dir, double time)
        {
            bool ns = Math.Abs(dir.Z) > Math.Abs(dir.X);
            float along = ns ? pos.Z : pos.X, s = Math.Sign(ns ? dir.Z : dir.X);
            float next = (s > 0 ? (float)Math.Ceiling(along / City.Pitch) : (float)Math.Floor(along / City.Pitch));
            float gap = Math.Abs(next * City.Pitch - along);
            if (gap < 9f || gap > 14f) return false;
            int other = (int)Math.Round((ns ? pos.X : pos.Z) / City.Pitch), n = (int)next;
            return ns ? !IsGreen(other, n, true, time) : !IsGreen(n, other, false, time);
        }

        public static float SpeedLimit(P2 pos, P2 dir) =>
            Math.Abs(dir.Z) > 0.7f && Math.Abs(pos.X - City.HighwayAvenue * City.Pitch) < 6f ? 27f : 13f;
    }
}
