using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Le fil entre ce téléphone et le relais : direct quand on héberge, WebSocket sinon.</summary>
    public abstract class Pipe
    {
        public enum Is { Opening, Open, Closed }
        public abstract Is State { get; } public abstract void Poll(); public abstract void Send(byte[] d); public abstract bool Take(out byte[] d); public abstract void Close();
    }

    /// <summary>L'hôte parle à son propre relais sans passer par le réseau.</summary>
    public sealed class LoopPipe : Pipe
    {
        sealed class Mine : Link { public readonly Queue<byte[]> Box = new(); public bool Gone; public override void Send(byte[] d) => Box.Enqueue(d); public override void Drop() => Gone = true; }
        readonly Mine me = new(); readonly Relay relay; readonly Func<double> now;
        public LoopPipe(Relay r, Func<double> now) { relay = r; this.now = now; r.Open(me, now()); }
        public override Is State => me.Gone ? Is.Closed : Is.Open; public override void Poll() { } public override void Send(byte[] d) => relay.Receive(me, d, now()); public override bool Take(out byte[] d) => me.Box.TryDequeue(out d); public override void Close() { relay.Close(me); me.Gone = true; }
    }

    public sealed class SockPipe : Pipe
    {
        readonly WebSocketPeer p = new() { InboundBufferSize = 1 << 17, OutboundBufferSize = 1 << 16 }; bool fast, failed;
        public SockPipe(string url) { failed = p.ConnectToUrl(url) != Error.Ok; }
        public override Is State => failed ? Is.Closed : p.GetReadyState() switch { WebSocketPeer.State.Connecting => Is.Opening, WebSocketPeer.State.Open => Is.Open, _ => Is.Closed };
        public override void Poll() { if (failed) return; p.Poll(); if (!fast && State == Is.Open) { fast = true; p.SetNoDelay(true); } }
        public override void Send(byte[] d) { if (State == Is.Open) p.Send(d, WebSocketPeer.WriteMode.Binary); }
        public override bool Take(out byte[] d) { d = null; if (failed || p.GetAvailablePacketCount() == 0) return false; d = p.GetPacket(); return true; } public override void Close() { if (!failed) p.Close(); }
    }

    /// <summary>La porte d'une partie Wi-Fi : le téléphone hôte écoute et fait tourner le relais pour tout le monde.</summary>
    public sealed class Door
    {
        sealed class Guest : Link { public readonly WebSocketPeer P = new() { InboundBufferSize = 1 << 16, OutboundBufferSize = 1 << 17 }; public bool Open, Dead; public double Since; public override void Send(byte[] d) { if (P.GetReadyState() == WebSocketPeer.State.Open) P.Send(d, WebSocketPeer.WriteMode.Binary); } public override void Drop() { Dead = true; P.Close(); } }
        readonly TcpServer tcp = new(); readonly List<Guest> guests = new(); public readonly Relay Relay; const int Most = 16; double swept;
        public Door(string code) { Relay = new Relay(() => code, 1, Game.I?.City); } public bool Listen() => tcp.Listen(Wire.Port) == Error.Ok;
        public void Poll(double now)
        {
            while (tcp.IsConnectionAvailable()) { var s = tcp.TakeConnection(); if (guests.Count >= Most) { s.DisconnectFromHost(); continue; } var n = new Guest { Since = now }; if (n.P.AcceptStream(s) == Error.Ok) guests.Add(n); }
            for (int i = guests.Count - 1; i >= 0; i--)
            {
                var c = guests[i]; c.P.Poll(); var st = c.P.GetReadyState(); if (st == WebSocketPeer.State.Open && !c.Open && !c.Dead) { c.Open = true; c.P.SetNoDelay(true); Relay.Open(c, now); } if (c.Open) while (!c.Dead && c.P.GetAvailablePacketCount() > 0) Relay.Receive(c, c.P.GetPacket(), now); if (st == WebSocketPeer.State.Closed || !c.Open && now - c.Since > 8) { Relay.Close(c); guests.RemoveAt(i); }
            }
            Relay.Tick(now); if (now - swept > 1) { swept = now; Relay.Sweep(now); }
        }
        public void Close() { foreach (var c in guests) c.P.Close(); foreach (var c in guests) c.P.Poll(); tcp.Stop(); }

        /// <summary>Pour les essais : fausse adresse Wi-Fi, qui mène en réalité à cette machine.</summary>
        public static string Force;
        /// <summary>Adresse de ce téléphone sur le Wi-Fi ou sur son propre partage de connexion ; null s'il n'y en a pas.</summary>
        public static string Address()
        {
            if (Force != null) return Force;             foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--lan=")) return a[6..]; string best = null; int top = 0; foreach (var i in IP.GetLocalInterfaces())
            {
                string n = ((string)i["name"]).ToLowerInvariant() + " " + ((string)i["friendly"]).ToLowerInvariant(); bool phone = n.Contains("rmnet") || n.Contains("ccmni") || n.Contains("pdp_ip") || n.Contains("tun") || n.Contains("ipsec") || n.Contains("docker"); if (phone) continue; /* réseau mobile ou VPN : injoignable de la pièce d'à côté */ bool wifi = n.Contains("wlan") || n.Contains("wl") || n.Contains("ap") || n.Contains("en0") || n.Contains("bridge");
                foreach (string ip in (string[])i["addresses"]) { if (Codes.Wifi(ip) == null) continue; int r = (wifi ? 4 : 1) + (ip.StartsWith("192.168.") ? 2 : ip.StartsWith("172.20.10.") ? 2 : 1); if (r > top) { top = r; best = ip; } }
            }
            return best;
        }
    }
}
