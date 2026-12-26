using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

/// <summary>Le serveur sur un PC de maison : n'écoute que ce PC et passe par un tunnel (Tailscale Funnel ou Cloudflare), sans ouvrir la box ni montrer l'adresse de la maison.</summary>
static class Home
{
    static string Dir => AppContext.BaseDirectory; public static string Data => Path.Combine(Dir, "data"); static readonly bool Win = OperatingSystem.IsWindows(); static readonly HttpClient web = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
    static string address = ""; static volatile Process child; static bool told; const string Release = "https://github.com/cloudflare/cloudflared/releases/latest/download/";
    static readonly Regex Fixed = new Regex(@"https://[a-z0-9-]+\.[a-z0-9-]+\.ts\.net", RegexOptions.IgnoreCase), Loose = new Regex(@"https://[a-z0-9]+(-[a-z0-9]+)+\.trycloudflare\.com", RegexOptions.IgnoreCase), Consent = new Regex(@"https://login\.tailscale\.com/\S+");

    /// <summary>Double-clic sous Windows, ou « --home » ailleurs. Un hébergeur donne toujours PORT.</summary>
    public static bool Wanted(string[] args) => args.Contains("--home") || Win && Environment.GetEnvironmentVariable("PORT") == null;
    static void Say(string s, ConsoleColor c = ConsoleColor.Gray) { lock (web) { Console.ForegroundColor = c; Console.WriteLine(s); Console.ResetColor(); } }
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);

    public static async Task Run(int port, Func<(int rooms, int players)> count, CancellationToken stop)
    {
        try { Console.OutputEncoding = System.Text.Encoding.UTF8; if (Win) Console.Title = "Serveur Marlow Bay"; } catch (IOException) { }
        Say("\n  SERVEUR MARLOW BAY\n", ConsoleColor.Yellow); if (Win) _ = Task.Factory.StartNew(() => { SetThreadExecutionState(0x80000001); stop.WaitHandle.WaitOne(); SetThreadExecutionState(0x80000000); }, TaskCreationOptions.LongRunning); // le PC ne se met pas en veille
        string tail = Tool("tailscale", @"C:\Program Files\Tailscale\tailscale.exe"), cloud = tail != null ? null : Tool("cloudflared", null) ?? await Fetch(stop); if (tail == null && cloud == null) { Say("  Aucun tunnel : le serveur ne répond qu'à ce PC. Relancez avec une connexion Internet.", ConsoleColor.Red); return; }
        Say(tail != null ? "  Tailscale trouvé : l'adresse restera toujours la même." : "  Passage par Cloudflare : l'adresse change à chaque démarrage. Pour une adresse fixe, installez Tailscale (voir LISEZ-MOI.txt)."); using var quit = stop.Register(Kill); AppDomain.CurrentDomain.ProcessExit += (_, _) => Kill();
        _ = Task.Run(async () => { (int, int) was = (0, 0); while (!stop.IsCancellationRequested) { var n = count(); if (n != was) { was = n; Say($"  {DateTime.Now:HH:mm}  {n.players} joueur(s), {n.rooms} partie(s)"); } await Task.Delay(2000, stop); } }, stop);
        int wait = 3; while (!stop.IsCancellationRequested)
        {
            address = ""; told = false; var born = DateTime.UtcNow; string conf = Path.Combine(Data, "tunnel.yml"); if (cloud != null) { Directory.CreateDirectory(Data); File.WriteAllText(conf, "# vide exprès : ignore les réglages Cloudflare déjà présents sur ce PC\n"); }
            try { await Tunnel(tail ?? cloud, tail != null ? new[] { "funnel", port.ToString() } : new[] { "tunnel", "--config", conf, "--no-autoupdate", "--url", $"http://127.0.0.1:{port}" }, stop); } catch (OperationCanceledException) { return; } catch (Exception e) { Say("  Tunnel : " + e.Message, ConsoleColor.Red); }
            if (stop.IsCancellationRequested) return; wait = (DateTime.UtcNow - born).TotalMinutes > 2 ? 3 : Math.Min(60, wait * 2); Say($"  Le tunnel s'est arrêté. Nouvel essai dans {wait} s.", ConsoleColor.Red); try { await Task.Delay(wait * 1000, stop); } catch (OperationCanceledException) { return; }
        }
    }
    static void Kill() { try { child?.Kill(true); } catch (Exception) { } }
    static string Tool(string name, string usual)
    {
        string file = name + (Win ? ".exe" : ""); foreach (var d in new[] { Dir }.Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))) if (d != "") { string p = Path.Combine(d.Trim('"'), file); if (File.Exists(p)) return p; } return usual != null && File.Exists(usual) ? usual : null;
    }
    /// <summary>Premier lancement : cherche le petit programme de Cloudflare sur sa page officielle, après accord.</summary>
    static async Task<string> Fetch(CancellationToken stop)
    {
        string name = Win ? "cloudflared-windows-amd64.exe" : "cloudflared-linux-amd64", to = Path.Combine(Dir, "cloudflared" + (Win ? ".exe" : "")); Say("  Pour que tout le monde puisse entrer, il faut le programme gratuit « cloudflared » de Cloudflare (environ 60 Mo).\n  Il sera téléchargé depuis " + Release + "\n"); if (Console.IsInputRedirected) return null; Say("  Appuyez sur Entrée pour accepter, ou fermez la fenêtre pour refuser.", ConsoleColor.Yellow); if (Console.ReadLine() == null) return null;
        try { using var big = new HttpClient { Timeout = TimeSpan.FromMinutes(20) }; Say("  Téléchargement..."); using (var from = await big.GetStreamAsync(Release + name, stop)) using (var f = File.Create(to + ".part")) await from.CopyToAsync(f, stop); File.Move(to + ".part", to, true); if (!Win) File.SetUnixFileMode(to, (UnixFileMode)0b111_101_101); return to; }
        catch (Exception e) { Say("  Téléchargement impossible : " + e.Message, ConsoleColor.Red); return null; }
    }
    static async Task Tunnel(string exe, string[] args, CancellationToken stop)
    {
        var i = new ProcessStartInfo(exe) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = false }; foreach (var a in args) i.ArgumentList.Add(a); using var p = Process.Start(i); child = p;
        void Hear(string s) { if (s == null) return; if (Consent.Match(s) is { Success: true } ok) Say("\n  Une seule fois : ouvrez cette page et acceptez Funnel, puis revenez ici.\n  " + ok.Value + "\n", ConsoleColor.Yellow); var m = Fixed.Match(s); if (!m.Success) m = Loose.Match(s); if (m.Success && address == "") { address = m.Value; _ = Announce(m.Value, stop); } else if (address == "" && (s.Contains("ERR") || s.Contains("rror"))) Say("  " + s.Trim(), ConsoleColor.DarkGray); }
        p.OutputDataReceived += (_, e) => Hear(e.Data); p.ErrorDataReceived += (_, e) => Hear(e.Data); p.BeginOutputReadLine(); p.BeginErrorReadLine(); try { await p.WaitForExitAsync(stop); } finally { if (!p.HasExited) Kill(); child = null; }
    }
    /// <summary>N'annonce l'adresse qu'après être passé soi-même par Internet pour la vérifier.</summary>
    static async Task Announce(string url, CancellationToken stop)
    {
        string bare = url["https://".Length..]; Say("  Adresse obtenue, vérification..."); for (int k = 0; k < 40 && !stop.IsCancellationRequested && address == url; k++)
        {
            try { if ((await web.GetStringAsync(url + "/health", stop)).StartsWith("ok ")) { told = true; break; } } catch (Exception) { } try { await Task.Delay(3000, stop); } catch (OperationCanceledException) { return; }
        }
        if (address != url) return; try { Directory.CreateDirectory(Data); File.WriteAllText(Path.Combine(Data, "adresse.txt"), bare + "\n"); } catch (IOException) { }
        if (told) Say($"\n  OUVERT À TOUT LE MONDE\n\n      {bare}\n\n  Dans le jeu : Play online > Server. Laissez cette fenêtre ouverte ; la fermer arrête le serveur.\n", ConsoleColor.Green); else Say($"  L'adresse {bare} ne répond pas encore. Le tunnel reste ouvert ; elle peut mettre quelques minutes à marcher.", ConsoleColor.Red);
    }
}
