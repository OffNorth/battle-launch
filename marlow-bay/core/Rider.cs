using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>
    /// « Neon Rider », la borne de Pulse Arcade : une route à trois voies qui accélère, des barrières à éviter, des orbes à prendre.
    /// Une voie libre, voisine de la précédente, existe toujours : chaque partie est faisable.
    /// </summary>
    public sealed class Rider
    {
        public struct Thing { public float Z; public int Lane; public bool Orb; }
        public const int Coin = 2; /* paliers de la salle et leur prix, payé une seule fois */ public static readonly int[] Marks = { 400, 1000, 2000 }, Prizes = { 60, 180, 500 };
        public readonly List<Thing> Things = new List<Thing>(); readonly Rng rng; float next = 45; int free = 1;
        public int Lane { get; private set; } = 1; /// <summary>Place réelle, entre deux voies pendant l'écart.</summary>
        public float X { get; private set; } = 1; public float Time { get; private set; } public float Way { get; private set; } public int Orbs { get; private set; } public bool Over { get; private set; }
        public float Speed => Math.Min(46, 15 + Time * .62f); public int Score => (int)(Way * .5f) + Orbs * 20;
        public Rider(int seed) => rng = new Rng(seed);
        public void Steer(int side) { if (!Over) Lane = Math.Max(0, Math.Min(2, Lane + Math.Sign(side))); }
        /// <summary>Avance la partie. Rend vrai si un orbe vient d'être pris.</summary>
        public bool Tick(float dt)
        {
            if (Over) return false; bool took = false; dt = Math.Min(dt, .05f); Time += dt; float step = Speed * dt; Way += step; float to = Lane - X; X += Math.Sign(to) * Math.Min(Math.Abs(to), dt * 9);
            while (next < Way + 130) Row();
            for (int i = Things.Count - 1; i >= 0; i--)
            {
                var t = Things[i]; float z = t.Z - Way; if (z < -6) { Things.RemoveAt(i); continue; } if (z > .9f || z < -.9f - step || Math.Abs(t.Lane - X) > .55f) continue;
                if (t.Orb) { Orbs++; took = true; Things.RemoveAt(i); } else { Over = true; return took; }
            }
            return took;
        }
        void Row()
        {
            float pace = 15 + next * .012f; free = Math.Max(0, Math.Min(2, free + rng.Range(-1, 2))); bool two = rng.Chance(Math.Min(.75f, .25f + next * .0004f)); int spare = rng.Range(0, 2); for (int l = 0, k = 0; l < 3; l++) { if (l == free) { if (rng.Chance(.55f)) Things.Add(new Thing { Z = next, Lane = l, Orb = true }); continue; } if (two || k++ == spare) Things.Add(new Thing { Z = next, Lane = l }); }
            next += Math.Max(14, Math.Min(46, pace) * .62f);
        }
        /// <summary>Paliers franchis par ce score et pas encore payés (`paid` : nombre déjà payé).</summary>
        public static int Reward(int score, ref int paid) { int sum = 0; while (paid < Marks.Length && score >= Marks[paid]) sum += Prizes[paid++]; return sum; }
    }
}
