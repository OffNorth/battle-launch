using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Le salon vu du téléphone : contrat proposé, partie jugée au loin, récompenses, messages, police des autres, spectateur.</summary>
    public sealed partial class Online
    {
        public Sheet Room { get; private set; } public Match Watched { get; private set; } int wasTurn = -1; public Contract Card { get; private set; } string cardKey = ""; public readonly List<string> Chat = new(); public int Unread; Finder finder; double styled = -99, cops; int style; SaveData Online2 => g.Profile;
        /// <summary>Ce que l'on demande au serveur en entrant : sorte de salon, genre et difficulté voulus.</summary>
        int mode = -1, wantGig = Wire.Any, wantLevel = Wire.Any; byte[] Hi() { var c = g.Profile.Career; return Wire.Greet(create ? "" : asked, Save.Nick, fireAsked, c.KeyA, c.KeyB, c.Crew, phase == Phase.Lost || !create ? Wire.ByCode : mode, wantGig, wantLevel); }
        public bool OpenTo(int kind, int gig, int level) { wantGig = gig; wantLevel = level; mode = kind; bool ok = Host(false, false); return ok; }
        public Seat MySeat => Room?.Seats.Find(s => s.Id == Me); public Seat SeatOf(int id) => Room?.Seats.Find(s => s.Id == id); public bool Playing => Room is { Playing: true };
        void Send(Packer p) { if (phase == Phase.In && pipe != null) pipe.Send(p.Done()); } static Packer Op(int op) => new Packer().U8(Wire.Game).U8(op);
        public void Propose(int gig, int level, int way, int limit) => Send(Op(Ask.Setup).U8(gig).U8(level).U8(way).U8(limit)); public void Ready(bool on) => Send(Op(Ask.Ready).U8(on ? 1 : 0).U16(MyRating)); public void Take(Role r) => Send(Op(Ask.Role).U8((int)r)); public void SwapTeam() => Send(Op(Ask.Team)); public void Begin() { Ready(true); Send(Op(Ask.Start)); } public void Abort() => Send(Op(Ask.Abort)); public void Share(int id, int pct) => Send(Op(Ask.Share).U8(id).U8(pct)); public void MeetAt(Lot l) => Send(Op(Ask.Meet).U16(l == null ? 0 : l.Id + 1));
        public void Draw(List<P2> p) { var w = Op(Ask.Path).U8(p.Count); foreach (var q in p) w.Part(q.X, Snap.Edge).Part(q.Z, Snap.Edge); Send(w); }
        int MyRating => g.Player.Car is { } v && v.CanSlide ? v.Rating : 0; public Lot Meeting => Room != null && Room.Meet > 0 ? g.City.Lots.Find(l => l.Id == Room.Meet - 1) : null;

        void Desk(int kind, ref Unpacker u)
        {
            switch (kind)
            {
                case Wire.Sheet: { if (!Sheet.Read(ref u, out var s)) break; int meet = Room?.Meet ?? 0; Room = s; string key = $"{s.Gig} {s.Seed} {s.Level} {s.Way} {(s.Path == null ? 0 : s.Path.Length + (int)s.Path[^1].X)}"; if (key != cardKey) { cardKey = key; Card = Contract.Make(g.City, (Gig)s.Gig, s.Seed, s.Level, s.Way, s.Path); } if (s.Meet != meet && Meeting is { } m) g.Hud.Toast("Meeting point: " + m.Name + "."); if (!s.Playing) { if (g.Duty is { Local: false } left) left.Clear(); Watched = null; } g.Hud.RoomChanged(); break; }
                case Wire.Match: Judge(ref u); break;
                case Wire.Award: { if (!Prize.Read(ref u, out var p)) break; var said = Ranks.Take(g.Profile, p); if (said.Count == 0) break; g.SaveNow(false); Sfx.Chime(); g.Hud.Results(p, said, Watched); break; }
                case Wire.Note: { var b = new StringBuilder(); while (u.Left > 0 && b.Length < 90) b.Append((char)u.U8()); g.Hud.Toast(b.ToString()); break; }
                case Wire.Chat: { var f = Find(u.U8()); if (f == null || f.Muted || u.Left is < 1 or > Wire.MaxText) break; string t = Clean(Encoding.UTF8.GetString(u.Rest)); if (t == "") break; Log(f.Title + ": " + t); f.Tell(t); if (!g.Hud.Chatting) Unread++; g.Hud.RoomChanged(); break; }
                case Wire.Boards: g.Hud.Board(ref u); break;
            }
        }
        static string Clean(string s) { var b = new StringBuilder(); foreach (char c in s.Trim()) if (!char.IsControl(c) && !char.IsSurrogate(c)) b.Append(c); return b.ToString(); } void Log(string s) { Chat.Add(s); if (Chat.Count > 40) Chat.RemoveAt(0); }
        /// <summary>Texte écrit, seulement entre amis : un salon public n'a que les phrases toutes prêtes.</summary>
        public void Write(string s) { s = Clean(s); if (s == "" || Room is not { Public: false }) return; while (Encoding.UTF8.GetByteCount(s) > Wire.MaxText) s = s[..^1]; Send(new Packer().U8(Wire.Chat).Bytes(Encoding.UTF8.GetBytes(s))); Log("You: " + s); }
        public void AskBoard(int k) => Send(new Packer().U8(Wire.Boards).U8(k));

        /// <summary>État de la partie, envoyé par l'arbitre.</summary>
        void Judge(ref Unpacker u)
        {
            if (Room == null || Card == null) return; if (Watched == null || Watched.Job != Card || Watched.Over) { var m = new Match(Card, new List<Member>()); if (!m.Read(ref u)) return; if (m.Over && Watched == null) return; Watched = m; } else if (!Watched.Read(ref u)) return;
            foreach (var m in Watched.People) if (SeatOf(m.Id) is { } s) { m.Nick = s.Nick; m.Share = s.Share; } if (Watched.Find(Me) == null || Watched.Over && g.Duty == null) return; if (g.Duty == null || g.Duty.M != Watched) { g.Duty?.Clear(); if (g.Runner.Active != null) g.CancelMission(); g.Race.Quit(null); g.Drift.Quit(null); Stare(null); g.Hud.Close(); g.Duty = new Duty(g, Watched, Me, false) { SendKnack = q => Send(Op(Ask.Knack).U8(q)), SendScore = v => Send(Op(Ask.Score).F32(v)) }; }
        }

        // ---- Allure et voiture : ce que les autres voient ------------------------------------------------
        void Dress()
        {
            var v = g.Player.Car; var parts = v?.Fitted; int h = 17; foreach (int x in Save.Me) h = h * 31 + x; if (parts != null) foreach (int x in parts) h = h * 31 + x; h = h * 31 + (v != null ? v.Id : 0) + g.Profile.Career.Level; if (h == style && now - styled < 25 || now - styled < 1) return; style = h; styled = now;
            var w = new Packer().U8(Talk.Style).U8(g.Profile.Career.Level).U8(Save.Me.Count); foreach (int x in Save.Me) w.U8(x); w.U16(v != null ? v.Id & 0xFFFF : 0).U8(parts?.Count ?? 0); if (parts != null) foreach (int x in parts) w.U8(x); w.U8(Pc.On ? 2 : OS.HasFeature("ios") ? 1 : 0); Tell(w.Done());
        }
        /// <summary>La police qui nous poursuit, montrée aux autres.</summary>
        void Pack3() { if (Friends.Count == 0 || now - cops < .16) return; int n = 0; foreach (var c in g.Police.Cars) if (IsInstanceValid(c.V) && !c.V.PlayerDriven && P2.Distance(c.V.Pos, g.Player.Pos) < 180) n++; n = g.Law.State is LawState.Pursuit or LawState.Searching ? Math.Min(3, n) : 0; if (n == 0 && packed == 0) return; cops = now; packed = n; var w = new Packer().U8(Talk.Cops).U32((uint)(now * 1000)).U8(n); foreach (var c in g.Police.Cars) { if (n <= 0) break; if (!IsInstanceValid(c.V) || c.V.PlayerDriven || P2.Distance(c.V.Pos, g.Player.Pos) >= 180) continue; n--; var o = c.V.GlobalPosition; var q = c.V.GlobalBasis.GetRotationQuaternion(); var l = c.V.LinearVelocity; w.U8(Array.IndexOf(Catalog.Vehicles, c.V.Stock)).U16(c.V.Id & 0xFFFF).F32(o.X).F32(o.Y).F32(o.Z).Part(q.X, 1).Part(q.Y, 1).Part(q.Z, 1).Part(q.W, 1).Part(l.X, 200).Part(l.Y, 200).Part(l.Z, 200); } Tell(w.Done()); }
        int packed;
        void Hear2(Friend f, int kind, ref Unpacker u)
        {
            if (kind == Talk.Style) { int level = u.U8(), n = u.U8(); if (n > 40) return; var me = new List<int>(); for (int i = 0; i < n; i++) me.Add(u.U8()); int car = u.U16(), k = u.U8(); if (k > 40) return; var parts = new List<int>(); for (int i = 0; i < k; i++) parts.Add(u.U8()); int kit = u.U8(); if (!u.Bad) { f.Wear(level, me, car, parts); f.Kit = kit; } return; }
            if (kind != Talk.Cops) return; uint t = u.U32(); int c = u.U8(); if (c > 4) return; var l = new List<Snap>(); for (int i = 0; i < c; i++) { var s = new Snap { T = t, Car = u.U8() + 1, CarId = u.U16(), X = u.F32(), Y = u.F32(), Z = u.F32(), Qx = u.Part(1), Qy = u.Part(1), Qz = u.Part(1), Qw = u.Part(1), Vx = u.Part(200), Vy = u.Part(200), Vz = u.Part(200), CarHealth = 100, Health = 100 }; float q = s.Qx * s.Qx + s.Qy * s.Qy + s.Qz * s.Qz + s.Qw * s.Qw; if (u.Bad || s.Car > Catalog.Vehicles.Length || Catalog.Vehicles[s.Car - 1].Class != VehicleClass.Police || q < .8f || q > 1.2f || Math.Abs(s.X) > Snap.Edge || Math.Abs(s.Z) > Snap.Edge || s.Y < -200 || s.Y > 4000) return; l.Add(s); } f.Chased(l, now);
        }

        // ---- Regarder un autre joueur --------------------------------------------------------------------
        public Friend Seen { get; private set; } /// <summary>Suit un joueur à la caméra ; null pour revenir à soi.</summary>
        public void Stare(Friend f) { if (Seen == f) return; bool was = Seen != null; Seen = f; if (f != null && !was) { g.Player.Script(true); g.Cam.Held = true; } else if (f == null && was) { g.Cam.Held = false; if (g.Player.Car == null) g.Player.Script(false); g.World.LoadAround(g.Player.Pos, 150); g.Cam.Snap(g.Player); } }
        public void NextSeen() { var l = Friends.FindAll(f => f.Here); if (l.Count == 0) { Stare(null); return; } int i = Seen == null ? 0 : l.IndexOf(Seen) + 1; Stare(i >= l.Count ? null : l[i]); }
        void Gaze(float dt) { if (Seen == null) return; if (!IsInstanceValid(Seen) || !Seen.Here || g.Duty != null || g.Ending != Game.Fate.None) { Stare(null); return; } var v = Seen.Ride; var b = v != null ? v.GetGlobalTransformInterpolated() : Seen.GetGlobalTransformInterpolated(); float far = v != null ? v.Spec.Length + 5 : 4.2f; g.Cam.Yaw = U.LerpAngle(g.Cam.Yaw, U.Yaw(b.Basis), U.Exp(2.5f, dt)); var rot = U.Eul(14, g.Cam.Yaw); var at = b.Origin + Vector3.Up * 1.4f + rot * Vector3.Back * far; if (Seen.GlobalPosition.Y < Interior.Up * .8f) at.Y = Mathf.Max(at.Y, U.GroundY(at) + .4f); g.Cam.GlobalTransform = new Transform3D(rot, at); }
        public P2 Focus => Seen != null && IsInstanceValid(Seen) ? Seen.Pos : g.Player.Pos;

        // ---- Avant d'entrer : salons publics et amis ---------------------------------------------------------
        /// <summary>Une question au serveur, sans entrer dans un salon.</summary>
        public void Find(byte[] question, Action<byte[]> answer) { finder?.Pipe.Close(); finder = null; if (Server == "") { answer(null); return; } finder = new Finder { Pipe = new SockPipe(Url(Server)), Ask = question, Answer = answer, Since = now }; }
        public void Browse(int gig, int level, Action<byte[]> a) => Find(new Packer().U8(Wire.Browse).U8(gig).U8(level).Done(), a); public void SeekFriends(Action<byte[]> a) { var l = g.Profile.Career.Friends; int n = Math.Min(24, l.Count / 2); var w = new Packer().U8(Wire.Seek).U8(n); for (int i = 0; i < n; i++) w.U32(l[i * 2]); Find(w.Done(), a); }
        sealed class Finder { public SockPipe Pipe; public byte[] Ask; public Action<byte[]> Answer; public double Since; public bool Sent; }
        void Search() { var f = finder; if (f == null) return; f.Pipe.Poll(); if (f.Pipe.State == Pipe.Is.Open && !f.Sent) { f.Sent = true; f.Pipe.Send(f.Ask); } if (f.Pipe.Take(out var d)) { finder = null; f.Pipe.Close(); f.Pipe.Poll(); f.Answer(d); } else if (f.Pipe.State == Pipe.Is.Closed || now - f.Since > 60) { finder = null; f.Pipe.Close(); f.Answer(null); } }
        void Empty() { Room = null; Watched = null; Card = null; cardKey = ""; Chat.Clear(); Unread = 0; Stare(null); if (g.Duty is { Local: false } d) d.Clear(); style = 0; styled = -99; packed = 0; }
    }

    public sealed partial class Friend
    {
        public uint Tag, Crew; public int Level = 1; public bool Muted; List<int> body, parts; int partsOf = -1; readonly List<(int id, Vehicle v, Track t, double seen)> chase = new(); public int Cops => chase.Count;
        public void Tell(string t) { Line = t; LineT = 6; g.Hud.Toast(Title + ": " + t); }
        /// <summary>Apparence complète et pièces de la voiture qu'il conduit.</summary>
        /// <summary>Appareil du joueur : 0 Android, 1 iPhone, 2 ordinateur.</summary>
        public int Kit = -1; public string Device => Kit switch { 0 => "Android", 1 => "iPhone", 2 => "PC", _ => "" };
        public void Wear(int level, List<int> me, int car, List<int> fit) { Level = Math.Clamp(level, 1, Ranks.Top); me = Self.Clean(me); if (body == null || !body.SequenceEqual(me)) { body = me; Look.WearMe(me); } partsOf = car; parts = fit.Count > 0 ? fit : null; Tune(); }
        void Tune() { if (!Ok(Car) || CarId != partsOf) return; var want = parts == null ? null : Tuning.Clean(Car.Stock, parts); var has = Car.Fitted; if (want == null ? has == null : has != null && has.SequenceEqual(want)) return; Car.Fit(want); }
        public List<int> Design => Ok(Car) && CarId == partsOf && parts != null ? Tuning.Clean(Car.Stock, parts) : null;
        /// <summary>Voitures de police à ses trousses : posées ici d'après ses messages.</summary>
        public void Chased(List<Snap> l, double now)
        {
            if (g.Law.State is LawState.Pursuit or LawState.Searching || GlobalPosition.DistanceTo(g.Player.GlobalPosition) > 320) l.Clear(); for (int i = chase.Count - 1; i >= 0; i--) if (!l.Exists(s => s.CarId == chase[i].id)) { if (Ok(chase[i].v)) chase[i].v.QueueFree(); chase.RemoveAt(i); }
            foreach (var s in l) { int i = chase.FindIndex(c => c.id == s.CarId); if (i < 0) { var v = Vehicle.Create(g.Population, Catalog.Vehicles[s.Car - 1], 0, new Vector3(s.X, s.Y, s.Z), 0); v.Lend(this); v.SetSiren(true); chase.Add((s.CarId, v, new Track(), now)); i = chase.Count - 1; } chase[i].t.Add(s, now); chase[i] = (chase[i].id, chase[i].v, chase[i].t, now); }
        }
        void Escort(double t) { for (int i = chase.Count - 1; i >= 0; i--) { var c = chase[i]; if (!Ok(c.v) || t - c.seen > 2) { if (Ok(c.v)) c.v.QueueFree(); chase.RemoveAt(i); } else if (c.t.Sample(t, out var s)) c.v.Follow(s); } }
        void Disband() { foreach (var c in chase) if (Ok(c.v)) c.v.QueueFree(); chase.Clear(); }
    }

    public sealed partial class Game
    {
        SaveData story, profile; const string StoryPath = "user://save.json", ProfilePath = "user://online.json";
        /// <summary>Sauvegarde du mode en ligne : son argent, ses voitures, son niveau. Celle de l'histoire n'est jamais touchée par une partie en ligne, ni l'inverse.</summary>
        public SaveData Profile { get { if (profile != null) return profile; string was = SaveFile.Path; SaveFile.Path = ProfilePath; profile = SaveFile.Load(); SaveFile.Path = was; if (profile.Career == null) { profile.Career = new Career { KeyA = GD.Randi(), KeyB = GD.Randi() }; profile.Money = 3000; profile.Made = true; profile.Sanitize(); profile.Me = new List<int>(Save.Me); Carry(Save, profile); } return profile; } }
        static void Carry(SaveData a, SaveData b) { b.CamView = a.CamView; b.LookSensitivity = a.LookSensitivity; b.SteerSensitivity = a.SteerSensitivity; b.Volume = a.Volume; b.VolMusic = a.VolMusic; b.VolEngine = a.VolEngine; b.VolRain = a.VolRain; b.VolFx = a.VolFx; b.Radio = a.Radio; b.People = a.People; b.View = a.View; b.Traffic = a.Traffic; b.Wheel = a.Wheel; b.SteerHelp = a.SteerHelp; b.Quality = a.Quality; b.Fps60 = a.Fps60; b.Rate = a.Rate; b.Gauge = a.Gauge; b.PadSize = a.PadSize; b.PadInk = a.PadInk; b.Lefty = a.Lefty; b.Pads = a.Pads; b.AutoGfx = a.AutoGfx; b.GfxTop = a.GfxTop; b.Extra = a.Extra; b.Full = a.Full; b.Keys = a.Keys; b.Nick = a.Nick; b.Persona = a.Persona; b.Server = a.Server; b.Slide = a.Slide; }
        public bool InOnlineLife => profile != null && Save == profile;
        /// <summary>Passe d'une vie à l'autre : l'une est rangée, l'autre reprend là où elle en était.</summary>
        public void Swap(bool online)
        {
            if (online == InOnlineLife) return; Around.Clear(); if (Runner.Active != null) CancelMission(); Duty?.Leave("You walked away."); Race.Quit(null); Drift.Quit(null); Forget(); Dresser.Now?.Leave(); Tables.Now?.Leave(); Workshop.Open?.Leave(); var next = online ? Profile : story; if (Inn.Active) Inn.Leave(); Boarding.Finish(); if (Player.Car?.Owned != null) Player.Exit(); SaveNow(false);
            foreach (var v in Population.All.Where(v => v.Owned != null).ToList()) { Population.Loose.Remove(v); v.QueueFree(); } Guns.Equip(""); Law.ClearAll(); Police.StandDown(); if (online) story = Save; Carry(Save, next); Save = next; SaveFile.Path = online ? ProfilePath : StoryPath; Economy.S = Save; if (Player.Health > 0) Player.Health = 100; Player.Look.WearMe(Save.Me); Heists = new Heists(this); if (online) { var news = Ranks.Turn(Save, Today); if (news != "") Hud.Toast(news); } Hud.Toast(online ? "Online life: its own money, garage and level." : "Back to your story."); SaveNow(false);
        }
        /// <summary>Jour réel, pour les défis et les saisons ; en partie, c'est l'arbitre qui le donne.</summary>
        public static int Today => (int)(DateTime.UtcNow - new DateTime(2025, 1, 6)).TotalDays;
    }
}
