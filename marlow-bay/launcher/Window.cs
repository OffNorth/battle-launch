using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Marlow Bay Launcher")]
[assembly: AssemblyProduct("Marlow Bay")]
[assembly: AssemblyVersion("1.1.0.0")]
/* version affichée par Windows (celle du jeu) ; AssemblyVersion reste celle du launcher, qui sert à proposer ses mises à jour */
[assembly: AssemblyFileVersion("0.15.0.0")]

namespace MarlowLauncher
{
    /// <summary>La fenêtre : accueil, nouveautés, réglages, aide. Tout le travail sur les fichiers est dans Installer.</summary>
    public sealed class Window : Form
    {
        const string Mine = "1.1.0", Web = "https://github.com/OffNorth/battle-launch/releases/latest"; static readonly string Home = Environment.GetEnvironmentVariable("MARLOW_HOME") ?? Installer.Home; readonly Prefs prefs = Prefs.Load(Home); Installer job; Release last; Process game;
        readonly Key go = new Key { Role = Key.Kind.Main }; readonly Key[] tabs = new Key[4]; readonly Page[] pages = new Page[4]; readonly System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer { Interval = 40 }; readonly List<Bitmap> views = new List<Bitmap>(); int view, before; float fade = 1, wait;
        string state = "", detail = "", told = ""; double done = -1; bool busy, seen;
        static int I(float v) { return Look.I(v); }
        public Window()
        {
            AutoScaleMode = AutoScaleMode.None; using (var g = CreateGraphics()) Look.K = Math.Min(2.5f, Math.Max(1, g.DpiX / 96f)); var room = Screen.PrimaryScreen.WorkingArea; Look.K = Math.Max(.75f, Math.Min(Look.K, Math.Min(room.Width / 1060f, room.Height / 650f))); T.Set(prefs.lang); job = Make(); Text = "Marlow Bay"; ClientSize = new Size(I(1040), I(600)); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; BackColor = Look.Rail; DoubleBuffered = true; try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { /* sans icône, la fenêtre marche */ }
            for (int i = 0; i < 4; i++) { int n = i; pages[i] = new Page { Bounds = new Rectangle(I(220), 0, I(820), I(600)) }; tabs[i] = new Key { Role = Key.Kind.Tab, Font = Look.F(17, true), Bounds = new Rectangle(I(14), I(112 + i * 54), I(192), I(46)) }; tabs[i].Click += delegate { Open(n); }; Controls.Add(tabs[i]); Controls.Add(pages[i]); }
            foreach (var n in new[] { "col", "ville", "vol" }) using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(n + ".jpg")) if (s != null) using (var b = new Bitmap(s)) views.Add(Fit(b, pages[0].Width, pages[0].Height)); go.Font = Look.F(21, true); go.Bounds = new Rectangle(I(558), I(504), I(230), I(62)); go.Click += delegate { Press(); }; pages[0].Controls.Add(go); pages[0].Draw = Front; pages[1].AutoScroll = true; pages[1].Draw = News; pages[2].Draw = Options; pages[3].AutoScroll = true; pages[3].Draw = Guide;
            Names(); Open(0); Say(T.S("Looking for updates...", "Recherche de mises à jour…")); go.Enabled = false; go.Text = "..."; clock.Tick += delegate { Tick(); }; clock.Start(); Shown += delegate { Search(); };
        }
        Installer Make() { return new Installer(prefs.folder != "" && Path.IsPathRooted(prefs.folder) ? prefs.folder : Home, Environment.GetEnvironmentVariable("MARLOW_SHEET") ?? Installer.Sheet); }
        static Bitmap Fit(Image s, int w, int h) { var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; float k = Math.Max(w / (float)s.Width, h / (float)s.Height) * 1.01f; g.DrawImage(s, (w - s.Width * k) / 2, (h - s.Height * k) / 2, s.Width * k, s.Height * k); } return b; }
        void Names() { string[] n = { T.S("Home", "Accueil"), T.S("What's new", "Nouveautés"), T.S("Settings", "Réglages"), T.S("Help", "Aide") }; for (int i = 0; i < 4; i++) tabs[i].Text = n[i]; Settings(); }
        void Open(int n) { for (int i = 0; i < 4; i++) { pages[i].Visible = i == n; tabs[i].On = i == n; tabs[i].Invalidate(); } if (n == 1) { seen = true; tabs[1].Dot = false; } if (n == 2) Settings(); told = ""; if (n == 0) go.Focus(); }
        void Say(string a, string b = "") { state = a; detail = b; pages[0].Invalidate(); }

        // ---- Travail en arrière-plan -------------------------------------------------------
        void Later(Action a) { try { BeginInvoke(a); } catch (InvalidOperationException) { /* fenêtre fermée entre-temps */ } }
        void Work(Action what, Action<Exception> end) { busy = true; var t = new Thread(() => { Exception bad = null; try { what(); } catch (Exception e) { bad = e; } Later(() => { busy = false; done = -1; end(bad); }); }) { IsBackground = true }; t.Start(); }
        void Search() { if (busy) return; go.Enabled = false; go.Text = "..."; Say(T.S("Looking for updates...", "Recherche de mises à jour…")); Release r = null; Work(() => r = job.Latest(), e => { if (r != null) last = r; Ready(e); if (r != null && job.Installed && job.Outdated(r)) { if (!seen) tabs[1].Dot = true; tabs[1].Invalidate(); if (prefs.auto && game == null) Get(); } }); }
        void Ready(Exception e)
        {
            Settings(); pages[1].Invalidate(); go.Enabled = true; if (game != null) { go.Enabled = false; go.Text = T.S("RUNNING", "EN COURS"); Say(T.S("The game is running", "Le jeu est lancé")); return; }
            if (last != null && job.Outdated(last)) { go.Text = job.Installed ? T.S("UPDATE", "METTRE À JOUR") : T.S("INSTALL", "INSTALLER"); Say((job.Installed ? T.S("New version: ", "Nouvelle version : ") : T.S("Ready to install version ", "Prêt à installer la version ")) + last.version, Weight(last.pc.size) + T.S(" to download", " à télécharger")); }
            else if (job.Installed) { go.Text = T.S("PLAY", "JOUER"); Say("Version " + job.Version + (e == null && last != null ? T.S(", up to date", ", à jour") : ""), e == null ? "" : T.Error(e)); } else { go.Text = T.S("RETRY", "RÉESSAYER"); Say(T.S("The game is not installed yet", "Le jeu n'est pas encore installé"), e == null ? "" : T.Error(e)); }
        }
        static string Weight(double b) { return (b / 1e6).ToString("0") + T.S(" MB", " Mo"); }
        void Press() { if (busy) { job.Cancel = true; go.Enabled = false; return; } if (last != null && job.Outdated(last)) Get(); else if (job.Installed) Play(); else Search(); }
        void Get()
        {
            if (busy || last == null) return; Open(0); go.Enabled = true; go.Text = "PAUSE"; var from = Stopwatch.StartNew(); double first = -1; long at = -999; string was = ""; var r = last; var j = job; Work(() => j.Install(r, (s, p) =>
            {
                if (s == was && from.ElapsedMilliseconds - at < 90 && p < 1) return; at = from.ElapsedMilliseconds; was = s; if (s == "download" && first < 0) first = p; double left = s == "download" && p > first + .01 ? from.Elapsed.TotalSeconds * (1 - p) / (p - first) : -1; string a = s == "download" ? T.S("Downloading", "Téléchargement") : s == "check" ? T.S("Checking the files", "Vérification des fichiers") : T.S("Installing", "Installation"), b = s == "download" ? Weight(p * r.pc.size) + " / " + Weight(r.pc.size) + (left > 0 ? "   " + (left > 90 ? Math.Ceiling(left / 60) + " min" : Math.Ceiling(left) + " s") : "") : "";
                Later(() => { if (!busy) return; done = p; Say(a, b); });
            }), e => { Ready(null); if (e != null) Say(T.Error(e), detail); }); Settings();
        }
        void Play()
        {
            try { var p = Process.Start(new ProcessStartInfo(Path.Combine(job.App, Installer.Exe)) { WorkingDirectory = job.App, UseShellExecute = false }); if (!prefs.stay || p == null) { Close(); return; } game = p; Ready(null); var t = new Thread(() => { try { p.WaitForExit(); } catch (Exception) { /* déjà fini */ } Later(() => { game = null; Ready(null); }); }) { IsBackground = true }; t.Start(); }
            catch (Exception e) { Say(T.S("Windows did not start the game.", "Windows n'a pas lancé le jeu."), e.Message); }
        }
        void Go(string what) { try { Process.Start(what); } catch (Exception e) { Tell(e.Message); } }
        void Folder(string d) { try { Directory.CreateDirectory(d); Process.Start("explorer.exe", "\"" + d + "\""); } catch (Exception e) { Tell(e.Message); } }
        void Tell(string s) { told = s; pages[2].Invalidate(); }
        protected override void OnFormClosing(FormClosingEventArgs e) { job.Cancel = true; clock.Stop(); base.OnFormClosing(e); }

        // ---- Accueil -----------------------------------------------------------------------
        void Tick() { if (!pages[0].Visible || WindowState == FormWindowState.Minimized || views.Count < 2) return; if (fade < 1) { fade = Math.Min(1, fade + .06f); pages[0].Invalidate(); return; } if ((wait += .04f) < 8) return; wait = 0; before = view; view = (view + 1) % views.Count; fade = SystemInformation.IsMenuAnimationEnabled ? 0 : 1; pages[0].Invalidate(); }
        float Front(Graphics g)
        {
            int w = pages[0].Width, h = pages[0].Height; if (views.Count > 0) { g.DrawImageUnscaled(views[fade < 1 ? before : view], 0, 0); if (fade < 1) using (var a = new ImageAttributes()) { a.SetColorMatrix(new ColorMatrix { Matrix33 = fade }); g.DrawImage(views[view], new Rectangle(0, 0, w, h), 0, 0, w, h, GraphicsUnit.Pixel, a); } }
            var band = new Rectangle(0, h - I(300), w, I(301)); using (var b = new LinearGradientBrush(band, Color.FromArgb(0, Look.Night), Color.FromArgb(250, Look.Night), 90f)) g.FillRectangle(b, band);
            using (var big = Look.F(54, true)) using (var mid = Look.F(18, true)) using (var small = Look.F(15)) { Look.Write(g, "Marlow Bay", big, Color.White, I(28), I(414), I(520)); Look.Write(g, state, mid, Color.White, I(32), I(498), I(505)); Look.Write(g, detail, small, Look.Soft, I(32), I(524), I(505)); }
            if (done >= 0) { Look.Fill(g, new RectangleF(I(34), I(562), I(490), I(8)), I(4) - .1f, Color.FromArgb(90, 255, 255, 255)); if (done > .02) Look.Fill(g, new RectangleF(I(34), I(562), (float)(I(490) * Math.Min(1, done)), I(8)), I(4) - .1f, Look.Sun); } return h;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Look.Fine(g); using (var f = Look.F(23, true)) Look.Write(g, "Marlow Bay", f, Look.Text, I(24), I(34), I(190)); using (var f = Look.F(13)) { Look.Write(g, "Launcher " + Mine, f, Look.Soft, I(26), I(64), I(190)); Look.Write(g, job.Installed ? T.S("Game ", "Jeu ") + job.Version : T.S("Game not installed", "Jeu non installé"), f, Look.Soft, I(26), I(564), I(190)); }
        }

        // ---- Nouveautés, aide --------------------------------------------------------------
        float News(Graphics g)
        {
            float x = I(40), y = I(36), w = I(700); using (var big = Look.F(32, true)) using (var f = Look.F(17)) using (var dot = new SolidBrush(Look.Sun))
            {
                if (last == null) { y += Look.Write(g, T.S("What's new", "Nouveautés"), big, Look.Text, x, y, w) + I(10); return y + Look.Write(g, T.S("The list appears here when the download server answers.", "La liste s'affiche ici dès que le serveur de téléchargement répond."), f, Look.Soft, x, y, w); }
                y += Look.Write(g, T.S("New in version ", "Nouveau dans la version ") + last.version, big, Look.Text, x, y, w) + I(18); var n = T.Fr && last.notesFr.Length > 0 ? last.notesFr : last.notes; if (n.Length == 0) y += Look.Write(g, T.S("No notes for this version.", "Pas de notes pour cette version."), f, Look.Soft, x, y, w); foreach (var s in n) { g.FillEllipse(dot, x + I(2), y + I(9), I(7), I(7)); y += Look.Write(g, s, f, Look.Text, x + I(24), y, w - I(24)) + I(12); }
            }
            return y + I(30);
        }
        float Guide(Graphics g)
        {
            float x = I(40), y = I(36), w = I(720); string[][] keys = { new[] { T.S("Walk, drive", "Marcher, conduire"), T.S("W A S D or arrows", "Z Q S D ou flèches") }, new[] { T.S("Run", "Courir"), T.S("Shift", "Maj") }, new[] { T.S("Jump, handbrake", "Sauter, frein à main"), T.S("Space", "Espace") }, new[] { T.S("Use, get in, talk", "Utiliser, monter, parler"), "E" }, new[] { T.S("Aim, fire", "Viser, tirer"), T.S("Right, left click", "Clic droit, gauche") }, new[] { T.S("Change weapon, reload", "Changer d'arme, recharger"), T.S("Q, R", "A, R") }, new[] { T.S("Phone", "Téléphone"), "Tab" }, new[] { T.S("Map", "Carte"), T.S("M", ", (virgule)") }, new[] { T.S("Change view", "Changer de vue"), "V" }, new[] { T.S("Full screen", "Plein écran"), "F11" }, new[] { T.S("Pause", "Pause"), T.S("Esc", "Échap") } };
            string[][] help = { new[] { T.S("Play with friends", "Jouer avec des amis"), T.S("On the same Wi-Fi: one player opens MENU, Play online, Host on Wi-Fi. The others choose Join with a code. PC, Android and iPhone play together, all on the same version.", "Sur le même Wi-Fi : un joueur ouvre MENU, Play online, Host on Wi-Fi. Les autres choisissent Join with a code. PC, Android et iPhone jouent ensemble, tous avec la même version.") }, new[] { T.S("The game is slow", "Le jeu rame"), T.S("In the game: MENU, then the graphics settings, and lower the quality or the number of people and cars.", "Dans le jeu : MENU, puis les réglages graphiques, et baisse la qualité ou le nombre de passants et de voitures.") }, new[] { T.S("The game does not start", "Le jeu ne se lance pas"), T.S("Here: Settings, then Repair. It downloads the game again and keeps your saved games.", "Ici : Réglages, puis Réparer. Le jeu est retéléchargé et tes parties sont gardées.") } };
            using (var big = Look.F(32, true)) using (var mid = Look.F(18, true)) using (var f = Look.F(16)) using (var line = new Pen(Look.Line))
            {
                y += Look.Write(g, T.S("Default keys", "Touches de départ"), big, Look.Text, x, y, w) + I(4); y += Look.Write(g, T.S("You can change them in the game: MENU, then the keys. A gamepad works too.", "Tu peux les changer dans le jeu : MENU, puis les touches. Une manette marche aussi. Lettres données pour un clavier AZERTY."), f, Look.Soft, x, y, w) + I(12);
                foreach (var k in keys) { Look.Write(g, k[0], f, Look.Soft, x, y, I(330)); Look.Write(g, k[1], f, Look.Text, x + I(340), y, I(380)); y += I(33); g.DrawLine(line, x, y - I(5), x + w, y - I(5)); } y += I(22); foreach (var s in help) { y += Look.Write(g, s[0], mid, Look.Text, x, y, w) + I(2); y += Look.Write(g, s[1], f, Look.Soft, x, y, w) + I(18); }
            }
            return y + I(14);
        }

        // ---- Réglages ----------------------------------------------------------------------
        string[][] rows = new string[0][]; const int First = 88, Step = 66;
        void Settings()
        {
            var p = pages[2]; var old = new List<Control>(); foreach (Control c in p.Controls) old.Add(c); int focus = old.FindIndex(c => c.Focused); p.SuspendLayout(); p.Controls.Clear(); foreach (var c in old) { var gone = c; if (IsHandleCreated) Later(() => gone.Dispose()); else gone.Dispose(); } var l = new List<string[]>(); bool on = job.Installed, free = !busy && game == null;
            Action<string, string, Control[]> row = (a, b, cs) => { int right = I(780); for (int i = cs.Length - 1; i >= 0; i--) { right -= cs[i].Width; cs[i].Location = new Point(right, I(First + l.Count * Step) + (I(Step) - cs[i].Height) / 2); cs[i].AccessibleName = a + (cs[i].Text == "" ? "" : ", " + cs[i].Text); right -= I(10); p.Controls.Add(cs[i]); } l.Add(new[] { a, b }); };
            Func<string, int, bool, Action, Key> key = (n, w, ok, a) => { var k = new Key { Text = n, Font = Look.F(15, true), Size = new Size(I(w), I(40)), Enabled = ok }; k.Click += delegate { a(); }; return k; }; Func<bool, Action<bool>, Switch> flip = (v, a) => { var s = new Switch { Checked = v }; s.CheckedChanged += delegate { a(s.Checked); Keep(); }; return s; };
            row(T.S("Language", "Langue"), T.S("Of the launcher. The game itself is in English.", "Celle du launcher. Le jeu est en anglais."), new Control[] { key(T.Fr ? "English" : "Français", 110, true, () => { prefs.lang = T.Fr ? "en" : "fr"; T.Set(prefs.lang); Keep(); told = ""; Names(); if (!busy) Ready(null); Invalidate(); foreach (var q in pages) q.Invalidate(); }) });
            row(T.S("Update automatically", "Mise à jour automatique"), T.S("Downloads a new version as soon as the launcher opens.", "Télécharge une nouvelle version dès l'ouverture du launcher."), new Control[] { flip(prefs.auto, v => prefs.auto = v) });
            row(T.S("Stay open during the game", "Rester ouvert pendant le jeu"), T.S("Otherwise the launcher closes when you press Play.", "Sinon, le launcher se ferme quand tu appuies sur Jouer."), new Control[] { flip(prefs.stay, v => prefs.stay = v) });
            row(T.S("Install folder", "Dossier d'installation"), on ? job.App : T.S("Choose it before installing: ", "À choisir avant d'installer : ") + job.App, new Control[] { key(T.S("Open", "Ouvrir"), 90, on, () => Folder(job.App)), key(T.S("Change", "Changer"), 100, !on && free, Pick) });
            row(T.S("Saved games", "Parties sauvegardées"), T.S("The copy goes into your Documents. The originals do not move.", "La copie va dans tes Documents. Les originaux ne bougent pas."), new Control[] { key(T.S("Open", "Ouvrir"), 90, true, () => Folder(Saves.Folder)), key(T.S("Copy", "Copier"), 100, true, Copy) });
            row(T.S("Repair the game", "Réparer le jeu"), T.S("Downloads everything again. Your saved games are kept.", "Retélécharge tout. Tes parties sont gardées."), new Control[] { key(T.S("Repair", "Réparer"), 110, on && free && last != null, Get) }); bool fresh = last != null && Installer.Newer(last.launcher, Mine);
            row(fresh ? T.S("A new launcher is out: ", "Nouveau launcher disponible : ") + last.launcher : T.S("Updates and removal", "Mises à jour et désinstallation"), fresh ? T.S("Download it from the project page.", "Télécharge-le depuis la page du projet.") : T.S("Removing the game keeps your saved games.", "Désinstaller le jeu garde tes parties."), new Control[] { fresh ? key(T.S("Download", "Télécharger"), 130, true, () => Go(Web)) : key(T.S("Check now", "Chercher"), 120, free, () => { Open(0); Search(); }), key(T.S("Uninstall", "Désinstaller"), 130, on && free, Drop) });
            rows = l.ToArray(); p.ResumeLayout(); if (focus >= 0 && focus < p.Controls.Count && p.Visible) p.Controls[focus].Focus(); p.Invalidate(); Invalidate();
        }
        void Keep() { try { prefs.Save(Home); } catch (Exception e) { Tell(e.Message); } }
        void Pick() { using (var d = new FolderBrowserDialog { Description = T.S("The game goes into a MarlowBay folder at this place.", "Le jeu ira dans un dossier MarlowBay à cet endroit.") }) { if (d.ShowDialog(this) != DialogResult.OK) return; string was = prefs.folder; try { prefs.folder = Path.Combine(d.SelectedPath, "MarlowBay"); job = Make(); Keep(); told = ""; } catch (Exception e) { prefs.folder = was; job = Make(); Tell(e.Message); } Ready(null); } }
        void Copy() { try { string f = Saves.Backup(Environment.GetEnvironmentVariable("MARLOW_SAVES") ?? Saves.Folder, Path.Combine(Environment.GetEnvironmentVariable("MARLOW_DOCS") ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Marlow Bay")); Tell(T.S("Copied: ", "Copié : ") + f); } catch (Exception e) { Tell(T.Error(e)); } }
        void Drop() { if (MessageBox.Show(this, T.S("Remove Marlow Bay from this PC? Your saved games are kept.", "Retirer Marlow Bay de ce PC ? Tes parties sauvegardées sont gardées."), "Marlow Bay", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return; try { job.Remove(); Ready(null); Tell(T.S("The game is removed.", "Le jeu est retiré.")); } catch (Exception e) { Ready(null); Tell(T.Error(e)); } }
        float Options(Graphics g)
        {
            using (var big = Look.F(32, true)) using (var mid = Look.F(17, true)) using (var f = Look.F(14)) using (var line = new Pen(Look.Line)) using (var one = new StringFormat { Trimming = StringTrimming.EllipsisPath, FormatFlags = StringFormatFlags.NoWrap }) using (var soft = new SolidBrush(Look.Soft))
            {
                Look.Write(g, T.S("Settings", "Réglages"), big, Look.Text, I(40), I(30), I(700)); for (int i = 0; i < rows.Length; i++) { int y = I(First + i * Step); Look.Write(g, rows[i][0], mid, Look.Text, I(40), y + I(10), I(470)); g.DrawString(rows[i][1], f, soft, new RectangleF(I(40), y + I(34), I(480), I(24)), one); g.DrawLine(line, I(42), y + I(Step), I(780), y + I(Step)); }
                Look.Write(g, told, f, Look.Sun, I(40), I(First + rows.Length * Step + 8), I(740));
            }
            return pages[2].Height;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [STAThread]
        static void Main()
        {
            try { SetProcessDPIAware(); } catch (Exception) { /* hors de Windows, pendant les essais */ } bool alone; using (new Mutex(true, "MarlowBayLauncher", out alone)) { if (!alone) return; Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new Window()); }
        }
    }
}
