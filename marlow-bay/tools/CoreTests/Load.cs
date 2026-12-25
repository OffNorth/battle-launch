using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using MarlowBay.Core;

/// <summary>Charge du serveur : des salons pleins qui envoient leur état quinze fois par seconde. dotnet run -- load ws://127.0.0.1:8080/play [salons]</summary>
static class Load
{
    static readonly List<double> late = new List<double>(); static int got, sent, refused;
    public static async Task<int> Run(string url, int rooms)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew(); var stop = new CancellationTokenSource(); var all = new List<Task>(); var seats = 0;
        async Task<(ClientWebSocket ws, string code)> Enter(string code)
        {
            var ws = new ClientWebSocket(); await ws.ConnectAsync(new Uri(url), CancellationToken.None); await ws.SendAsync(Wire.Greet(code, 1, false), WebSocketMessageType.Binary, true, CancellationToken.None); var buf = new byte[600]; var r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), CancellationToken.None); if (buf[0] != Wire.Welcome) { Interlocked.Increment(ref refused); return (null, null); } Interlocked.Increment(ref seats); return (ws, new string(buf.Skip(5).Take(buf[4]).Select(b => (char)b).ToArray()));
        }
        async Task Live(ClientWebSocket ws)
        {
            var hear = Task.Run(async () => { var buf = new byte[600]; try { while (true) { var r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), stop.Token); if (r.MessageType == WebSocketMessageType.Close) return; if (buf[0] != Wire.All || buf[2] != Talk.State) continue; uint t = BitConverter.ToUInt32(buf, 3); Interlocked.Increment(ref got); double d = clock.Elapsed.TotalMilliseconds - t; lock (late) late.Add(d); } } catch (Exception) { } });
            var next = clock.Elapsed.TotalSeconds; try { while (!stop.IsCancellationRequested) { var s = new Snap { T = (uint)clock.Elapsed.TotalMilliseconds, Car = 1, Qw = 1, X = 5 }; var p = s.Pack(); var m = new byte[p.Length + 1]; m[0] = Wire.All; p.CopyTo(m, 1); await ws.SendAsync(m, WebSocketMessageType.Binary, true, stop.Token); Interlocked.Increment(ref sent); next += 1 / 15.0; double w = next - clock.Elapsed.TotalSeconds; if (w > 0) await Task.Delay((int)(w * 1000), stop.Token); } } catch (Exception) { } await hear;
        }
        for (int r = 0; r < rooms; r++) { var (a, code) = await Enter(""); if (a == null) continue; all.Add(Live(a)); for (int i = 1; i < 8; i++) { var (b, _) = await Enter(code); if (b != null) all.Add(Live(b)); } }
        int g0 = got, s0 = sent; lock (late) late.Clear(); await Task.Delay(15000); int g1 = got - g0, s1 = sent - s0; stop.Cancel(); await Task.WhenAll(all); late.Sort(); Console.WriteLine($"{seats} joueurs, {refused} refusés ; {s1 / 15} messages reçus par le serveur et {g1 / 15} distribués par seconde ({g1 / (double)Math.Max(1, s1):0.00} pour 1) ; retard médian {late[late.Count / 2]:0.0} ms, 99 % sous {late[(int)(late.Count * .99)]:0.0} ms"); return refused == 0 && g1 > s1 * 6.8 ? 0 : 1;
    }
}
