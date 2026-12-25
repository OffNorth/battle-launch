using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Écrit un message octet par octet : ni texte libre ni objet, rien à deviner à la lecture.</summary>
    public sealed class Packer
    {
        byte[] b = new byte[96]; int n; public int Length => n;
        void Room(int k) { if (n + k > b.Length) Array.Resize(ref b, Math.Max(b.Length * 2, n + k)); }
        public Packer U8(int v) { Room(1); b[n++] = (byte)v; return this; }
        public Packer U16(int v) => U8(v).U8(v >> 8);
        public Packer U32(uint v) => U16((int)(v & 0xFFFF)).U16((int)(v >> 16));
        public Packer F32(float v) => U32((uint)BitConverter.SingleToInt32Bits(v));
        /// <summary>Nombre entre -max et max sur deux octets.</summary>
        public Packer Part(float v, float max) => U16((short)Math.Round(Math.Clamp(float.IsFinite(v) ? v / max : 0, -1, 1) * 32767));
        public Packer Bytes(ReadOnlySpan<byte> s) { Room(s.Length); s.CopyTo(b.AsSpan(n)); n += s.Length; return this; }
        public Packer Code(string s) { U8(s.Length); foreach (char c in s) U8(c); return this; }
        public byte[] Done() => b.AsSpan(0, n).ToArray();
    }

    /// <summary>Relit un message. Trop court ou absurde : <see cref="Bad"/> passe à vrai et tout le reste vaut zéro.</summary>
    public ref struct Unpacker
    {
        readonly ReadOnlySpan<byte> b; int i; public bool Bad { get; private set; } public Unpacker(ReadOnlySpan<byte> s) { b = s; i = 0; Bad = false; }
        public int Left => b.Length - i; public ReadOnlySpan<byte> Rest => b.Slice(i);
        public int U8() { if (i >= b.Length) { Bad = true; return 0; } return b[i++]; }
        public int U16() { int a = U8(); return a | U8() << 8; }
        public uint U32() { uint a = (uint)U16(); return a | (uint)U16() << 16; }
        public float F32() { float v = BitConverter.Int32BitsToSingle((int)U32()); if (float.IsFinite(v)) return v; Bad = true; return 0; }
        public float Part(float max) => (short)U16() / 32767f * max;
        public string Code() { int n = U8(); if (n > 8 || n > Left) { Bad = true; return ""; } var c = new char[n]; for (int k = 0; k < n; k++) c[k] = (char)U8(); return new string(c); }
    }

    /// <summary>
    /// Codes de partie, faits de signes qui ne se confondent pas. Cinq signes : une partie sur le serveur. Quatre ou six : l'adresse d'un
    /// téléphone sur le même Wi-Fi, avec un contrôle qui repère une faute de frappe.
    /// </summary>
    public static class Codes
    {
        public const string Signs = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; public const int Net = 5, Longest = 6;
        static int Check(uint v) { uint c = 5; for (int i = 0; i < 28; i += 4) c = (c * 3 + (v >> i & 15)) % 16; return (int)c; }
        static string Spell(uint v, int n) { var c = new char[n]; for (int i = n - 1; i >= 0; i--, v >>= 5) c[i] = Signs[(int)(v & 31)]; return new string(c); }
        static bool Read(string s, out uint v) { v = 0; foreach (char c in s) { int k = Signs.IndexOf(c); if (k < 0) return false; v = v << 5 | (uint)k; } return true; }
        /// <summary>Code d'une adresse privée ; null si l'adresse n'en est pas une.</summary>
        public static string Wifi(string ip)
        {
            var p = (ip ?? "").Split('.'); if (p.Length != 4) return null; var q = new uint[4]; for (int i = 0; i < 4; i++) if (!uint.TryParse(p[i], out q[i]) || q[i] > 255) return null; uint low = q[2] << 8 | q[3];
            if (q[0] == 192 && q[1] == 168) return Spell(low << 4 | (uint)Check(low), 4); uint kind = q[0] == 10 ? 0u : q[0] == 172 && q[1] >= 16 && q[1] < 32 ? 1u : 9; if (kind == 9) return null; uint v = kind << 24 | q[1] << 16 | low; return Spell(v << 4 | (uint)Check(v), 6);
        }
        /// <summary>Adresse cachée dans un code Wi-Fi ; null si le code est faux.</summary>
        public static string Address(string code)
        {
            if (code == null || code.Length != 4 && code.Length != 6 || !Read(code, out uint v) || Check(v >> 4) != (v & 15)) return null; v >>= 4; if (code.Length == 4) return $"192.168.{v >> 8 & 255}.{v & 255}"; uint kind = v >> 24, b = v >> 16 & 255;
            return kind == 0 ? $"10.{b}.{v >> 8 & 255}.{v & 255}" : kind == 1 && b >= 16 && b < 32 ? $"172.{b}.{v >> 8 & 255}.{v & 255}" : null;
        }
        public static bool IsNet(string c) => c != null && c.Length == Net && Read(c, out _);
        public static string Random(Func<int, int> below) { var c = new char[Net]; for (int i = 0; i < Net; i++) c[i] = Signs[below(32)]; return new string(c); }
    }

    /// <summary>Surnoms tirés de deux listes : aucun texte libre ne circule, donc rien à modérer et aucune donnée personnelle.</summary>
    public static class Nick
    {
        static readonly string[] First = { "Swift", "Lucky", "Quiet", "Golden", "Salty", "Brave", "Misty", "Rusty", "Velvet", "Sunny", "Stormy", "Clever", "Copper", "Electric", "Frosty", "Gentle", "Hidden", "Jolly", "Lunar", "Mellow", "Noble", "Rapid", "Silver", "Wild" };
        static readonly string[] Last = { "Heron", "Gannet", "Otter", "Marlin", "Fox", "Badger", "Falcon", "Pelican", "Lynx", "Raven", "Beetle", "Comet", "Harbor", "Pilot", "Tiger", "Turtle", "Wolf", "Magpie", "Rider", "Sailor", "Panther", "Dolphin", "Hare", "Moth" };
        public static int Count => First.Length * Last.Length; public static string Of(int n) { n = ((n % Count) + Count) % Count; return First[n / Last.Length] + " " + Last[n % Last.Length]; }
    }

    /// <summary>Ce que le relais comprend. Le contenu des messages de jeu ne le regarde pas : il ajoute seulement qui parle.</summary>
    public static class Wire
    {
        public const int Version = 2, MaxPlayers = 8, MaxBytes = 400, Port = 47810;
        // Du joueur au relais.
        public const byte Hello = 1, All = 2, One = 3, Ping = 4;
        // Salon et partie : demandes au salon, liste des salons publics, amis en jeu, classements, message écrit (salon privé seulement).
        public const byte Game = 20, Browse = 21, Seek = 22, Boards = 23, Chat = 24, Sheet = 25, Match = 26, Award = 27, Note = 28;
        public const int MaxText = 120, Private = 0, ByCode = 1, Open = 2, Quick = 3, Any = 255;
        // Du relais au joueur (All et Ping gardent leur numéro).
        public const byte Welcome = 1, Refused = 5, Joined = 6, Left = 7, Host = 8;
        public const byte Full = 1, Unknown = 2, OldGame = 3, Busy = 4;
        public static byte[] Greet(string code, int nick, bool fire, uint a = 0, uint b = 0, uint crew = 0, int mode = -1, int gig = Any, int level = Any) => new Packer().U8(Hello).U8(Version).U8(mode >= 0 ? mode : code == "" ? Private : ByCode).Code(code).U16(nick).U8(fire ? 1 : 0).U32(a).U32(b).U32(crew).U8(gig).U8(level).Done();
        public static string Why(int r) => r switch { Full => "This game is full.", Unknown => "No game has this code.", OldGame => "The game versions differ. Update both phones.", Busy => "The server is busy. Try again soon.", _ => "The connection was refused." };
    }

    /// <summary>Une liaison avec un joueur, quel que soit le moyen de transport.</summary>
    public abstract class Link
    {
        internal Lounge Room; internal double Seen, Fill; internal float Tokens = 60; public int Id { get; internal set; } public int Nick { get; internal set; } public uint Tag { get; internal set; } public uint Crew { get; internal set; } internal double Wrote = -9;
        public abstract void Send(byte[] data); public abstract void Drop();
    }

    public sealed class Lounge { public string Code; public bool Fire, Public; public int Host; public Umpire Umpire; public double Empty; public readonly List<Link> People = new List<Link>(); int next; internal int NextId() { do next = next % 250 + 1; while (People.Exists(p => p.Id == next)); return next; } }

    /// <summary>
    /// Le relais : des salons fermés de huit joueurs, rien d'enregistré. Il tourne tel quel dans le téléphone qui héberge (Wi-Fi) et sur le serveur
    /// (Internet). Il ne fait confiance à personne : taille, débit et silence sont bornés.
    /// </summary>
    public sealed class Relay
    {
        const float Rate = 45; const double Silence = 20, Shy = 6; readonly Dictionary<string, Lounge> rooms = new Dictionary<string, Lounge>(); readonly List<Link> links = new List<Link>(); readonly Func<string> name; readonly int maxRooms; readonly City city; readonly Func<uint> dice; readonly Func<int> day; public readonly Boards Boards = new Boards(); public int Rooms => rooms.Count; public int Players { get { int n = 0; foreach (var r in rooms.Values) n += r.People.Count; return n; } }
        /// <param name="name">Donne le code d'un nouveau salon.</param>
        /// <param name="city">Plan de la ville, pour juger les parties ; sans lui, le relais ne fait que transmettre.</param>
        public Relay(Func<string> name, int maxRooms, City city = null, Func<uint> dice = null, Func<int> day = null) { this.name = name; this.maxRooms = maxRooms; this.city = city; var r = new Random(); this.dice = dice ?? (() => (uint)r.Next() * 2u ^ (uint)r.Next()); this.day = day ?? (() => (int)((DateTime.UtcNow - new DateTime(2025, 1, 6)).TotalDays)); }
        public void Open(Link l, double now) { l.Seen = l.Fill = now; links.Add(l); }
        void Refuse(Link l, byte why) { l.Send(new[] { Wire.Refused, why }); Close(l); l.Drop(); }
        public void Close(Link l)
        {
            links.Remove(l); var r = l.Room; if (r == null) return; l.Room = null; r.People.Remove(l); r.Umpire?.Leave(l, l.Seen); if (r.People.Count == 0) { r.Empty = l.Seen; if (r.Umpire == null || !r.Umpire.Playing) rooms.Remove(r.Code); return; } foreach (var p in r.People) p.Send(new[] { Wire.Left, (byte)l.Id });
            if (r.Host != l.Id) return; r.Host = r.People[0].Id; foreach (var p in r.People) p.Send(new[] { Wire.Host, (byte)r.Host });
        }
        /// <summary>Écarte les liaisons muettes.</summary>
        public void Sweep(double now) { for (int i = links.Count - 1; i >= 0; i--) { if (i >= links.Count) continue; var l = links[i]; if (now - l.Seen > (l.Room == null ? Shy : Silence)) { Close(l); l.Drop(); } } if (rooms.Count > 0) foreach (var r in new List<Lounge>(rooms.Values)) if (r.People.Count == 0 && now - r.Empty > Umpire.Hold) rooms.Remove(r.Code); }
        /// <summary>Fait avancer les parties en cours ; à appeler plusieurs fois par seconde.</summary>
        public void Tick(double now) { foreach (var r in rooms.Values) r.Umpire?.Tick(now); }
        public void Receive(Link l, ReadOnlySpan<byte> d, double now)
        {
            if (d.Length == 0 || !links.Contains(l)) return; if (d.Length > Wire.MaxBytes) { Close(l); l.Drop(); return; } l.Tokens = Math.Min(60, l.Tokens + (float)(now - l.Fill) * Rate); l.Fill = now; l.Seen = now; if (l.Tokens < 1) return; /* trop bavard : le surplus est jeté */ l.Tokens--;
            if (d[0] == Wire.Hello) { Enter(l, d.Slice(1), now); return; } var r = l.Room; if (d[0] == Wire.Boards && d.Length > 1) { l.Send(Boards.Page(d[1], l.Tag)); return; } if (r == null) { if (d[0] == Wire.Browse) l.Send(List(d.Slice(1))); else if (d[0] == Wire.Seek) l.Send(Seek(d.Slice(1))); return; }
            switch (d[0])
            {
                case Wire.Ping: l.Send(d.ToArray()); break;
                case Wire.Game when d.Length > 1: r.Umpire?.Hear(l, d.Slice(1), now); break;
                case Wire.Chat when d.Length > 1 && d.Length <= Wire.MaxText + 1 && !r.Public && now - l.Wrote > .7: { l.Wrote = now; var m = new Packer().U8(Wire.Chat).U8(l.Id).Bytes(d.Slice(1)).Done(); foreach (var p in r.People) if (p != l) p.Send(m); break; }
                case Wire.All when d.Length > 1: { if (d[1] == Talk.State) r.Umpire?.Move(l.Id, d.Slice(2), now); var m = new byte[d.Length + 1]; m[0] = Wire.All; m[1] = (byte)l.Id; d.Slice(1).CopyTo(m.AsSpan(2)); foreach (var p in r.People.ToArray()) if (p != l) p.Send(m); break; }
                case Wire.One when d.Length > 2: { int to = d[1]; var m = d.ToArray(); m[0] = Wire.All; m[1] = (byte)l.Id; r.People.Find(p => p.Id == to && p != l)?.Send(m); break; }
            }
        }
        /// <summary>Salons publics où il reste de la place, du plus rempli au moins rempli.</summary>
        List<Lounge> Open(int gig, int level) { var a = new List<Lounge>(); foreach (var r in rooms.Values) if (r.Public && r.Umpire != null && r.People.Count is > 0 and < Wire.MaxPlayers && (gig == Wire.Any || r.Umpire.Gig == gig) && (level == Wire.Any || r.Umpire.Level == level)) a.Add(r); a.Sort((x, y) => x.Umpire.Playing != y.Umpire.Playing ? x.Umpire.Playing ? 1 : -1 : x.People.Count != y.People.Count ? y.People.Count.CompareTo(x.People.Count) : string.CompareOrdinal(x.Code, y.Code)); return a; }
        static void Line(Packer w, Lounge r) => w.Code(r.Code).U8(r.Umpire.Gig).U8(r.Umpire.Level).U8(r.People.Count).U8(r.Umpire.Playing ? 1 : 0).U16(r.People[0].Nick);
        byte[] List(ReadOnlySpan<byte> d) { var u = new Unpacker(d); int gig = u.U8(), level = u.U8(); var a = Open(gig, level); if (a.Count > 12) a.RemoveRange(12, a.Count - 12); var w = new Packer().U8(Wire.Browse).U8(a.Count); foreach (var r in a) Line(w, r); return w.Done(); }
        /// <summary>Parmi ces étiquettes, qui joue en ce moment ? Un salon privé reste privé : on dit seulement que l'ami est là.</summary>
        byte[] Seek(ReadOnlySpan<byte> d) { var u = new Unpacker(d); int n = Math.Min(24, u.U8()); var found = new List<(uint, Link)>(); for (int i = 0; i < n; i++) { uint t = u.U32(); if (u.Bad) break; foreach (var p in links) if (p.Room != null && p.Tag == t) { found.Add((t, p)); break; } } var w = new Packer().U8(Wire.Seek).U8(found.Count); foreach (var (t, p) in found) { bool open = p.Room.Public && p.Room.People.Count < Wire.MaxPlayers; w.U32(t).U16(p.Nick).Code(open ? p.Room.Code : ""); } return w.Done(); }
        void Enter(Link l, ReadOnlySpan<byte> d, double now)
        {
            if (l.Room != null) return; var u = new Unpacker(d); int v = u.U8(); int mode = u.U8(); string code = u.Code(); int nick = u.U16(); bool fire = u.U8() != 0; uint a = u.U32(), b = u.U32(), crew = u.U32(); int gig = u.U8(), level = u.U8(); if (v != Wire.Version || u.Bad) { Refuse(l, Wire.OldGame); return; } l.Tag = Tags.Of(a, b); l.Crew = crew; Lounge r; bool open = mode is Wire.Open or Wire.Quick, create = mode != Wire.ByCode; if (mode == Wire.Quick) { var found = Open(gig, level); if (found.Count > 0) { code = found[0].Code; create = false; } }
            if (create) { if (rooms.Count >= maxRooms) { Refuse(l, Wire.Busy); return; } code = name(); for (int i = 0; rooms.ContainsKey(code); i++) { if (i > 50) { Refuse(l, Wire.Busy); return; } code = name(); } r = rooms[code] = new Lounge { Code = code, Fire = fire, Public = open }; if (city != null) { r.Umpire = new Umpire(r, city, Boards, dice, day); if (gig < Contract.All.Length) r.Umpire.Gig = gig; if (level < 4) r.Umpire.Level = level; } }
            else if (!rooms.TryGetValue(code, out r)) { Refuse(l, Wire.Unknown); return; } if ((a | b) != 0 && r.People.Find(p => p.Tag == l.Tag) is { } old) { Close(old); old.Drop(); rooms[r.Code] = r; } /* revenu avant que sa coupure soit remarquée */ if (r.People.Count >= Wire.MaxPlayers) { Refuse(l, Wire.Full); return; }
            l.Id = r.NextId(); l.Nick = nick % Core.Nick.Count; l.Room = r; if (r.People.Count == 0) r.Host = l.Id; var w = new Packer().U8(Wire.Welcome).U8(l.Id).U8(r.Host).U8(r.Fire ? 1 : 0).Code(r.Code).U8(r.People.Count); foreach (var p in r.People) w.U8(p.Id).U16(p.Nick).U32(p.Tag).U32(p.Crew); l.Send(w.Done());
            var hey = new Packer().U8(Wire.Joined).U8(l.Id).U16(l.Nick).U32(l.Tag).U32(l.Crew).Done(); foreach (var p in r.People) p.Send(hey); r.People.Add(l); r.Umpire?.Join(l, now);
        }
    }
}
