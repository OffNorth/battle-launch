using System;
using System.Collections.Generic;
using System.Linq;
using MarlowBay.Core;

/// <summary>Salons en ligne : de la proposition à la récompense, avec coupures et tricheurs.</summary>
static class RoomTests
{
    static void Is(bool ok, string why) { if (!ok) throw new Exception(why); }
    sealed class Phone : Link { public readonly List<byte[]> Box = new(); public bool Cut; public override void Send(byte[] d) => Box.Add(d); public override void Drop() => Cut = true; public byte[] Last(int k) => Box.FindLast(m => m[0] == k); public int Num(int k) => Box.Count(m => m[0] == k); public Sheet Sheet { get { var d = Last(Wire.Sheet); var u = new Unpacker(d); u.U8(); Is(Core.Read(ref u, out var s), "feuille illisible"); return s; } } }
    static class Core { public static bool Read(ref Unpacker u, out Sheet s) => MarlowBay.Core.Sheet.Read(ref u, out s); }
    static byte[] Op(int op, params int[] v) { var p = new Packer().U8(Wire.Game).U8(op); foreach (int x in v) p.U8(x); return p.Done(); }
    static byte[] Ready(int rating = 300) => new Packer().U8(Wire.Game).U8(Ask.Ready).U8(1).U16(rating).Done();
    static Relay Make(City c) { int n = 0; uint d = 5; return new Relay(() => "ROOM" + "ABCDEFGHJK"[n++ % 10], 20, c, () => d = d * 1664525 + 1013904223, () => 400); }
    static Phone In(Relay r, uint key, int mode = Wire.Private, string code = "", double t = 0, int gig = Wire.Any, uint crew = 0) { var l = new Phone(); r.Open(l, t); r.Receive(l, Wire.Greet(code, (int)key, false, key, key * 3, crew, mode, gig), t); return l; }
    static byte[] State(P2 p, float y, float v, int car, Mark3 m) => new Packer().U8(Wire.All).Bytes(new Snap { T = 1, X = p.X, Z = -p.Z, Y = y, Speed = v, Car = car, Marks = m, CarHealth = 100, Health = 100, Qw = 1 }.Pack()).Done();
    /// <summary>Conduit les téléphones jusqu'à la fin de la partie, par les seuls messages du réseau.</summary>
    static double Drive(Relay r, Umpire u, List<Phone> l, double t, Func<double, bool> each = null)
    {
        var at = new Dictionary<Phone, P2>(); for (int step = 0; step < 6000 && u.Match is { Over: false } m; step++)
        {
            t += .1; if (each != null && !each(t)) break; var s = m.Now; foreach (var p in l) { if (p.Cut || p.Id == 0) continue; var me = m.Find(p.Id); if (me == null) continue; if (!at.TryGetValue(p, out var pos)) pos = m.Job.Meet; Goal g = null; for (int i = 0; i < s.Goals.Count; i++) if (m.Got[i] < (s.Goals[i].Kind is Do.Reach or Do.Bring ? .999f : s.Goals[i].Need) && m.Suits(s.Goals[i], me)) { g = s.Goals[i]; break; } g ??= s.Goals[0]; var to = g.Kind == Do.Race ? g.Gates[Match.Gate(g, me.Passed)] : g.Kind == Do.Evade ? g.At + new P2(700, 0) : g.At; var d = to - pos; float far = d.Length; bool there = far < 1; pos = far < 3 ? to : pos + d * (3 / far); at[p] = pos; bool foot = g.Kind is Do.Work or Do.Take; r.Receive(p, State(pos, g.Inside ? g.Y : 5, there ? 0 : 30, foot ? 0 : 1, (g.Inside ? Mark3.Indoors : 0) | (foot && there ? Mark3.Working : 0)), t); }
            r.Tick(t);
        }
        return t;
    }
    public static void All(City city, Action<string, Action> test)
    {
        test("salon : proposer, choisir, être prêt, jouer, être payé une fois", () =>
        {
            var r = Make(city); var a = In(r, 11); var b = In(r, 12, Wire.ByCode, "ROOMA"); var u = a.Room.Umpire; Is(a.Sheet.Seats.Count == 2 && a.Sheet.Seats[1].Role == 1 && a.Sheet.Seats[0].Tag != a.Sheet.Seats[1].Tag, "feuille"); r.Receive(b, Op(Ask.Setup, 1, 1, 1, 0), 1); Is(u.Gig == 0, "un invité a changé le contrat"); r.Receive(a, Op(Ask.Setup, (int)Gig.Bank, 0, 0, 0), 1); r.Receive(a, Op(Ask.Start), 2); Is(u.Match == null && a.Num(Wire.Note) == 1, "commencé sans attendre"); r.Receive(b, Op(Ask.Role, 2), 2); r.Receive(b, Ready(), 2); r.Receive(b, Op(Ask.Start), 2); Is(u.Match == null, "un invité a lancé"); r.Receive(a, Op(Ask.Share, b.Id, 150), 2); r.Receive(b, Ready(), 2); r.Receive(a, Op(Ask.Start), 3); Is(u.Playing && b.Sheet.Playing, "pas lancé");
            double t = Drive(r, u, new() { a, b }, 3); Is(u.Match.State == Run.Won, u.Match.State + " " + u.Match.Why + " " + u.Match.Stage); Prize P(Phone p) { var q = new Unpacker(p.Last(Wire.Award)); q.U8(); Is(Prize.Read(ref q, out var x), "récompense illisible"); return x; } Is(a.Num(Wire.Award) == 1 && b.Num(Wire.Award) == 1, "payé plusieurs fois"); var pa = P(a); var pb = P(b); Is(pb.Money > pa.Money && pa.Id != pb.Id, $"{pa.Money} {pb.Money}"); for (int i = 0; i < 200; i++) r.Tick(t += .1); Is(u.Match == null && a.Num(Wire.Award) == 1, "le salon ne se libère pas");
            var s = new SaveData { Career = new Career() }; s.Sanitize(); int cash = s.Money; Is(Ranks.Take(s, pa).Count > 1 && s.Money >= cash + pa.Money, "rien reçu"); cash = s.Money; int xp = s.Career.Xp; Is(Ranks.Take(s, pa).Count == 0 && s.Money == cash && s.Career.Xp == xp, "payé deux fois");
        });
        test("salon : coupure, retour à sa place, récompense gardée", () =>
        {
            var r = Make(city); var a = In(r, 21); var b = In(r, 22, Wire.ByCode, "ROOMA"); var u = a.Room.Umpire; r.Receive(a, Op(Ask.Setup, (int)Gig.Circuit, 0, 0, 0), 1); r.Receive(b, Ready(), 1); r.Receive(a, Op(Ask.Start), 2); var l = new List<Phone> { a, b }; bool cut = false, back = false; int passed = 0; Drive(r, u, l, 2, t => { if (!cut && u.Match.Clock > 20) { cut = true; passed = u.Match.Find(b.Id).Passed; r.Close(b); Is(u.Match.People.Count == 2 && a.Sheet.Seats[1].Away, "place perdue"); } if (cut && !back && u.Match.Clock > 26) { back = true; b = In(r, 22, Wire.ByCode, "ROOMA", t); l[1] = b; var m = u.Match.Find(b.Id); Is(m != null && m.Passed == passed && !m.Gone && b.Num(Wire.Match) > 0, "le retour ne retrouve pas sa partie"); } return true; }); Is(back && u.Match.State == Run.Won && b.Num(Wire.Award) == 1, "course après retour : " + u.Match.State);
            Is(r.Boards.Rows[2].Count == 2 && r.Boards.Rows[5].Count == 2, "classements vides"); var page = new Unpacker(r.Boards.Page(2, b.Tag)); page.U8(); page.U8(); Is(page.U16() is 1 or 2 && page.U8() == 2, "page"); var o = new Boards(); Is(o.Load(r.Boards.Save()) && o.Rows[2][0].Value == r.Boards.Rows[2][0].Value && !o.Load(new byte[] { 1, 0, 0, 9, 9 }), "classement relu"); Is(o.Rows[2].Count == 2, "un fichier abîmé efface le classement");
        });
        test("salon : l'hôte arrête la partie, chacun le sait et repart", () =>
        {
            var r = Make(city); var a = In(r, 25); var b = In(r, 26, Wire.ByCode, "ROOMA"); r.Receive(a, Op(Ask.Setup, (int)Gig.Circuit, 0, 0, 0), 1); r.Receive(b, Ready(), 1); r.Receive(a, Op(Ask.Start), 2); r.Tick(2.1); r.Receive(b, Op(Ask.Abort), 3); Is(a.Room.Umpire.Match is { Over: false }, "un invité a tout arrêté"); r.Receive(a, Op(Ask.Abort), 4); int n = b.Num(Wire.Match); r.Tick(4.1); Is(b.Num(Wire.Match) == n + 1 && b.Num(Wire.Award) == 1 && a.Num(Wire.Award) == 1, "arrêt passé sous silence"); r.Tick(20); Is(a.Room.Umpire.Match == null && !a.Sheet.Playing, "salon bloqué");
        });
        test("salon : absent trop longtemps, même joueur deux fois, salon vide", () =>
        {
            var r = Make(city); var a = In(r, 31); var b = In(r, 32, Wire.ByCode, "ROOMA"); var u = a.Room.Umpire; r.Receive(b, Ready(), 1); r.Receive(a, Op(Ask.Start), 1); r.Tick(1); var twin = In(r, 32, Wire.ByCode, "ROOMA", 2); Is(b.Cut && u.Seats.Count == 2 && u.Match.Find(twin.Id) != null, "doublon"); r.Close(twin); r.Close(a); Is(r.Rooms == 1, "partie en cours effacée"); a = In(r, 31, Wire.ByCode, "ROOMA", 10); Is(a.Num(Wire.Welcome) == 1 && a.Room.Host == a.Id, "retour refusé"); r.Close(a); for (double t = 10; t < 220; t += 1) { r.Tick(t); r.Sweep(t); } Is(r.Rooms == 0, "salon fantôme");
        });
        test("salons publics : liste, arrivée rapide, filtres, amis, texte écrit", () =>
        {
            var r = Make(city); var a = In(r, 41, Wire.Open, "", 0, (int)Gig.Drag); var b = In(r, 42); var q = In(r, 43, Wire.Quick, "", 0, (int)Gig.Drag); Is(q.Room == a.Room, "arrivée rapide"); var z = In(r, 44, Wire.Quick, "", 0, (int)Gig.Bank); Is(z.Room != a.Room && z.Room.Public && z.Room.Umpire.Gig == (int)Gig.Bank, "salon créé faute de place"); Is(In(r, 45, Wire.Quick).Room == a.Room, "le plus rempli d'abord"); var w = new Phone(); r.Open(w, 0); r.Receive(w, new byte[] { Wire.Browse, Wire.Any, Wire.Any }, 0); var l = w.Last(Wire.Browse); Is(l[1] == 2, l[1] + " salons"); r.Receive(w, new byte[] { Wire.Browse, (byte)Gig.Bank, Wire.Any }, 0); Is(w.Last(Wire.Browse)[1] == 1, "filtre"); r.Receive(w, new Packer().U8(Wire.Seek).U8(3).U32(a.Tag).U32(b.Tag).U32(99).Done(), 0); var u = new Unpacker(w.Last(Wire.Seek)); u.U8(); Is(u.U8() == 2 && u.U32() == a.Tag, "amis"); u.U16(); Is(u.Code() == a.Room.Code && u.U32() == b.Tag, "code public"); u.U16(); Is(u.Code() == "", "code privé révélé"); r.Receive(w, new byte[] { Wire.Seek, 200 }, 0);
            var text = new Packer().U8(Wire.Chat).U8('H').U8('i').Done(); r.Receive(a, text, 1); Is(q.Num(Wire.Chat) == 0, "texte libre dans un salon public"); var c = In(r, 46, Wire.ByCode, b.Room.Code); r.Receive(b, text, 1); r.Receive(b, text, 1.1); Is(c.Num(Wire.Chat) == 1 && c.Last(Wire.Chat)[2] == 'H', "texte privé"); r.Receive(b, new byte[200], 3);
        });
        test("salon : itinéraire dessiné, catégorie de voitures, équipes", () =>
        {
            var r = Make(city); var a = In(r, 51); var b = In(r, 52, Wire.ByCode, "ROOMA"); var u = a.Room.Umpire; byte[] Path(params P2[] p) { var w = new Packer().U8(Wire.Game).U8(Ask.Path).U8(p.Length); foreach (var q in p) w.Part(q.X, Snap.Edge).Part(q.Z, Snap.Edge); return w.Done(); } r.Receive(a, Path(new P2(0, 0), new P2(3, 0)), 1); Is(u.Path == null, "portes collées"); r.Receive(a, Path(new P2(0, 0), new P2(300, 0), new P2(300, 200)), 1); Is(u.Gig == (int)Gig.Custom && Math.Abs(b.Sheet.Path[1].X - 300) < 1, "itinéraire"); r.Receive(b, Ready(), 1); r.Receive(a, Op(Ask.Start), 2); Is(u.Playing && u.Match.Job.Stages[0].Goals[0].Gates.Length == 3, "course dessinée"); r.Receive(a, Op(Ask.Abort), 3); r.Tick(3); r.Tick(20); r.Receive(a, Op(Ask.Setup, (int)Gig.Drag, 1, 0, 2), 21); r.Receive(b, Ready(700), 21); r.Receive(a, Op(Ask.Start), 22); Is(!u.Playing, "voiture trop puissante acceptée"); r.Receive(a, Op(Ask.Setup, (int)Gig.DriftTeam, 1, 0, 0), 24); r.Receive(b, Ready(), 24); r.Receive(a, Op(Ask.Start), 25); Is(!u.Playing, "quatre joueurs demandés");
        });
        test("salon : messages absurdes", () => { var r = Make(city); var a = In(r, 61); In(r, 62, Wire.ByCode, "ROOMA"); var g = new Random(3); double t = 0; for (int i = 0; i < 6000; i++) { t += .03; var d = new byte[g.Next(1, 60)]; g.NextBytes(d); d[0] = (byte)(g.Next(2) == 0 ? Wire.Game : g.Next(20, 25)); if (d.Length > 1) d[1] = (byte)g.Next(0, 13); r.Receive(a, d, t); r.Tick(t); } Is(a.Room != null || a.Cut, "perdu"); });
        test("progression : niveaux, défis, saison", () =>
        {
            for (int l = 1; l <= Ranks.Top; l++) Is(Ranks.LevelOf(Ranks.At(l)) == l && (l == 1 || Ranks.LevelOf(Ranks.At(l) - 1) == l - 1), "niveau " + l); var s = new SaveData { Career = new Career() }; s.Sanitize(); for (int i = 0; i < 40; i++) { var g = (Gig)(i % 20); var p = new Prize { A = 1, B = (uint)i, Day = 100, Gig = (int)g, Level = 2, Rank = 1, Money = 1000, Xp = 500, Rep = 5, Cup = 10, Points = 12000, Won = true, Crew = Contract.Of(g).Crew, Extras = 3 }; Ranks.Take(s, p); } var c = s.Career; Is(c.Level > 8 && c.Daily.All(x => x == -1) && c.Weekly.All(x => x == -1) && c.Won.Count > 2 && c.HeistsWon == 6, $"niveau {c.Level} {string.Join(" ", c.Daily)} {string.Join(" ", c.Weekly)} {c.HeistsWon}"); int cash = s.Money; Is(Ranks.Turn(s, 100 + 28) != "" && s.Money > cash && c.SeasonCups == 0 && c.Daily.All(x => x == 0), "saison"); Is(Ranks.Turn(s, 128) == "", "saison payée deux fois"); Ranks.Befriend(c, 5, 9, true); Is(Ranks.Friend(c, 5), "ami"); Ranks.Befriend(c, 5, 9, false); Is(!Ranks.Friend(c, 5), "ami retiré");
        });
    }
}
