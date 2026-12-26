using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace MarlowLauncher
{
    /// <summary>Essais du launcher sans fenêtre : un petit serveur local joue le rôle de GitHub.</summary>
    static class Test
    {
        static int good, bad; static byte[] file, sheet; static int cutAt = -1; static bool ranged;
        static void Is(bool ok, string what) { if (ok) good++; else bad++; Console.WriteLine((ok ? "ok    " : "ECHEC ") + what); }
        static string Fails(Action a) { try { a(); return ""; } catch (LauncherException e) { return e.Message; } catch (Exception e) { return e.GetType().Name; } }
        static byte[] Zip(string name, string text, string evil = null) { using (var m = new MemoryStream()) { using (var z = new ZipArchive(m, ZipArchiveMode.Create, true)) { var all = new[] { new[] { "MarlowBay-PC/" + name, text }, new[] { "MarlowBay-PC/data/a.txt", new string('x', 300000) + Guid.NewGuid() } }; foreach (var f in all) using (var w = new StreamWriter(z.CreateEntry(f[0]).Open())) w.Write(f[1]); if (evil != null) using (var w = new StreamWriter(z.CreateEntry(evil).Open())) w.Write("x"); } return m.ToArray(); } }
        static void Publish(string v, byte[] z, string at, string hash = null) { file = z; if (hash == null) using (var h = SHA256.Create()) hash = BitConverter.ToString(h.ComputeHash(z)).Replace("-", "").ToLower(); sheet = Encoding.UTF8.GetBytes("{\"version\":\"" + v + "\",\"pc\":{\"url\":\"" + at + "g.zip\",\"size\":" + z.Length + ",\"sha256\":\"" + hash + "\"},\"android\":{\"url\":\"x\"},\"notes\":[\"n\"]}"); }
        static void Main()
        {
            string at = "http://127.0.0.1:47921/", dir = Path.Combine(Path.GetTempPath(), "mbl" + Guid.NewGuid().ToString("N")); var l = new HttpListener(); l.Prefixes.Add(at); l.Start();
            var t = new Thread(() => { while (l.IsListening) { try { var c = l.GetContext(); var b = c.Request.RawUrl.EndsWith(".json") ? sheet : file; int from = 0; string r = c.Request.Headers["Range"]; if (r != null) { ranged = true; from = int.Parse(r.Substring(6).TrimEnd('-')); c.Response.StatusCode = 206; } int n = b.Length - from; if (cutAt > 0 && b == file) n = Math.Min(n, cutAt); c.Response.ContentLength64 = n; c.Response.OutputStream.Write(b, from, n); c.Response.Close(); } catch (Exception) { } } }) { IsBackground = true }; t.Start();
            var i = new Installer(dir, at + "version.json"); Action<string, double> none = (a, b) => { }; string exe = Path.Combine(i.App, Installer.Exe);
            Is(!i.Installed && i.Version == "", "rien au départ"); Publish("1.0.0", Zip("MarlowBay.exe", "un"), at); var v = i.Latest(); Is(v.version == "1.0.0" && i.Outdated(v) && v.notes.Length == 1, "fiche lue"); double last = 0; i.Install(v, (s, p) => last = p); Is(i.Installed && i.Version == "1.0.0" && File.ReadAllText(exe) == "un" && File.Exists(Path.Combine(i.App, "data/a.txt")) && !i.Outdated(v) && last == 1, "installé");
            Publish("1.1.0", Zip("MarlowBay.exe", "deux"), at, new string('0', 64)); v = i.Latest(); Is(Fails(() => i.Install(v, none)) == "hash" && File.ReadAllText(exe) == "un", "fichier altéré : refusé, l'ancienne version reste");
            Publish("1.1.0", Zip("MarlowBay.exe", "deux"), at); v = i.Latest(); cutAt = file.Length / 3; string cut = Fails(() => i.Install(v, none)); cutAt = -1; Is(cut == "cut" && File.ReadAllText(exe) == "un", "coupure : l'ancienne version reste  " + cut); i.Install(v, none); Is(ranged && File.ReadAllText(exe) == "deux" && i.Version == "1.1.0", "reprise au point de coupure, mise à jour faite"); Is(!Directory.Exists(i.App + ".old") && !File.Exists(Path.Combine(dir, "download.part")), "rien ne traîne");
            Publish("1.2.0", Zip("MarlowBay.exe", "mal", "MarlowBay-PC/../../evasion.txt"), at); v = i.Latest(); Is(Fails(() => i.Install(v, none)) == "content" && File.ReadAllText(exe) == "deux" && !File.Exists(Path.Combine(Path.GetDirectoryName(dir), "evasion.txt")) && !File.Exists(Path.Combine(dir, "evasion.txt")), "archive piégée : refusée"); File.Delete(Path.Combine(dir, "download.part"));
            Publish("1.2.0", Zip("autre.exe", "x"), at); v = i.Latest(); Is(Fails(() => i.Install(v, none)) == "content" && File.ReadAllText(exe) == "deux", "archive sans le jeu : refusée"); File.Delete(Path.Combine(dir, "download.part"));
            Publish("1.2.0", Zip("MarlowBay.exe", "trois"), at); v = i.Latest(); Is(Fails(() => i.Install(v, (s, p) => { if (s == "check") i.Cancel = true; })) == "OperationCanceledException" && File.ReadAllText(exe) == "deux", "annulation : rien ne change"); Directory.Move(i.App, i.App + ".old"); var j = new Installer(dir, at + "version.json"); Is(j.Installed && File.ReadAllText(exe) == "deux", "échange interrompu : réparé au démarrage");
            sheet = Encoding.UTF8.GetBytes("<html>"); Is(Fails(() => i.Latest()) == "sheet", "fiche illisible : refusée"); Is(!Installer.Trusted("http://github.com/OffNorth/battle-launch/releases/x") && !Installer.Trusted("https://github.com/autre/depot/releases/x") && !Installer.Trusted("https://exemple.com/a") && !Installer.Trusted("file:///etc/passwd") && Installer.Trusted(Installer.Sheet), "seul le dépôt du jeu est admis");
            string sv = Path.Combine(dir, "sv"), bk = Path.Combine(dir, "bk"); Is(Fails(() => Saves.Backup(sv, bk)) == "nosave", "aucune partie : pas d'archive vide"); Directory.CreateDirectory(sv); File.WriteAllText(Path.Combine(sv, "save.json"), "{}"); File.WriteAllText(Path.Combine(sv, "autre.log"), "x"); string made = Saves.Backup(sv, bk); using (var z = ZipFile.OpenRead(made)) Is(z.Entries.Count == 1 && z.Entries[0].Name == "save.json" && File.Exists(Path.Combine(sv, "save.json")), "parties copiées, originaux intacts");
            var pr = Prefs.Load(dir); Is(pr.auto && !pr.stay && pr.lang == "", "réglages de départ"); pr.auto = false; pr.lang = "fr"; pr.Save(dir); pr = Prefs.Load(dir); Is(!pr.auto && pr.lang == "fr", "réglages gardés"); File.WriteAllText(Path.Combine(dir, "launcher.json"), "{abîmé"); Is(Prefs.Load(dir).auto, "réglages abîmés : ceux de départ"); Is(Installer.Newer("1.10.0", "1.9.0") && !Installer.Newer("1.1.0", "1.1.0") && !Installer.Newer("", "1.0") && !Installer.Newer("x", "1.0"), "numéros comparés");
            i.Remove(); Is(!i.Installed && !Directory.Exists(i.App) && i.Version == "", "désinstallé"); l.Stop(); Is(Fails(() => i.Latest()) != "", "hors ligne : une erreur claire, pas un plantage"); Directory.Delete(dir, true); Console.WriteLine("LAUNCHER " + good + " réussis, " + bad + " en échec"); Environment.Exit(bad);
        }
    }
}
