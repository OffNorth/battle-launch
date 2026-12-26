using System.Threading.Tasks;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>L'autoradio : six stations de musique originale. Le morceau suivant se compose sur un fil à part pendant que l'on écoute le premier.</summary>
    public sealed partial class Radio : Node
    {
        public sealed record Station(string Name, string Style, string Kind, string[] Titles);
        public static readonly Station[] Stations =
        {
            new("Tide FM", "wave", "synthwave", new[] { "Neon Causeway", "Last Ferry Out", "Glass Horizon", "Two Lanes South" }), new("Harbor Lo-Fi", "lofi", "slow beats", new[] { "Rain on Lantern Street", "Cold Noodles", "Third Floor Window", "Sunday Tram" }),
            new("Club 88", "house", "house", new[] { "Copper Ballroom", "Meet Me at Nine", "Velvet Rope", "Lights Up" }), new("Palm Radio", "palm", "island rhythm", new[] { "Pelican Walk", "Salt and Lime", "Slow Tide", "Coconut Telegraph" }),
            new("Blue Lantern", "jazz", "jazz", new[] { "Old Quay Waltz in Four", "Smoke Break", "Margot's Table", "Half Past Late" }), new("Redline", "phonk", "drift phonk", new[] { "Clutch Kick", "Minami Midnight", "Tyre Smoke", "Third Gear Ghost" })
        };
        Game g; AudioStreamPlayer a; Task<byte[]> next; (int st, int song) want = (-1, 0), ready = (-1, 0), playing = (-1, 0); byte[] stock; float left, tell; public float Level { get; private set; }
        public string Song => playing.st < 0 ? "" : Stations[playing.st].Titles[playing.song % Stations[playing.st].Titles.Length]; public bool Sounding => a.Playing && playing.st >= 0; public int Now => playing.st;
        public static Radio Create(Game g) { var r = new Radio { g = g, Name = "Radio" }; r.a = new AudioStreamPlayer { Bus = Sfx.Music, VolumeDb = -80 }; r.AddChild(r.a); g.AddChild(r); return r; }
        /// <summary>Station suivante, puis arrêt, puis la première.</summary>
        public void Next() { if (g.Player.Car == null) return; g.Save.Radio = g.Save.Radio >= Stations.Length - 1 ? -1 : g.Save.Radio + 1; Sfx.Tick(); if (g.Save.Radio < 0) { g.Hud.Toast("Radio off."); return; } var s = Stations[g.Save.Radio]; g.Hud.Toast($"{s.Name}, {s.Kind}"); tell = 0; }
        public override void _Process(double d)
        {
            if (g.Player == null || g.Save == null) return; float dt = (float)d; int st = Mathf.Clamp(g.Save.Radio, -1, Stations.Length - 1); bool on = st >= 0 && g.Player.Car is { Charred: false } && g.Save.VolMusic > .01f; if (on && playing.st != st && want.st != st) Ask(st, (g.Clock.Day * 3 + (int)g.Clock.Hour) % 4);
            if (next is { IsCompleted: true }) { if (next.IsCompletedSuccessfully) { stock = next.Result; ready = want; } else GD.PushError("Radio: " + next.Exception?.InnerException?.Message); next = null; if (ready.st != want.st) stock = null; }
            if (on && stock != null && ready.st == st && (playing.st != st || left <= 0)) Start(); if (playing.st >= 0 && playing.st == st && on) { left -= dt; if (next == null && stock == null && left < 70) Ask(st, playing.song + 1); }
            float to = on && playing.st == st ? 1 : 0; Level = Mathf.MoveToward(Level, to, dt * 1.6f); if (a.Playing) { bool held = Level <= 0; if (a.StreamPaused != held) a.StreamPaused = held; Sfx.Volume(a, Level * (g.Cam.Interior ? .62f : .5f)); }
            if (tell > 0 && (tell -= dt) <= 0 && on) g.Hud.Toast($"{Stations[st].Name}: {Song}");
        }
        void Ask(int st, int song) { if (next != null) { if (want.st == st) return; if (!next.IsCompleted) return; } want = (st, song); stock = null; string style = Stations[st].Style; int seed = song % 4 + 1; next = Task.Run(() => Composer.Write(style, seed)); }
        void Start() { var w = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, Stereo = true, MixRate = Composer.Rate, Data = stock }; left = Composer.Seconds(stock); stock = null; playing = ready; a.Stop(); a.Stream = w; a.StreamPaused = false; a.Play(); Level = 0; tell = .6f; }
    }

    // ---- Volumes par famille ----------------------------------------------------------------------------
    public static partial class Sfx
    {
        public const string Music = "Music", Engines = "Engines", Ambience = "Ambience", Effects = "Effects";
        /// <summary>Un canal par famille de sons, créé au démarrage : chacun a son réglage.</summary>
        public static void Desk() { foreach (string s in new[] { Music, Engines, Ambience, Effects }) if (AudioServer.GetBusIndex(s) < 0) { AudioServer.AddBus(); int i = AudioServer.BusCount - 1; AudioServer.SetBusName(i, s); AudioServer.SetBusSend(i, "Master"); } }
        public static void Mix(SaveData s) { void V(string bus, float v) { int i = bus == "" ? 0 : AudioServer.GetBusIndex(bus); if (i < 0) return; AudioServer.SetBusMute(i, v < .01f); AudioServer.SetBusVolumeDb(i, Mathf.LinearToDb(Mathf.Max(.01f, v * v))); } V("", s.Volume); V(Music, s.VolMusic); V(Engines, s.VolEngine); V(Ambience, s.VolRain); V(Effects, s.VolFx); }
        static AudioStreamWav shower;
        /// <summary>Pluie douce : un souffle grave qui ondule lentement et de petites gouttes éparses, au lieu d'un bruit blanc.</summary>
        public static AudioStreamWav Rain
        {
            get
            {
                if (shower != null) return shower; var r = new Rng(11); int c = Rate * 9, fade = Rate; var d = new float[c]; float a = 0, b = 0, e = 0; for (int i = 0; i < c; i++) { float w = r.Range(-1f, 1f), t = i / (float)Rate; a += (w - a) * .11f; b += (a - b) * .16f; e += (b - e) * .004f; d[i] = (b - e) * 2.1f * (1 + .16f * Mathf.Sin(t * 1.4f) + .1f * Mathf.Sin(t * .8f + 2)); }
                for (int k = 0; k < 330; k++) { int at = r.Range(0, c - Rate / 8); float f = r.Range(500f, 1500f) * Mathf.Tau / Rate, v = r.Range(.012f, .06f), fall = r.Range(55f, 120f); for (int i = 0; i < Rate / 10; i++) { float t = i / (float)Rate; d[at + i] += v * Mathf.Sin(i * f * (1 + t * 2)) * Mathf.Exp(-t * fall) * Mathf.Min(1, i / 12f); } }
                for (int i = 0; i < fade; i++) { float t = i / (float)fade; d[c - fade + i] = d[c - fade + i] * Mathf.Cos(t * Mathf.Pi * .5f) + d[i] * Mathf.Sin(t * Mathf.Pi * .5f); } return shower = Wav(d[fade..], true);
            }
        }
    }

    public sealed partial class Hud
    {
        /// <summary>Réglage des sons : une barre par famille, que l'on tire ou que l'on touche.</summary>
        public void Sounds()
        {
            var s = g.Save; badge = "music"; var box = Open("Sound", "Drag a bar, or touch it where you want it."); page = "sound"; void Line(string n, float v, System.Action<float> set, string id) => Slide(box, n, v, x => { set(x); Sfx.Mix(s); }, id);
            Line("Everything", s.Volume, x => s.Volume = x, "FadeAll"); Line("Music and radio", s.VolMusic, x => s.VolMusic = x, "FadeMusic"); Line("Engines", s.VolEngine, x => s.VolEngine = x, "FadeEngine"); Line("City, nature and weather", s.VolRain, x => s.VolRain = x, "FadeRain"); Line("Voices and effects", s.VolFx, x => s.VolFx = x, "FadeFx");
            box.AddChild(Row("Back", () => { g.SaveNow(false); Settings(); }));
        }
        /// <summary>Densité des rues : moins de monde, c'est aussi moins de travail pour l'appareil.</summary>
        public void Streets()
        {
            var s = g.Save; badge = "people"; var box = Open("People and traffic", "Fewer of them also makes the game run lighter."); page = "streets"; void Set() => g.Quality.Share(s.People, s.Traffic);
            Slide(box, "Pedestrians", s.People, x => { s.People = x; Set(); }, "FadePeople"); Slide(box, "Drivers", s.Traffic, x => { s.Traffic = x; Set(); }, "FadeTraffic"); box.AddChild(Row("Back", () => { g.SaveNow(false); Settings(); }));
        }
        /// <summary>Distance d'affichage : jusqu'où la ville est dessinée en détail.</summary>
        public void Distance()
        {
            var s = g.Save; float low = Quality.Shortest, high = Quality.Longest; string Say() => s.View > 0 ? $"{g.World.Radius:0} m" : $"{g.World.Radius:0} m, automatic"; badge = "gear"; var box = Open("Render distance", "How far the city is drawn in full detail. Shorter runs lighter, with a soft haze on the horizon. Longer looks better and needs a stronger " + Pc.Device + "."); page = "distance"; Label l = null;
            void Set() => g.Quality.Reach(s.View, g.World, g.Cam, g.Env); void Leave() { if (g.World.Radius > g.Quality.Near * 1.05f) Trial.Begin(s.Quality); g.SaveNow(false); Settings(); }
            l = Slide(box, Say(), Mathf.Clamp((g.World.Radius - low) / (high - low), 0, 1), x => { s.View = Mathf.Round((low + x * (high - low)) / 10) * 10; Set(); l.Text = Say(); }, "FadeView"); box.AddChild(Row("Automatic: follows the graphics level", () => { s.View = 0; Set(); Distance(); })); box.AddChild(Row("Back", Leave));
        }
        Label Slide(Container box, string name, float v, System.Action<float> set, string id) { var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 18); var l = new Label { Text = name, CustomMinimumSize = new Vector2(280, 74), VerticalAlignment = VerticalAlignment.Center }; l.AddThemeFontSizeOverride("font_size", 30); l.AddThemeColorOverride("font_color", Ink); h.AddChild(l); h.AddChild(new Fader { Value = v, Name = id, CustomMinimumSize = new Vector2(620, 74), Set = x => { set(x); } }); box.AddChild(h); return l; }
    }
    /// <summary>Curseur de volume, assez grand pour le pouce.</summary>
    public sealed partial class Fader : Control
    {
        public float Value; public System.Action<float> Set; bool held;
        public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b) { held = b.Pressed; if (held) To(b.Position.X); else Sfx.Tick(); } else if (e is InputEventMouseMotion m && held) To(m.Position.X); }
        void To(float x) { Value = Mathf.Round(Mathf.Clamp((x - 20) / (Size.X - 140), 0, 1) * 20) / 20; Set?.Invoke(Value); QueueRedraw(); }
        public override void _Draw() { float w = Size.X - 140, y = Size.Y * .5f, x = 20 + w * Value; DrawStyleBox(Ui.Box(new Color(1, 1, 1, .14f), 9), new Rect2(20, y - 9, w, 18)); if (Value > 0) DrawStyleBox(Ui.Box(Hud.Amber, 9), new Rect2(20, y - 9, Mathf.Max(18, w * Value), 18)); DrawCircle(new Vector2(x, y), 21, Colors.White); DrawString(Ui.Bold, new Vector2(w + 52, y + 10), Value < .01f ? "Off" : $"{Value * 100:0}%", HorizontalAlignment.Left, -1, 28, Hud.Ink); }
    }
}
