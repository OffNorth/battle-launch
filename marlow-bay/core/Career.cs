using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Progression en ligne : elle vit dans la sauvegarde en ligne et ne touche jamais celle de l'histoire.</summary>
    public sealed class Career
    {
        /// <summary>Numéro secret de ce téléphone pour le serveur ; `Crew` : équipe rejointe.</summary>
        public uint KeyA, KeyB, Crew; public int Xp, Rep, Cups, Season, SeasonCups, Titles, Day, Week, Played, Wins, HeistsWon, BestDrift;
        /// <summary>Avancement des défis du jour (3) et de la semaine (3) ; -1 : récompense déjà touchée.</summary>
        public List<int> Daily = new List<int>(), Weekly = new List<int>(); /// <summary>Parties déjà payées, amis (étiquette puis surnom), objets gagnés.</summary>
        public List<string> Runs = new List<string>(); public List<uint> Friends = new List<uint>(); public List<int> Won = new List<int>();
        public void Sanitize() { Xp = Pos(Xp); Rep = Pos(Rep); Cups = Pos(Cups); SeasonCups = Pos(SeasonCups); Titles = Pos(Titles); Played = Pos(Played); Wins = Pos(Wins); HeistsWon = Pos(HeistsWon); BestDrift = Pos(BestDrift); Daily = Three(Daily); Weekly = Three(Weekly); Runs ??= new List<string>(); while (Runs.Count > 64) Runs.RemoveAt(0); Friends ??= new List<uint>(); if (Friends.Count % 2 != 0) Friends.Clear(); while (Friends.Count > 48) Friends.RemoveRange(0, 2); Won ??= new List<int>(); Won.RemoveAll(i => i < 0 || i >= Ranks.Prizes.Length); }
        static int Pos(int v) => Math.Max(0, Math.Min(2000000000, v)); static List<int> Three(List<int> l) { l ??= new List<int>(); while (l.Count < 3) l.Add(0); return l; }
        public uint Tag => Tags.Of(KeyA, KeyB); public int Level => Ranks.LevelOf(Xp);
    }

    /// <summary>Niveaux, ce qu'ils ouvrent, défis et saisons.</summary>
    public static class Ranks
    {
        public const int Top = 50; /// <summary>Expérience totale pour atteindre un niveau : 250 de plus à chaque marche.</summary>
        public static int At(int level) => 125 * (level - 1) * level + 250 * (level - 1); public static int LevelOf(int xp) { int l = 1; while (l < Top && xp >= At(l + 1)) l++; return l; }
        public static readonly string[] Titles = { "Newcomer", "Regular", "Local", "Name on the street", "Fixer", "Big name", "Boss of the Bay" }; public static string Fame(int rep) { int[] at = { 0, 30, 90, 200, 400, 800, 1500 }; int i = at.Length - 1; while (rep < at[i]) i--; return Titles[i]; }
        /// <summary>Niveau demandé en ligne pour un véhicule, une pièce ou un vêtement : l'argent seul ne suffit pas.</summary>
        public static int ForCar(VehicleSpec s) => s.Price <= 0 ? 1 : s.Price < 20000 ? 1 : s.Price < 45000 ? 3 : s.Price < 90000 ? 6 : s.Price < 200000 ? 10 : 15;
        public static int ForPart(int step) => step <= 1 ? 1 : step == 2 ? 4 : step == 3 ? 8 : 12;
        /// <summary>Récompenses de niveau : argent, allure exclusive, réduction au garage.</summary>
        public static readonly (int Level, string Name, int Cash)[] Prizes = { (2, "Welcome bonus", 2000), (4, "Street parts unlocked", 3000), (6, "Garage discount 5%", 5000), (8, "Race parts unlocked", 8000), (10, "Garage discount 10%", 12000), (12, "Full catalog of parts", 15000), (15, "Every car in town", 25000), (20, "Garage discount 20%", 50000), (30, "Legend bonus", 120000), (50, "Boss of the Bay", 500000) };
        public static float Discount(int level) => level >= 20 ? .2f : level >= 10 ? .1f : level >= 6 ? .05f : 0;

        public struct Goal { public string Text; public int Need, Cash, Xp; public Func<Prize, int> Count; }
        static bool Any(Prize p, params Gig[] g) => p.Won && Array.IndexOf(g, (Gig)p.Gig) >= 0; static bool Races(Prize p) => Contract.All[p.Gig].Group == "Races";
        static readonly Goal[] Day3 =
        {
            new Goal { Text = "Finish 2 online jobs", Need = 2, Cash = 2500, Xp = 200, Count = p => p.Won ? 1 : 0 }, new Goal { Text = "Win a race", Need = 1, Cash = 2500, Xp = 250, Count = p => Races(p) && p.Rank == 1 && p.Won ? 1 : 0 }, new Goal { Text = "Score 8,000 drift points", Need = 8000, Cash = 2500, Xp = 250, Count = p => Contract.All[p.Gig].Group == "Drift" ? p.Points : 0 },
            new Goal { Text = "Meet 3 personal goals", Need = 3, Cash = 3000, Xp = 250, Count = p => (p.Extras & 1) + (p.Extras >> 1 & 1) }, new Goal { Text = "Finish a crew job on Hard", Need = 1, Cash = 4000, Xp = 350, Count = p => p.Won && p.Crew && p.Level >= 2 ? 1 : 0 }, new Goal { Text = "Take part in 3 races", Need = 3, Cash = 2500, Xp = 200, Count = p => Races(p) ? 1 : 0 }, new Goal { Text = "Pull off a heist", Need = 1, Cash = 4000, Xp = 350, Count = p => Any(p, Gig.Bank, Gig.Casino, Gig.Boost) ? 1 : 0 },
        };
        static readonly Goal[] Week3 =
        {
            new Goal { Text = "Finish 12 online jobs", Need = 12, Cash = 20000, Xp = 1500, Count = p => p.Won ? 1 : 0 }, new Goal { Text = "Win 5 races", Need = 5, Cash = 22000, Xp = 1600, Count = p => Races(p) && p.Rank == 1 && p.Won ? 1 : 0 }, new Goal { Text = "Pull off 3 heists", Need = 3, Cash = 25000, Xp = 1800, Count = p => Any(p, Gig.Bank, Gig.Casino, Gig.Boost) ? 1 : 0 }, new Goal { Text = "Score 60,000 drift points", Need = 60000, Cash = 20000, Xp = 1500, Count = p => Contract.All[p.Gig].Group == "Drift" ? p.Points : 0 }, new Goal { Text = "Earn 60 season points", Need = 60, Cash = 24000, Xp = 1700, Count = p => p.Cup },
        };
        /// <summary>Trois défis tirés du numéro du jour : les mêmes pour tout le monde.</summary>
        public static Goal[] Dailies(int day) => Pick(Day3, day * 7 + 3); public static Goal[] Weeklies(int day) => Pick(Week3, day / 7 * 11 + 5); static Goal[] Pick(Goal[] of, int seed) { var r = new Rng(seed); var l = new List<Goal>(of); var o = new Goal[3]; for (int i = 0; i < 3; i++) { int k = r.Range(0, l.Count); o[i] = l[k]; l.RemoveAt(k); } return o; }
        /// <summary>Contrat à l'honneur cette semaine : moitié d'expérience en plus.</summary>
        public static Gig Featured(int day) => (Gig)new Rng(day / 7 * 17 + 1).Range(0, (int)Gig.Custom);

        /// <summary>Jour et semaine nouveaux : les défis repartent ; saison finie : les points de saison donnent un titre.</summary>
        public static string Turn(SaveData s, int day)
        {
            var c = s.Career; string news = ""; int season = Boards.SeasonOf(day); if (c.Season != season) { if (c.SeasonCups >= 100) { c.Titles++; int cash = Math.Min(60000, c.SeasonCups * 100); s.Money += cash; news = $"Season over with {c.SeasonCups} points: ${cash:N0}."; } c.Season = season; c.SeasonCups = 0; } if (c.Day != day) { c.Day = day; c.Daily = new List<int> { 0, 0, 0 }; } if (c.Week != day / 7) { c.Week = day / 7; c.Weekly = new List<int> { 0, 0, 0 }; } return news;
        }
        /// <summary>Encaisse une récompense de l'arbitre. Rend ce qui a été gagné ; liste vide si cette partie a déjà été payée.</summary>
        public static List<string> Take(SaveData s, in Prize p)
        {
            var c = s.Career; var said = new List<string>(); if (c.Runs.Contains(p.Id)) return said; c.Runs.Add(p.Id); while (c.Runs.Count > 64) c.Runs.RemoveAt(0); var turned = Turn(s, p.Day); if (turned != "") said.Add(turned); int before = c.Level; c.Played++; if (p.Won) { c.Wins += p.Rank == 1 || p.Crew ? 1 : 0; if (Any(p, Gig.Bank, Gig.Casino, Gig.Boost)) c.HeistsWon++; } if (Contract.All[p.Gig].Group == "Drift") c.BestDrift = Math.Max(c.BestDrift, p.Points);
            s.Money += p.Money; c.Xp += p.Xp; c.Rep += p.Rep; c.Cups += p.Cup; c.SeasonCups += p.Cup; if (p.Money > 0) said.Add($"Money  ${p.Money:N0}"); said.Add($"Experience  {p.Xp:N0}"); if (p.Rep > 0) said.Add($"Reputation  {p.Rep}"); if (p.Cup > 0) said.Add($"Season points  {p.Cup}");
            Goals(s, Dailies(p.Day), c.Daily, p, "Daily", said); Goals(s, Weeklies(p.Day), c.Weekly, p, "Weekly", said); for (int i = 0; i < Prizes.Length; i++) if (c.Level >= Prizes[i].Level && !c.Won.Contains(i)) { c.Won.Add(i); s.Money += Prizes[i].Cash; said.Add($"{Prizes[i].Name}  ${Prizes[i].Cash:N0}"); } if (c.Level > before) said.Insert(0, $"Level {c.Level} reached  up"); return said;
        }
        static void Goals(SaveData s, Goal[] g, List<int> done, in Prize p, string kind, List<string> said) { for (int i = 0; i < 3; i++) { if (done[i] < 0) continue; done[i] += g[i].Count(p); if (done[i] < g[i].Need) continue; done[i] = -1; s.Money += g[i].Cash; s.Career.Xp += g[i].Xp; said.Add($"{kind}: {g[i].Text}  ${g[i].Cash:N0}"); } }
        public static bool Friend(Career c, uint tag) { for (int i = 0; i < c.Friends.Count; i += 2) if (c.Friends[i] == tag) return true; return false; }
        public static void Befriend(Career c, uint tag, int nick, bool on) { for (int i = c.Friends.Count - 2; i >= 0; i -= 2) if (c.Friends[i] == tag) c.Friends.RemoveRange(i, 2); if (!on) return; c.Friends.Add(tag); c.Friends.Add((uint)nick); if (c.Friends.Count > 48) c.Friends.RemoveRange(0, 2); }
    }
}
