using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

namespace MarlowLauncher
{
    /// <summary>Un fichier publié : adresse, taille en octets, empreinte SHA-256.</summary>
    public sealed class Pack { public string url = "", sha256 = ""; public long size, unpacked; }
    /// <summary>La fiche de version publiée à côté des fichiers (version.json).</summary>
    public sealed class Release { public string version = ""; public Pack pc = new Pack(); /* nouveautés, en anglais puis en français */ public string[] notes = new string[0], notesFr = new string[0]; /* dernière version du launcher lui-même */ public string launcher = ""; }

    /// <summary>Choix du joueur, gardés dans launcher.json. Un fichier abîmé rend les choix de départ.</summary>
    public sealed class Prefs
    {
        public string lang = "", folder = ""; public bool auto = true, stay; static string At(string home) { return Path.Combine(home, "launcher.json"); }
        public static Prefs Load(string home) { try { return new JavaScriptSerializer().Deserialize<Prefs>(File.ReadAllText(At(home))) ?? new Prefs(); } catch (Exception) { return new Prefs(); } }
        public void Save(string home) { Directory.CreateDirectory(home); File.WriteAllText(At(home), new JavaScriptSerializer().Serialize(this)); }
    }
    /// <summary>Parties sauvegardées par le jeu : copie de secours dans une archive datée. Ne modifie jamais les originaux.</summary>
    public static class Saves
    {
        public static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Godot", "app_userdata", "Marlow Bay"); } }
        public static string Backup(string from, string to)
        {
            var all = Directory.Exists(from) ? Directory.GetFiles(from, "*.json*") : new string[0]; if (all.Length == 0) throw new LauncherException("nosave"); Directory.CreateDirectory(to); string f = Path.Combine(to, "MarlowBay-" + DateTime.Now.ToString("yyyy-MM-dd-HHmmss") + ".zip"); using (var z = ZipFile.Open(f, ZipArchiveMode.Create)) foreach (var s in all) z.CreateEntryFromFile(s, Path.GetFileName(s)); return f;
        }
    }

    public class LauncherException : Exception { public LauncherException(string m) : base(m) { } }

    /// <summary>
    /// Installe et met à jour le jeu, sans fenêtre : lit la fiche, télécharge (avec reprise), vérifie l'empreinte, déballe à côté puis échange les dossiers.
    /// L'ancienne version ne disparaît que quand la nouvelle est complète. Les parties sauvegardées sont ailleurs et ne sont jamais touchées.
    /// </summary>
    public sealed class Installer
    {
        public const string Sheet = "https://github.com/OffNorth/battle-launch/releases/latest/download/version.json", Exe = "MarlowBay.exe";
        readonly string root, sheet; public string App { get { return Path.Combine(root, "app"); } } string Part { get { return Path.Combine(root, "download.part"); } } string Mark { get { return Path.Combine(root, "installed.txt"); } }
        public volatile bool Cancel;
        public Installer(string folder, string address = Sheet)
        {
            root = folder; sheet = address; Directory.CreateDirectory(root); ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; /* TLS 1.2, éteint par défaut sur les vieux Windows */ ServicePointManager.DefaultConnectionLimit = 8; Mend();
        }
        public static string Home { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MarlowBay"); } }
        /// <summary>Un échange de dossiers coupé net (panne de courant) : on remet l'ancienne version.</summary>
        void Mend() { string old = App + ".old"; if (!Directory.Exists(App) && Directory.Exists(old)) Directory.Move(old, App); }
        public bool Installed { get { return File.Exists(Path.Combine(App, Exe)); } }
        public string Version { get { try { return Installed && File.Exists(Mark) ? File.ReadAllText(Mark).Trim() : ""; } catch (IOException) { return ""; } } }
        public bool Outdated(Release r) { return !Installed || Version != r.version; }

        /// <summary>Le jeu ne vient que de GitHub, en connexion chiffrée ; cette machine seule est admise en plus, pour les essais.</summary>
        public static bool Trusted(string url)
        {
            Uri u; if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return false; if (u.IsLoopback && u.Scheme == "http") return true; return u.Scheme == "https" && u.Host == "github.com" && u.AbsolutePath.StartsWith("/OffNorth/battle-launch/releases/", StringComparison.OrdinalIgnoreCase);
        }
        static HttpWebRequest Ask(string url) { var q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "MarlowBay-Launcher"; q.Timeout = 20000; q.ReadWriteTimeout = 30000; q.AllowAutoRedirect = true; return q; }
        public Release Latest()
        {
            if (!Trusted(sheet)) throw new LauncherException("address"); string text; using (var a = Ask(sheet).GetResponse()) using (var r = new StreamReader(a.GetResponseStream())) { var c = new char[65536]; int n = 0, k; while (n < c.Length && (k = r.Read(c, n, c.Length - n)) > 0) n += k; text = new string(c, 0, n); }
            Release v; try { v = new JavaScriptSerializer().Deserialize<Release>(text); } catch (Exception) { throw new LauncherException("sheet"); }
            if (v != null) { v.notes = v.notes ?? new string[0]; v.notesFr = v.notesFr ?? new string[0]; v.launcher = v.launcher ?? ""; } if (v == null || string.IsNullOrEmpty(v.version) || v.pc == null || !Trusted(v.pc.url) || v.pc.sha256 == null || v.pc.sha256.Length != 64 || v.pc.size <= 0) throw new LauncherException("sheet"); return v;
        }

        /// <summary>Télécharge, vérifie, installe. `step` reçoit l'étape (« download », « check », « unpack ») et l'avancement de 0 à 1.</summary>
        public void Install(Release r, Action<string, double> step)
        {
            Cancel = false; long need = r.pc.size + Math.Max(r.pc.unpacked, r.pc.size * 2) + 50000000; var disk = Free(); if (disk >= 0 && disk < need - Length(Part)) throw new LauncherException("space");
            Download(r.pc, step); step("check", 0); if (!string.Equals(Hash(Part, p => step("check", p)), r.pc.sha256, StringComparison.OrdinalIgnoreCase)) { File.Delete(Part); throw new LauncherException("hash"); }
            string fresh = App + ".new", old = App + ".old"; Wipe(fresh); Unpack(Part, fresh, p => step("unpack", p)); if (!File.Exists(Path.Combine(fresh, Exe))) { Wipe(fresh); throw new LauncherException("content"); }
            Wipe(old); if (Directory.Exists(App)) { try { Directory.Move(App, old); } catch (IOException) { Wipe(fresh); throw new LauncherException("running"); } catch (UnauthorizedAccessException) { Wipe(fresh); throw new LauncherException("running"); } }
            try { Directory.Move(fresh, App); } catch (Exception) { Mend(); throw; } File.WriteAllText(Mark, r.version); File.Delete(Part); try { Wipe(old); } catch (Exception) { /* un antivirus tient encore un fichier : effacé au prochain passage */ }
        }
        long Free() { try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(root))).AvailableFreeSpace; } catch (Exception) { return -1; } }
        static long Length(string f) { return File.Exists(f) ? new FileInfo(f).Length : 0; }
        void Stop() { if (Cancel) throw new OperationCanceledException(); }
        void Download(Pack p, Action<string, double> step)
        {
            long have = Length(Part); if (have > p.size) { File.Delete(Part); have = 0; } if (have == p.size) return; var q = Ask(p.url); if (have > 0) q.AddRange(have);
            using (var a = (HttpWebResponse)q.GetResponse())
            {
                if (have > 0 && a.StatusCode != HttpStatusCode.PartialContent) have = 0; using (var s = a.GetResponseStream()) using (var f = new FileStream(Part, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write))
                { var b = new byte[1 << 17]; int n; long all = have; while ((n = s.Read(b, 0, b.Length)) > 0) { Stop(); all += n; if (all > p.size) throw new LauncherException("hash"); f.Write(b, 0, n); step("download", (double)all / p.size); } if (all < p.size) throw new LauncherException("cut"); }
            }
        }
        string Hash(string file, Action<double> step)
        {
            using (var h = SHA256.Create()) using (var f = File.OpenRead(file)) { var b = new byte[1 << 20]; int n; long all = 0; while ((n = f.Read(b, 0, b.Length)) > 0) { Stop(); h.TransformBlock(b, 0, n, null, 0); all += n; step((double)all / f.Length); } h.TransformFinalBlock(b, 0, 0); return BitConverter.ToString(h.Hash).Replace("-", ""); }
        }
        /// <summary>Déballe en retirant le dossier de tête ; refuse tout nom qui sortirait du dossier.</summary>
        void Unpack(string zip, string to, Action<double> step)
        {
            string full = Path.GetFullPath(to) + Path.DirectorySeparatorChar; Directory.CreateDirectory(to); using (var z = ZipFile.OpenRead(zip))
            {
                int i = 0; foreach (var e in z.Entries)
                {
                    Stop(); step(++i / (double)z.Entries.Count); string n = e.FullName.Replace('\\', '/'); int cut = n.IndexOf('/'); n = cut < 0 ? n : n.Substring(cut + 1); if (n == "") continue; string f; try { f = Path.GetFullPath(Path.Combine(to, n)); } catch (Exception) { throw new LauncherException("content"); }
                    if (!f.StartsWith(full, StringComparison.OrdinalIgnoreCase)) throw new LauncherException("content"); if (n.EndsWith("/")) { Directory.CreateDirectory(f); continue; } Directory.CreateDirectory(Path.GetDirectoryName(f)); e.ExtractToFile(f, true);
                }
            }
        }
        static void Wipe(string d) { if (Directory.Exists(d)) Directory.Delete(d, true); }
        /// <summary>« 1.10.0 » est plus récent que « 1.9.0 ». Un numéro illisible n'est jamais plus récent.</summary>
        public static bool Newer(string a, string b) { System.Version x, y; return System.Version.TryParse(a, out x) && System.Version.TryParse(b, out y) && x > y; }
        /// <summary>Retire le jeu, pas les parties sauvegardées.</summary>
        public void Remove() { if (Directory.Exists(App)) { string gone = App + ".gone"; Wipe(gone); try { Directory.Move(App, gone); } catch (IOException) { throw new LauncherException("running"); } Wipe(gone); } File.Delete(Part); File.Delete(Mark); }
    }
}
