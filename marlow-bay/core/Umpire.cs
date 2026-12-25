using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Étiquette publique d'un joueur ou d'une équipe, tirée d'un numéro secret : aucune donnée personnelle.</summary>
    public static class Tags
    {
        public static uint Of(uint a, uint b) { ulong h = ((ulong)a << 32 | b) ^ 0x9E3779B97F4A7C15UL; for (int i = 0; i < 3; i++) { h ^= h >> 31; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 29; } return (uint)(h & 0x3FFFFFFF); }
        public static string Text(uint t) { var c = new char[6]; for (int i = 5; i >= 0; i--, t >>= 5) c[i] = Codes.Signs[(int)(t & 31)]; return new string(c); }
        static readonly string[] Of1 = { "Harbor", "Midnight", "Canyon", "Neon", "Summit", "Velvet", "Tidal", "Copper", "Rogue", "Paper", "Lantern", "Iron", "Coral", "Phantom", "Sunset", "Static" }, Of2 = { "Foxes", "Racers", "Society", "Drifters", "Club", "Union", "Wolves", "Garage", "Syndicate", "Runners", "Herons", "Works", "Knights", "Engine", "Collective", "Tigers" };
        /// <summary>Nom d'équipe tiré de son numéro ; 0 : sans équipe.</summary>
        public static string Crew(uint id) => id == 0 ? "" : Of1[id & 15] + " " + Of2[id >> 4 & 15];
    }

    /// <summary>Meilleurs résultats des parties jugées ici. Seul l'arbitre y écrit.</summary>
    public sealed class Boards
    {
        public struct Row { public uint Tag, Crew; public int Nick; public float Value; } public const int Keep = 50, Shown = 10;
        public static readonly (string Name, Gig[] From, bool Low)[] All = { ("Minami best lap", new[] { Gig.TimeAttack }, true), ("Drag time", new[] { Gig.Drag }, true), ("Speedway best lap", new[] { Gig.Circuit, Gig.TeamRace, Gig.Endurance }, true), ("Drift points", new[] { Gig.DriftJam, Gig.DriftTeam }, false), ("Tandem points", new[] { Gig.DriftBattle }, false), ("Season points", null, false), ("Crews of the season", null, false) };
        public readonly List<Row>[] Rows = new List<Row>[All.Length]; public int Season; public bool Dirty; public Boards() { for (int i = 0; i < Rows.Length; i++) Rows[i] = new List<Row>(); }
        /// <summary>Une saison dure quatre semaines.</summary>
        public static int SeasonOf(int day) => day / 28; void Turn(int day) { int s = SeasonOf(day); if (s == Season) return; Season = s; Rows[5].Clear(); Rows[6].Clear(); Dirty = true; }
        void Put(int k, Row r, bool add) { var l = Rows[k]; bool low = All[k].Low; int i = l.FindIndex(x => k == 6 ? x.Crew == r.Crew : x.Tag == r.Tag); if (i >= 0) { if (add) r.Value += l[i].Value; else if (low ? l[i].Value <= r.Value : l[i].Value >= r.Value) return; l.RemoveAt(i); } int at = l.FindIndex(x => low ? r.Value < x.Value : r.Value > x.Value); l.Insert(at < 0 ? l.Count : at, r); if (l.Count > (add ? 2000 : Keep)) l.RemoveAt(l.Count - 1); Dirty = true; }
        public void Note(Gig g, Member m, uint tag, uint crew, in Prize p, int day)
        {
            Turn(day); var r = new Row { Tag = tag, Crew = crew, Nick = m.Nick }; for (int k = 0; k < 5; k++) if (Array.IndexOf(All[k].From, g) >= 0) { r.Value = k < 3 ? k == 1 ? m.Done : m.Best : m.Points; if (r.Value > 0) Put(k, r, false); } if (p.Cup <= 0) return; r.Value = p.Cup; Put(5, r, true); if (crew != 0) Put(6, r, true);
        }
        public byte[] Page(int k, uint me) { k = Math.Max(0, Math.Min(Rows.Length - 1, k)); var l = Rows[k]; int n = Math.Min(Shown, l.Count), mine = l.FindIndex(x => x.Tag == me); var w = new Packer().U8(Wire.Boards).U8(k).U16(mine + 1).U8(n); for (int i = 0; i < n; i++) w.U32(l[i].Tag).U32(l[i].Crew).U16(l[i].Nick).F32(l[i].Value); return w.Done(); }
        /// <summary>Tout le classement en octets, pour le garder d'un démarrage à l'autre.</summary>
        public byte[] Save() { var w = new Packer().U8(1).U16(Season); foreach (var l in Rows) { w.U16(l.Count); foreach (var r in l) w.U32(r.Tag).U32(r.Crew).U16(r.Nick).F32(r.Value); } Dirty = false; return w.Done(); }
        public bool Load(byte[] d) { var u = new Unpacker(d); if (u.U8() != 1) return false; int s = u.U16(); var all = new List<Row>[Rows.Length]; for (int k = 0; k < all.Length; k++) { all[k] = new List<Row>(); int n = u.U16(); if (n > 3000) return false; for (int i = 0; i < n && !u.Bad; i++) all[k].Add(new Row { Tag = u.U32(), Crew = u.U32(), Nick = u.U16(), Value = u.F32() }); } if (u.Bad) return false; Season = s; for (int k = 0; k < all.Length; k++) { Rows[k].Clear(); Rows[k].AddRange(all[k]); } return true; }
    }

    /// <summary>Demandes d'un joueur au salon.</summary>
    public static class Ask { public const byte Setup = 1, Ready = 2, Role = 3, Team = 4, Start = 5, Abort = 6, Share = 7, Knack = 8, Score = 9, Path = 10, Meet = 11; }

    /// <summary>Ce que chacun a choisi dans le salon.</summary>
    public sealed class Seat { public int Id, Nick, Role, Team, Share = 100, Rating; public uint Tag, Crew; public bool Ready, Away; public double Since; }

    /// <summary>
    /// Le salon et sa partie. Il vit dans le relais : sur le serveur, ou dans le téléphone qui héberge en Wi-Fi. L'hôte propose un contrat, chacun
    /// choisit son rôle et se dit prêt ; ensuite l'arbitre juge seul, distribue les récompenses une seule fois et garde sa place à qui revient.
    /// </summary>
    public sealed class Umpire
    {
        public const float Beat = .25f, Hold = 90; readonly Lounge room; readonly City city; readonly Boards boards; readonly Func<uint> dice; readonly Func<int> day; public readonly List<Seat> Seats = new List<Seat>(); public int Gig, Level = 1, Way, Seed, Limit, Meet; public P2[] Path; public Match Match { get; private set; } double beat; readonly List<(uint tag, Prize p)> owed = new List<(uint, Prize)>(); bool paid; double over;
        public Umpire(Lounge room, City city, Boards boards, Func<uint> dice, Func<int> day) { this.room = room; this.city = city; this.boards = boards; this.dice = dice; this.day = day; Seed = (int)(dice() & 0xFFFF); }
        public bool Playing => Match != null && !Match.Over; public int Waiting { get { int n = 0; foreach (var s in Seats) if (s.Away) n++; return n; } }

        // ---- Entrées et sorties --------------------------------------------------------------------
        public void Join(Link l, double now)
        {
            var s = Seats.Find(x => x.Tag == l.Tag && x.Away); if (s != null) { var m = Match?.Find(s.Id); if (m != null) { m.Id = l.Id; m.Gone = false; m.Heard = now; m.Warp = now; m.Seen = false; } s.Id = l.Id; s.Away = false; s.Nick = l.Nick; s.Crew = l.Crew; } else { int role = 0; while (role < 4 && Seats.Exists(x => x.Role == role)) role++; Seats.Add(new Seat { Id = l.Id, Nick = l.Nick, Tag = l.Tag, Crew = l.Crew, Role = Seats.Count > 4 ? 3 : role, Team = Seats.Count % 2 }); }
            Tell(); if (Match != null) l.Send(State()); for (int i = owed.Count - 1; i >= 0; i--) if (owed[i].tag == l.Tag) l.Send(Award(owed[i].p));
        }
        public void Leave(Link l, double now) { var s = Seats.Find(x => x.Id == l.Id); if (s == null) return; s.Ready = false; var m = Match?.Find(l.Id); if (Playing && m != null) { m.Gone = true; m.Left = now; s.Away = true; s.Since = now; } else Seats.Remove(s); Tell(); }

        // ---- Demandes ------------------------------------------------------------------------------
        public void Hear(Link l, ReadOnlySpan<byte> d, double now)
        {
            var s = Seats.Find(x => x.Id == l.Id); if (s == null) return; var u = new Unpacker(d); int op = u.U8(); bool host = room.Host == l.Id; switch (op)
            {
                case Ask.Setup: { int g = u.U8(), level = u.U8(), way = u.U8(), limit = u.U8(); if (u.Bad || !host || Playing || g >= Contract.All.Length || level > 3 || way > 2 || limit > 5) return; Gig = g; Level = level; Way = way; Limit = limit; Seed = (int)(dice() & 0xFFFF); foreach (var x in Seats) x.Ready = false; break; }
                case Ask.Ready: { bool on = u.U8() != 0; int rating = u.U16(); if (u.Bad) return; s.Ready = on; s.Rating = Math.Min(1200, rating); break; }
                case Ask.Role: { int r = u.U8(); if (u.Bad || r > 4 || Playing) return; s.Role = r; break; }
                case Ask.Team: if (Playing) return; s.Team ^= 1; break;
                case Ask.Share: { int id = u.U8(), v = u.U8(); var x = Seats.Find(q => q.Id == id); if (u.Bad || !host || x == null || Playing) return; x.Share = Math.Min(200, v); break; }
                case Ask.Path: { int n = u.U8(); if (!host || Playing || n < 2 || n > 24) return; var p = new P2[n]; for (int i = 0; i < n; i++) p[i] = new P2(u.Part(Snap.Edge), u.Part(Snap.Edge)); if (u.Bad) return; for (int i = 1; i < n; i++) if (P2.Distance(p[i - 1], p[i]) < 25) return; Path = p; Gig = (int)Core.Gig.Custom; break; }
                case Ask.Meet: { int lot = u.U16(); if (u.Bad || !host || lot > city.Lots.Count) return; Meet = lot; break; }
                case Ask.Start: if (!host || Playing) return; { string no = Refusal(); if (no != "") { l.Send(Note(no)); return; } } Begin(now); return;
                case Ask.Abort: if (!host || !Playing) return; Match.Abort("The host stopped the job."); return;
                case Ask.Knack: Match?.Knack(l.Id, u.U8()); return; case Ask.Score: { float v = u.F32(); if (!u.Bad) Match?.Score(l.Id, v); return; } default: return;
            } Tell();
        }
        /// <summary>Ce qui empêche de commencer ; vide si tout est bon.</summary>
        public string Refusal()
        {
            var info = Contract.All[Gig]; int n = Seats.Count - Waiting; if (n < info.Min) return $"This one needs {info.Min} players."; foreach (var s in Seats) if (!s.Away && !s.Ready && s.Id != room.Host) return Core.Nick.Of(s.Nick) + " is not ready."; if (!info.Crew && Limit > 0) foreach (var s in Seats) if (!s.Away && s.Rating > Limits[Limit]) return Core.Nick.Of(s.Nick) + "'s car is above the class limit."; if (info.Id is Core.Gig.TeamRace or Core.Gig.DriftTeam) { int a = 0; foreach (var s in Seats) if (!s.Away) a += s.Team; if (a == 0 || a == n) return "Both teams need someone."; } return "";
        }
        /// <summary>Note la plus haute admise dans chaque catégorie : toutes, puis D, C, B, A, S.</summary>
        public static readonly int[] Limits = { 9999, 439, 559, 679, 799, 9999 }; public static readonly string[] LimitNames = { "Any car", "Class D", "Class C or less", "Class B or less", "Class A or less", "Class S or less" };
        void Begin(double now) { Seats.RemoveAll(s => s.Away); owed.Clear(); paid = false; var l = new List<Member>(); foreach (var s in Seats) l.Add(new Member { Id = s.Id, Nick = s.Nick, Role = s.Role, Team = s.Team, Share = s.Share, Rating = s.Rating, Heard = now }); Match = new Match(Contract.Make(city, (Gig)Gig, Seed, Level, Way, Path), l, dice(), dice()); foreach (var s in Seats) s.Ready = false; Tell(); All(State()); beat = now; }

        // ---- À chaque instant ----------------------------------------------------------------------
        public void Move(int id, ReadOnlySpan<byte> state, double now) { if (Playing && Snap.Read(state, Catalog.Vehicles.Length, 255, 255, out var s)) Match.Move(id, s, now); }
        public void Tick(double now)
        {
            if (Match == null) return; if (Match.Over && paid) { if (now - over > 12) { Match = null; Seats.RemoveAll(s => s.Away); owed.Clear(); Seed = (int)(dice() & 0xFFFF); Tell(); } return; } foreach (var s in Seats) if (s.Away && now - s.Since > Hold) { s.Away = false; s.Id = -1; } if (Seats.RemoveAll(s => s.Id < 0) > 0) Tell(); int turn = Match.Turn; var was = Match.State; Match.Tick(now); if (Match.Over && !paid) { paid = true; over = now; Pay(); All(State()); return; } if (Match.Turn != turn || Match.State != was || now - beat >= Beat) { beat = now; All(State()); }
        }
        /// <summary>Chaque récompense est calculée ici, une fois ; celle d'un absent l'attend le temps du salon.</summary>
        void Pay() { int d = day(); foreach (var m in Match.People) { var s = Seats.Find(x => x.Id == m.Id); if (s == null || m.Gone && !s.Away) continue; var p = Match.For(m, d); boards?.Note(Match.Job.Gig, m, s.Tag, s.Crew, p, d); owed.Add((s.Tag, p)); room.People.Find(l => l.Id == m.Id)?.Send(Award(p)); } }
        static byte[] Award(in Prize p) => new Packer().U8(Wire.Award).Bytes(p.Pack()).Done(); static byte[] Note(string t) { var w = new Packer().U8(Wire.Note); foreach (char c in t) w.U8(c); return w.Done(); }
        byte[] State() => new Packer().U8(Wire.Match).Bytes(Match.Pack()).Done(); void All(byte[] d) { foreach (var p in room.People) p.Send(d); }
        void Tell() => All(Sheet());
        public byte[] Sheet()
        {
            var w = new Packer().U8(Wire.Sheet).U8(room.Public ? 1 : 0).U8(Gig).U8(Level).U8(Way).U16(Seed).U8(Limit).U16(Meet).U8(Playing ? 1 : 0).U8(Seats.Count); foreach (var s in Seats) w.U8(s.Id).U16(s.Nick).U32(s.Tag).U32(s.Crew).U8(s.Role).U8((s.Team & 1) | (s.Ready ? 2 : 0) | (s.Away ? 4 : 0)).U8(s.Share).U16(s.Rating); var p = Gig == (int)Core.Gig.Custom ? Path : null; w.U8(p?.Length ?? 0); if (p != null) foreach (var q in p) w.Part(q.X, Snap.Edge).Part(q.Z, Snap.Edge); return w.Done();
        }
    }

    /// <summary>Feuille du salon, telle que la reçoit chaque téléphone.</summary>
    public sealed class Sheet
    {
        public bool Public, Playing; public int Gig, Level, Way, Seed, Limit, Meet; public readonly List<Seat> Seats = new List<Seat>(); public P2[] Path;
        public static bool Read(ref Unpacker u, out Sheet s) { s = new Sheet { Public = u.U8() != 0, Gig = u.U8(), Level = u.U8(), Way = u.U8(), Seed = u.U16(), Limit = u.U8(), Meet = u.U16(), Playing = u.U8() != 0 }; int n = u.U8(); if (u.Bad || n > 16 || s.Gig >= Contract.All.Length || s.Level > 3 || s.Way > 2 || s.Limit > 5) return false; for (int i = 0; i < n; i++) { var x = new Seat { Id = u.U8(), Nick = u.U16(), Tag = u.U32(), Crew = u.U32(), Role = Math.Min(4, u.U8()) }; int f = u.U8(); x.Team = f & 1; x.Ready = (f & 2) != 0; x.Away = (f & 4) != 0; x.Share = u.U8(); x.Rating = u.U16(); s.Seats.Add(x); } int k = u.U8(); if (u.Bad || k > 24) return false; if (k > 0) { s.Path = new P2[k]; for (int i = 0; i < k; i++) s.Path[i] = new P2(u.Part(Snap.Edge), u.Part(Snap.Edge)); } return !u.Bad; }
    }
}
