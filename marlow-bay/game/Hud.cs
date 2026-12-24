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
        const float Span = 1600, Ox = -250, Oz = -300; public Game G; Texture2D tex;
        public void Build()
        {
            const int S = 512; var px = new byte[S * S * 3]; int sea = 0x2C5F70, sand = 0xD8C79A, grass = 0x6F8A5A, road = 0xE9E6DB, plate = 0x4A5A60, bld = 0x7D8C90, hw = 0xE0A030; void Set(int x, int y, int c) { int i = ((S - 1 - y) * S + x) * 3; px[i] = (byte)(c >> 16); px[i + 1] = (byte)(c >> 8); px[i + 2] = (byte)c; }
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { var p = new P2(Ox + x * Span / S, Oz + y * Span / S); bool grid = p.X > -8 && p.X < City.EastEdge + 8 && p.Z > -8 && p.Z < 1008; float rx = Mathf.Abs(p.X - Mathf.Round(p.X / 100) * 100), rz = Mathf.Abs(p.Z - Mathf.Round(p.Z / 100) * 100); Set(x, y, !City.OnLand(p) ? sea : !grid ? (p.X > 1100 ? sand : grass) : rx < 7 ? (Mathf.Abs(p.X - 200) < 9 ? hw : road) : rz < 7 ? road : p.X < 200 ? grass : plate); }
            foreach (var l in G.City.Lots) if (l.Kind != LotKind.Park) for (float z = -l.D / 2; z < l.D / 2; z += 2) for (float x = -l.W / 2; x < l.W / 2; x += 2) Set((int)((l.Center.X + x - Ox) / Span * S), (int)((l.Center.Z + z - Oz) / Span * S), bld);
            tex = ImageTexture.CreateFromImage(Image.CreateFromData(S, S, false, Image.Format.Rgb8, px)); ClipContents = true;
        }
        public override void _Draw()
        {
            float view = G.Player.Car != null ? 420 : 260, k = Size.X / view; var me = G.Player.Pos; var mid = Size / 2; DrawRect(new Rect2(Vector2.Zero, Size), Art.Rgb(0x2C5F70)); DrawTextureRect(tex, new Rect2(mid + new Vector2(Ox - me.X, me.Z - (Oz + Span)) * k, Vector2.One * Span * k), false);
            void Blip(P2 p, Color c, float s, bool edge) { var d = new Vector2(p.X - me.X, me.Z - p.Z) * k; if (edge) { float m = Mathf.Max(Mathf.Abs(d.X), Mathf.Abs(d.Y)) / (mid.X - 14); if (m > 1) d /= m; } DrawCircle(mid + d, s + 2, new Color(.05f, .1f, .12f)); DrawCircle(mid + d, s, c); }
            if (G.Law.State != LawState.Clear) foreach (var c in G.Police.Cars) if (IsInstanceValid(c.V)) Blip(c.V.Pos, new Color(.3f, .55f, 1), 7, false); var t = G.Runner.Target;
            if (t != null) Blip(t.Value, new Color(.2f, .95f, .82f), 10, true); else if (G.Runner.Active == null) { var main = G.NextMain(); foreach (var m in G.Missions) if (m.Kind != MissionKind.Main && G.Available(m)) Blip(m.Start, m.Kind == MissionKind.Side ? new Color(.56f, .85f, .35f) : new Color(1, .42f, .24f), 7, false); if (G.RandomEvent != null) Blip(G.RandomEvent.Start, Colors.White, 8, true); if (main != null) Blip(main.Start, Hud.Amber, 10, true); }
            DrawSetTransform(mid, Mathf.DegToRad(G.Player.Heading)); DrawColoredPolygon(new[] { new Vector2(0, -15), new Vector2(10, 11), new Vector2(0, 5), new Vector2(-10, 11) }, Colors.White); DrawSetTransform(Vector2.Zero); DrawRect(new Rect2(Vector2.Zero, Size), new Color(.06f, .12f, .15f), false, 6);
        }
    }

    /// <summary>Interface construite par code : commandes, tableau de bord, carte, menus.</summary>
    public sealed partial class Hud : CanvasLayer
    {
        public static readonly Color Panel = new(.06f, .12f, .15f, .6f), Amber = new(1, .75f, .3f), Ink = new(.95f, .95f, .9f); public static Font Bold;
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
            Bold ??= new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = .7f }; root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; AddChild(root); root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); Fit(); GetViewport().SizeChanged += Fit;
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
        public override void _Process(double d)
        {
            if (g.Player == null || goal == null) return; float dt = (float)d; if ((promptT -= dt) <= 0) { promptT = .12f; action = g.Prompt(); var u = Pad["USE"]; if (u.Label != action || u.Shown != (action != "")) { u.Label = action; u.Shown = action != ""; Pad.QueueRedraw(); } } int h = (int)g.Clock.Hour, m = (int)((g.Clock.Hour - h) * 60); info.Text = $"${g.Save.Money:N0}\nDay {g.Clock.Day}  {h:00}:{m:00}  {City.DistrictName(g.City.DistrictAt(g.Player.Pos))}";
            health.Size = new Vector2(296 * g.Player.Health / 100, 14); heat.Size = new Vector2(58 * g.Law.Heat, 12); heat.Visible = g.Law.Heat > 0; heat.Color = g.Law.State == LawState.Searching && Time.GetTicksMsec() / 400 % 2 == 0 ? new Color(1, .8f, .6f) : new Color(1, .42f, .2f); var r = g.Runner;
            goal.Text = r.Active == null ? "" : r.Step.Text + (r.Step.Kind == StepKind.Race ? $"  ({r.GateIndex + 1}/{r.Step.Gates.Length})" : "") + (r.Step.Needs != null && (g.Player.Car == null || g.Player.Car.Spec.Class != r.Step.Needs) ? $"\nYou need a {r.Step.Needs.ToString().ToLowerInvariant()}" : "") + (r.Step.TimeLimit > 0 ? $"\n{(int)r.TimeLeft / 60}:{(int)r.TimeLeft % 60:00}" : ""); speed.Text = g.Player.Car != null ? $"{g.Player.Speed * 3.6f:0} km/h" : "";
            if (toastT > 0) toastT -= dt; else if (toasts.Count > 0) { toast.Text = toasts.Dequeue(); toastT = 2.8f; } else toast.Text = ""; if ((bannerT -= dt) < 0) banner.Text = ""; if ((sayT -= dt) < 0) say.Text = ""; if (fadeT > 0) { fadeT -= dt; fade.Color = new Color(0, 0, 0, Mathf.Clamp(fadeT, 0, 1)); } map.QueueRedraw();
        }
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
            if (menu != null) { Close(); return; } var l = new List<(string, Action)> { ("Resume", Close), ("Save", () => { g.SaveNow(true); Close(); }), ("Settings", Settings), ("People I know", Contacts) }; if (g.Runner.Active != null) l.Add(("Abandon job", () => { Close(); g.CancelMission(); })); l.Add(("New game", () => Open("New game", "This erases your progress on this phone.", ("Erase and restart", g.NewGame), ("Keep playing", Close)))); Open("Marlow Bay", $"Jobs done: {g.Save.MissionsDone.Count}/{g.Missions.Count}   Tide markers: {g.Save.Markers.Count}/{g.City.TideMarkers.Count}   Vehicles: {g.Save.Vehicles.Count}   Properties: {g.Save.Properties.Count}", l.ToArray());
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
            Open($"{c.Name}, {c.Age}", $"{c.Job}. \"{line}\"", ("Say hello", () => End(MemoryKind.Greeted, c.Traits.Warmth > .4f ? "Nice to see a friendly face." : "Yeah. Hi.")), ("Ask about the day", () => End(MemoryKind.ChattedWith, c.Now switch { Activity.Stroll => "Just getting some air before I head back.", Activity.Socialize => "Meeting someone. They're late, as always.", Activity.Shop => "Out shopping. Prices, honestly!", Activity.Work => $"Heading to work at {c.Work.Name}.", Activity.Eat => "Starving. I'm off to eat.", Activity.Party => "Lantern Strip tonight!", _ => "Going home. Long day." })), ("Give $20", () => { if (g.Economy.Spend(20, "Gift to " + c.Name)) End(MemoryKind.Helped, "Really? Thank you!"); else { Close(); Toast("You can't afford that."); } }), ("Be rude", () => End(MemoryKind.Insulted, c.Traits.Courage > .5f ? "Say that again?" : "Wow. Okay.")), ("Leave", Close));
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
                case LotKind.Restaurant: case LotKind.Gas: case LotKind.Shop: case LotKind.Mall: it.Add(($"Eat something  ${Catalog.MealPrice}", () => Buy(() => { if (!e.Spend(Catalog.MealPrice, "Meal")) return false; g.Player.Health = Mathf.Min(100, g.Player.Health + 40); return true; }, "You feel better"))); break;
                case LotKind.Nightclub: it.Add(("Dance for a while  $30", () => Buy(() => { if (!e.Spend(30, "Cover charge")) return false; g.Clock.Advance(1); foreach (var c in g.Society.People) if (!c.Travelling && c.At == l) c.Remember(MemoryKind.Greeted, Citizen.PlayerId, g.Clock.Total); return true; }, "You met a few regulars"))); break;
                case LotKind.Hospital: it.Add(("Treatment  $100", () => Buy(() => { if (!e.Spend(100, "Treatment")) return false; g.Player.Health = 100; return true; }, "Patched up"))); break;
                case LotKind.Police: text = g.Law.CrimesOnRecord == 0 ? "Your record is clean." : $"Incidents on file today: {g.Law.CrimesOnRecord}."; break;
            }
            foreach (var p in Catalog.Properties)
            {
                if (g.Home(p.Id) != l) continue; var x = p; if (!g.Save.Properties.Contains(x.Id)) it.Add(($"Buy {x.Name}  ${x.Price:N0}" + (x.DailyIncome > 0 ? $" (+${x.DailyIncome:N0}/day)" : ""), () => Buy(() => e.BuyProperty(x.Id), "You own " + x.Name)));
                else if (x.Kind == LotKind.House || x.Kind == LotKind.Villa) it.Add(("Sleep until morning", () => { int d = g.Clock.Advance((31 - g.Clock.Hour) % 24); if (d > 0) e.CollectIncome(d); g.Player.Health = 100; Close(); Fade("Good morning."); g.SaveNow(true); }));
            }
            it.Add(("Leave", Close)); Open(l.Name, text, it.ToArray());
        }
    }
}
