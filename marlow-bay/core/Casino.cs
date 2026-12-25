using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>
    /// Règles des jeux du casino, sans affichage. Uniquement avec la monnaie fictive de la partie : aucun achat, aucun gain réel.
    /// Une carte est un entier de 0 à 51 : rang = c % 13 (0 = deux, 12 = as), couleur = c / 13.
    /// </summary>
    public static class Card
    {
        static readonly string[] Ranks = { "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A" };
        public static int Rank(int c) => c % 13; public static int Suit(int c) => c / 13; public static string Name(int c) => Ranks[Rank(c)]; public static bool Red(int c) => Suit(c) is 1 or 2;
    }

    public sealed class Shoe
    {
        readonly Rng rng; readonly int decks; readonly List<int> left = new List<int>();
        public Shoe(Rng r, int n) { rng = r; decks = n; }
        public int Draw() { if (left.Count < 20) { left.Clear(); for (int d = 0; d < decks; d++) for (int i = 0; i < 52; i++) left.Add(i); } int k = rng.Range(0, left.Count), c = left[k]; left[k] = left[left.Count - 1]; left.RemoveAt(left.Count - 1); return c; }
        public void Fresh() => left.Clear();
    }

    public enum Hand { Betting, Playing, Done }

    /// <summary>Blackjack : le croupier tire jusqu'à 16 et s'arrête à 17 ; le blackjack paie trois pour deux.</summary>
    public sealed class Blackjack
    {
        public readonly List<int> Mine = new List<int>(), House = new List<int>(); public Hand State; public int Bet, Paid; public string Result = ""; readonly Shoe shoe;
        public Blackjack(Shoe s) { shoe = s; }
        public static int Points(List<int> h) { int t = 0, aces = 0; foreach (int c in h) { int r = Card.Rank(c); if (r == 12) { aces++; t += 11; } else t += Math.Min(10, r + 2); } while (t > 21 && aces-- > 0) t -= 10; return t; }
        public static bool Natural(List<int> h) => h.Count == 2 && Points(h) == 21;
        public void Deal(int bet) { Bet = bet; Paid = 0; Result = ""; Mine.Clear(); House.Clear(); Mine.Add(shoe.Draw()); House.Add(shoe.Draw()); Mine.Add(shoe.Draw()); House.Add(shoe.Draw()); State = Hand.Playing; if (Natural(Mine)) Finish(); }
        public void Hit() { if (State != Hand.Playing) return; Mine.Add(shoe.Draw()); if (Points(Mine) >= 21) Finish(); }
        public void Stand() { if (State == Hand.Playing) Finish(); }
        public bool CanDouble => State == Hand.Playing && Mine.Count == 2;
        /// <summary>Double la mise (déjà prélevée par l'appelant), une seule carte.</summary>
        public void Double() { if (!CanDouble) return; Bet *= 2; Mine.Add(shoe.Draw()); Finish(); }
        void Finish()
        {
            State = Hand.Done; int me = Points(Mine); if (me > 21) { Result = "Bust"; return; } if (Natural(Mine)) { if (Natural(House)) { Paid = Bet; Result = "Push"; } else { Paid = Bet + Bet * 3 / 2; Result = "Blackjack!"; } return; }
            while (Points(House) < 17) House.Add(shoe.Draw()); int it = Points(House); if (Natural(House)) { Result = "House blackjack"; return; } if (it > 21 || me > it) { Paid = Bet * 2; Result = it > 21 ? "House busts, you win" : "You win"; } else if (me == it) { Paid = Bet; Result = "Push"; } else Result = "House wins";
        }
    }

    /// <summary>Baccara (punto banco) : on parie sur le joueur, la banque ou l'égalité ; les tirages suivent le tableau officiel.</summary>
    public sealed class Baccarat
    {
        public enum On { Player, Banker, Tie }
        public readonly List<int> P = new List<int>(), B = new List<int>(); public int Paid; public string Result = ""; readonly Shoe shoe; public Baccarat(Shoe s) { shoe = s; }
        static int V(int c) { int r = Card.Rank(c); return r == 12 ? 1 : r >= 8 ? 0 : r + 2; } public static int Points(List<int> h) { int t = 0; foreach (int c in h) t += V(c); return t % 10; }
        public void Play(On on, int bet)
        {
            P.Clear(); B.Clear(); P.Add(shoe.Draw()); B.Add(shoe.Draw()); P.Add(shoe.Draw()); B.Add(shoe.Draw()); int p = Points(P), b = Points(B);
            if (p < 8 && b < 8) { if (p <= 5) { int c = shoe.Draw(), v = V(c); P.Add(c); if (b <= 2 || b == 3 && v != 8 || b == 4 && v is >= 2 and <= 7 || b == 5 && v is >= 4 and <= 7 || b == 6 && (v == 6 || v == 7)) B.Add(shoe.Draw()); } else if (b <= 5) B.Add(shoe.Draw()); }
            p = Points(P); b = Points(B); var win = p > b ? On.Player : b > p ? On.Banker : On.Tie; Result = win == On.Tie ? $"Tie, {p} all" : $"{win} wins {Math.Max(p, b)} to {Math.Min(p, b)}"; Paid = win == On.Tie && on != On.Tie ? bet : win != on ? 0 : on == On.Player ? bet * 2 : on == On.Banker ? bet + bet * 95 / 100 : bet * 9;
        }
    }

    /// <summary>Roulette à un seul zéro.</summary>
    public static class Roulette
    {
        public static readonly int[] Wheel = { 0, 32, 15, 19, 4, 21, 2, 25, 17, 34, 6, 27, 13, 36, 11, 30, 8, 23, 10, 5, 24, 16, 33, 1, 20, 14, 31, 9, 22, 18, 29, 7, 28, 12, 35, 3, 26 };
        static readonly HashSet<int> reds = new HashSet<int> { 1, 3, 5, 7, 9, 12, 14, 16, 18, 19, 21, 23, 25, 27, 30, 32, 34, 36 }; public static bool Red(int n) => reds.Contains(n);
        public enum Bet { Number, Red, Black, Even, Odd, Low, High, Dozen1, Dozen2, Dozen3 }
        /// <summary>Somme rendue, mise comprise ; 0 si le pari est perdu.</summary>
        public static int Pay(Bet b, int number, int stake, int n) => b switch
        {
            Bet.Number => n == number ? stake * 36 : 0, Bet.Red => Red(n) ? stake * 2 : 0, Bet.Black => n > 0 && !Red(n) ? stake * 2 : 0, Bet.Even => n > 0 && n % 2 == 0 ? stake * 2 : 0, Bet.Odd => n % 2 == 1 ? stake * 2 : 0, Bet.Low => n is >= 1 and <= 18 ? stake * 2 : 0, Bet.High => n >= 19 ? stake * 2 : 0,
            Bet.Dozen1 => n is >= 1 and <= 12 ? stake * 3 : 0, Bet.Dozen2 => n is >= 13 and <= 24 ? stake * 3 : 0, _ => n >= 25 ? stake * 3 : 0
        };
    }

    /// <summary>Machine à sous à trois rouleaux.</summary>
    public static class Slots
    {
        public static readonly string[] Names = { "Cherry", "Lemon", "Bell", "Anchor", "Gull", "Seven" }; static readonly int[] weight = { 7, 6, 5, 4, 3, 2 }, three = { 6, 9, 16, 34, 80, 300 };
        public static int Reel(Rng r) { int t = 0; foreach (int w in weight) t += w; int k = r.Range(0, t); for (int i = 0; i < 6; i++) if ((k -= weight[i]) < 0) return i; return 0; }
        public static int Pay(int a, int b, int c, int stake) { if (a == b && b == c) return stake * three[a]; int cherries = (a == 0 ? 1 : 0) + (b == 0 ? 1 : 0) + (c == 0 ? 1 : 0); return cherries == 2 ? stake * 2 : 0; }
        /// <summary>Part rendue en moyenne, calculée exactement.</summary>
        public static double Return() { double t = 0, s = 0; foreach (int w in weight) s += w; for (int a = 0; a < 6; a++) for (int b = 0; b < 6; b++) for (int c = 0; c < 6; c++) t += weight[a] * weight[b] * weight[c] / (s * s * s) * Pay(a, b, c, 1); return t; }
    }

    /// <summary>Poker contre la maison (Texas hold'em) : mise d'entrée, trois cartes communes, puis suivre pour le double ou se coucher.</summary>
    public sealed class Holdem
    {
        public readonly List<int> Mine = new List<int>(), House = new List<int>(), Board = new List<int>(); public Hand State; public int Ante, Paid; public string Result = ""; readonly Shoe shoe; public Holdem(Shoe s) { shoe = s; }
        public void Deal(int ante) { shoe.Fresh(); Ante = ante; Paid = 0; Result = ""; Mine.Clear(); House.Clear(); Board.Clear(); for (int i = 0; i < 2; i++) { Mine.Add(shoe.Draw()); House.Add(shoe.Draw()); } for (int i = 0; i < 3; i++) Board.Add(shoe.Draw()); State = Hand.Playing; }
        public void Fold() { if (State != Hand.Playing) return; State = Hand.Done; Result = "You fold"; }
        /// <summary>Suit : deux fois la mise d'entrée, déjà prélevée par l'appelant.</summary>
        public void Call()
        {
            if (State != Hand.Playing) return; State = Hand.Done; Board.Add(shoe.Draw()); Board.Add(shoe.Draw()); long me = Best(Mine, Board), it = Best(House, Board); int bonus = Class(me) switch { 8 => 20, 7 => 10, 6 => 3, 5 => 2, _ => 1 };
            if (it < Qualify) { Paid = Ante + Ante * bonus + Ante * 2; Result = "House does not qualify. " + Name(me); } else if (me > it) { Paid = Ante + Ante * bonus + Ante * 4; Result = "You win with " + Name(me); } else if (me == it) { Paid = Ante * 3; Result = "Split pot"; } else Result = "House wins with " + Name(it);
        }
        static readonly long Qualify = Score(1, new[] { 2, 0, 0, 0, 0 }); // une paire de quatre
        static long Score(int cls, int[] k) { long s = cls; foreach (int v in k) s = s * 16 + v; return s; } public static int Class(long s) => (int)(s >> 20);
        public static string Name(long s) => new[] { "high card", "a pair", "two pair", "three of a kind", "a straight", "a flush", "a full house", "four of a kind", "a straight flush" }[Class(s)];
        public static long Best(List<int> a, List<int> b)
        {
            var all = new List<int>(a); all.AddRange(b); long best = -1; int n = all.Count; var h = new int[5]; for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++) for (int k = j + 1; k < n; k++) for (int l = k + 1; l < n; l++) for (int m = l + 1; m < n; m++) { h[0] = all[i]; h[1] = all[j]; h[2] = all[k]; h[3] = all[l]; h[4] = all[m]; best = Math.Max(best, Five(h)); } return best;
        }
        public static long Five(int[] h)
        {
            var count = new int[13]; bool flush = true; foreach (int c in h) { count[Card.Rank(c)]++; flush &= Card.Suit(c) == Card.Suit(h[0]); } var by = new List<int>(); for (int n = 4; n > 0; n--) for (int r = 12; r >= 0; r--) if (count[r] == n) by.Add(r); int straight = -1; if (by.Count == 5) { if (by[0] - by[4] == 4) straight = by[0]; else if (by[0] == 12 && by[1] == 3) straight = 3; }
            var k = new int[5]; for (int i = 0; i < by.Count; i++) k[i] = by[i]; if (straight >= 0) k = new[] { straight, 0, 0, 0, 0 }; int top = count[by[0]], next = by.Count > 1 ? count[by[1]] : 0; int cls = straight >= 0 && flush ? 8 : top == 4 ? 7 : top == 3 && next == 2 ? 6 : flush ? 5 : straight >= 0 ? 4 : top == 3 ? 3 : top == 2 && next == 2 ? 2 : top == 2 ? 1 : 0; return Score(cls, k);
        }
    }

    /// <summary>Roue offerte une fois par jour de jeu.</summary>
    public static class DailyWheel
    {
        public static readonly (string name, int money)[] Slices = { ("$250", 250), ("$1,000", 1000), ("$100", 100), ("$2,500", 2500), ("$500", 500), ("Free meal", 0), ("$150", 150), ("$5,000", 5000), ("$300", 300), ("$750", 750) };
        public static bool Ready(SaveData s) => s.WheelDay < s.Day;
        public static int Spin(SaveData s, Rng r) { s.WheelDay = s.Day; int k = r.Range(0, Slices.Length); return k == 7 && r.Chance(.5f) ? 0 : k; }
    }

    public static class Limits
    {
        /// <summary>Total misé qui ouvre le salon privé ; plafonds des tables.</summary>
        public const int VipAt = 5000, TableMax = 1000, VipMax = 10000;
        public static bool Vip(SaveData s) => s.Staked >= VipAt;
        public static readonly int[] Chips = { 10, 50, 100, 500, 1000, 5000, 10000 };
    }
}
