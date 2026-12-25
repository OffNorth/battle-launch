using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Écran d'accueil (histoire ou en ligne) et téléphone du personnage.</summary>
    public sealed partial class Hud
    {
        bool home; /// <summary>L'écran d'accueil attend un choix.</summary>
        public bool AtHome => home;
        /// <summary>Écran d'accueil, devant la ville : on y revient en fermant ses sous-menus.</summary>
        public void Title()
        {
            g.Boarding.Finish(); home = true; bool fresh = !g.Save.Made && g.Save.MissionsDone.Count == 0; Open("", ""); page = "home"; foreach (var c in menu.GetChildren()) c.QueueFree(); ((ColorRect)menu).Color = Colors.Transparent; menu.AddChild(new Turner { G = g });
            var shade = new TextureRect { Texture = new GradientTexture2D { Gradient = new Gradient { Offsets = new[] { 0f, .42f, .7f }, Colors = new[] { new Color(.03f, .07f, .1f, .93f), new Color(.03f, .07f, .1f, .72f), new Color(.03f, .07f, .1f, 0) } }, Width = 256, Height = 8 }, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore }; menu.AddChild(shade); shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var v = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }; v.AddThemeConstantOverride("separation", 14); menu.AddChild(v); v.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.LeftWide); v.OffsetLeft = 130; v.OffsetRight = 760; void L(string s, Font f, int size, Color c) { var l = new Label { Text = s }; l.AddThemeFontOverride("font", f); l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", c); v.AddChild(l); }
            L("MARLOW BAY", Ui.Bold, 104, Ink); L(fresh ? "A whole city, and nobody knows you yet." : $"Day {g.Save.Day}, ${g.Save.Money + g.Save.Bank:N0}, {g.Save.MissionsDone.Count} jobs done", Ui.Regular, 30, Ui.Dim); v.AddChild(new Control { CustomMinimumSize = new Vector2(0, 26) });
            void B(string s, string pic, Action a, bool lead = false) => v.AddChild(Row(s, a, pic, lead)); void Play() { home = false; Close(); g.Cam.Snap(g.Player); }
            if (fresh) B("Start your story", "play", () => { Play(); Dresser.Open(g, Dresser.Place.New, "Body"); }, true); else B("Continue your story", "play", Play, true); B("Play online", "people", OnlineMenu); if (!fresh) B("Character", "eye", () => { Play(); Dresser.Open(g, Dresser.Place.Home, "Body"); }); B("Settings", "gear", Settings); if (!fresh) B("New game", "restart", Restart); if (Pc.On) B("Quit", "exit", () => { g.SaveNow(false); g.Shut(); });
        }
        void Restart() => Open("New game", "This erases your progress on this " + Pc.Device + ".", ("Erase and restart", g.NewGame), ("Keep playing", Close));
        /// <summary>Retour à l'accueil depuis la partie : on enregistre, et on quitte le jeu en ligne.</summary>
        void Homeward() { g.SaveNow(false); if (g.Online.On) g.Online.Leave(null); Title(); }

        /// <summary>Tourne lentement autour du personnage derrière l'écran d'accueil.</summary>
        sealed partial class Turner : Control
        {
            public Game G; float a = 205; public override void _Ready() { ProcessMode = ProcessModeEnum.Always; MouseFilter = MouseFilterEnum.Ignore; }
            public override void _Process(double d) { if (!IsInstanceValid(G.Player) || G.Player.Car != null) return; a += (float)d * 3.2f; G.Player.Look.Visible = true; var o = G.Player.GetGlobalTransformInterpolated().Origin + Vector3.Up * 1.25f; var rot = U.Eul(7, a); var back = rot * Vector3.Back; float far = 4.6f; if (U.Ray(G.Player, o, o + back * (far + .3f), U.World, out var hit)) far = Mathf.Max(1.4f, o.DistanceTo(hit) - .35f); G.Cam.GlobalTransform = new Transform3D(rot, o + back * far - rot * Vector3.Right * far * .32f); }
        }

        // ---- Téléphone ---------------------------------------------------------------------------------
        /// <summary>Le téléphone : une grille d'applications, toutes branchées sur le jeu.</summary>
        public void Phone()
        {
            Open("", ""); page = "phone"; foreach (var c in menu.GetChildren()) c.QueueFree(); var mid = new CenterContainer(); menu.AddChild(mid); mid.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); var shell = new PanelContainer { CustomMinimumSize = new Vector2(700, 0) }; var st = Ui.Box(new Color(.04f, .075f, .1f, .98f), 54, new Color(.62f, .68f, .7f, .55f), 5, 24); st.SetContentMarginAll(38); st.ContentMarginTop = 26; shell.AddThemeStyleboxOverride("panel", st); mid.AddChild(shell); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 22); shell.AddChild(v);
            var bar = new HBoxContainer(); v.AddChild(bar); void L(Node on, string s, int size, Color c, HorizontalAlignment a) { var l = new Label { Text = s, HorizontalAlignment = a, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; l.AddThemeFontOverride("font", Ui.Bold); l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", c); on.AddChild(l); } L(bar, $"{(int)g.Clock.Hour:00}:{(int)(g.Clock.Hour % 1 * 60):00}", 32, Ink, HorizontalAlignment.Left); L(bar, g.InOnlineLife ? "Online life" : "Day " + g.Clock.Day, 24, Ui.Dim, HorizontalAlignment.Center); L(bar, $"${g.Save.Money:N0}", 32, Amber, HorizontalAlignment.Right);
            var grid = new GridContainer { Columns = 4 }; grid.AddThemeConstantOverride("h_separation", 20); grid.AddThemeConstantOverride("v_separation", 18); v.AddChild(grid); void App(string name, string pic, int rgb, Action a) { var b = new Button { FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(141, 152), Name = "App" + name }; foreach (var k in new[] { "normal", "hover", "pressed" }) b.AddThemeStyleboxOverride(k, Ui.Box(new Color(1, 1, 1, k == "normal" ? 0 : k == "hover" ? .06f : .16f), 22)); var tile = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore, Position = new Vector2(23, 8), Size = new Vector2(95, 95) }; tile.AddThemeStyleboxOverride("panel", Ui.Box(Art.Rgb(rgb), 26)); b.AddChild(tile); var i = new IconView { Name3 = pic, R = 27, Tone = Colors.White, MouseFilter = Control.MouseFilterEnum.Ignore }; tile.AddChild(i); i.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); var t = new Label { Text = name, HorizontalAlignment = HorizontalAlignment.Center, Position = new Vector2(0, 108), Size = new Vector2(141, 34), MouseFilter = Control.MouseFilterEnum.Ignore }; t.AddThemeFontOverride("font", Ui.Bold); t.AddThemeFontSizeOverride("font_size", 23); t.AddThemeColorOverride("font_color", Ink); b.AddChild(t); b.Pressed += a; grid.AddChild(b); }
            App("Map", "map", 0x2F8F6B, BigMap); App("Cab", "cab", 0xC98A1B, Cab); App("Jobs", "start", 0x3D7FC1, JobsPage); if (g.InOnlineLife) App("Crew jobs", "star", 0xB0453A, g.Online.On ? Lobby : OnlineMenu); else App("Heists", "star", 0xB0453A, () => { if (g.Duty == null) g.Heists.Board(); }); App("Going out", "race", 0x7A5BC4, Outings); App("Garage", "garage", 0x4E6472, Fleet); App("Bank", "coin", 0x2D7D8E, Balance); App("Bag", "cart", 0x9A6A3A, Bag); App("People", "heart", 0xC24D73, Contacts); App("News", "news", 0x56606B, News); App("Me", "people", 0x3C9AA6, StoryPage); App("Settings", "gear", 0x5B6770, Settings);
            var foot = Row("Put away", Close, "back"); foot.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; v.AddChild(foot);
        }
        string Far(P2 p) { float d = P2.Distance(p, g.Player.Pos); return d < 1000 ? $"{d:0} m" : $"{d / 1000:0.0} km"; }
        (string, Action) Way(string name, P2 at) => ($"{name}  {Far(at)}", () => { g.Pin = at; Close(); Toast("Route set: " + name); });
        void JobsPage() { var l = g.InOnlineLife || g.Engaged ? new() : g.Missions.Where(g.Available).OrderBy(m => m.Kind != MissionKind.Main).ThenBy(m => P2.Distance(m.Start, g.Player.Pos)).Take(9).Select(m => Way(m.Title, m.Start)).ToList(); if (g.RandomEvent != null && !g.Engaged) l.Insert(0, Way("Someone in need", g.RandomEvent.Start)); string t = g.Engaged ? "Finish what you started first." : g.InOnlineLife ? "Story jobs wait in your story. Online, look at crew jobs." : l.Count == 0 ? "You did everything there was to do. The city is yours." : "Pick one to get a route."; l.Add(("Back", Phone)); badge = "start"; Open("Jobs", t, l.ToArray()); }
        void Outings() { var l = Racing.Courses.Where(c => c.Fee > 0).Select(c => Way(c.Name, c.Desk)).ToList(); l.Add(Way("Ebisu Minami drift", Drifting.Desk)); if (g.Around.On == Happenings.Kind.Meet) l.Insert(0, Way("Car meet, right now", g.Around.At)); foreach (var k in new[] { LotKind.Casino, LotKind.Nightclub, LotKind.Cinema, LotKind.Restaurant, LotKind.Beach }) if (g.City.Nearest(k, g.Player.Pos) is { } x) l.Add(Way(x.Name, x.Curb)); l.Add(("Back", Phone)); badge = "race"; Open("Going out", "Racing, drifting, eating or dancing: pick a place to get a route.", l.ToArray()); }
        void Fleet() { var l = new List<(string, Action)>(); foreach (var o in g.Save.Vehicles) { var s = Catalog.Vehicle(o.Id); l.Add(($"{s.Name}  class {Tuning.Class(Tuning.Rating(Tuning.Apply(s, o.Parts ?? Tuning.Clean(s, null)), Tuning.Sheet(o.Parts ?? Tuning.Clean(s, null)), 1 + o.Engine * .1f))}", Fleet)); } if (g.City.Nearest(LotKind.Garage, g.Player.Pos) is { } x) l.Add(Way(x.Name, x.Curb)); if (g.City.Nearest(LotKind.Dealership, g.Player.Pos) is { } y) l.Add(Way(y.Name, y.Curb)); l.Add(("Back", Phone)); badge = "garage"; Open("Garage", g.Save.Vehicles.Count == 0 ? "You do not own a vehicle yet." : "Your vehicles wait at any garage.", l.ToArray()); }
        void Balance() { var s = g.Save; var l = new List<(string, Action)>(); if (g.City.Nearest(LotKind.Bank, g.Player.Pos) is { } x) l.Add(Way(x.Name, x.Curb)); l.Add(("Back", Phone)); badge = "coin"; Open("Bank", $"In your pocket: ${s.Money:N0}\nAccount: ${s.Bank:N0}, earning 1% a day (up to $500)\nPlaces you own: {(s.Properties.Count == 0 ? "none" : string.Join(", ", s.Properties.Select(p => Catalog.Property(p).Name)))}\nA teller moves money in and out.", l.ToArray()); }
        void Bag() { var s = g.Save; var l = new List<(string, Action)>(); foreach (var w in s.Weapons) { var o = w; var a = Arsenal.Of(o.Id); l.Add(($"{a.Name}  {(s.Weapon == o.Id ? "in hand, " : "")}{o.Loaded + o.Ammo} rounds", () => { if (g.InOnlineLife || g.Player.Car == null) g.Guns.Equip(s.Weapon == o.Id ? "" : o.Id); Bag(); })); } l.Add(("Back", Phone)); badge = "cart"; Open("Bag", $"Food {s.Food:0}%, rest {s.Rest:0}%, health {g.Player.Health:0}%.\n{(s.Weapons.Count == 0 ? "No weapons on you." : "Choose what you hold.")} {s.Wardrobe.Count + s.Outfits.Count} clothes at home.", l.ToArray()); }
        void StoryPage() { if (g.InOnlineLife) { ProfilePage(); return; } var s = g.Save; string Lap(float t) => t <= 0 ? "none yet" : $"{(int)t / 60}:{t % 60:00.00}"; badge = "people"; Open("Me", $"Jobs done: {s.MissionsDone.Count} of {g.Missions.Count}. Heists pulled off: {s.HeistsDone}.\nTide markers: {s.Markers.Count} of {g.City.TideMarkers.Count}. Races won: {s.RacesWon}.\nBest lap on the circuit: {Lap(s.BestLap)}. Best lap at Minami: {Lap(s.LapMinami)}.\nBest drift: {s.BestDrift:N0}. Best run at Minami: {s.BestMinami:N0}. Championships won: {s.DriftCups}.", ("People I know", Contacts), ("Back", Phone)); }
    }
    public sealed partial class MiniMap
    {
        /// <summary>Un appui sur la grande carte y pose un repère, un second au même endroit l'enlève.</summary>
        public override void _GuiInput(InputEvent e)
        {
            if (Wide <= 0 || e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } b) return; float k = Size.X / Wide; var d = (b.Position - Size / 2) / k; var p = new P2((Map.MinX + Map.MaxX) * .5f + d.X, (Map.MinZ + Map.MaxZ) * .5f - d.Y); G.Pin = G.Pin is { } old && P2.Distance(old, p) < 60 ? null : p; Sfx.Tick(); QueueRedraw();
        }
    }
    public sealed partial class Game
    {
        /// <summary>Repère posé sur la carte ou depuis le téléphone ; il s'efface à l'arrivée.</summary>
        public P2? Pin; void Arrive() { if (Pin is { } p && P2.Distance(p, Player.Pos) < 22) { Pin = null; Hud.Toast("You have arrived."); } }
        public void Shut() { Trial.End(); SaveFile.Flush(); GetTree().Quit(); }
    }
}
