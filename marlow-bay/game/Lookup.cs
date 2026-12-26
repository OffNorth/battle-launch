using System;
using Godot;

namespace MarlowBay
{
    /// <summary>Cherche l'adresse du serveur public dans un petit fichier en ligne, seulement quand on ouvre le jeu en ligne. Rien n'est envoyé.</summary>
    public sealed partial class Lookup : HttpRequest
    {
        public string Address { get; private set; } = ""; double at = -999; Action<string> done; static double Now => Time.GetTicksMsec() / 1000.0;
        static string Option(string n) { foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith(n)) return a[n.Length..]; return null; }
        public static Lookup Create(Node host) { var l = new Lookup { Name = "Lookup", ProcessMode = ProcessModeEnum.Always, Timeout = 6, BodySizeLimit = 2000, MaxRedirects = 2 }; host.AddChild(l); l.RequestCompleted += l.Read; return l; }
        /// <summary>Au plus une demande par minute. Les essais automatiques n'appellent jamais Internet, sauf adresse donnée exprès.</summary>
        public void Seek(Action<string> then)
        {
            string from = Option("--list="); if (from == null) { foreach (var a in OS.GetCmdlineUserArgs()) if (a == "--autotest" || a.StartsWith("--studio")) return; from = ProjectSettings.GetSetting("marlow/online/list", "").AsString(); }
            if (from == "" || Now - at < 60) return; at = Now; done = then; if (Request(from) != Error.Ok) at = Now - 50;
        }
        void Read(long result, long code, string[] head, byte[] body)
        {
            if (result != (long)Result.Success || code != 200) { at = Now - 45; if (code == 404 && Address != "") { Address = ""; done?.Invoke(""); } return; }
            string found = Pick(System.Text.Encoding.UTF8.GetString(body)); if (found == Address) return; Address = found; done?.Invoke(found);
        }
        /// <summary>Première ligne utile. Seul un nom de serveur simple est accepté ; « ws:// » seulement pour un essai sur cette machine.</summary>
        public static string Pick(string text)
        {
            foreach (var line in text.Split('\n'))
            {
                string s = line.Trim(); if (s == "" || s[0] == '#') continue; if (s.StartsWith("https://")) s = s[8..]; s = s.TrimEnd('/'); string n = s.StartsWith("ws://127.0.0.1:") ? s[15..] : s; if (n.Length is 0 or > 120 || n == s && !n.Contains('.')) return "";
                foreach (char c in n) if (!(c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '.' or '-' or ':')) return ""; return s;
            }
            return "";
        }
    }
}
