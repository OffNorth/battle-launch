using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Carrière à Fort Petrel : grades, exercices et sorties. Garnison et adversaires sont imaginaires.</summary>
    public static class Service
    {
        public enum Kind { Drill, Supply, Patrol }
        public static readonly (string Name, int At, string Perk)[] Ranks =
        {
            ("Recruit", 0, "The guards let you in."), ("Private", 30, "Supply runs. Army fatigues are yours."), ("Corporal", 90, "Helicopter patrols."),
            ("Sergeant", 190, "The fort's ground vehicles are at your disposal. Combat gear is yours."), ("Lieutenant", 340, "The fort's helicopters are at your disposal."), ("Captain", 540, "The fort's jets are at your disposal."),
        };
        public static int Rank(SaveData s) { if (!s.Enlisted) return -1; int r = 0; for (int i = 0; i < Ranks.Length; i++) if (s.Service >= Ranks[i].At) r = i; return r; }
        /// <summary>Grade exigé pour une sortie, solde et points de service.</summary>
        public static readonly (Kind Id, string Name, string Brief, int Rank, int Pay, int Points)[] Jobs =
        {
            (Kind.Drill, "Range drill", "Three firing lines, fifteen targets, one rifle lent by the range. The clock starts at the first line.", 0, 220, 15),
            (Kind.Supply, "Supply run", "Take a loaded truck into town. Raiders have been stopping them on the way.", 1, 1500, 30),
            (Kind.Patrol, "Air patrol", "Fly the patrol line in a Bulwark, burn the raiders' fuel dumps, bring it back in one piece.", 2, 2400, 40),
        };
        public static int Pay(Kind k, int rank) => (int)(Jobs[(int)k].Pay * (1 + .15f * Math.Max(0, rank)) / 10) * 10; public const float DrillPar = 55, DrillLimit = 120;
        /// <summary>Ajoute des points ; renvoie le nouveau grade, ou -1 s'il n'a pas changé. Le grade donne sa tenue.</summary>
        public static int Gain(SaveData s, int points) { int was = Rank(s); s.Service += points; int now = Rank(s); Kit(s); return now > was ? now : -1; }
        /// <summary>Rend l'arme prêtée.</summary>
        public static void Return(SaveData s) { if (string.IsNullOrEmpty(s.Loan)) return; s.Weapons.RemoveAll(w => w.Id == s.Loan); if (s.Weapon == s.Loan) s.Weapon = ""; s.Loan = ""; }
        static void Kit(SaveData s) { if (Rank(s) >= 1) Self.Gift(s, Trait.Wear, 13); if (Rank(s) >= 3) Self.Gift(s, Trait.Wear, 14); }
        /// <summary>Ce véhicule du fort est-il mis à disposition ? À terre dès sergent, hélicoptères dès lieutenant, avions dès capitaine.</summary>
        public static bool Cleared(SaveData s, VehicleSpec v) => v.Livery >= 0 && Rank(s) >= (v.Class == VehicleClass.Plane ? 5 : v.Class == VehicleClass.Helicopter ? 4 : 3);
        /// <summary>Guichet, devant l'entrée ; lignes de tir et rangées de cibles, sur l'aire bétonnée.</summary>
        public static readonly P2 Desk = new P2(568.5f, 1972), Pool = new P2(600, 1961), Pad = new P2(330, 1912); public static readonly P2[] Lines = { new P2(285, 1934), new P2(255, 1934), new P2(225, 1934) };
        public static List<P2> Targets(int line, int seed) { var r = new Rng(seed * 7 + line); var l = new List<P2>(); for (int i = 0; i < 5; i++) l.Add(new P2(Lines[line].X - 11 + i * 5.5f + r.Range(-1.6f, 1.6f), r.Range(1909f, 1924f))); return l; }
        /// <summary>Tour de patrouille : quatre balises, puis un campement à l'écart de tout, sur un terrain à peu près plat.</summary>
        public static P2 Camp(City c, int seed)
        {
            var r = new Rng(seed + 41); P2 best = new P2(-420, 1700); float low = 1e9f; for (int i = 0; i < 160; i++)
            {
                var p = Pad + new P2(r.Range(-1500f, 1300f), r.Range(-1500f, 200f)); float d = P2.Distance(p, Pad); if (d < 650 || d > 1700 || !City.OnLand(p)) continue; Map.Nearest(p, out _, out float off); if (Math.Abs(off) < 45) continue; bool near = false; foreach (var l in c.Lots) if (P2.Distance(l.Center, p) < 85) { near = true; break; } if (near) continue; foreach (var f in Map.Fields) if (f.Edge(p) < 80) near = true; if (near || Map.Verona.Has(p, 60)) continue;
                float lo = 1e9f, hi = -1e9f; for (int k = 0; k < 9; k++) { float h = Map.Terrain(p + new P2((k % 3 - 1) * 16, (k / 3 - 1) * 16)); lo = Math.Min(lo, h); hi = Math.Max(hi, h); } if (lo < 1.5f) continue; if (hi - lo < low) { low = hi - lo; best = p; } if (low < 1.2f) break;
            }
            return best;
        }
    }
}
