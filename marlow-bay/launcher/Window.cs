using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Marlow Bay Launcher")]
[assembly: AssemblyProduct("Marlow Bay")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace MarlowLauncher
{
    /// <summary>Textes du launcher : français si Windows est en français, anglais sinon.</summary>
    static class T
    {
        public static bool Fr = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr"; public static string S(string en, string fr) { return Fr ? fr : en; }
        public static string Error(Exception e)
        {
            if (e is LauncherException) switch (e.Message)
            {
                case "space": return S("Not enough free space on this disk.", "Pas assez de place libre sur ce disque."); case "hash": return S("The download was damaged. Try again.", "Le fichier reçu est abîmé. Réessaie."); case "running": return S("Close Marlow Bay first, then try again.", "Ferme d'abord Marlow Bay, puis réessaie.");
                case "cut": return S("The connection dropped. Try again: it resumes where it stopped.", "La connexion a coupé. Réessaie : ça reprend où ça s'est arrêté."); case "content": return S("This package is not complete. Try again later.", "Ce paquet est incomplet. Réessaie plus tard."); default: return S("The version list cannot be read right now.", "La liste des versions est illisible pour l'instant.");
            }
            if (e is OperationCanceledException) return S("Paused. The download will resume where it stopped.", "En pause. Le téléchargement reprendra où il s'est arrêté."); if (e is WebException) return S("No connection to the download server.", "Pas de connexion au serveur de téléchargement."); return S("Something went wrong: ", "Un problème est survenu : ") + e.Message;
        }
    }

    /// <summary>Bouton dessiné à la main, utilisable à la souris et au clavier.</summary>
    sealed class Key : Button
    {
        public bool Main; bool over;
        public Key() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; Cursor = Cursors.Hand; }
        protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); } protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; InvokePaintBackground(this, e); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; var r = new Rectangle(1, 1, Width - 3, Height - 3); Color back = Main ? (over ? Color.FromArgb(255, 200, 92) : Color.FromArgb(255, 176, 48)) : Color.FromArgb(over ? 235 : 200, 18, 38, 48); if (!Enabled) back = Color.FromArgb(150, 60, 76, 84);
            using (var p = Window.Round(r, 8)) { using (var b = new SolidBrush(back)) g.FillPath(b, p); if (Focused && ShowFocusCues) using (var q = new Pen(Color.White, 2)) g.DrawPath(q, p); } using (var f = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) using (var b = new SolidBrush(Main && Enabled ? Color.FromArgb(20, 28, 32) : Color.White)) g.DrawString(Text, Font, b, new RectangleF(0, 0, Width, Height), f);
        }
    }

    public sealed class Window : Form
    {
        readonly Installer job = new Installer(Environment.GetEnvironmentVariable("MARLOW_HOME") ?? Installer.Home, Environment.GetEnvironmentVariable("MARLOW_SHEET") ?? Installer.Sheet); Release last; readonly Key go = new Key { Main = true }, more = new Key(); readonly ContextMenuStrip menu = new ContextMenuStrip(); Image view; string state = "", detail = ""; double done = -1; bool busy; float k = 1;
        public static GraphicsPath Round(Rectangle r, int d) { var p = new GraphicsPath(); d *= 2; p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
        public Window()
        {
            using (var g = CreateGraphics()) k = Math.Max(1, g.DpiX / 96f); Text = "Marlow Bay"; ClientSize = new Size(I(960), I(540)); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; BackColor = Color.FromArgb(12, 24, 30); DoubleBuffered = true; try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("view.jpg")) if (s != null) view = new Bitmap(s); go.SetBounds(I(700), I(446), I(220), I(58)); go.Font = new Font("Segoe UI", 15, FontStyle.Bold); more.SetBounds(I(636), I(446), I(54), I(58)); more.Font = new Font("Segoe UI", 15, FontStyle.Bold); more.Text = "..."; more.AccessibleName = T.S("More options", "Autres options"); Controls.Add(go); Controls.Add(more); AcceptButton = go; go.Click += delegate { Press(); }; more.Click += delegate { Fill(); menu.Show(more, new Point(0, 0), ToolStripDropDownDirection.AboveRight); }; Say(T.S("Looking for updates...", "Recherche de mises à jour…")); go.Enabled = false; go.Text = "..."; Shown += delegate { Look(); };
        }
        int I(float v) { return (int)Math.Round(v * k); }
        void Say(string a, string b = "") { state = a; detail = b; Invalidate(); }
        void Work(Action what, Action<Exception> end) { busy = true; var t = new Thread(() => { Exception bad = null; try { what(); } catch (Exception e) { bad = e; } try { BeginInvoke((Action)(() => { busy = false; done = -1; end(bad); })); } catch (InvalidOperationException) { /* fenêtre fermée entre-temps */ } }) { IsBackground = true }; t.Start(); }
        void Look() { Release r = null; Work(() => r = job.Latest(), e => { last = r; Ready(e); }); }
        void Ready(Exception e)
        {
            go.Enabled = true; if (last != null && job.Outdated(last)) { go.Text = job.Installed ? T.S("UPDATE", "METTRE À JOUR") : T.S("INSTALL", "INSTALLER"); Say(job.Installed ? T.S("Version ", "Version ") + last.version + T.S(" is out", " disponible") : T.S("Ready to install version ", "Prêt à installer la version ") + last.version, Size2(last.pc.size) + T.S(" to download", " à télécharger")); }
            else if (job.Installed) { go.Text = T.S("PLAY", "JOUER"); Say(T.S("Version ", "Version ") + job.Version + (e == null ? T.S(", up to date", ", à jour") : ""), e == null ? "" : T.Error(e)); } else { go.Text = T.S("RETRY", "RÉESSAYER"); Say(T.S("The game is not installed yet", "Le jeu n'est pas encore installé"), e == null ? "" : T.Error(e)); }
        }
        static string Size2(double b) { return (b / 1e6).ToString("0") + T.S(" MB", " Mo"); }
        void Press() { if (busy) { job.Cancel = true; go.Enabled = false; return; } if (last != null && job.Outdated(last)) Get(); else if (job.Installed) Play(); else { go.Enabled = false; Say(T.S("Looking for updates...", "Recherche de mises à jour…")); Look(); } }
        void Get()
        {
            go.Text = T.S("PAUSE", "PAUSE"); var from = Stopwatch.StartNew(); double first = -1; long at = 0; var r = last; Work(() => job.Install(r, (s, p) =>
            {
                if (from.ElapsedMilliseconds - at < 90 && p < 1) return; at = from.ElapsedMilliseconds; if (s == "download" && first < 0) first = p; double left = s == "download" && p > first + .01 ? from.Elapsed.TotalSeconds * (1 - p) / (p - first) : -1; string a = s == "download" ? T.S("Downloading", "Téléchargement") : s == "check" ? T.S("Checking the files", "Vérification des fichiers") : T.S("Installing", "Installation"), b = s == "download" ? Size2(p * r.pc.size) + " / " + Size2(r.pc.size) + (left > 0 ? "   " + (left > 90 ? Math.Ceiling(left / 60) + " min" : Math.Ceiling(left) + " s") : "") : "";
                try { BeginInvoke((Action)(() => { if (!busy) return; done = p; Say(a, b); })); } catch (InvalidOperationException) { }
            }), e => { Ready(null); if (e != null) Say(T.Error(e)); });
        }
        void Play()
        {
            try { Process.Start(new ProcessStartInfo(Path.Combine(job.App, Installer.Exe)) { WorkingDirectory = job.App, UseShellExecute = false }); Close(); } catch (Exception e) { Say(T.S("Windows did not start the game.", "Windows n'a pas lancé le jeu."), e.Message); }
        }
        void Fill()
        {
            menu.Items.Clear(); Action<string, bool, Action> add = (n, on, a) => { var i = menu.Items.Add(n); i.Enabled = on; i.Click += delegate { a(); }; }; add(T.S("Look for updates", "Chercher une mise à jour"), !busy, () => { go.Enabled = false; Say(T.S("Looking for updates...", "Recherche de mises à jour…")); Look(); }); add(T.S("Repair: download everything again", "Réparer : tout retélécharger"), !busy && last != null && job.Installed, Get); add(T.S("Open the game folder", "Ouvrir le dossier du jeu"), job.Installed, () => Process.Start("explorer.exe", "\"" + job.App + "\""));
            add(T.S("Uninstall the game", "Désinstaller le jeu"), !busy && job.Installed, () => { if (MessageBox.Show(this, T.S("Remove Marlow Bay from this PC? Your saved games are kept.", "Retirer Marlow Bay de ce PC ? Tes parties sauvegardées sont gardées."), "Marlow Bay", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return; try { job.Remove(); Ready(null); } catch (Exception e) { Say(T.Error(e)); } });
        }
        protected override void OnFormClosing(FormClosingEventArgs e) { job.Cancel = true; base.OnFormClosing(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; int w = ClientSize.Width, h = ClientSize.Height; if (view != null) { float s = Math.Max(w / (float)view.Width, h / (float)view.Height); g.DrawImage(view, (w - view.Width * s) / 2, (h - view.Height * s) / 2, view.Width * s, view.Height * s); }
            var band = new Rectangle(0, h - I(220), w, I(221)); using (var b = new LinearGradientBrush(band, Color.FromArgb(0, 8, 18, 24), Color.FromArgb(240, 8, 18, 24), 90f)) g.FillRectangle(b, band); using (var big = new Font("Segoe UI", 34, FontStyle.Bold)) using (var mid = new Font("Segoe UI", 13, FontStyle.Bold)) using (var small = new Font("Segoe UI", 10.5f)) using (var soft = new SolidBrush(Color.FromArgb(205, 222, 228)))
            {
                g.DrawString("Marlow Bay", big, Brushes.White, I(32), I(352)); var text = new RectangleF(I(38), I(430), I(580), I(28)); g.DrawString(state, mid, Brushes.White, text); g.DrawString(detail, small, soft, new RectangleF(I(38), I(458), I(580), I(42)));
                if (done >= 0) { var r = new Rectangle(I(40), I(496), I(570), I(8)); using (var b = new SolidBrush(Color.FromArgb(90, 255, 255, 255))) g.FillRectangle(b, r); using (var b = new SolidBrush(Color.FromArgb(255, 176, 48))) g.FillRectangle(b, r.X, r.Y, (int)(r.Width * Math.Min(1, done)), r.Height); }
            }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [STAThread]
        static void Main()
        {
            try { SetProcessDPIAware(); } catch (Exception) { /* hors de Windows, pendant les essais */ } bool alone; using (new Mutex(true, "MarlowBayLauncher", out alone)) { if (!alone) return; Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new Window()); }
        }
    }
}
