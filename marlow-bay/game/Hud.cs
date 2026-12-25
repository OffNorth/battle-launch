using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Commandes tactiles à plusieurs doigts : chaque doigt garde le rôle du point où il s'est posé.</summary>
    public sealed partial class TouchPad : Control
    {
        public sealed class Key { public string Name, Label; public Vector2 Off; public float R; public int Mode; public Action Press; public bool Down; public bool Shown = true; }
        public Hud H; public bool Driving; public Vector2 Stick, Look; public readonly List<Key> Keys = new(); readonly Dictionary<int, object> fingers = new(); static readonly object StickRole = new(), LookRole = new(); Vector2 StickAt => new(250, Size.Y - 240); const float StickR = 160;
        public Key this[string n] => Keys.Find(k => k.Name == n); Vector2 At(Key k) => Size - k.Off; bool Live(Key k) => k.Shown && (k.Mode == 0 || k.Mode == (Driving ? 2 : 1));
        public void Add(string n, float x, float y, float r, int mode, Action press = null) => Keys.Add(new Key { Name = n, Label = n, Off = new Vector2(x, y), R = r, Mode = mode, Press = press });
        public void Reset() { fingers.Clear(); Stick = Look = Vector2.Zero; foreach (var k in Keys) k.Down = false; QueueRedraw(); }
        public override void _Input(InputEvent e)
        {
            if (H.MenuOpen) return;
            if (e is InputEventScreenTouch t)
            {
                var p = t.Position - GlobalPosition; if (!t.Pressed) { if (fingers.Remove(t.Index, out var r)) { if (r is Key k) k.Down = fingers.ContainsValue(k); else if (r == StickRole) Stick = Vector2.Zero; QueueRedraw(); } return; }
                foreach (var k in Keys) if (Live(k) && p.DistanceTo(At(k)) < k.R * 1.12f) { fingers[t.Index] = k; k.Down = true; k.Press?.Invoke(); QueueRedraw(); return; } if (p.X < Size.X * .4f && p.Y > Size.Y * .4f) { fingers[t.Index] = StickRole; Move(p); } else fingers[t.Index] = LookRole;
            }
            else if (e is InputEventScreenDrag d && fingers.TryGetValue(d.Index, out var role)) { if (role == StickRole) Move(d.Position - GlobalPosition); else if (role == LookRole) Look += d.Relative; }
        }
        void Move(Vector2 p) { var v = (p - StickAt) / StickR; v.Y = -v.Y; Stick = v.LimitLength(1); if (Stick.Length() < .12f) Stick = Vector2.Zero; QueueRedraw(); }
        public override void _Draw()
        {
            var f = Hud.Bold; DrawCircle(StickAt, StickR, Hud.Panel, true, -1, true); DrawArc(StickAt, StickR, 0, Mathf.Tau, 48, new Color(1, 1, 1, .28f), 3, true); DrawCircle(StickAt + new Vector2(Stick.X, -Stick.Y) * StickR * .7f, 64, new Color(1, 1, 1, .5f), true, -1, true);
            foreach (var k in Keys) { if (!Live(k)) continue; var p = At(k); DrawCircle(p, k.R, k.Down ? new Color(1, .74f, .3f, .85f) : Hud.Panel, true, -1, true); DrawArc(p, k.R, 0, Mathf.Tau, 40, new Color(1, 1, 1, .28f), 3, true); int fs = k.Label.Length > 5 ? 25 : 30; DrawString(f, p + new Vector2(-k.R, fs * .36f), k.Label, HorizontalAlignment.Center, k.R * 2, fs, k.Down ? new Color(.1f, .12f, .14f) : Hud.Ink); }
        }
    }

    /// <summary>Mini-carte : nord en haut, centrée sur le joueur.</summary>
    public sealed partial class MiniMap : Control
    {
        readonly List<Vector2> line = new();
        const float Cell = 6; const int W = 700, H = 524; public Game G; Texture2D tex; System.Threading.Tasks.Task<byte[]> job; public float Wide; public void Share(MiniMap o) { tex = o.tex; job = o.job; places = o.places; ClipContents = true; }
        List<(string, P2)> places = new();
        /// <summary>Fond de carte (relief, eau, ville) calculé en arrière-plan ; les rues et les bâtiments sont tracés par-dessus.</summary>
        public void Build()
        {
            ClipContents = true; job = System.Threading.Tasks.Task.Run(() =>
            {
                var px = new byte[W * H * 3]; System.Threading.Tasks.Parallel.For(0, H, y =>
                {
                    for (int x = 0; x < W; x++) { var p = new P2(Map.MinX + (x + .5f) * Cell, Map.MinZ + (y + .5f) * Cell); float h = Map.Terrain(p), water = Map.WaterLevel(p); var d = City.DistrictAt(p); Map.River.Project(p, out float s, out float off); int c = h < water || Mathf.Abs(off) < Map.RiverHalf(s) - 3 && s > 1 && s < Map.River.Length - 1 ? 0x2C5F70 : City.OnBeach(p) ? 0xD8C79A : d is District.Countryside or District.River or District.Greens || City.PlaceName(p) != City.DistrictName(d) ? 0x6F8A5A : d is District.Residential or District.Villas or District.Campus ? 0x5F7560 : 0x4A5A60; float k = 1; if (h > water) { var e = new P2(9, -9); k = 1 + Mathf.Clamp((Map.Relief(p + e) - Map.Relief(p - e)) * -.028f, -.28f, .28f) + Mathf.Clamp(h / 300, 0, .3f); } int i = ((H - 1 - y) * W + x) * 3; for (int q = 0; q < 3; q++) px[i + q] = (byte)Mathf.Clamp((c >> (16 - q * 8) & 255) * k, 0, 255); }
                }); return px;
            });
            var sum = new Dictionary<string, (P2 at, int n)>(); for (float z = Map.MinZ + 60; z < Map.MaxZ; z += 90) for (float x = Map.MinX + 60; x < Map.MaxX; x += 90) { var p = new P2(x, z); string n = City.PlaceName(p); sum.TryGetValue(n, out var v); sum[n] = (v.at + p, v.n + 1); }
            foreach (var (n, v) in sum) if (v.n > 1) places.Add((n, v.at * (1f / v.n)));
        }
        static Color Ink(Road r) => r.Class switch { RoadClass.Highway or RoadClass.Ramp => Art.Rgb(0xE0A030), RoadClass.Track => Art.Rgb(0xB59B6E), _ => Art.Rgb(0xE9E6DB) };
        public override void _Draw()
        {
            if (tex == null && job is { IsCompletedSuccessfully: true }) tex = ImageTexture.CreateFromImage(Image.CreateFromData(W, H, false, Image.Format.Rgb8, job.Result));
            float view = Wide > 0 ? Wide : G.Player.Car != null ? 420 : 260, k = Size.X / view; var me = Wide > 0 ? new P2((Map.MinX + Map.MaxX) * .5f, (Map.MinZ + Map.MaxZ) * .5f) : G.Player.Pos; var mid = Size / 2; Vector2 To(P2 p) => mid + new Vector2(p.X - me.X, me.Z - p.Z) * k; DrawRect(new Rect2(Vector2.Zero, Size), Art.Rgb(0x2C5F70)); if (tex != null) DrawTextureRect(tex, new Rect2(To(new P2(Map.MinX, Map.MinZ + H * Cell)), new Vector2(W, H) * Cell * k), false);
            float far = Mathf.Max(Size.X, Size.Y) / k * .5f + 30; bool Near(P2 a, float m) => Mathf.Abs(a.X - me.X) < far + m && Mathf.Abs(a.Z - me.Z) < far + m;
            if (Wide == 0) foreach (var l in G.City.Lots) if (Near(l.Center, 30) && l.Kind != LotKind.Beach) { float a = l.W * .5f, b = l.D * .5f; DrawColoredPolygon(new[] { To(l.At(-a, -b)), To(l.At(a, -b)), To(l.At(a, b)), To(l.At(-a, b)) }, l.Open ? Art.Rgb(0x6F9A5A) : Art.Rgb(0x8C9CA0)); }
            for (int pass = 0; pass < 2; pass++) foreach (var r in Map.Roads) if (r.Class >= RoadClass.Ramp == (pass == 1))
            {
                if (Wide > 0 && r.Class == RoadClass.Lane) continue; int step = Wide > 0 ? 6 : 2; line.Clear(); void Flush() { if (line.Count > 1) DrawPolyline(line.ToArray(), Ink(r), Mathf.Max(Wide > 0 ? 1.6f : 2, r.Half * 2 * k)); line.Clear(); }
                for (int i = 0; ; i += step) { if (i >= r.P.Length) i = r.P.Length - 1; if (Near(r.P[i], 25)) line.Add(To(r.P[i])); else Flush(); if (i == r.P.Length - 1) break; } Flush();
            }
            void Blip(P2 p, Color c, float s, bool edge) { var d = new Vector2(p.X - me.X, me.Z - p.Z) * k; if (edge) { float m = Mathf.Max(Mathf.Abs(d.X), Mathf.Abs(d.Y)) / (mid.X - 14); if (m > 1) d /= m; } DrawCircle(mid + d, s + 2, new Color(.05f, .1f, .12f)); DrawCircle(mid + d, s, c); }
            if (G.Law.State != LawState.Clear) foreach (var c in G.Police.Cars) if (IsInstanceValid(c.V)) Blip(c.V.Pos, new Color(.3f, .55f, 1), 7, false); var t = G.Runner.Target;
            if (t != null) Blip(t.Value, new Color(.2f, .95f, .82f), 10, true); else if (G.Runner.Active == null) { var main = G.NextMain(); foreach (var m in G.Missions) if (m.Kind != MissionKind.Main && G.Available(m)) Blip(m.Start, m.Kind == MissionKind.Side ? new Color(.56f, .85f, .35f) : new Color(1, .42f, .24f), 7, false); if (G.RandomEvent != null) Blip(G.RandomEvent.Start, Colors.White, 8, true); if (main != null) Blip(main.Start, Hud.Amber, 10, true); }
            var here = Wide > 0 ? mid + new Vector2(G.Player.Pos.X - me.X, me.Z - G.Player.Pos.Z) * k : mid; if (Wide > 0) foreach (var (n, at) in places) { DrawStringOutline(Hud.Bold, To(at) - new Vector2(150, 0), n, HorizontalAlignment.Center, 300, 20, 7, new Color(.05f, .1f, .12f, .85f)); DrawString(Hud.Bold, To(at) - new Vector2(150, 0), n, HorizontalAlignment.Center, 300, 20, new Color(1, .95f, .8f)); } DrawSetTransform(here, Mathf.DegToRad(G.Player.Heading)); DrawColoredPolygon(new[] { new Vector2(0, -15), new Vector2(10, 11), new Vector2(0, 5), new Vector2(-10, 11) }, Colors.White); DrawSetTransform(Vector2.Zero); DrawRect(new Rect2(Vector2.Zero, Size), new Color(.06f, .12f, .15f), false, 6);
        }
    }

    /// <summary>Interface construite par code : commandes, tableau de bord, carte, menus.</summary>
    public sealed partial class Hud : CanvasLayer
    {
        public static readonly Color Panel = new(.06f, .12f, .15f, .6f), Amber = new(1, .75f, .3f), Ink = new(.95f, .95f, .9f); static Font bold; public static Font Bold => bold ??= new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = .7f };
        Game g; Control root, menu; public TouchPad Pad; MiniMap map; Label info, goal, toast, banner, say, speed; ColorRect health, heat, fade; string action = ""; float promptT, toastT, bannerT, sayT, fadeT; readonly Queue<string> toasts = new(); public bool MenuOpen => menu != null; public string Action => action;

        public static Hud Create(Game g) { var h = new Hud { g = g, Name = "Hud", ProcessMode = ProcessModeEnum.Always }; g.AddChild(h); h.Build(); return h; }
        Label Text(Control.LayoutPreset at, Vector2 pos, Vector2 size, int fs, HorizontalAlignment al, bool bold = false)
        {
            var l = new Label { HorizontalAlignment = al, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = size }; l.AddThemeFontSizeOverride("font_size", fs); l.AddThemeColorOverride("font_color", Ink); l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, .75f)); l.AddThemeConstantOverride("outline_size", fs / 5); if (bold) l.AddThemeFontOverride("font", Bold); Put(l, at, pos, size); return l;
        }
        void Put(Control c, Control.LayoutPreset at, Vector2 pos, Vector2 size) { root.AddChild(c); c.SetAnchorsPreset(at); float ax = c.AnchorLeft, ay = c.AnchorTop; c.OffsetLeft = pos.X - ax * size.X; c.OffsetTop = pos.Y - ay * size.Y; c.OffsetRight = c.OffsetLeft + size.X; c.OffsetBottom = c.OffsetTop + size.Y; }
        ColorRect Bar(float y, float w, float h, Color c) { var r = new ColorRect { Color = c, MouseFilter = Control.MouseFilterEnum.Ignore }; Put(r, Control.LayoutPreset.TopLeft, new Vector2(40, y), new Vector2(w, h)); return r; }
        void Build()
        {
            root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; AddChild(root); root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); Fit(); GetViewport().SizeChanged += Fit;
            Pad = new TouchPad { H = this, MouseFilter = Control.MouseFilterEnum.Ignore }; root.AddChild(Pad); Pad.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); Pad.Add("JUMP", 180, 180, 92, 1, () => g.Input.Jump()); Pad.Add("RUN", 390, 140, 76, 1); Pad.Add("GAS", 180, 190, 104, 2); Pad.Add("BRAKE", 400, 150, 82, 2); Pad.Add("DRIFT", 405, 335, 64, 2); Pad.Add("VIEW", 110, 560, 56, 2, () => g.Input.Cam()); Pad.Add("USE", 190, 405, 82, 0, () => g.Input.Use());
            map = new MiniMap { G = g, MouseFilter = Control.MouseFilterEnum.Ignore }; map.Build(); Put(map, Control.LayoutPreset.TopLeft, new Vector2(36, 30), new Vector2(300, 300));
            Bar(344, 296, 14, Panel); health = Bar(344, 296, 14, new Color(.45f, .8f, .45f)); heat = Bar(364, 0, 12, new Color(1, .42f, .2f)); info = Text(Control.LayoutPreset.TopRight, new Vector2(-180, 26), new Vector2(760, 100), 34, HorizontalAlignment.Right); goal = Text(Control.LayoutPreset.CenterTop, new Vector2(0, 30), new Vector2(760, 120), 34, HorizontalAlignment.Center);
            toast = Text(Control.LayoutPreset.TopLeft, new Vector2(40, 390), new Vector2(520, 110), 28, HorizontalAlignment.Left); banner = Text(Control.LayoutPreset.Center, new Vector2(0, -190), new Vector2(1300, 160), 62, HorizontalAlignment.Center, true); banner.AddThemeColorOverride("font_color", Amber); say = Text(Control.LayoutPreset.CenterBottom, new Vector2(0, -130), new Vector2(860, 100), 34, HorizontalAlignment.Center); speed = Text(Control.LayoutPreset.CenterBottom, new Vector2(0, -26), new Vector2(400, 80), 56, HorizontalAlignment.Center, true);
            var m = new Button { Text = "MENU", FocusMode = Control.FocusModeEnum.None }; Style(m, 24, 50); m.Pressed += PauseMenu; Put(m, Control.LayoutPreset.TopRight, new Vector2(-34, 28), new Vector2(124, 92)); fade = new ColorRect { Color = Colors.Transparent, MouseFilter = Control.MouseFilterEnum.Ignore }; AddChild(fade); fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        }
        /// <summary>Évite les encoches et coins arrondis de l'écran.</summary>
        void Fit()
        {
            if (!OS.HasFeature("mobile")) return; var win = (Vector2)DisplayServer.WindowGetSize(); var safe = DisplayServer.GetDisplaySafeArea(); if (win.X < 1 || safe.Size.X < 1) return; var k = GetViewport().GetVisibleRect().Size / win; root.OffsetLeft = safe.Position.X * k.X; root.OffsetTop = safe.Position.Y * k.Y; root.OffsetRight = -Mathf.Max(0, win.X - safe.End.X) * k.X; root.OffsetBottom = -Mathf.Max(0, win.Y - safe.End.Y) * k.Y;
        }
        static void Style(Button b, int fs, int radius) { StyleBoxFlat S(Color c) { var s = new StyleBoxFlat { BgColor = c }; s.SetCornerRadiusAll(radius); s.SetContentMarginAll(10); return s; } b.AddThemeStyleboxOverride("normal", S(radius > 30 ? Panel : new Color(.14f, .27f, .31f))); b.AddThemeStyleboxOverride("hover", S(new Color(.18f, .34f, .39f))); b.AddThemeStyleboxOverride("pressed", S(new Color(.75f, .5f, .15f))); b.AddThemeFontSizeOverride("font_size", fs); b.AddThemeColorOverride("font_color", Ink); }

        public void ReadInput(TouchState s)
        {
            bool car = g.Player.Car != null; if (Pad.Driving != car) { Pad.Driving = car; Pad.QueueRedraw(); } if (AutoTest.Driving) return; s.Look += Pad.Look; Pad.Look = Vector2.Zero; s.Move = Pad.Stick; s.Run = Pad["RUN"].Down; s.Steer = Pad.Stick.X; s.Gas = Pad["GAS"].Down; s.Brake = Pad["BRAKE"].Down; s.Handbrake = Pad["DRIFT"].Down; if (OS.HasFeature("mobile")) return;
            float X(Godot.Key a, Godot.Key b) => (Input.IsPhysicalKeyPressed(b) ? 1 : 0) - (Input.IsPhysicalKeyPressed(a) ? 1 : 0); var k = new Vector2(X(Godot.Key.A, Godot.Key.D), X(Godot.Key.S, Godot.Key.W)); if (k != Vector2.Zero) { s.Move = k; s.Steer = k.X; s.Gas |= k.Y > 0; s.Brake |= k.Y < 0; } s.Run |= Input.IsPhysicalKeyPressed(Godot.Key.Shift); s.Handbrake |= Input.IsPhysicalKeyPressed(Godot.Key.Space);
        }
        public override void _UnhandledKeyInput(InputEvent e) { if (e is not InputEventKey { Pressed: true, Echo: false } k) return; if (k.PhysicalKeycode == Godot.Key.Escape) PauseMenu(); else if (menu == null) { if (k.PhysicalKeycode == Godot.Key.Space) g.Input.Jump(); if (k.PhysicalKeycode == Godot.Key.E) g.Input.Use(); if (k.PhysicalKeycode == Godot.Key.V) g.Input.Cam(); } }
        int frame;
        public override void _Process(double d)
        {
            if (g.Player == null || goal == null) return; float dt = (float)d; if ((promptT -= dt) <= 0) { promptT = .12f; action = g.Prompt(); var u = Pad["USE"]; if (u.Label != action || u.Shown != (action != "")) { u.Label = action; u.Shown = action != ""; Pad.QueueRedraw(); } } int h = (int)g.Clock.Hour, m = (int)((g.Clock.Hour - h) * 60); info.Text = $"${g.Save.Money:N0}\nDay {g.Clock.Day}  {h:00}:{m:00}  {Where(g.Player.Pos)}";
            health.Size = new Vector2(296 * g.Player.Health / 100, 14); heat.Size = new Vector2(58 * g.Law.Heat, 12); heat.Visible = g.Law.Heat > 0; heat.Color = g.Law.State == LawState.Searching && Time.GetTicksMsec() / 400 % 2 == 0 ? new Color(1, .8f, .6f) : new Color(1, .42f, .2f); var r = g.Runner;
            goal.Text = r.Active == null ? "" : r.Step.Text + (r.Step.Kind == StepKind.Race ? $"  ({r.GateIndex + 1}/{r.Step.Gates.Length})" : "") + (r.Step.Needs != null && (g.Player.Car == null || g.Player.Car.Spec.Class != r.Step.Needs) ? $"\nYou need a {r.Step.Needs.ToString().ToLowerInvariant()}" : "") + (r.Step.TimeLimit > 0 ? $"\n{(int)r.TimeLeft / 60}:{(int)r.TimeLeft % 60:00}" : ""); speed.Text = g.Player.Car != null ? $"{g.Player.Speed * 3.6f:0} km/h" : "";
            if (toastT > 0) toastT -= dt; else if (toasts.Count > 0) { toast.Text = toasts.Dequeue(); toastT = 2.8f; } else toast.Text = ""; if ((bannerT -= dt) < 0) banner.Text = ""; if ((sayT -= dt) < 0) say.Text = ""; if (fadeT > 0) { fadeT -= dt; fade.Color = new Color(0, 0, 0, Mathf.Clamp(fadeT, 0, 1)); } if (++frame % 2 == 0) map.QueueRedraw();
        }
        static string Where(P2 p) => City.PlaceName(p);
        public void Toast(string t) { if (toasts.Count < 5) toasts.Enqueue(t); } public void Banner(string t) { banner.Text = t; bannerT = 4; } public void Say(string t) { say.Text = t; sayT = 5; } public void Fade(string t) { fadeT = 2; Banner(t); }

        // ---- Menus --------------------------------------------------------------
        public void Close() { menu?.QueueFree(); menu = null; GetTree().Paused = false; }
        void Open(string title, string text, params (string label, Action act)[] items)
        {
            menu?.QueueFree(); Pad.Reset(); GetTree().Paused = true; menu = new ColorRect { Color = new Color(.02f, .06f, .08f, .74f) }; AddChild(menu); menu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); var mid = new CenterContainer(); menu.AddChild(mid); mid.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); var card = new PanelContainer { CustomMinimumSize = new Vector2(1240, 0) }; var st = new StyleBoxFlat { BgColor = new Color(.07f, .14f, .17f, .98f) }; st.SetCornerRadiusAll(26); st.SetContentMarginAll(44); card.AddThemeStyleboxOverride("panel", st); mid.AddChild(card); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 22); card.AddChild(v);
            Label L(string s, int fs, Color c) { var l = new Label { Text = s, AutowrapMode = TextServer.AutowrapMode.WordSmart }; l.AddThemeFontSizeOverride("font_size", fs); l.AddThemeColorOverride("font_color", c); v.AddChild(l); return l; } L(title, 50, Amber).AddThemeFontOverride("font", Bold); if (text != "") L(text, 31, Ink);
            var grid = new GridContainer { Columns = 2 }; grid.AddThemeConstantOverride("h_separation", 18); grid.AddThemeConstantOverride("v_separation", 16); v.AddChild(grid); foreach (var (label, act) in items) { var b = new Button { Text = label, CustomMinimumSize = new Vector2(567, 84), FocusMode = Control.FocusModeEnum.None, ClipText = true }; Style(b, 29, 16); b.Pressed += act; grid.AddChild(b); }
        }
        public void MissionCard(Mission m, Action go) => Open(m.Title, $"{m.Brief}\nReward: ${m.Reward:N0}", ("Take the job", () => { Close(); go(); }), ("Not now", Close));
        public void PauseMenu()
        {
            if (menu != null) { Close(); return; } var l = new List<(string, Action)> { ("Resume", Close), ("Save", () => { g.SaveNow(true); Close(); }), ("Map", BigMap), ("Call a cab", Cab), ("People I know", Contacts), ("Town news", News), ("Settings", Settings) }; if (g.Runner.Active != null) l.Add(("Abandon job", () => { Close(); g.CancelMission(); })); l.Add(("New game", () => Open("New game", "This erases your progress on this phone.", ("Erase and restart", g.NewGame), ("Keep playing", Close)))); Open("Marlow Bay", $"Jobs done: {g.Save.MissionsDone.Count}/{g.Missions.Count}   Tide markers: {g.Save.Markers.Count}/{g.City.TideMarkers.Count}   Vehicles: {g.Save.Vehicles.Count}   Properties: {g.Save.Properties.Count}", l.ToArray());
        }
        public void BigMap()
        {
            Open("Marlow Bay", ""); var box = (VBoxContainer)menu.GetChild(0).GetChild(0).GetChild(0); var m = new MiniMap { G = g, Wide = 4800, CustomMinimumSize = new Vector2(1150, 760), MouseFilter = Control.MouseFilterEnum.Ignore }; m.Share(map); box.AddChild(m); var b = new Button { Text = "Back", CustomMinimumSize = new Vector2(0, 76), FocusMode = Control.FocusModeEnum.None }; Style(b, 29, 16); b.Pressed += Close; box.AddChild(b);
        }
        void Cab()
        {
            if (g.Runner.Active != null || g.Law.State != LawState.Clear) { Close(); Toast(g.Runner.Active != null ? "Finish your job first." : "No cab will stop for you now."); return; } var l = new List<(string, Action)>();
            foreach (var (k, d) in new[] { (LotKind.Garage, District.Residential), (LotKind.Market, District.OldTown), (LotKind.Factory, District.Industrial), (LotKind.Garage, District.Port), (LotKind.Tower, District.Downtown), (LotKind.Nightclub, District.Nightlife), (LotKind.Museum, District.Campus), (LotKind.Mall, District.Shopping), (LotKind.Stadium, District.Greens), (LotKind.Villa, District.Villas), (LotKind.Farm, District.Countryside), (LotKind.Beach, District.Countryside) }) { var x = g.City.Lots.Find(o => o.Kind == k && o.District == d) ?? g.City.Lots.Find(o => o.Kind == k); if (x != null) l.Add(($"{x.Name}  ${20 + (int)(P2.Distance(x.Curb, g.Player.Pos) * .04f)}", () => { Close(); g.CabTo(x); })); }
            l.Add(("Back", Close)); Open("Call a cab", "Where to?", l.ToArray());
        }
        public void News() { var t = new List<string>(); for (int i = g.Society.Wire.Count - 1; i >= 0 && t.Count < 9; i--) { var n = g.Society.Wire[i]; int ago = (int)(g.Clock.Total - n.At); t.Add($"{(ago < 1 ? "Just now" : ago < 24 ? ago + " h ago" : ago / 24 + " d ago")}: {n.Text}"); } Open("Town news", t.Count == 0 ? "A quiet day so far." : string.Join("\n", t), ("Back", Close)); }
        public void Life(Citizen c)
        {
            var p = g.Society.People; Citizen friend = null; foreach (var kv in c.Relations) if (kv.Key >= 0 && kv.Key != c.Partner && (friend == null || kv.Value > c.OpinionOf(friend.Id))) friend = p[kv.Key]; string need = c.Hunger > .7f ? "hungry" : c.Fatigue > .7f ? "tired" : c.Injury > .3f ? "hurt" : c.Loneliness > .7f ? "lonely" : c.Boredom > .7f ? "bored" : "doing fine";
            var t = $"{c.GoalLine()}\nWork: {(c.Job == Job.Retired ? "retired" : c.Job.ToString().ToLowerInvariant() + " at " + c.Work.Name)}. Home: {c.Home.Name}.\nFeeling {need}. {(c.Partner >= 0 ? "In love with " + p[c.Partner].Name + ". " : "")}{(friend != null ? "Close to " + friend.Name + ". " : "")}{(c.Rival >= 0 ? "Can't stand " + p[c.Rival].Name + "." : "")}\n\nLately:\n"; for (int i = Mathf.Max(0, c.Diary.Count - 6); i < c.Diary.Count; i++) t += c.Diary[i] + "\n"; if (c.Diary.Count == 0) t += "Nothing much yet."; Open(c.Name, t.TrimEnd(), ("Back", () => Talk(c)), ("Leave", Close));
        }
        void Settings()
        {
            var s = g.Save; void Set(Action a) { a(); g.ApplySettings(); Settings(); } static float Next(float v, float step, float min, float max) => v + step > max + .01f ? min : v + step;
            Open("Settings", $"{g.Quality.Fps:0} FPS, internal resolution {g.Quality.Scale * 100:0}%", ("Graphics: " + Quality.Names[s.Quality], () => Set(() => s.Quality = (s.Quality + 1) % 4)), ("Frame rate: " + (s.Fps60 ? "60" : "30"), () => Set(() => s.Fps60 = !s.Fps60)), ($"Camera sensitivity: {s.LookSensitivity:0.0}", () => Set(() => s.LookSensitivity = Next(s.LookSensitivity, .2f, .4f, 2.4f))), ($"Steering sensitivity: {s.SteerSensitivity:0.0}", () => Set(() => s.SteerSensitivity = Next(s.SteerSensitivity, .1f, .5f, 1.5f))), ($"Volume: {s.Volume * 100:0}%", () => Set(() => s.Volume = Next(s.Volume, .2f, 0, 1))), ("Back", () => { g.SaveNow(false); Close(); }));
        }
        void Contacts() { var t = new List<string>(); foreach (var c in g.Society.People) { float o = c.OpinionOf(Citizen.PlayerId); if (Mathf.Abs(o) > .05f && t.Count < 8) t.Add($"{c.Name}, {c.Job.ToString().ToLowerInvariant()}: {(o > .5f ? "friend" : o > 0 ? "friendly" : o > -.4f ? "wary" : "hostile")}"); } Open("People I know", t.Count == 0 ? "Nobody yet. Go say hello." : string.Join("\n", t), ("Back", Close)); }

        public void Talk(Citizen c)
        {
            float now = g.Clock.Total; string line = c.ReplyToPlayer(now); void End(MemoryKind k, string reply) { c.Remember(k, Citizen.PlayerId, now); Close(); Say(reply); }
            Open($"{c.Name}, {c.Age}", $"{c.Job}. \"{line}\"", ("Say hello", () => End(MemoryKind.Greeted, c.Traits.Warmth > .4f ? "Nice to see a friendly face." : "Yeah. Hi.")), ("What are you up to?", () => End(MemoryKind.ChattedWith, g.Society.Clash(c) ? "None of your business." : c.Thought())), ("Heard anything?", () => { News n = null; foreach (var x in c.Heard) if (x.About != c.Id && (n == null || x.At > n.At)) n = x; End(MemoryKind.ChattedWith, g.Society.Clash(c) ? "Not from you." : n == null ? "Nothing worth repeating." : (n.About == Citizen.PlayerId ? "About you, actually. " : "") + n.Text); }), ("How's life?", () => { if (g.Society.Clash(c)) End(MemoryKind.ChattedWith, "I don't talk to you."); else Life(c); }), ("Give $20", () => { if (g.Economy.Spend(20, "Gift to " + c.Name)) End(MemoryKind.Helped, "Really? Thank you!"); else { Close(); Toast("You can't afford that."); } }), ("Be rude", () => { bool hit = c.Traits.Courage > .7f && c.Traits.Warmth < .45f; End(MemoryKind.Insulted, hit ? "Say that again? I dare you!" : c.Traits.Courage > .5f ? "Say that again?" : "Wow. Okay."); if (hit) { g.Player.Hurt(12); Toast(c.First + " shoves you hard."); Sfx.Crash(g.Player.GlobalPosition, .4f); } }), ("Leave", Close));
        }

        public void Shop(Lot l)
        {
            var e = g.Economy; var it = new List<(string, Action)>(); string text = $"You have ${g.Save.Money:N0}."; void Buy(Func<bool> f, string ok) { bool done = f(); if (done) { Toast(ok); g.SaveNow(false); } else Toast("Not possible right now."); Shop(l); }
            switch (l.Kind)
            {
                case LotKind.Dealership: foreach (var v in Catalog.Vehicles) if (v.Price > 0) { var x = v; it.Add(($"{x.Name}  ${x.Price:N0}", () => Buy(() => { if (!e.BuyVehicle(x.Id, g.Save.Vehicles.Count % 8)) return false; g.Retrieve(g.Save.Vehicles[g.Save.Vehicles.Count - 1]); return true; }, x.Name + " is yours"))); } break;
                case LotKind.Clothes: foreach (var o in Catalog.Outfits) { var x = o; bool own = g.Save.Outfits.Contains(x.Id); it.Add((x.Name + (own ? g.Save.Outfit == x.Id ? "  (worn)" : "  (owned)" : $"  ${x.Price:N0}"), () => Buy(() => { if (!e.BuyOutfit(x.Id)) return false; g.Player.Look.WearOutfit(x); g.Law.ChangeOfLook(); return true; }, "Looking good"))); } break;
                case LotKind.Garage:
                    var car = g.Player.Car; if (car != null)
                    {
                        it.Add(($"Repair  ${Catalog.RepairPrice}", () => Buy(() => { if (car.Health >= 100 || !e.Spend(Catalog.RepairPrice, "Repair")) return false; car.Repair(); return true; }, "Good as new"))); it.Add(($"New paint  ${Catalog.PaintPrice}", () => Buy(() => { if (!e.Spend(Catalog.PaintPrice, "Paint job")) return false; car.Repaint((car.Paint + 1) % 8); if (g.Law.State != LawState.Pursuit) g.Law.ChangeOfLook(); return true; }, "Fresh coat")));
                        if (car.Owned != null) it.Add((car.Owned.Engine >= Catalog.MaxEngine ? "Engine fully tuned" : $"Tune engine {car.Owned.Engine + 1}/{Catalog.MaxEngine}  ${Catalog.EnginePrice * (car.Owned.Engine + 1):N0}", () => Buy(() => e.UpgradeEngine(car.Owned), "More power"))); else text += " Stolen vehicles can be repaired and painted, not tuned.";
                    }
                    else { text += g.Save.Vehicles.Count == 0 ? " Drive in to repair or customize a vehicle. You own none yet." : " Pick a vehicle to bring out, or drive in to customize."; for (int i = Mathf.Max(0, g.Save.Vehicles.Count - 9); i < g.Save.Vehicles.Count; i++) { var o = g.Save.Vehicles[i]; it.Add(("Bring out " + Catalog.Vehicle(o.Id).Name, () => { Close(); g.Retrieve(o); })); } } break;
                case LotKind.Cinema: case LotKind.Museum: it.Add(("Take your time  $12", () => Buy(() => { if (!e.Spend(12, "Ticket")) return false; int d = g.Clock.Advance(2); if (d > 0) e.CollectIncome(d); g.Player.Health = Mathf.Min(100, g.Player.Health + 20); return true; }, "Two hours well spent"))); break;
                case LotKind.Gym: case LotKind.Stadium: it.Add(("Train for an hour  $10", () => Buy(() => { if (!e.Spend(10, "Training")) return false; int d = g.Clock.Advance(1); if (d > 0) e.CollectIncome(d); g.Player.Health = 100; g.Player.Stamina = 1; return true; }, "You feel stronger"))); break;
                case LotKind.Hotel: it.Add(("Rent a room until morning  $80", () => { if (!e.Spend(80, "Hotel room")) { Close(); Toast("You can't afford that."); return; } int d = g.Clock.Advance((31 - g.Clock.Hour) % 24); if (d > 0) e.CollectIncome(d); g.Player.Health = 100; Close(); Fade("Good morning."); g.SaveNow(true); })); break;
                case LotKind.School: case LotKind.Library: { int n = 0; foreach (var c in g.Society.People) if (!c.Travelling && c.At == l) n++; text += $" {n} people are studying or working here right now."; break; }
                case LotKind.Restaurant: case LotKind.Cafe: case LotKind.Market: case LotKind.Gas: case LotKind.Shop: case LotKind.Mall: it.Add(($"Eat something  ${Catalog.MealPrice}", () => Buy(() => { if (!e.Spend(Catalog.MealPrice, "Meal")) return false; g.Player.Health = Mathf.Min(100, g.Player.Health + 40); return true; }, "You feel better"))); break;
                case LotKind.Nightclub: it.Add(("Dance for a while  $30", () => Buy(() => { if (!e.Spend(30, "Cover charge")) return false; g.Clock.Advance(1); foreach (var c in g.Society.People) if (!c.Travelling && c.At == l) c.Remember(MemoryKind.Greeted, Citizen.PlayerId, g.Clock.Total); return true; }, "You met a few regulars"))); break;
                case LotKind.Hospital: it.Add(("Treatment  $100", () => Buy(() => { if (!e.Spend(100, "Treatment")) return false; g.Player.Health = 100; return true; }, "Patched up"))); break;
                case LotKind.Police: text = g.Law.CrimesOnRecord == 0 ? "Your record is clean." : $"Incidents on file today: {g.Law.CrimesOnRecord}."; break;
            }
            if (g.Society.Venues.TryGetValue(l.Id, out var ven) && ven.Sells) text += $"  {ven.Served} customers today, shelves {(ven.Stock < 1 ? "empty" : ven.Stock < 14 ? "nearly empty" : "stocked")}.";
            foreach (var p in Catalog.Properties)
            {
                if (g.Home(p.Id) != l) continue; var x = p; if (!g.Save.Properties.Contains(x.Id)) it.Add(($"Buy {x.Name}  ${x.Price:N0}" + (x.DailyIncome > 0 ? $" (+${x.DailyIncome:N0}/day)" : ""), () => Buy(() => e.BuyProperty(x.Id), "You own " + x.Name)));
                else if (x.Kind == LotKind.House || x.Kind == LotKind.Villa) it.Add(("Sleep until morning", () => { int d = g.Clock.Advance((31 - g.Clock.Hour) % 24); if (d > 0) e.CollectIncome(d); g.Player.Health = 100; Close(); Fade("Good morning."); g.SaveNow(true); }));
            }
            it.Add(("Leave", Close)); Open(l.Name, text, it.ToArray());
        }
    }
}
