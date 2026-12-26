using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    public enum Run { Count, Go, Won, Lost }

    /// <summary>Un participant vu par l'arbitre. Seules ses positions reçues comptent, jamais ce qu'il affirme avoir accompli.</summary>
    public sealed class Member
    {
        public int Id, Nick, Role, Team, Share = 100, Car = -1, RideOf, Passed, Downs, Rating; public string Tag = ""; public bool Hunted, Working, Indoors, Ready, Bot, Gone, Down, Seen; public P2 Pos, Was; public float Y, Speed, Health = 100, CarHealth = 100, Points, Cup, Worked, Allow, Skill, Best, LapAt, Done = -1, Low = 100, Fast, Sum; public double Heard, Warp = -9, Left;
        public bool Active => !Gone && Seen; public int Rank = 1;
    }

    /// <summary>Récompense d'une partie, calculée par l'arbitre. `Id` est unique : elle ne se touche qu'une fois.</summary>
    public struct Prize
    {
        public uint A, B; public int Day, Gig, Level, Rank, Money, Xp, Rep, Cup, Points, Time, Extras; public bool Won, Crew; public string Id => A.ToString("x8") + B.ToString("x8");
        public byte[] Pack() => new Packer().U32(A).U32(B).U16(Day).U8(Gig).U8(Level).U8(Rank).U32((uint)Money).U16(Xp).U16(Rep).U16(Cup).U32((uint)Points).U32((uint)Time).U8(Extras).U8((Won ? 1 : 0) | (Crew ? 2 : 0)).Done();
        public static bool Read(ref Unpacker u, out Prize p) { p = new Prize { A = u.U32(), B = u.U32(), Day = u.U16(), Gig = u.U8(), Level = u.U8(), Rank = u.U8(), Money = (int)u.U32(), Xp = u.U16(), Rep = u.U16(), Cup = u.U16(), Points = (int)u.U32(), Time = (int)u.U32(), Extras = u.U8() }; int f = u.U8(); p.Won = (f & 1) != 0; p.Crew = (f & 2) != 0; return !u.Bad && p.Gig < Contract.All.Length && p.Level < 4 && p.Money >= 0 && p.Money <= 400000; }
    }

    /// <summary>
    /// L'arbitre d'un contrat : lui seul fait avancer les étapes, d'après les positions reçues. Il tourne sur le serveur, dans le téléphone qui
    /// héberge en Wi-Fi, et dans le jeu hors ligne (l'équipe est alors faite de personnages).
    /// </summary>
    public sealed class Match
    {
        public readonly Contract Job; public readonly List<Member> People; public Run State { get; private set; } = Run.Count; public int Stage { get; private set; } public float Left { get; private set; } = Lead; public float Clock { get; private set; } public float[] Got { get; private set; } = new float[0]; public string Why { get; private set; } = ""; public int Falls { get; private set; } public float Loot { get; private set; } = 1; public int Turn { get; private set; }
        /// <summary>Points de l'étape en cours, à remettre à zéro pour chaque manche.</summary>
        public const float Lead = 4, Grace = 60; double last = -1; float first = -1, total, legal; public Stage Now => Job.Stages[Math.Min(Stage, Job.Stages.Count - 1)]; public bool Over => State >= Run.Won; readonly uint a, b;
        /// <summary>Objectifs personnels, deux par partie.</summary>
        public static readonly string[] Extras = { "Never go down", "Bring your car back above 70%", "Do your share of the work", "Finish in the top half", "Finish with time to spare", "Reach 160 km/h" }; public int Wish(int slot) { var set = Job.Info.Crew ? new[] { 0, 1, 2, 4 } : new[] { 1, 3, 5 }; int i = (Job.Seed & 0xFFFF) % set.Length; return set[(i + slot) % set.Length]; }
        public Match(Contract job, List<Member> people, uint a = 0, uint b = 0) { Job = job; People = people; this.a = a; this.b = b; foreach (var m in people) { m.Passed = m.Downs = 0; m.Points = m.Cup = m.Worked = m.Best = m.LapAt = m.Fast = m.Skill = m.Sum = 0; m.Done = -1; m.Low = 100; m.Rank = 1; m.Down = false; } Got = new float[Now.Goals.Count]; }
        public Member Find(int id) => People.Find(m => m.Id == id);
        IEnumerable<Member> Alive { get { foreach (var m in People) if (m.Active) yield return m; } } int Count { get { int n = 0; foreach (var _ in Alive) n++; return n; } }

        /// <summary>Nouvel état d'un joueur. Un déplacement impossible (téléportation) suspend ses objectifs un instant.</summary>
        public void Move(int id, in Snap s, double now)
        {
            var m = Find(id); if (m == null) return; var p = new P2(s.X, s.Z * -1); float dt = (float)Math.Max(.02, now - m.Heard); if (m.Seen && P2.Distance(p, m.Pos) > 20 + 130 * dt) m.Warp = now; else if (m.Seen && State == Run.Go && Stage < Job.Stages.Count) Pass(m, m.Pos, p, now); m.Was = m.Pos; m.Pos = p; m.Y = s.Y; m.Speed = Math.Abs(s.Speed); m.Health = s.Health; m.CarHealth = s.CarHealth; m.Car = s.Car - 1; m.RideOf = s.RideOf; m.Hunted = s.Has(Mark3.Hunted); m.Working = s.Has(Mark3.Working); m.Indoors = s.Has(Mark3.Indoors); m.Heard = now; m.Seen = true;
            bool down = s.Health <= 0; if (down && !m.Down && State == Run.Go) { m.Downs++; Falls++; } m.Down = down; if (State != Run.Go) return; if (m.Car >= 0) { m.Low = Math.Min(m.Low, m.CarHealth); if (now - m.Warp > 2) m.Fast = Math.Max(m.Fast, Math.Min(140, m.Speed)); }
            // Points de glisse : jamais plus que ce que la vitesse permet, et seulement sur la piste.
            var d = Now.Goals[0]; if (d.Kind == Do.Drift && m.Car >= 0 && P2.Distance(p, d.At) < d.Radius) m.Allow = Math.Min(60000, m.Allow + dt * (m.Speed > 4 ? 300 + 85 * m.Speed : 0));
        }
        /// <summary>Total de glisse annoncé pour la manche.</summary>
        public void Score(int id, float claim) { var m = Find(id); if (m == null || State != Run.Go || Now.Goals[0].Kind != Do.Drift || !float.IsFinite(claim)) return; float more = Math.Max(0, Math.Min(claim - m.Points, m.Allow)); m.Points += more; m.Allow -= more; }
        /// <summary>Épreuve d'adresse réussie : le travail en cours va un peu plus vite.</summary>
        public void Knack(int id, int quality) { var m = Find(id); if (m != null) m.Skill = Math.Max(0, Math.Min(3, quality)); }

        void Pass(Member m, P2 from, P2 to, double now)
        {
            var g = Now.Goals[0]; if (g.Kind != Do.Race || m.Done >= 0 || m.Car < 0 || now - m.Warp < 1 || Catalog.Vehicles[Math.Min(m.Car, Catalog.Vehicles.Length - 1)].Flies) return; int n = g.Gates.Length, all = Gates(g); var at = g.Gates[Gate(g, m.Passed)]; var d = to - from; float l = d.Length, k = l < .01f ? 0 : Math.Max(0, Math.Min(1, ((at.X - from.X) * d.X + (at.Z - from.Z) * d.Z) / (l * l))); if (P2.Distance(from + d * k, at) > g.Radius) return;
            m.Passed++; if (g.Laps > 1 && m.Passed % n == 0) { float lap = Clock - m.LapAt; m.LapAt = Clock; if (m.Best <= 0 || lap < m.Best) m.Best = lap; } if (m.Passed >= all) { m.Done = Clock; if (g.Laps == 1) m.Best = Clock; if (first < 0) first = Clock; }
        }
        /// <summary>Portes à passer en tout : la première est la ligne, déjà derrière soi au départ.</summary>
        public static int Gates(Goal g) => g.Laps > 1 ? g.Gates.Length * g.Laps : g.Gates.Length - 1; public static int Gate(Goal g, int passed) => (passed + 1) % g.Gates.Length;

        public bool Suits(Goal g, Member m) { if (g.Role < 0 || m.Role == g.Role) return true; foreach (var o in Alive) if (o.Role == g.Role) return false; return true; }
        Member Pilot(Member m) => m.RideOf > 0 ? Find(m.RideOf) ?? m : m;
        bool Near(Goal g, Member m, double now) => now - m.Warp > .8 && m.Health > 0 && P2.Distance(m.Pos, g.At) < g.Radius + .6f && (g.Inside ? m.Indoors && Math.Abs(m.Y - g.Y) < 2.5f : !m.Indoors);

        public void Tick(double now)
        {
            float dt = last < 0 ? 0 : (float)Math.Max(0, Math.Min(1, now - last)); last = now; if (Over) return; Order(); if (State == Run.Count) { if ((Left -= dt) > 0) return; State = Run.Go; Begin(); return; }
            Clock += dt; total += dt; var s = Now; int people = Count; if (people == 0) { Lose("Nobody is left."); return; } if (Job.Info.Crew && Falls > Job.Lives) { Lose("Too many of you were taken down."); return; }
            foreach (var m in Alive) if (now - m.Heard > 8) m.Seen = false; bool all = true; for (int i = 0; i < s.Goals.Count; i++)
            {
                var g = s.Goals[i]; float add = 0; switch (g.Kind)
                {
                    case Do.Reach: { int n = 0; foreach (var m in Alive) if (Near(g, m, now)) n++; Got[i] = g.Each ? n / (float)people : Math.Min(1, n); break; }
                    case Do.Work: if (Got[i] >= g.Need) break; foreach (var m in Alive) if (Suits(g, m) && Near(g, m, now) && m.Working && m.Speed < 1.5f) { add = Math.Max(add, 1 + .25f * m.Skill); m.Worked += dt; } Got[i] = Math.Min(g.Need, Got[i] + add * dt); break;
                    case Do.Take: foreach (var m in Alive) if (Near(g, m, now) && m.Working && m.Speed < 1.5f) { add += 1; m.Worked += dt; } Got[i] = Math.Min(g.Need, Got[i] + add * dt); Loot = Got[i] / g.Need; if (Got[i] >= g.Need * .25f && Got[i] < g.Need) { bool stay = false; foreach (var m in Alive) stay |= m.Indoors; if (!stay) Got[i] = g.Need; } break;
                    case Do.Bring: if (Got[i] >= 1) break; { int n = 0; bool role = false; foreach (var m in Alive) { var p = Pilot(m); if (p.Car < 0 || p.Car >= Catalog.Vehicles.Length || !Near(g, m, now) || p.Speed > 5) continue; var v = Catalog.Vehicles[p.Car]; if (g.Class is { } c && v.Class != c || g.Car != null && v.Id != g.Car || v.Flies || v.Class == VehicleClass.Boat) continue; n++; role |= Suits(g, p); } Got[i] = g.Each ? n >= people ? 1 : n / (float)people * .99f : role ? 1 : 0; break; }
                    case Do.Evade: { bool free = true; foreach (var m in Alive) free &= !m.Hunted && !m.Indoors && (g.Radius <= 0 || P2.Distance(m.Pos, g.At) > g.Radius); Got[i] = free ? Math.Min(g.Need, Got[i] + dt) : Math.Max(0, Got[i] - dt * 2); break; }
                    case Do.Race: { int home = 0; foreach (var m in Alive) if (m.Done >= 0) home++; Got[i] = home == people || first >= 0 && Clock - first > Grace ? 1 : 0; if (first >= 0) Left = Math.Min(Left, Math.Max(.1f, Grace - (Clock - first))); break; }
                    case Do.Drift: Got[i] = 0; break;
                }
                if (g.Cargo && Clock > 6 && g.Car != null) foreach (var m in Alive) if (m.Car >= 0 && Catalog.Vehicles[m.Car].Id == g.Car && m.CarHealth < 12 && Suits(g, m)) { Lose(g.Class == VehicleClass.Truck ? "The truck was wrecked." : "One of the cars was wrecked."); return; } if (g.Kind != Do.Race && g.Kind != Do.Drift || g.Kind == Do.Race) all &= Got[i] >= (g.Kind is Do.Reach or Do.Bring or Do.Race ? .999f : g.Need); else all = false;
            }
            if (s.Time > 0 && (Left -= dt) <= 0) { if (s.Lasts || first >= 0) all = true; else if (s.Goals[0].Kind == Do.Take && Got[0] >= s.Goals[0].Need * .25f) all = true; else { Lose("Out of time."); return; } } if (!all) return; legal += s.Time > 0 ? Math.Max(0, Left / s.Time) : 0; if (s.Versus) Points(); if (Stage + 1 < Job.Stages.Count && !(Job.Stages[Stage + 1].Decider && !Level())) { Stage++; Turn++; if (Now.Grid) { State = Run.Count; Left = Lead; } else Begin(); } else Finish();
        }
        void Begin() { var s = Now; Got = new float[s.Goals.Count]; Left = s.Time; Clock = 0; first = -1; foreach (var m in People) { m.Skill = 0; if (s.Versus) { m.Passed = 0; m.Done = -1; m.LapAt = m.Best = m.Points = m.Allow = 0; } if (s.Grid && Turn > 0) m.Warp = last; } }
        /// <summary>Égalité en tête, aux points des manches.</summary>
        bool Level() { float a = -1; int n = 0; foreach (var m in Alive) if (m.Cup > a) { a = m.Cup; n = 1; } else if (m.Cup == a) n++; return n > 1; }
        void Lose(string why) { Why = why; State = Run.Lost; Turn++; } void Finish() { Order(); State = Run.Won; Turn++; } public void Abort(string why) { if (!Over) Lose(why); }
        static readonly int[] Cup = { 10, 7, 5, 4, 3, 2, 1, 1 }; int rounds; void Points() { Order(); rounds++; var g = Now.Goals[0]; foreach (var m in People) { m.Sum += g.Kind == Do.Drift ? m.Points * -.01f : m.Done >= 0 ? m.Done : Clock + 30; if (!m.Gone) m.Cup += Job.Stages.Count > 1 ? Cup[Math.Min(7, m.Rank - 1)] : 0; } }

        // ---- Classement ------------------------------------------------------------------------
        public float TeamScore(int team) { float t = 0; foreach (var m in People) if (m.Team == team) t += Now.Goals[0].Kind == Do.Drift ? m.Points : Cup[Math.Min(7, m.Rank - 1)]; return t; }
        void Order() { if (!Now.Versus) return; var g = Now.Goals[0]; var l = new List<Member>(People); l.Sort((x, y) => Better(g, x, y)); for (int i = 0; i < l.Count; i++) l[i].Rank = i + 1; }
        int Better(Goal g, Member x, Member y)
        {
            if (x.Gone != y.Gone) return x.Gone ? 1 : -1; int tie = x.Id.CompareTo(y.Id); if (g.Kind == Do.Drift) return x.Points != y.Points ? y.Points.CompareTo(x.Points) : tie; if (Now.ByLap) { float a = x.Best > 0 ? x.Best : 1e6f - x.Passed, b = y.Best > 0 ? y.Best : 1e6f - y.Passed; return a != b ? a.CompareTo(b) : tie; }
            bool p = x.Done >= 0, q = y.Done >= 0; if (p != q) return p ? -1 : 1; if (p) return x.Done != y.Done ? x.Done.CompareTo(y.Done) : tie; if (x.Passed != y.Passed) return y.Passed.CompareTo(x.Passed); var at = g.Gates[Gate(g, x.Passed)]; float u = P2.Distance(x.Pos, at), v = P2.Distance(y.Pos, at); return u != v ? u.CompareTo(v) : tie;
        }

        // ---- Récompenses ------------------------------------------------------------------------
        public bool Met(Member m, int wish) => wish switch { 0 => m.Downs == 0, 1 => m.Car >= 0 && m.Low > 70, 2 => m.Worked >= 6, 3 => m.Rank <= Math.Max(1, (People.Count + 1) / 2), 4 => legal / Math.Max(1, Job.Stages.Count) > .2f, _ => m.Fast > 44.4f };
        public Prize For(Member m, int day)
        {
            var p = new Prize { A = a, B = b ^ (uint)(m.Id * 2654435761u), Day = day, Gig = (int)Job.Gig, Level = Job.Level, Won = State == Run.Won, Crew = Job.Info.Crew, Time = (int)((Now.ByLap || Now.Goals[0].Kind == Do.Race ? m.Best > 0 && Now.ByLap ? m.Best : Math.Max(0, m.Done) : total) * 1000), Points = (int)m.Points }; int rank = m.Rank; if (rounds > 1) { rank = 1; foreach (var o in People) if (o.Cup > m.Cup || o.Cup == m.Cup && (o.Sum < m.Sum || o.Sum == m.Sum && o.Id < m.Id)) rank++; /* à égalité de points, le plus rapide au total */ } p.Rank = rank; if (!p.Won || m.Gone && !m.Seen) { p.Won = false; p.Xp = Math.Min(60, (int)(total / 12)); return p; }
            int n = Math.Max(1, People.Count); float money; if (Job.Info.Crew) { float shares = 0; foreach (var o in People) shares += Math.Max(0, o.Share); money = Job.Pay * (.6f + .2f * n) * (Job.Gig is Gig.Bank or Gig.Casino ? .25f + .75f * Loot : 1) * (shares > 0 ? Math.Max(0, m.Share) / shares : 1f / n); }
            else { bool drift = Now.Goals[0].Kind == Do.Drift; if (drift ? m.Points < 200 && rounds < 2 : m.Done < 0 && m.Best <= 0 && rounds < 2) { p.Xp = 30; return p; } float[] by = { 1, .62f, .42f, .3f, .24f, .18f, .14f, .1f }; float k = by[Math.Min(7, rank - 1)]; if (Job.Teams) { bool win = TeamScore(m.Team) >= TeamScore(1 - m.Team); k = win ? .8f : .35f; if (!win) p.Won = false; } money = Job.Pay * k * (n > 1 ? 1 + .12f * (n - 2) : .4f); p.Cup = n > 1 ? Cup[Math.Min(7, rank - 1)] * 3 : 0; }
            float share = 0; for (int i = 0; i < 2; i++) if (Met(m, Wish(i))) { p.Extras |= 1 << i; share += .1f; } p.Money = (int)(money * (1 + share) / 10) * 10; p.Xp = (int)Math.Min(4000, (Ranks.Featured(day) == Job.Gig ? 1.5f : 1) * (120 + Math.Min(900, total) * .5f) * Contract.Worth[Job.Level] * (Job.Info.Crew ? 1.3f : rank == 1 ? 1.2f : .8f) * (1 + share)); p.Rep = (Job.Info.Crew ? 6 : Math.Max(1, 7 - rank)) + Job.Level * 2; if (Job.Info.Crew) p.Cup = 5 + 5 * Job.Level; return p;
        }

        // ---- Réseau --------------------------------------------------------------------------------
        /// <summary>État public de la partie, pour tous.</summary>
        public byte[] Pack()
        {
            var w = new Packer().U8((int)State).U8(Turn).U8(Stage).F32(Left).F32(Clock).U8(Falls).U8((int)(Loot * 100)).U8(Got.Length); foreach (float v in Got) w.F32(v); w.U8(People.Count); foreach (var m in People) w.U8(m.Id).U8(m.Role).U8(m.Team | (m.Gone ? 128 : 0)).U8(m.Rank).U16(m.Passed).F32(m.Done).F32(m.Best).F32(m.Points).U8((int)m.Cup); var why = Why.Length > 60 ? Why.Substring(0, 60) : Why; w.U8(why.Length); foreach (char c in why) w.U8(c); return w.Done();
        }
        public bool Read(ref Unpacker u)
        {
            int st = u.U8(), turn = u.U8(), stage = u.U8(); float left = u.F32(), clock = u.F32(); int falls = u.U8(), loot = u.U8(), n = u.U8(); if (u.Bad || st > 3 || stage >= Job.Stages.Count || n > 12) return false; var got = new float[n]; for (int i = 0; i < n; i++) got[i] = u.F32(); int k = u.U8(); if (u.Bad || k > 16) return false; var seen = new List<int>();
            for (int i = 0; i < k; i++) { int id = u.U8(); var m = Find(id); if (m == null) People.Add(m = new Member { Id = id }); seen.Add(id); m.Role = u.U8(); int t = u.U8(); m.Team = t & 1; m.Gone = t >= 128; m.Rank = u.U8(); m.Passed = u.U16(); m.Done = u.F32(); m.Best = u.F32(); m.Points = u.F32(); m.Cup = u.U8(); m.Seen = true; }
            int l = u.U8(); var c = new char[Math.Min(l, 60)]; for (int i = 0; i < c.Length; i++) c[i] = (char)u.U8(); if (u.Bad) return false; People.RemoveAll(m => !seen.Contains(m.Id)); State = (Run)st; Turn = turn; Stage = stage; Left = left; Clock = clock; Falls = falls; Loot = loot / 100f; Got = got.Length == Now.Goals.Count ? got : new float[Now.Goals.Count]; Why = new string(c); return true;
        }
        /// <summary>Entre deux messages, le temps continue de s'écouler à l'écran.</summary>
        public void Drift(float dt) { if (State == Run.Count || State == Run.Go && Now.Time > 0) Left = Math.Max(0, Left - dt); if (State == Run.Go) Clock += dt; }
    }
}
