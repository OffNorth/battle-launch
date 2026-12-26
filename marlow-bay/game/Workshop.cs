using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Atelier : la voiture au centre, qu'on fait tourner au doigt, les familles de pièces à gauche, les choix et leur effet à droite.
    /// Un choix se voit tout de suite ; rien n'est payé ni gardé avant « Fit parts ».
    /// </summary>
    public sealed partial class Workshop : Control
    {
        Game g; Vehicle car; List<int> was, now; string group = "Body"; Part part = Part.Body; float yaw = 215, pitch = 9, reach = 6.2f, spinT; bool drag, seen; OmniLight3D key; SpotLight3D rim; Control left, right, foot; Dyno dyno; Control panel;
        public static Workshop Open { get; private set; } public List<int> Plan => now; public int Bill => Tuning.Cost(was, now);

        public static Workshop Enter(Game g, Vehicle car)
        {
            Open?.Leave(); var w = new Workshop { g = g, car = car, Name = "Workshop", ProcessMode = ProcessModeEnum.Always, MouseFilter = MouseFilterEnum.Stop }; w.was = Tuning.Clean(car.Stock, car.Owned?.Parts); w.now = new List<int>(w.was); if (!Tuning.Shapes(car.Stock)) { w.group = "Engine"; w.part = Part.Turbo; } g.Hud.AddChild(w); w.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); Open = w; w.Begin(); return w;
        }
        void Begin()
        {
            g.Hud.Cover(true); g.Cam.Held = true; GetTree().Paused = !g.Online.On; yaw = U.Yaw(car.GlobalBasis) + 215; reach = car.Spec.Length + 3.2f; seen = g.Player.Look.Visible; g.Player.Look.Visible = false; key = new OmniLight3D { OmniRange = 11, LightEnergy = 1.6f, LightColor = new Color(1, .96f, .9f), Position = car.GlobalPosition + new Vector3(1.5f, 4.2f, 1.5f) }; g.AddChild(key); rim = new SpotLight3D { SpotRange = 13, SpotAngle = 46, LightEnergy = 3, LightColor = new Color(.85f, .92f, 1) }; g.AddChild(rim); Lay();
        }
        public void Leave()
        {
            if (Open != this) return; Open = null; g.Player.Look.Visible = seen; dyno?.Stop(); if (IsInstanceValid(car)) { car.Fit(Stockish(was) ? null : was); if (car.Owned != null) car.Owned.Parts = Stockish(was) ? null : was; } Vehicle.Prune(g.Population.All); key.QueueFree(); rim.QueueFree(); g.Cam.Held = false; GetTree().Paused = false; g.Hud.Cover(false); QueueFree(); g.SaveNow(false);
        }
        static bool Stockish(List<int> k) { for (int i = 0; i < k.Count; i++) if (k[i] != ((Part)i == Part.Color ? -1 : 0)) return false; return true; }
        /// <summary>Essaie un choix : la voiture le porte aussitôt.</summary>
        public void Try(Part p, int v) { now[(int)p] = v; now = Tuning.Clean(car.Stock, now); car.Fit(now); part = p; Lay(); }
        public void Show(string gr) { group = gr; foreach (var p in Tuning.Parts) if (p.Group == gr && Tuning.Fits(car.Stock, p.Id)) { part = p.Id; break; } Lay(); }
        public void Look(Part p) { part = p; Lay(); }
        public bool Pay()
        {
            int bill = Bill; var o = car.Owned; if (o == null) return false; if (!g.Economy.Fit(o, now)) { g.Hud.Toast($"You need ${bill:N0}."); Lay(); return false; } was = new List<int>(now); if (Stockish(was)) o.Parts = null; else o.Parts = new List<int>(was); g.Law.ChangeOfLook(); Sfx.Play(Sfx.Ratchet, .5f); g.SaveNow(false); Lay(); return true;
        }
        public void Run() { dyno?.Stop(); dyno = Dyno.Begin(this, car); }

        // ---- Mise en page -----------------------------------------------------------
        static Label Text(Node on, string s, int size, Color c, bool bold = true, HorizontalAlignment a = HorizontalAlignment.Left) { var l = new Label { Text = s, HorizontalAlignment = a, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore, ClipText = true }; l.AddThemeFontOverride("font", bold ? Ui.Bold : Ui.Regular); l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", c); on.AddChild(l); return l; }
        public static Button Btn(string s, string value, bool on, Action act, float h = 78, int size = 29)
        {
            var ink = on ? new Color(.09f, .12f, .14f) : Hud.Ink; var b = new Button { Text = s, Alignment = HorizontalAlignment.Left, ClipText = true, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, h), SizeFlagsHorizontal = SizeFlags.ExpandFill }; b.AddThemeFontOverride("font", Ui.Bold); b.AddThemeFontSizeOverride("font_size", size); foreach (string k in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" }) b.AddThemeColorOverride(k, ink); float right = value == "" ? 20 : Ui.Wide(Ui.Bold, value, 25) + 38;
            foreach (var (st, c) in new[] { ("normal", on ? Hud.Amber : new Color(.115f, .205f, .245f, .95f)), ("hover", on ? Hud.Amber.Lightened(.1f) : new Color(.15f, .25f, .29f)), ("pressed", new Color(1, .82f, .48f)) }) { var x = Ui.Box(c, 14, new Color(1, 1, 1, .09f)); x.ContentMarginLeft = 22; x.ContentMarginRight = right; b.AddThemeStyleboxOverride(st, x); }
            if (value != "") { var r = new Label { Text = value, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore }; r.AddThemeFontOverride("font", Ui.Bold); r.AddThemeFontSizeOverride("font_size", 25); r.AddThemeColorOverride("font_color", on ? ink : Hud.Amber); b.AddChild(r); r.SetAnchorsPreset(LayoutPreset.RightWide); r.OffsetLeft = -right; r.OffsetRight = -18; } b.Pressed += act; return b;
        }
        PanelContainer Card(float x0, float y0, float w) { var p = new PanelContainer { Position = new Vector2(x0, y0), CustomMinimumSize = new Vector2(w, 0), Size = new Vector2(w, 0) }; var s = Ui.Box(new Color(.055f, .11f, .14f, .93f), 24, new Color(1, 1, 1, .12f), 2, 14); s.SetContentMarginAll(22); p.AddThemeStyleboxOverride("panel", s); panel.AddChild(p); return p; }
        static VBoxContainer Column(Node on, int gap = 10) { var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", gap); on.AddChild(v); return v; }
        void Lay()
        {
            panel?.QueueFree(); panel = new Control { MouseFilter = MouseFilterEnum.Ignore }; AddChild(panel); panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); float W = Mathf.Max(1920, Size.X); int rate = car.Rating;
            var v = Column(Card(36, 32, 640), 14); left = v; Text(v, car.Stock.Name, 40, Hud.Ink); Text(v, $"Class {Tuning.Class(rate)}   {rate}   ${g.Save.Money:N0}", 28, Hud.Amber); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 14); v.AddChild(row); var a = Column(row); a.CustomMinimumSize = new Vector2(196, 0); a.SizeFlagsHorizontal = SizeFlags.Fill; var b = Column(row); b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            foreach (string gr in Tuning.Groups) { bool any = false; foreach (var p in Tuning.Parts) any |= p.Group == gr && Tuning.Fits(car.Stock, p.Id); if (any) { string q = gr; a.AddChild(Btn(q, "", q == group, () => Show(q), 82, 28)); } }
            foreach (var p in Tuning.Parts) if (p.Group == group && Tuning.Fits(car.Stock, p.Id)) { var x = p; int c = now[(int)p.Id]; b.AddChild(Btn(p.Name, "", p.Id == part, () => Look(x.Id), 82, 28)); }
            var spec = Tuning.Spec(part); var r = Column(Card(W - 596, 32, 560)); right = r; Text(r, spec.Name, 38, Hud.Ink); if (spec.Note != "") Text(r, spec.Note, 23, Ui.Dim, false).AutowrapMode = TextServer.AutowrapMode.WordSmart;
            if (part is Part.Color or Part.VinylTone)
            {
                var grid = new GridContainer { Columns = 6 }; grid.AddThemeConstantOverride("h_separation", 12); grid.AddThemeConstantOverride("v_separation", 12); r.AddChild(grid); for (int i = 0; i < Tuning.ToneRgb.Length; i++) { int n = i; bool on = now[(int)part] == i; var s = new Button { CustomMinimumSize = new Vector2(74, 74), FocusMode = FocusModeEnum.None, Name = "tone" + i }; foreach (string st in new[] { "normal", "hover", "pressed" }) s.AddThemeStyleboxOverride(st, Ui.Box(Art.Rgb(Tuning.ToneRgb[i]), 14, on ? Hud.Amber : new Color(1, 1, 1, .25f), on ? 6 : 2)); s.Pressed += () => Try(part, n); grid.AddChild(s); }
                int k = now[(int)part]; Text(r, k < 0 ? "Factory colour" : $"{Tuning.ToneNames[k]}   ${spec.Options[k].price:N0}", 27, Hud.Amber);
            }
            else for (int i = 0; i < spec.Options.Length; i++) { int n = i; var (name, price) = spec.Options[i]; bool on = now[(int)part] == i, mine = was[(int)part] == i; r.AddChild(Btn(name, mine ? "Fitted" : price == 0 ? "Free" : $"${price:N0}", on, () => Try(part, n), 74)); }
            var bars = new Bars { S = car.Stock, T0 = Tuning.Sheet(was), S0 = Tuning.Apply(car.Stock, was), T1 = car.Tune, S1 = car.Spec, Boost = 1 + (car.Owned?.Engine ?? 0) * .1f, CustomMinimumSize = new Vector2(0, 270) }; r.AddChild(bars);
            var f = new HBoxContainer { Position = new Vector2(W * .5f - 470, 1080 - 118), CustomMinimumSize = new Vector2(940, 0) }; foot = f; f.AddThemeConstantOverride("separation", 16); panel.AddChild(f); f.AddChild(Btn("Leave", "", false, Leave, 86)); f.AddChild(Btn("Dyno", "", false, Run, 86)); f.AddChild(Btn("Undo", "", false, () => { now = new List<int>(was); car.Fit(now); Lay(); }, 86)); bool change = false; for (int i = 0; i < now.Count; i++) change |= now[i] != was[i]; var pay = Btn("Fit parts", $"${Bill:N0}", change, () => Pay(), 86); pay.CustomMinimumSize = new Vector2(330, 86); pay.Disabled = !change; f.AddChild(pay);
            if (dyno != null && IsInstanceValid(dyno)) dyno.MoveToFront();
        }
        public override void _GuiInput(InputEvent e)
        {
            if (e is InputEventScreenDrag d) { Turn(d.Relative); drag = true; } else if (e is InputEventMouseMotion m && (m.ButtonMask & MouseButtonMask.Left) != 0 && !drag) Turn(m.Relative); if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wz) reach = Mathf.Clamp(reach * (wz.ButtonIndex == MouseButton.WheelUp ? .92f : 1.08f), 3.6f, 11); if (e is InputEventMagnifyGesture z) reach = Mathf.Clamp(reach / z.Factor, 3.6f, 11);
        }
        void Turn(Vector2 r) { yaw += r.X * .22f; pitch = Mathf.Clamp(pitch + r.Y * .12f, 2, 58); spinT = 4; }
        public override void _Process(double dd)
        {
            float dt = (float)dd; if (!IsInstanceValid(car) || car.IsQueuedForDeletion()) { was = now; Open = null; key.QueueFree(); rim.QueueFree(); g.Cam.Held = false; GetTree().Paused = false; g.Hud.Cover(false); QueueFree(); return; }
            if (spinT > 0) spinT -= dt; else yaw += dt * 5; var c = car.GlobalPosition + Vector3.Up * car.Spec.Height * .45f; var rot = U.Eul(pitch, yaw); var at = c + rot.Z * reach; at.Y = Mathf.Max(at.Y, U.GroundY(at) + .25f); g.Cam.GlobalTransform = new Transform3D(Basis.LookingAt(c - at, Vector3.Up), at); g.Cam.Fov = 50; rim.GlobalTransform = new Transform3D(Basis.LookingAt(c - (at + Vector3.Up * 2), Vector3.Up), at + Vector3.Up * 2);
            float n = Art.Night; key.LightEnergy = .5f + 2.4f * n; rim.LightEnergy = .6f + 4 * n;
        }

        /// <summary>Barres comparées : ce qui est monté, ce qui est essayé.</summary>
        sealed partial class Bars : Control
        {
            public VehicleSpec S, S0, S1; public TuneSheet T0, T1; public float Boost = 1;
            public override void _Draw()
            {
                float p0 = Tuning.Peak(S0, T0, Boost), p1 = Tuning.Peak(S1, T1, Boost); int r0 = Tuning.Rating(S0, T0, Boost), r1 = Tuning.Rating(S1, T1, Boost); var rows = new (string n, float a, float b, float top, string text, bool less)[] { ("Power", p0, p1, 900, $"{p1:0} hp", false), ("Top speed", S0.TopSpeed, S1.TopSpeed, 95, $"{S1.TopSpeed * Boost * 3.6f:0} km/h", false), ("Grip", S0.Grip, S1.Grip, 1.8f, $"{S1.Grip:0.00}", false), ("Braking", S0.Brake, S1.Brake, 20, $"{S1.Brake:0.0}", false), ("Weight", S0.Mass, S1.Mass, 3000, $"{S1.Mass:0} kg", true), ("Rating", r0, r1, 999, $"{Tuning.Class(r1)} {r1}", false) };
                float y = 20; foreach (var (n, a, b, top, text, less) in rows) { float x0 = 130, w = Size.X - x0 - 124; DrawString(Ui.Regular, new Vector2(0, y + 18), n, HorizontalAlignment.Left, 126, 24, Ui.Dim); DrawRect(new Rect2(x0, y + 4, w, 14), new Color(1, 1, 1, .10f)); float lo = Mathf.Min(a, b) / top, hi = Mathf.Max(a, b) / top; DrawRect(new Rect2(x0, y + 4, w * Mathf.Clamp(lo, 0, 1), 14), Hud.Amber); if (Mathf.Abs(a - b) > top * .001f) DrawRect(new Rect2(x0 + w * Mathf.Clamp(lo, 0, 1), y + 4, w * Mathf.Clamp(hi - lo, 0, 1), 14), b > a ^ less ? Ui.Green : Ui.Red); DrawString(Ui.Bold, new Vector2(Size.X - 116, y + 20), text, HorizontalAlignment.Right, 116, 25, Hud.Ink); y += 41; }
            }
        }

        /// <summary>Banc de puissance : la courbe se trace pendant la montée en régime, comparée à la voiture d'origine.</summary>
        sealed partial class Dyno : Control
        {
            Workshop w; float t; VehicleSpec stock, spec; TuneSheet sheet; float boost, top; AudioStreamPlayer sound; Motor.Kind kind; const float Time3 = 3.4f;
            public static Dyno Begin(Workshop w, Vehicle car)
            {
                var d = new Dyno { w = w, stock = car.Stock, spec = car.Spec, sheet = car.Tune, boost = 1 + (car.Owned?.Engine ?? 0) * .1f, MouseFilter = MouseFilterEnum.Stop }; w.AddChild(d); d.Position = new Vector2(Mathf.Max(1920, w.Size.X) * .5f - 300, 300); d.Size = new Vector2(620, 470); d.top = Mathf.Max(Tuning.Peak(d.spec, d.sheet, d.boost), Tuning.Peak(d.stock, new TuneSheet(), 1)) * 1.08f; d.top = Mathf.Ceil(d.top / 80) * 80; d.kind = Motor.Of(car); d.sound = Sfx.Loop(d, Motor.Layer(d.kind, 2).W, Sfx.Engines); return d;
            }
            public void Stop() { if (IsInstanceValid(this) && !IsQueuedForDeletion()) QueueFree(); }
            public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton { Pressed: true } or InputEventScreenTouch { Pressed: true } && t > Time3) Stop(); }
            public override void _Process(double dt) { t += (float)dt; float k = Mathf.Clamp(t / Time3, 0, 1); sound.PitchScale = Motor.Rpm(kind, .1f + k * .9f) / Motor.Layer(kind, 2).Rpm; Sfx.Volume(sound, t < Time3 ? .32f : Mathf.Max(0, .32f - (t - Time3) * .8f)); QueueRedraw(); }
            public override void _Draw()
            {
                DrawStyleBox(Ui.Box(new Color(.04f, .08f, .10f, .95f), 22, new Color(1, 1, 1, .16f), 2, 14), new Rect2(Vector2.Zero, Size)); var r = new Rect2(76, 74, Size.X - 110, Size.Y - 170); DrawString(Ui.Bold, new Vector2(28, 48), "Dyno", HorizontalAlignment.Left, -1, 34, Hud.Ink); for (int i = 0; i <= 4; i++) { float y = r.End.Y - r.Size.Y * i / 4; DrawLine(new Vector2(r.Position.X, y), new Vector2(r.End.X, y), new Color(1, 1, 1, .12f), 2); DrawString(Ui.Regular, new Vector2(10, y + 8), $"{top * i / 4:0}", HorizontalAlignment.Right, 58, 21, Ui.Dim); }
                float upto = Mathf.Clamp(t / Time3, 0, 1); void Curve(Func<float, float> f, Color c, float end, float wide) { var p = new List<Vector2>(); for (int i = 6; i <= 60; i++) { float x = i / 60f; if (x > end) break; p.Add(new Vector2(Mathf.Lerp(r.Position.X, r.End.X, x), r.End.Y - r.Size.Y * f(x) / top)); } if (p.Count > 1) DrawPolyline(p.ToArray(), c, wide, true); }
                var plain = new TuneSheet(); Curve(x => Tuning.Horses(stock, plain, 1, x), new Color(1, 1, 1, .35f), 1, 3); Curve(x => Tuning.Horses(spec, sheet, boost, x), Hud.Amber, upto, 5); float peak = 0, at = 0; for (int i = 6; i <= 60; i++) { float h = Tuning.Horses(spec, sheet, boost, i / 60f); if (i / 60f <= upto && h > peak) { peak = h; at = i / 60f; } }
                for (int i = 1; i <= 8; i++) DrawString(Ui.Regular, new Vector2(Mathf.Lerp(r.Position.X, r.End.X, i / 8f) - 20, r.End.Y + 28), $"{i}", HorizontalAlignment.Center, 40, 21, Ui.Dim); DrawString(Ui.Regular, new Vector2(r.Position.X, r.End.Y + 58), "x1000 rpm", HorizontalAlignment.Left, -1, 21, Ui.Dim); DrawString(Ui.Bold, new Vector2(200, Size.Y - 24), $"{peak:0} hp at {at * 8000:0} rpm", HorizontalAlignment.Right, Size.X - 230, 34, t > Time3 ? Hud.Amber : Hud.Ink); if (t > Time3) DrawString(Ui.Regular, new Vector2(Size.X - 240, 46), "Tap to close", HorizontalAlignment.Right, 210, 24, Ui.Dim);
            }
        }
    }

    public static partial class Sfx { static AudioStreamWav ratchet; public static AudioStreamWav Ratchet => ratchet ??= Make(.5f, false, t => { float b = Mathf.PosMod(t, .045f); return t > .42f ? 0 : Hiss(t, 14000) * Mathf.Exp(-b * 260) * .8f + .2f * Mathf.Sin(t * 5200) * Mathf.Exp(-b * 300); }); }
}
