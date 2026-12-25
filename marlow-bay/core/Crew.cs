using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Quelqu'un que l'on engage pour un coup : son rôle, son habileté (1 à 3) et la part qu'il demande.</summary>
    public sealed class Hire { public string Name, Note; public Role Role; public int Skill, Cut, Look; }

    /// <summary>Préparation d'un braquage hors ligne : lieu, approche, équipe et travaux déjà faits. Rangée dans la sauvegarde.</summary>
    public static class Heist
    {
        public static readonly Hire[] Crew =
        {
            new Hire { Name = "Ives", Role = Role.Driver, Skill = 3, Cut = 34, Look = 412, Note = "Has never been caught" }, new Hire { Name = "Tamsin", Role = Role.Driver, Skill = 1, Cut = 16, Look = 77, Note = "Eager, new to this" },
            new Hire { Name = "Okoro", Role = Role.Tech, Skill = 3, Cut = 38, Look = 903, Note = "Opens anything" }, new Hire { Name = "Pell", Role = Role.Tech, Skill = 2, Cut = 24, Look = 1288, Note = "Slow and steady" },
            new Hire { Name = "Marisol", Role = Role.Support, Skill = 3, Cut = 30, Look = 655, Note = "Sees everything" }, new Hire { Name = "Dunn", Role = Role.Support, Skill = 1, Cut = 14, Look = 230, Note = "Works cheap" },
            new Hire { Name = "Quill", Role = Role.Escape, Skill = 2, Cut = 22, Look = 1501, Note = "Knows every back road" },
        };
        public enum Prep { Scout = 1, Gear = 2, Car = 4 }
        /// <summary>Un plan : genre, approche, difficulté, travaux faits, équipe (un bit par personne), graine.</summary>
        public const int Size = 6; public static List<int> Fresh(Gig g, int seed) => new List<int> { (int)g, 0, 1, 0, 1 << 1 | 1 << 3 | 1 << 5, seed & 0xFFFF };
        public static List<int> Clean(List<int> p) { if (p == null || p.Count != Size || p[0] != (int)Gig.Bank && p[0] != (int)Gig.Casino) return null; p[1] = City.Clamp(p[1], 0, 2); p[2] = City.Clamp(p[2], 0, 3); p[3] &= 7; p[4] &= (1 << Crew.Length) - 1; p[5] = Math.Abs(p[5]) & 0xFFFF; return p; }
        public static List<Hire> Hired(List<int> p) { var l = new List<Hire>(); for (int i = 0; i < Crew.Length; i++) if ((p[4] >> i & 1) != 0) l.Add(Crew[i]); return l; }
        /// <summary>Change la personne engagée pour un rôle : la suivante, puis personne.</summary>
        public static void Swap(List<int> p, Role r) { int from = -1; var of = new List<int>(); for (int i = 0; i < Crew.Length; i++) if (Crew[i].Role == r) { if ((p[4] >> i & 1) != 0) from = of.Count; of.Add(i); p[4] &= ~(1 << i); } if (from + 1 < of.Count) p[4] |= 1 << of[from + 1]; }
        /// <summary>Lieux que l'on vient de voler : numéro du lieu, jour où ils sont remis.</summary>
        public const int BankRest = 5, TillRest = 2; public static bool Rests(SaveData s, int lot) { for (int i = 0; i + 1 < s.Robbed.Count; i += 2) if (s.Robbed[i] == lot && s.Day < s.Robbed[i + 1]) return true; return false; }
        public static void Rest(SaveData s, int lot, int days) { for (int i = s.Robbed.Count - 2; i >= 0; i -= 2) if (s.Robbed[i] == lot || s.Day >= s.Robbed[i + 1]) s.Robbed.RemoveRange(i, 2); s.Robbed.Add(lot); s.Robbed.Add(s.Day + days); }
        public static void Sanitize(SaveData s) { s.Plan = Clean(s.Plan); s.Robbed ??= new List<int>(); if (s.Robbed.Count % 2 != 0) s.Robbed.Clear(); s.HeistsDone = Math.Max(0, s.HeistsDone); }
    }
}
