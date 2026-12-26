using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Partie à plusieurs. Chacun garde sa ville, son argent et ses missions sur son téléphone ; on partage les joueurs, leurs véhicules, leurs tirs,
    /// l'heure, les feux et le temps qu'il fait. Rien n'est envoyé tant qu'on n'a pas choisi de jouer en ligne.
    /// </summary>
    public sealed partial class Online : Node
    {
        public enum Phase { Off, Linking, In, Lost }
        Game g; Pipe pipe; Door door; string code = "", url = "", asked = ""; bool create, fireAsked; double now, tick, since, heard, pinged, sent, world, retry; int tries; float moving; Phase phase; public readonly List<Friend> Friends = new();
        public Phase State => phase; public bool On => phase is Phase.In or Phase.Lost; public int Me { get; private set; } public int HostId { get; private set; } public bool Hosting => On && HostId == Me; public bool Fire { get; private set; } public bool Lan { get; private set; } public string Code => code; public int Delay { get; private set; } public int Score { get; private set; }
        public int Sent, Got; /// <summary>Dernier joueur qui nous a touché, et quand.</summary>
        int foe; double foeAt = -99, safe = -99; public static Online Create(Game g) { var o = new Online { g = g, Name = "Online", ProcessMode = ProcessModeEnum.Always }; g.AddChild(o); o.Lookup = Lookup.Create(o); return o; }
        public Lookup Lookup { get; private set; }
        SaveData Save => g.Save; public string MyName => Nick.Of(Save.Nick);

        // ---- Entrer et sortir -------------------------------------------------------------
        /// <summary>Adresse du serveur Internet : celle de l'option, celle tapée par le joueur, celle trouvée en ligne, ou celle fixée dans le projet. Vide : pas de serveur.</summary>
        public string Server { get { foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--server=")) return a[9..]; string s = Save.Server; return s != "" ? s : Lookup.Address != "" ? Lookup.Address : ProjectSettings.GetSetting("marlow/online/server", "").AsString(); } }
        public static string Url(string s) { s = s.Trim().TrimEnd('/'); if (s == "") return ""; if (s.StartsWith("ws://") || s.StartsWith("wss://")) return s + "/play"; foreach (var p in new[] { "https://", "http://" }) if (s.StartsWith(p)) s = s[p.Length..]; return "wss://" + s + "/play"; }
        public bool Host(bool lan, bool fire)
        {
            int kind = lan || mode < 0 ? Wire.Private : mode; Leave(null); mode = kind; create = true; fireAsked = fire; Lan = lan; asked = ""; if (lan) { string ip = Door.Address(), c = Codes.Wifi(ip); if (c == null) { g.Hud.Toast("Connect to Wi-Fi or turn on your hotspot first."); return false; } door = new Door(c); if (!door.Listen()) { door = null; g.Hud.Toast($"This {Pc.Device} cannot host a game right now."); return false; } } return Dial();
        }
        public bool Join(string c)
        {
            Leave(null); mode = -1; create = false; asked = c; if (Codes.IsNet(c)) { Lan = false; if (Server == "") { g.Hud.Toast("Internet games need a server address first."); return false; } } else { string ip = Codes.Address(c); if (ip == null) { g.Hud.Toast("This code is not right. Check every sign."); return false; } Lan = true; url = $"ws://{(ip == Door.Force ? "127.0.0.1" : ip)}:{Wire.Port}/play"; } return Dial();
        }
        bool Dial()
        {
            pipe?.Close(); if (!Lan) url = Url(Server); pipe = door != null ? new LoopPipe(door.Relay, () => now) : new SockPipe(url); if (phase != Phase.Lost) phase = Phase.Linking; since = now; hello = false; return true;
        }
        bool hello;
        /// <summary>Quitte la partie ; `why` : message à l'écran, null pour rien dire.</summary>
        public void Leave(string why)
        {
            bool was = phase != Phase.Off; phase = Phase.Off; guests.Clear(); knocked = -1; Seasons.Share(null); Empty(); if (g.Player?.Lift != null) g.Player.Hopoff(); foreach (var f in Friends) f.Vanish(); Friends.Clear(); pipe?.Close(); if (pipe is SockPipe s) s.Poll(); pipe = null; door?.Close(); door = null; Me = HostId = Score = 0; code = ""; tries = 0; if (was && why != null) g.Hud.Toast(why); if (was) { g.Swap(false); g.Hud.Linked(why); }
        }
        void Drop(string why) { bool open = phase == Phase.Lost || phase == Phase.In && door == null; if (!open) { Leave(why); return; } pipe?.Close(); pipe = null; if (phase == Phase.In) { phase = Phase.Lost; tries = 0; g.Hud.Toast("Connection lost. Trying to get back in..."); } if (++tries > 6) { Leave("The game is over: no connection."); return; } retry = now + (tries == 1 ? .5 : 3); create = false; asked = code; }
        public override void _ExitTree() { pipe?.Close(); door?.Close(); }

        public override void _Process(double d)
        {
            now += d; Search(); Gaze((float)d); if (phase == Phase.Off) return; door?.Poll(now); if (phase == Phase.Lost && pipe == null) { if (now > retry) Dial(); return; } if (pipe == null) return; pipe.Poll();
            if (pipe.State == Pipe.Is.Open && !hello) { hello = true; heard = now; pipe.Send(Hi()); } while (pipe != null && pipe.Take(out var m)) { heard = now; Got++; Read(m); }
            if (pipe == null) return; if (pipe.State == Pipe.Is.Closed) { Drop(Lan ? "Nobody answers. Are both devices on the same Wi-Fi?" : "The server does not answer."); return; } if (!hello) { if (now - since > (Lan ? 7 : 72)) Drop("No answer. Try again."); return; }
            if (door == null && now - heard > 12) { Drop("No answer. Try again."); return; } if (now - pinged > 2 && phase == Phase.In) { pinged = now; pipe.Send(new Packer().U8(Wire.Ping).U32((uint)(now * 1000)).Done()); }
        }

        // ---- Messages reçus ----------------------------------------------------------------
        void Read(byte[] d)
        {
            var u = new Unpacker(d); switch (u.U8())
            {
                case Wire.Welcome: Enter(ref u); break; case Wire.Refused: { int why = u.U8(); phase = Phase.Linking; Leave(why == Wire.Unknown && tries > 0 ? "The game is over." : Wire.Why(why)); break; }
                case Wire.Joined: { int id = u.U8(), n = u.U16(); uint tag = u.U32(), crew = u.U32(); if (!u.Bad) { var f = Add(id, n, tag, crew); styled = -99; g.Hud.Toast(f.Title + " joined the game."); Sfx.Chime(); sent = 0; world = -9; } break; }
                case Wire.Left: { var f = Find(u.U8()); if (f != null) { g.Hud.Toast(f.Title + " left the game."); Friends.Remove(f); f.Vanish(); } break; }
                case Wire.Host: HostId = u.U8(); if (HostId == Me) Seasons.Share(null); if (HostId == Me) g.Hud.Toast("You are the host now."); break; case Wire.Ping: Delay = Math.Max(1, (int)(now * 1000 - u.U32())); break;
                case Wire.All: { var f = Find(u.U8()); if (f != null && !u.Bad && u.Left > 0) Hear(f, u.Rest); break; }
                default: if (!g.Busy) Desk(d[0], ref u); break;
            }
        }
        void Enter(ref Unpacker u)
        {
            int me = u.U8(), host = u.U8(); bool fire = u.U8() != 0; string c = u.Code(); int n = u.U8(); if (u.Bad || n > Wire.MaxPlayers) { Leave("The server sent something odd."); return; } foreach (var f in Friends) f.Vanish(); Friends.Clear(); bool back = phase == Phase.Lost; Me = me; HostId = host; Fire = fire; code = c; for (int i = 0; i < n; i++) { int id = u.U8(), nick = u.U16(); uint tag = u.U32(), crew = u.U32(); if (!u.Bad) Add(id, nick, tag, crew); } phase = Phase.In; if (!back) Empty(); styled = -99; g.Swap(true); tries = 0; sent = 0; world = -9; pinged = now - 1.5; safe = now + 3; if (back) g.Hud.Toast("Back in the game."); g.Hud.Linked();
        }
        Friend Add(int id, int nick, uint tag, uint crew) { Friends.RemoveAll(f => { if (f.Id != id) return false; f.Vanish(); return true; }); var n = Friend.Create(g, id, nick); n.Tag = tag; n.Crew = crew; Friends.Add(n); return n; }
        public Friend Find(int id) => Friends.Find(f => f.Id == id);
        void Hear(Friend f, ReadOnlySpan<byte> d)
        {
            if (d[0] == Talk.State) { if (Snap.Read(d.Slice(1), Catalog.Vehicles.Length, Arsenal.All.Length, Catalog.Outfits.Length, out var s)) f.Track.Add(s, now); return; } if (g.Busy) return; var u = new Unpacker(d); int kind = u.U8(); Vector3 V(ref Unpacker q) => new(q.F32(), q.F32(), q.F32());
            switch (kind)
            {
                case Talk.Shot: { int gun = u.U8(); var end = V(ref u); if (!u.Bad && gun <= Arsenal.All.Length) f.Fired(gun, end); break; }
                case Talk.Hit: { float dmg = u.U8(); bool car = u.U8() != 0; if (!u.Bad) Suffer(f, dmg, car); break; }
                case Talk.Boom when f.Often(ref f.BoomT, .25f): { var at = V(ref u); float r = u.U8(); if (u.Bad || at.DistanceTo(f.GlobalPosition) > 600 || r > 12) break; g.Fx.Fire(at, r); Sfx.Boom(at); if (f.Car != null && IsInstanceValid(f.Car) && f.Car.GlobalPosition.DistanceTo(at) < 5) f.Car.Char(); float far = g.Player.GlobalPosition.DistanceTo(at); if (Fire && now > safe && far < r) { Blame(f); g.Player.Hurt(f.Allow(85 * (1 - far / r))); } g.Population.Panic(at, 90, 10); break; }
                case Talk.Down when f.Often(ref f.DownT, 3): { int by = u.U8(); var k = Find(by); if (by == Me) { Score++; f.Beaten++; g.Hud.Toast("You took out " + f.Title + "."); Sfx.Chime(); } else g.Hud.Toast(k != null && k != f ? $"{k.Title} took out {f.Title}." : f.Title + " is down."); break; }
                case Talk.Say when f.Often(ref f.SayT, .8f): f.Say(u.U8()); break;
                case Talk.World when f.Id == HostId: { float hour = u.F32(), light = u.F32(); int w = u.U8(); if (!u.Bad && hour >= 0 && hour < 24 && light >= 0 && w < 5) { Align(hour, light, (Weather)w); if (u.Left >= 2) Seasons.Share(u.U16() / 1000f); } break; }
                case Talk.Knock or Talk.Garage: Answer(f, kind, ref u); break;
                case Talk.Style or Talk.Cops: Hear2(f, kind, ref u); break;
                case Talk.Took: { int who = u.U8(), id = u.U16(); if (!u.Bad) Taken(f, who, id); break; }
            }
        }
        void Tell(byte[] d) { if (phase != Phase.In || pipe == null) return; Sent++; var m = new byte[d.Length + 1]; m[0] = Wire.All; d.CopyTo(m, 1); pipe.Send(m); }
        void TellOne(int to, byte[] d) { if (phase != Phase.In || pipe == null) return; Sent++; var m = new byte[d.Length + 2]; m[0] = Wire.One; m[1] = (byte)to; d.CopyTo(m, 2); pipe.Send(m); }

        /// <summary>L'heure et la météo de l'hôte partent tout de suite.</summary>
        public void Share() => world = -99;
        // ---- À chaque pas du jeu ------------------------------------------------------------
        public void Tick(float dt)
        {
            tick += dt; if (Math.Abs(tick - now) > .12) tick = now; if (!On) return; foreach (var f in Friends) f.Show(dt, tick); if (phase != Phase.In) return; var s = Shown(); bool busy = s.Speed > .05f || s.Has(Mark3.Aiming | Mark3.Falling) || s.Car > 0 && Mathf.Abs(s.Steer) > .02f; moving = busy ? .7f : moving - dt; if (now - sent >= (moving > 0 ? 1 / 15.0 : .3) - .002) { sent = now; Tell(s.Pack()); } Dress(); Pack3();
            if (HostId == Me && now - world > 3) { world = now; Tell(new Packer().U8(Talk.World).F32(g.Clock.Hour).F32((float)(g.LightTime % 100000)).U8((int)g.Weather.Current).U16((int)(Seasons.Phase * 1000)).Done()); }
        }
        public Snap Shown()
        {
            var p = g.Player; var v = p.Car; var b = v ?? (Node3D)p; var o = b.GlobalPosition; var s = new Snap { T = (uint)(now * 1000), X = o.X, Y = o.Y, Z = o.Z, Yaw = p.Heading, Speed = v != null ? Mathf.Abs(v.Forward) : p.Lift != null ? 0 : p.Look.Speed, Health = p.Health, Outfit = Mathf.Max(0, Array.FindIndex(Catalog.Outfits, x => x.Id == Save.Outfit)), Persona = Save.Persona, Weapon = p.Look.Armed != null ? Arsenal.IndexOf(p.Look.Armed) + 1 : 0, Pitch = p.Look.AimPitch, Qw = 1 };
            if (p.Look.Aiming) s.Marks |= Mark3.Aiming; if (p.Swimming) s.Marks |= Mark3.Swimming; if (p.Falling) s.Marks |= Mark3.Falling; if (p.Canopy) s.Marks |= Mark3.Canopy; if (g.Inn.Active) s.Marks |= Mark3.Indoors; if (g.Duty is { Working: true }) s.Marks |= Mark3.Working; if (g.Law.State == LawState.Pursuit) s.Marks |= Mark3.Hunted; if (p.Lift != null && p.Pilot != null) { s.RideOf = p.Pilot.Id; s.Seat = p.LiftSeat; }
            if (v == null) return s; var q = v.GlobalBasis.GetRotationQuaternion(); var l = v.LinearVelocity; s.Car = Array.IndexOf(Catalog.Vehicles, v.Stock) + 1; s.Paint = v.Paint % 8; s.CarId = v.Id & 0xFFFF; s.Qx = q.X; s.Qy = q.Y; s.Qz = q.Z; s.Qw = q.W; s.Vx = l.X; s.Vy = l.Y; s.Vz = l.Z; s.Steer = v.Helm; s.Gas = v.IsAir ? v.Power : Mathf.Abs(v.Throttle); s.CarHealth = v.Health; if (v.BrakeInput > .05f || v.Handbrake) s.Marks |= Mark3.Braking; return s;
        }
        /// <summary>Même heure, mêmes feux et même temps que l'hôte. Le temps ne recule jamais : en avance, on l'attend ; en retard, on le rejoint.</summary>
        void Align(float hour, float light, Weather w)
        {
            float ahead = (hour - g.Clock.Hour + 24) % 24; Hold = false; if (ahead > 23) Hold = ahead < 23.97f; else if (ahead > .03f) { g.Clock.Advance(ahead); g.Society.Tick(g.Clock.Total, ahead > .5f ? g.Society.People.Count : 24); } if (Math.Abs(g.LightTime % 100000 - light) > .35) g.LightTime = light + Delay * .001; if (g.Weather.Current != w) g.Weather.Force(w);
        }
        /// <summary>Notre horloge est en avance sur celle de l'hôte : elle s'arrête un instant.</summary>
        public bool Hold { get; private set; }

        // ---- Entre joueurs --------------------------------------------------------------------
        public void Marks(List<Guns.Mark> l) { if (On && Fire) foreach (var f in Friends) if (f.Upright) l.Add(new Guns.Mark(f.GlobalPosition, 1.78f, true, f)); }
        public void Shot(int gun, Vector3 end) { if (On && Friends.Count > 0) Tell(new Packer().U8(Talk.Shot).U8(gun).F32(end.X).F32(end.Y).F32(end.Z).Done()); }
        public void Hit(Friend f, float dmg, bool car) { if (On && Fire) TellOne(f.Id, new Packer().U8(Talk.Hit).U8((int)Mathf.Clamp(dmg, 1, 120)).U8(car ? 1 : 0).Done()); }
        public void Boom(Vector3 at, float r) { if (On) Tell(new Packer().U8(Talk.Boom).F32(at.X).F32(at.Y).F32(at.Z).U8((int)r).Done()); }
        public void Say(int k) { if (!On) return; Tell(new Packer().U8(Talk.Say).U8(k).Done()); g.Hud.Toast("You: " + Talk.Lines[k]); g.Player.Look.Act = null; }
        void Blame(Friend f) { foe = f.Id; foeAt = now; }
        void Suffer(Friend f, float dmg, bool car)
        {
            if (!Fire || now < safe || !f.Here || f.GlobalPosition.DistanceTo(g.Player.GlobalPosition) > 520 || g.Player.Health <= 0) return; dmg = f.Allow(dmg); Blame(f); var v = g.Player.Car; if (car) { if (v == null) return; v.Shot(dmg * .8f); g.Player.Hurt(dmg * .12f); Sfx.Ping(v.GlobalPosition); } else if (v == null) { g.Player.Look.Flinch(g.Player.GlobalPosition - f.GlobalPosition, Mathf.Clamp(dmg * .035f, .6f, 1.6f)); g.Player.Hurt(dmg * .45f); g.Fx.Puff(g.Player.GlobalPosition + Vector3.Up * 1.2f, Vector3.Up, new Color(.55f, .5f, .45f)); }
        }
        /// <summary>On est à terre : le dit aux autres. Rend le nom du joueur responsable, null si ce n'est la faute de personne.</summary>
        public string Fallen() { if (!On) return null; var f = now - foeAt < 9 ? Find(foe) : null; Tell(new Packer().U8(Talk.Down).U8(f?.Id ?? 0).Done()); foeAt = -99; safe = now + 5; return f?.Title; }
        /// <summary>De nouveau debout : quelques secondes sans pouvoir être touché.</summary>
        public void Risen() => safe = now + 5;
        /// <summary>Renversé par la voiture d'un autre joueur.</summary>
        public void Trample() { var p = g.Player; if (!On || !Fire || now < safe || p.Aboard != null || p.Scripted) return; foreach (var f in Friends) if (f.Car != null && f.Here && f.Car.Speed > 6 && Mathf.Abs(f.Car.GlobalPosition.Y - p.GlobalPosition.Y) < 1.6f && Population.Touches(f.Car, p.Pos, .25f)) { Blame(f); p.Hurt(Mathf.Min(60, f.Car.Speed * 2.2f)); Sfx.Crash(p.GlobalPosition, .5f); safe = now + 1; return; } }

        // ---- Monter avec quelqu'un, prendre sa voiture ---------------------------------------------
        public Vehicle CarOf(int id) => id == Me ? g.Player.Car : Find(id)?.Car;
        /// <summary>Un véhicule d'ami à portée, avec une place libre ?</summary>
        public (Friend f, int seat) Offer()
        {
            if (!On || g.Player.Aboard != null) return default; foreach (var f in Friends)
            {
                var v = f.Car; if (v == null || !IsInstanceValid(v) || v.Speed > 3 || v.Charred || v.IsAir && v.Alt > 2 || Mathf.Abs(v.GlobalPosition.Y - g.Player.GlobalPosition.Y) > 2.5f || !Population.Touches(v, g.Player.Pos, 2.4f)) continue; for (int k = 0; k < v.Guests2; k++) if (!Friends.Exists(o => o.Now.RideOf == f.Id && o.Now.Seat == k)) return (f, k);
            }
            return default;
        }
        public void Took(Vehicle v) { if (v.TagWho == 0) return; int who = v.TagWho, id = v.TagId; v.TagWho = v.TagId = 0; if (On) Tell(new Packer().U8(Talk.Took).U8(who).U16(id).Done()); }
        void Taken(Friend by, int who, int id) { foreach (var v in g.Population.All) { bool his = who == Me ? (v.Id & 0xFFFF) == id && v.Remote == null && v.TagWho == 0 : v.TagWho == who && v.TagId == id; if (!his || v.PlayerDriven || v == g.Boarding.Car || by.GlobalPosition.DistanceTo(v.GlobalPosition) > 60) continue; g.Population.Adopt(v); g.Population.Loose.Remove(v); v.QueueFree(); if (who == Me && v.Owned != null) g.Hud.Toast("Someone borrowed your " + v.Spec.Name + "."); return; } }
        /// <summary>Rejoint un ami là où il est ; rend la raison si ce n'est pas possible.</summary>
        public string Visit(Friend f)
        {
            if (!f.Here) return "Not in the city yet."; if (g.Engaged) return "Finish your job first."; if (g.Law.State == LawState.Pursuit) return "Lose the constables first."; var p = f.GlobalPosition; if (p.Y - U.GroundY(p) > 6) return f.Title + " is in the air. Wait for the landing."; if (U.GroundY(p) < Map.WaterLevel(U.P(p)) - .5f) return f.Title + " is on the water."; g.Visit(p + f.GlobalBasis.X * 2.6f + f.GlobalBasis.Z * 1.5f, f.Title); return null;
        }
        public void Redress() { foreach (var f in Friends) f.Redress(); }
    }
}
