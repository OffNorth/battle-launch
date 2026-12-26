using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using MarlowBay.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// Relais Internet de Marlow Bay. Il met en relation des joueurs, juge les missions et tient les classements (pseudo et numéro anonyme). Ni compte, ni adresse, ni partie enregistrés.
// Réglages (variables d'environnement, toutes facultatives) : PORT, MAX_ROOMS, MAX_PER_ADDRESS, MAX_TRIES, DATA_DIR (dossier des classements ; sans lui ils repartent à zéro au redémarrage).
int Env(string n, int d) => int.TryParse(Environment.GetEnvironmentVariable(n), out int v) && v > 0 ? v : d;
int port = Env("PORT", 8080), perAddress = Env("MAX_PER_ADDRESS", 24), perMinute = Env("MAX_TRIES", 30); bool home = Home.Wanted(args); var relay = new Relay(() => Codes.Random(RandomNumberGenerator.GetInt32), Env("MAX_ROOMS", 100), new City(), () => (uint)RandomNumberGenerator.GetInt32(int.MaxValue) * 2u ^ (uint)RandomNumberGenerator.GetInt32(int.MaxValue), () => (int)(DateTime.UtcNow - new DateTime(2025, 1, 6)).TotalDays); var gate = new object(); var clock = System.Diagnostics.Stopwatch.StartNew(); double Now() => clock.Elapsed.TotalSeconds;
var open = new ConcurrentDictionary<string, int>(); var tries = new ConcurrentDictionary<string, (double since, int n)>();

var b = WebApplication.CreateSlimBuilder(args); b.Logging.ClearProviders(); b.Logging.AddSimpleConsole(); b.Logging.SetMinimumLevel(LogLevel.Warning); b.WebHost.ConfigureKestrel(k => { if (home) k.ListenLocalhost(port); else k.ListenAnyIP(port); k.Limits.MaxRequestBodySize = 1024; k.AddServerHeader = false; });
var app = b.Build(); app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(15) });
app.MapGet("/", () => "Marlow Bay relay: running."); app.MapGet("/health", () => { lock (gate) return Results.Text($"ok {relay.Rooms} rooms, {relay.Players} players"); });
app.Map("/play", async (HttpContext c) =>
{
    if (!c.WebSockets.IsWebSocketRequest) { c.Response.StatusCode = 400; return; } string who = From(c); double t = Now(); int room = who == Hidden ? 8 : 1; // tunnel qui ne dit pas d'où vient le joueur : tous comptent ensemble, avec des limites plus larges
    // Au plus 30 entrées par minute et par adresse : deviner un code au hasard devient sans espoir.
    var v = tries.AddOrUpdate(who, (t, 1), (_, o) => t - o.since > 60 ? (t, 1) : (o.since, o.n + 1)); if (v.n > perMinute * room) { c.Response.StatusCode = 429; return; } if (open.AddOrUpdate(who, 1, (_, n) => n + 1) > perAddress * room) { Done(who); c.Response.StatusCode = 429; return; }
    try { using var ws = await c.WebSockets.AcceptWebSocketAsync(); await new Player(ws, relay, gate, Now).Run(app.Lifetime.ApplicationStopping); } finally { Done(who); }
});
using var broom = new Timer(_ => { lock (gate) relay.Sweep(Now()); double t = Now(); foreach (var (k, o) in tries) if (t - o.since > 120) tries.TryRemove(k, out var _); }, null, 1000, 1000);
string dir = Environment.GetEnvironmentVariable("DATA_DIR") ?? (home ? Home.Data : null), file = string.IsNullOrEmpty(dir) ? null : System.IO.Path.Combine(dir, "boards.bin"); byte[] kept = null;
if (file != null) try { System.IO.Directory.CreateDirectory(dir); if (System.IO.File.Exists(file)) lock (gate) relay.Boards.Load(System.IO.File.ReadAllBytes(file)); } catch (Exception e) { Console.Error.WriteLine("boards: " + e.GetType().Name); }
// Écrit à côté puis remplace : une coupure ne laisse jamais un fichier à moitié plein.
void Keep() { if (file == null) return; byte[] d; lock (gate) d = relay.Boards.Save(); if (kept != null && d.AsSpan().SequenceEqual(kept)) return; try { System.IO.File.WriteAllBytes(file + ".new", d); System.IO.File.Move(file + ".new", file, true); kept = d; } catch (Exception e) { Console.Error.WriteLine("boards: " + e.GetType().Name); } }
using var pulse = new Timer(_ => { lock (gate) relay.Tick(Now()); }, null, 100, 100); using var scribe = new Timer(_ => Keep(), null, 20000, 20000); app.Lifetime.ApplicationStopping.Register(Keep);
if (!home) { await app.RunAsync(); return; }
try { await app.StartAsync(); } catch (System.IO.IOException) { Console.Error.WriteLine($"Le port {port} est déjà pris : le serveur tourne peut-être déjà dans une autre fenêtre."); if (!Console.IsInputRedirected) Console.ReadLine(); return; }
_ = Home.Run(port, () => { lock (gate) return (relay.Rooms, relay.Players); }, app.Lifetime.ApplicationStopping); await app.WaitForShutdownAsync();

void Done(string who) { if (open.AddOrUpdate(who, 0, (_, n) => n - 1) <= 0) open.TryRemove(new System.Collections.Generic.KeyValuePair<string, int>(who, 0)); }
// Derrière un hébergeur, l'adresse du joueur est donnée par le frontal (la dernière publique ajoutée). Elle ne sert qu'aux limites, en mémoire, jamais écrite.
static bool Inner(IPAddress a) { if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4(); var q = a.GetAddressBytes(); return IPAddress.IsLoopback(a) || q.Length == 4 && (q[0] == 10 || q[0] == 172 && q[1] >= 16 && q[1] < 32 || q[0] == 192 && q[1] == 168) || q.Length == 16 && (q[0] & 0xFE) == 0xFC; }
// Ces en-têtes ne valent que s'ils viennent d'un frontal voisin : un joueur relié directement pourrait les inventer.
static string From(HttpContext c) { var near = c.Connection.RemoteIpAddress; if (near == null || !Inner(near)) return near?.ToString() ?? "?"; if (IPAddress.TryParse(c.Request.Headers["CF-Connecting-IP"].ToString(), out var cf)) return cf.ToString(); var p = c.Request.Headers["X-Forwarded-For"].ToString().Split(','); for (int i = p.Length - 1; i >= 0; i--) if (IPAddress.TryParse(p[i].Trim(), out var a) && !Inner(a)) return a.ToString(); return IPAddress.IsLoopback(near) ? Hidden : near.ToString(); }

partial class Program { const string Hidden = "tunnel"; }

/// <summary>Un joueur relié. Une file d'attente bornée : celui dont la connexion ne suit plus est déconnecté, sans gêner les autres.</summary>
sealed class Player : Link
{
    readonly WebSocket ws; readonly Relay relay; readonly object gate; readonly Func<double> now; readonly Channel<byte[]> mail = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(512) { SingleReader = true }); readonly CancellationTokenSource end = new CancellationTokenSource();
    public Player(WebSocket ws, Relay relay, object gate, Func<double> now) { this.ws = ws; this.relay = relay; this.gate = gate; this.now = now; }
    public override void Send(byte[] d) { if (!mail.Writer.TryWrite(d)) end.Cancel(); }
    public override void Drop() => mail.Writer.TryComplete();
    public async Task Run(CancellationToken stop)
    {
        using var both = CancellationTokenSource.CreateLinkedTokenSource(stop, end.Token); lock (gate) relay.Open(this, now()); var post = Post(both.Token); var read = Read(both.Token);
        try { await Task.WhenAny(post, read); } finally { lock (gate) relay.Close(this); mail.Writer.TryComplete(); try { await post.WaitAsync(TimeSpan.FromSeconds(2)); } catch (Exception) { } try { if (ws.State is WebSocketState.Open or WebSocketState.CloseReceived) { using var short1 = new CancellationTokenSource(2000); await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, short1.Token); } } catch (Exception) { } end.Cancel(); try { await read; } catch (Exception) { } }
    }
    async Task Post(CancellationToken t) { await foreach (var d in mail.Reader.ReadAllAsync(t)) await ws.SendAsync(d, WebSocketMessageType.Binary, true, t); }
    async Task Read(CancellationToken t)
    {
        var buf = new byte[Wire.MaxBytes + 1]; try { while (true) { var r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), t); if (r.MessageType != WebSocketMessageType.Binary || !r.EndOfMessage) return; lock (gate) relay.Receive(this, buf.AsSpan(0, r.Count), now()); } } catch (WebSocketException) { } catch (OperationCanceledException) { }
    }
}
