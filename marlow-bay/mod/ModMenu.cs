using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class Game { public ModMenu Mod; partial void Mods() => Mod = ModMenu.Create(this); }
    public sealed partial class Player { partial void Spare(ref float d) { if (Game.I?.Mod?.God == true) d = 0; } }
    public sealed partial class Vehicle { partial void Spare(ref float d) { if (PlayerDriven && Game.I?.Mod?.God == true) d = 0; } }
    public sealed partial class Guns
    {
        /// <summary>Balles guidées : la cible la plus proche du viseur, tête comprise.</summary>
        partial void Lock(Vector3 eye, float range, ref Vector3 dir, ref bool done)
        {
            var mod = g.Mod; if (mod == null || !mod.Aimbot || mod.Target(eye, dir, range) is not { } to) return; dir = (to - eye).Normalized(); bloom = 0; done = true;
        }
    }

    /// <summary>Menu de mod pour ordinateur. Inser ou F1 : le menu ; F2 : se téléporter là où l'on regarde ; F3 : voler à travers les murs.</summary>
    public sealed partial class ModMenu : CanvasLayer
    {
        public bool God, Ammo, NoPolice, Aimbot, Lock = true, Esp, Fly; public float Fov = 12;
        Game g; Control panel; TabContainer tabs; Overlay overlay; bool held; int tab; readonly List<Guns.Mark> marks = new();
        public bool Open => panel != null;
        public static ModMenu Create(Game g) { var m = new ModMenu { g = g, Name = "ModMenu", Layer = 100, ProcessMode = ProcessModeEnum.Always }; m.overlay = new Overlay { M = m, MouseFilter = Control.MouseFilterEnum.Ignore }; m.AddChild(m.overlay); m.overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); g.AddChild(m); return m; }

        List<Guns.Mark> Marks() { marks.Clear(); g.Population.Marks(marks); g.Police.Marks(marks); g.Online.Marks(marks); return marks; }
        /// <summary>La tête visée : dans le cône autour du viseur, à portée et visible.</summary>
        public Vector3? Target(Vector3 eye, Vector3 dir, float range)
        {
            float best = Fov; Vector3? pick = null; foreach (var m in Marks()) { var head = m.Foot + Vector3.Up * (m.Tall * .88f); var to = head - eye; float d = to.Length(); if (d < 1 || d > range) continue; float off = Mathf.RadToDeg(dir.AngleTo(to)); if (off < best && !U.Ray(g, eye, head, U.World, out _)) { best = off; pick = head; } } return pick;
        }

        public override void _Input(InputEvent e)
        {
            if (e is not InputEventKey { Pressed: true, Echo: false } k || g.Busy) return;
            var c = k.PhysicalKeycode; if (c is Godot.Key.Insert or Godot.Key.F1) Toggle(); else if (c == Godot.Key.F2) Blink(); else if (c == Godot.Key.F3) Flight(!Fly); else if (c == Godot.Key.Escape && Open) Toggle(); else return; GetViewport().SetInputAsHandled();
        }
        /// <summary>Ouvre ou ferme le menu. En solo la partie attend ; la souris est rendue.</summary>
        public void Toggle()
        {
            if (Open) { tab = tabs.CurrentTab; panel.QueueFree(); panel = null; g.Cam.Held = held; if (!g.Hud.MenuOpen) GetTree().Paused = false; return; }
            if (g.Hud.MenuOpen) return; held = g.Cam.Held; g.Cam.Held = true; GetTree().Paused = !g.Online.On; Build();
        }

        public override void _Process(double dd)
        {
            float dt = (float)dd; overlay.QueueRedraw(); if (g.Busy || g.Player == null) return;
            if (God) { g.Player.Health = 100; g.Save.Food = g.Save.Rest = 100; }
            if (Ammo) foreach (var w in g.Save.Weapons) { var s = Arsenal.Of(w.Id); w.Loaded = s.Magazine; w.Ammo = s.MaxAmmo; }
            if (NoPolice && g.Law.State != LawState.Clear) { g.Law.ClearAll(); g.Police.StandDown(); }
            if (Open) return;
            // Visée verrouillée : la caméra suit la tête tant qu'on vise.
            if (Aimbot && Lock && g.Guns.Ready) { var cam = g.Cam.GlobalTransform; if (Target(cam.Origin, -cam.Basis.Z, 200) is { } head) { var to = (head - cam.Origin).Normalized(); g.Cam.Yaw = U.LerpAngle(g.Cam.Yaw, U.Yaw(U.P(to)), U.Exp(18, dt)); g.Cam.Pitch = Mathf.Lerp(g.Cam.Pitch, -Mathf.RadToDeg(Mathf.Asin(to.Y)), U.Exp(18, dt)); } }
            if (Fly) Glide(dt);
        }

        // ---- Déplacements ---------------------------------------------------
        /// <summary>Pose le joueur, ou son véhicule, à un endroit.</summary>
        public void Warp(Vector3 at)
        {
            if (g.Inn.Active) g.Inn.Leave(); g.Boarding.Clear(); g.World.LoadAround(U.P(at), 150);
            if (g.Player.Car is { } v) { v.GlobalPosition = at + Vector3.Up * 1.2f; v.LinearVelocity = v.AngularVelocity = Vector3.Zero; v.ResetPhysicsInterpolation(); g.Player.GlobalPosition = v.GlobalPosition; } else g.Player.Teleport(at + Vector3.Up * .2f);
            g.Cam.Snap(g.Player);
        }
        void Go(P2 p) { Warp(U.V(p, U.GroundY(p))); }
        /// <summary>Là où l'on regarde : le premier mur ou le sol, jusqu'à 1 500 m.</summary>
        public void Blink()
        {
            var cam = g.Cam.GlobalTransform; var dir = -cam.Basis.Z; var from = cam.Origin + dir * cam.Origin.DistanceTo(g.Player.GlobalPosition);
            if (!U.Ray(g, from, from + dir * 1500, U.World, out var hit)) { g.Hud.Toast("Look at the ground or a wall."); return; } var back = hit - dir * .8f; var p = U.P(back); Warp(new Vector3(back.X, Mathf.Max(back.Y, U.GroundY(p, back.Y)), back.Z));
        }
        public void Flight(bool on)
        {
            if (on == Fly || on && g.Player.Car != null) return; Fly = on; g.Player.Script(on); if (!on) g.Player.Teleport(g.Player.GlobalPosition); g.Hud.Toast(on ? "Fly: WASD, Space up, Ctrl down, Shift fast. F3 to land." : "Fly off");
        }
        void Glide(float dt)
        {
            static int K(Godot.Key k) => Input.IsPhysicalKeyPressed(k) ? 1 : 0;
            var turn = new Basis(Vector3.Up, -Mathf.DegToRad(g.Cam.Yaw)); var move = turn * new Vector3(K(Godot.Key.D) - K(Godot.Key.A), 0, K(Godot.Key.S) - K(Godot.Key.W)) + Vector3.Up * (K(Godot.Key.Space) - K(Godot.Key.Ctrl));
            g.Player.GlobalPosition += move * (K(Godot.Key.Shift) > 0 ? 90 : 25) * dt;
        }

        // ---- Véhicules ------------------------------------------------------
        public Vehicle Bring(string id)
        {
            if (g.Inn.Active) g.Inn.Leave(); if (Fly) Flight(false); g.Boarding.Clear(); if (g.Player.Car != null) g.Player.Exit();
            var spec = Catalog.Vehicle(id); var at = U.P(g.Player.GlobalPosition - g.Player.GlobalBasis.Z * (spec.Length * .5f + 2)); var v = g.Population.Spawn(id, 0, at, g.Player.Heading, g.Player.GlobalPosition.Y); g.Population.Adopt(v); g.Player.Enter(v); g.Cam.Snap(g.Player); return v;
        }
        /// <summary>Monte la pièce suivante sur le véhicule conduit.</summary>
        public void Next(Part part)
        {
            var v = g.Player.Car; if (v == null) return; var list = Tuning.Clean(v.Spec, v.Fitted); int i = (int)part, n = Tuning.Spec(part).Options.Length; list[i] = list[i] + 1 >= n ? (part == Part.Color ? -1 : 0) : list[i] + 1; Fit(v, list);
        }
        /// <summary>La meilleure mécanique : moteur, transmission et châssis.</summary>
        public void Max()
        {
            var v = g.Player.Car; if (v == null) return; var list = Tuning.Clean(v.Spec, v.Fitted);
            foreach (var (part, pick) in new[] { (Part.Swap, 3), (Part.Turbo, 2), (Part.Diff, 2), (Part.Weight, 2), (Part.Tyres, 2), (Part.Brakes, 2), (Part.Springs, 2) }) list[(int)part] = pick;
            if (v.Owned != null) v.Owned.Engine = Catalog.MaxEngine; Fit(v, list);
        }
        static void Fit(Vehicle v, List<int> list) { v.Fit(list); if (v.Owned != null) v.Owned.Parts = v.Fitted; }

        // ---- Menu -----------------------------------------------------------
        void Build()
        {
            panel = new PanelContainer(); AddChild(panel); panel.SetAnchorsPreset(Control.LayoutPreset.TopLeft); panel.Position = new Vector2(40, 40); panel.Size = panel.CustomMinimumSize = new Vector2(960, 940);
            panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(.05f, .08f, .1f, .96f), ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 14, ContentMarginBottom = 14, CornerRadiusTopLeft = 10, CornerRadiusTopRight = 10, CornerRadiusBottomLeft = 10, CornerRadiusBottomRight = 10 });
            tabs = new TabContainer(); panel.AddChild(tabs); tabs.AddThemeFontSizeOverride("font_size", 36);
            VBoxContainer Tab(string name) { var s = new ScrollContainer { Name = name, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; s.AddChild(v); tabs.AddChild(s); return v; }
            Button B(Node on, string text, Action act) { var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, Alignment = HorizontalAlignment.Left }; b.AddThemeFontSizeOverride("font_size", 34); b.Pressed += act; on.AddChild(b); return b; }
            void Flag(Node on, string text, Func<bool> get, Action<bool> set) { Button b = null; b = B(on, "", () => { set(!get()); b.Text = text + (get() ? "   [ON]" : "   [off]"); }); b.Text = text + (get() ? "   [ON]" : "   [off]"); }
            void Again() { Toggle(); Toggle(); }

            var me = Tab("Player"); Flag(me, "God mode", () => God, x => God = x); Flag(me, "Infinite ammo", () => Ammo, x => Ammo = x); Flag(me, "No police", () => NoPolice, x => { NoPolice = x; g.Police.Enabled = !x; if (x) { g.Police.StandDown(); g.Law.ClearAll(); } });
            var row = new HBoxContainer(); me.AddChild(row); var amount = new SpinBox { Theme = new Theme { DefaultFontSize = 34 }, MinValue = 100, MaxValue = 100_000_000, Step = 100, Value = 100_000, Prefix = "$", CustomMinimumSize = new Vector2(380, 0) }; row.AddChild(amount); B(row, "Give money", () => { g.Economy.Earn((int)amount.Value, "Mod"); g.SaveNow(false); });
            B(me, "All weapons", () => { foreach (var w in Arsenal.All) Arsenal.Give(g.Save, w.Id, 99); }); B(me, "Repair my vehicle", () => g.Player.Car?.Repair()); B(me, "Time +6 hours", () => g.Clock.Advance(6)); B(me, "Change weather", () => g.Weather.Force((Weather)(((int)g.Weather.Current + 1) % 5)));

            var aim = Tab("Aim and ESP"); Flag(aim, "Aimbot (bullets find the head)", () => Aimbot, x => Aimbot = x); Flag(aim, "Camera lock while aiming", () => Lock, x => Lock = x); Flag(aim, "Wallhack (see through walls)", () => Esp, x => Esp = x);
            Button fov = null; fov = B(aim, $"Aimbot cone: {Fov:0}°", () => { Fov = Fov >= 45 ? 5 : Fov + (Fov < 12 ? 7 : Fov < 25 ? 13 : 20); fov.Text = $"Aimbot cone: {Fov:0}°"; });

            var tp = Tab("Teleport"); B(tp, "Where I look (F2)", () => { Toggle(); Blink(); }); B(tp, "Fly through walls (F3)", () => { Toggle(); Flight(!Fly); });
            foreach (var f in g.Online.Friends) if (f.Here) { var who = f; B(tp, "Player: " + who.Title, () => { Toggle(); if (GodotObject.IsInstanceValid(who)) Warp(who.GlobalPosition + Vector3.Right * 2); }); }
            foreach (LotKind kind in Enum.GetValues<LotKind>()) if (g.City.Nearest(kind, g.Player.Pos) is { } lot) { var at = lot.Door; B(tp, $"{kind}  ({lot.Name}, {P2.Distance(g.Player.Pos, at):0} m)", () => { Toggle(); Go(at); }); }

            var car = Tab("Vehicles"); foreach (var s in Catalog.Vehicles) { var id = s.Id; B(car, $"{s.Name}  ({s.Class})", () => { Toggle(); Bring(id); }); }

            var tune = Tab("Tuning"); var v = g.Player.Car;
            if (v == null) tune.AddChild(new Label { Text = "Get in a vehicle first.", Theme = new Theme { DefaultFontSize = 34 } });
            else
            {
                B(tune, "Max performance", () => { Max(); Again(); }); B(tune, "Back to stock", () => { Fit(v, Tuning.Clean(v.Spec, null)); Again(); });
                foreach (var part in Tuning.Parts) { var id = part.Id; int got = Tuning.Get(v.Fitted, id); B(tune, $"{part.Name}: {(got < 0 ? "factory" : part.Options[got].name)}", () => { Next(id); Again(); }); }
            }
            tabs.CurrentTab = Mathf.Clamp(tab, 0, tabs.GetTabCount() - 1);
        }

        /// <summary>Le wallhack : un cadre et la distance sur chaque personne, à travers les murs.</summary>
        sealed partial class Overlay : Control
        {
            public ModMenu M;
            public override void _Draw()
            {
                var g = M.g; if (!M.Esp || g == null || g.Busy || g.Player == null || g.Hud.MenuOpen) return; var cam = g.Cam; var font = ThemeDB.FallbackFont;
                foreach (var m in M.Marks())
                {
                    float d = m.Foot.DistanceTo(g.Player.GlobalPosition); var head = m.Foot + Vector3.Up * m.Tall; if (d > 350 || cam.IsPositionBehind(head) || cam.IsPositionBehind(m.Foot)) continue;
                    var a = cam.UnprojectPosition(head); var b = cam.UnprojectPosition(m.Foot); float h = Mathf.Max(6, b.Y - a.Y), w = h * .42f; var tone = m.Who is Friend ? new Color(.2f, .9f, 1) : m.Foe ? new Color(1, .25f, .2f) : new Color(.6f, 1, .4f);
                    DrawRect(new Rect2(a.X - w / 2, a.Y, w, h), tone, false, 2); DrawString(font, a + new Vector2(-w / 2, -6), (m.Who is Friend f ? f.Title + " " : "") + $"{d:0} m", HorizontalAlignment.Left, -1, 18, tone);
                }
            }
        }
    }
}
