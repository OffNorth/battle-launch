using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Jeu sur ordinateur : clavier, souris et manette remplacent les boutons tactiles. Tout le reste (ville, sauvegarde, réseau) est commun aux téléphones.</summary>
    public sealed partial class Pc : Node
    {
        /// <summary>Vrai sur un ordinateur. `--touch` y rend les boutons du téléphone, `--pc` force ce mode pendant les essais.</summary>
        public static readonly bool On = Decide(); static bool Decide() { var a = OS.GetCmdlineUserArgs(); return !OS.HasFeature("mobile") && !a.Contains("--touch") && (a.Contains("--pc") || !a.Contains("--autotest") && !a.Any(x => x.StartsWith("--studio"))); }
        public static string Device => On ? "computer" : "phone";
        /// <summary>La manette a servi en dernier : les touches affichées suivent.</summary>
        public bool Stick { get; private set; } Game g; float steer; Vector2 pointer; bool pressed; public bool Seized { get; private set; }
        public static Pc Create(Game g) { if (!On) return null; var p = new Pc { g = g, Name = "Pc", ProcessMode = ProcessModeEnum.Always }; g.AddChild(p); return p; }
        bool Playing => !g.Hud.MenuOpen && !g.Hud.Covered && !g.Cam.Held && g.Ending == Game.Fate.None && !(g.Duty?.Working ?? false);
        static float Axis(JoyAxis a) { float best = 0; foreach (int j in Input.GetConnectedJoypads()) { float v = Input.GetJoyAxis(j, a); if (Mathf.Abs(v) > Mathf.Abs(best)) best = v; } return best; }
        static bool Joy(JoyButton b) { foreach (int j in Input.GetConnectedJoypads()) if (Input.IsJoyButtonPressed(j, b)) return true; return false; }
        static bool Key(Key k) => Input.IsPhysicalKeyPressed(k); static Vector2 Dead(Vector2 v) { float l = v.Length(); return l < .16f ? Vector2.Zero : v / l * Mathf.Min(1, (l - .16f) / .8f); }

        Binds keys; List<int> read; /// <summary>Touches du joueur, relues quand la sauvegarde change.</summary>
        public Binds Keys { get { if (keys == null || !ReferenceEquals(read, g.Save.Keys)) { read = g.Save.Keys; keys = new Binds(read); } return keys; } }
        /// <summary>Force d'une commande tenue, de 0 à 1 (les gâchettes sont progressives).</summary>
        float Pull(Act a)
        {
            float best = 0; for (int s = 0; s < Binds.Slots; s++) { int c = Keys[a, s]; if (c == 0) continue; best = Mathf.Max(best, s > 1 ? c >= 100 ? Axis((JoyAxis)(c - 100)) : Joy((JoyButton)(c - 1)) ? 1 : 0 : c > 0 ? Key((Key)c) ? 1 : 0 : Seized && Input.IsMouseButtonPressed((MouseButton)(-c)) ? 1 : 0); } return best;
        }
        bool Held(Act a, float from = .3f) => Pull(a) > from;
        /// <summary>Commandes tenues, lues à chaque pas.</summary>
        public void Read(TouchState s, float dt)
        {
            var car = g.Player.Car; bool air = car is { IsAir: true }, road = car != null && !air; float X(Act a, Act b) => (Held(b) ? 1 : 0) - (Held(a) ? 1 : 0); var k = road ? new Vector2(X(Act.SteerLeft, Act.SteerRight), X(Act.Brake, Act.Gas)) : new Vector2(X(Act.Left, Act.Right), X(Act.Back, Act.Forward)); var l = Dead(new Vector2(Axis(JoyAxis.LeftX), -Axis(JoyAxis.LeftY)));
            s.Move = k != Vector2.Zero ? k.LimitLength(1) : l; if (l != Vector2.Zero) steer = l.X * Mathf.Lerp(.55f, 1, Mathf.Abs(l.X)); else steer = Mathf.MoveToward(steer, k.X, dt * (k.X == 0 || k.X * steer < 0 ? 7 : 2.8f)); s.Steer = air ? s.Move.X : steer; if (car == null) steer = 0;
            s.Run = car == null && Held(Act.Run); s.Fire = car == null && Held(Act.Fire, .4f);
            if (air) { s.Gas = Held(Act.Up); s.Brake = Held(Act.Down); s.Handbrake = car.Spec.Armed && Held(Act.Cannon); } else { s.Gas = road && Held(Act.Gas, .12f); s.Brake = road && Held(Act.Brake, .12f); s.Handbrake = road && Held(Act.Handbrake); }
            if (car == null && g.Guns.Drawn) { bool aim = Held(Act.Aim, .4f); if (aim != g.Guns.Zoom && (aim || aimed)) g.Guns.ToggleZoom(); aimed = aim; }
        }

        // ---- Choix d'une touche dans les réglages ----------------------------------------------------------
        Binds.Deed wanted; bool wantPad; Action<int?> tell;
        /// <summary>Attend la prochaine touche et la rend ; rien si le joueur renonce.</summary>
        public void Listen(Binds.Deed it, bool pad, Action<int?> then) { wanted = it; wantPad = pad; tell = then; }
        void Heard(int? code) { if (code is { } c && !Binds.Fits(wanted, c, wantPad)) return; var t = tell; tell = null; wanted = null; t?.Invoke(code); }
        bool Capture(InputEvent e)
        {
            if (tell == null) return false; if (!g.Hud.MenuOpen) { tell = null; return false; }
            switch (e)
            {
                case InputEventKey { Pressed: true, Echo: false } k: { var c = k.PhysicalKeycode != Godot.Key.None ? k.PhysicalKeycode : k.Keycode; if (c == Godot.Key.Escape) Heard(null); else if (c == Godot.Key.Backspace) Heard(0); else if (!wantPad && c != Godot.Key.None) Heard((int)c); break; }
                case InputEventMouseButton { Pressed: true } m: if (wantPad) return false; Heard(m.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown ? Binds.Wheel : -(int)m.ButtonIndex); break;
                case InputEventJoypadButton { Pressed: true } j: if (j.ButtonIndex == JoyButton.Start || !wantPad && j.ButtonIndex == JoyButton.B) Heard(null); else if (wantPad) Heard(1 + (int)j.ButtonIndex); break;
                case InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft or JoyAxis.TriggerRight } a: if (wantPad && a.AxisValue > .6f) { low[a.Axis == JoyAxis.TriggerLeft ? 0 : 1] = false; Heard(100 + (int)a.Axis); } break;
                default: return false;
            }
            GetViewport().SetInputAsHandled(); return true;
        }
        readonly bool[] low = { true, true };
        bool aimed;
        public override void _Process(double d)
        {
            if (g.Hud == null || g.Player == null) return; float dt = (float)d; bool play = Playing && (GetWindow().HasFocus() || DisplayServer.GetName() == "headless"); if (play != Seized) { Seized = play; Input.MouseMode = play ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible; if (!play) pointer = GetViewport().GetMousePosition(); }
            var r = Dead(new Vector2(Axis(JoyAxis.RightX), Axis(JoyAxis.RightY))); if (play) { if (r != Vector2.Zero) g.Hud.Pad.Look += r * r.Length() * dt * 1150; return; }
            // Menus à la manette : le stick déplace le pointeur, A appuie ; tous les écrans marchent ainsi, casino et atelier compris.
            var l = Dead(new Vector2(Axis(JoyAxis.LeftX), Axis(JoyAxis.LeftY))); if (l != Vector2.Zero) { var size = GetViewport().GetVisibleRect().Size; pointer = (GetViewport().GetMousePosition() + l * l.Length() * dt * 1500).Clamp(Vector2.Zero, size); GetViewport().WarpMouse(pointer); }
        }
        void Click(bool down) { if (pressed == down) return; pressed = down; var at = GetViewport().GetScreenTransform() * GetViewport().GetMousePosition(); Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at, ButtonMask = down ? MouseButtonMask.Left : 0 }); }
        public override void _Input(InputEvent e)
        {
            if (g.Hud == null || g.Player == null) return;
            if (Capture(e)) return; switch (e)
            {
                case InputEventMouseMotion m: if (m.ScreenRelative.LengthSquared() > 4) Stick = false; if (Seized) g.Hud.Pad.Look += m.ScreenRelative * .62f; break;
                case InputEventMouseButton { Pressed: true } b when Seized: Press(b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown ? Binds.Wheel : -(int)b.ButtonIndex, false); break;
                case InputEventJoypadMotion j: if (Mathf.Abs(j.AxisValue) > .4f) Stick = true; if (j.Axis is JoyAxis.TriggerLeft or JoyAxis.TriggerRight) { int n = j.Axis == JoyAxis.TriggerLeft ? 0 : 1; if (j.AxisValue < .3f) low[n] = true; else if (j.AxisValue > .5f && low[n]) { low[n] = false; if (Seized) Press(100 + (int)j.Axis, true); } } break;
                case InputEventJoypadButton j: Stick = true; Button(j.ButtonIndex, j.Pressed); break;
                case InputEventKey { Pressed: true, Echo: false } k: Stick = false; Down(k); break;
            }
        }
        void Button(JoyButton b, bool down)
        {
            if (!Seized) { if (b == JoyButton.A) Click(down); else if (down && b is JoyButton.B or JoyButton.Start && down && g.Hud.MenuOpen) g.Hud.Back(); return; } if (!down) return; if (b == JoyButton.Start) g.Hud.PauseMenu(); else Press(1 + (int)b, true);
        }
        /// <summary>Une touche vient d'être enfoncée en jeu : fait l'action qui lui est donnée en ce moment.</summary>
        void Press(int code, bool pad)
        {
            var car = g.Player.Car; var now = car == null ? Binds.When.Foot : car.IsAir ? Binds.When.Air : Binds.When.Car; int from = pad ? 2 : 0;
            foreach (var it in Binds.All) if (!it.Hold && (it.On == now || it.On == Binds.When.Always) && (Keys[it.A, from] == code || Keys[it.A, from + 1] == code))
                    switch (it.A) { case Act.Jump: g.Input.Jump(); return; case Act.Swap: g.Guns.Swap(); return; case Act.Reload: g.Guns.Reload(); return; case Act.Slide: Slide(); return; case Act.Use: g.Input.Use(); return; case Act.View: g.Input.Cam(); return; case Act.Map: g.Hud.BigMap(); return; case Act.Phone: g.Hud.Phone(); return; case Act.Say: g.Hud.SayMenu(); return; case Act.Bite: g.Inn.Taste(); return; case Act.Lay: g.Inn.Shelve(); return; case Act.Radio: g.Radio.Next(); return; case Act.Stunt: g.Hud.Stunt(); return; }
        }
        void Slide() { if (g.Player.Car is not { CanSlide: true }) return; g.Save.Slide = !g.Save.Slide; g.Hud.Toast(g.Save.Slide ? "Slide mode: throw it in, hold the gas, steer the angle." : "Grip mode."); }
        void Down(InputEventKey k)
        {
            var c = k.PhysicalKeycode; if (c == Godot.Key.F11 || c == Godot.Key.Enter && k.AltPressed) { g.Save.Full = !g.Save.Full; Window(g.Save); return; } if (g.Hud.Typing) return;
            if (g.Ending != Game.Fate.None) { if (c is Godot.Key.Enter or Godot.Key.Space || Is(Act.Use, c)) g.Leave(0); return; } if (c == Godot.Key.Escape) { if (g.Hud.MenuOpen) g.Hud.Back(); else if (Seized) g.Hud.PauseMenu(); return; } if (Is(Act.Map, c) && g.Hud.MapOpen) { g.Hud.Close(); return; } if (!Seized) return;
            Press((int)c, false);
        }
        bool Is(Act a, Key k) => Keys[a, 0] == (int)k || Keys[a, 1] == (int)k;
        /// <summary>Fenêtre ou plein écran, retenu dans la sauvegarde.</summary>
        public static void Window(SaveData s) { if (On && DisplayServer.GetName() != "headless") DisplayServer.WindowSetMode(s.Full ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed); }
        /// <summary>Images par seconde : au rythme de l'écran sur ordinateur.</summary>
        public static int Rate(SaveData s) => !On ? s.Rate > 0 ? Math.Min(s.Rate, Fastest) : s.Fps60 ? 60 : 30 : !s.Fps60 ? 30 : Mathf.Clamp(Mathf.RoundToInt(DisplayServer.ScreenGetRefreshRate()), 60, 240);
        /// <summary>Le plus rapide que l'écran du téléphone montre : 60 ou 90.</summary>
        static int Fastest => DisplayServer.ScreenGetRefreshRate() > 85 ? 90 : 60;
        /// <summary>Choix suivant : 30, 45, 60, puis 90 si l'écran suit.</summary>
        public static void Faster(SaveData s) { if (On) { s.Fps60 = !s.Fps60; return; } s.Rate = Rate(s) switch { 30 => 45, 45 => 60, 60 when Fastest > 60 => 90, _ => 30 }; s.Fps60 = s.Rate >= 60; }
        /// <summary>Nom de la touche d'une action, pour l'appareil utilisé en dernier.</summary>
        public string Cap(Act a) { int from = Stick ? 2 : 0, c = Keys[a, from] != 0 ? Keys[a, from] : Keys[a, from + 1]; return c == 0 ? "?" : Binds.Label(c, Stick); }
    }

    /// <summary>Sur ordinateur, l'action possible s'affiche avec sa touche.</summary>
    public sealed partial class KeyView : HudView
    {
        string act = "", cap = "";
        protected override string State(float dt) { act = G.Hud.Doing; cap = G.Pc?.Cap(Act.Use) ?? ""; Visible = Pc.On && act != ""; return act + cap; }
        protected override void Paint() { if (act == "") return; string t = act[..1] + act[1..].ToLowerInvariant(); float key = Mathf.Max(48, Ui.Wide(Ui.Bold, cap, 32) + 24), w = Ui.Wide(Ui.Bold, t, 32) + 56 + key, x = (Size.X - w) / 2; DrawStyleBox(Ui.Box(new Color(.04f, .085f, .11f, .72f), 18), new Rect2(x, 0, w, 70)); DrawStyleBox(Ui.Box(Hud.Amber, 11), new Rect2(x + 11, 11, key, 48)); Ui.Write(Ui.Bold, new Vector2(x + 11, 47), cap, 32, new Color(.09f, .12f, .14f), HorizontalAlignment.Center, key); Ui.Write(Ui.Bold, new Vector2(x + 30 + key, 46), t, 32, Hud.Ink, HorizontalAlignment.Left, w); }
    }
    public sealed partial class Hud
    {
        public string Doing => action; /// <summary>Un champ de texte a la main : les lettres vont au texte, pas au jeu.</summary>
        public bool Typing => GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit; public bool MapOpen => menu != null && page == "map";
        /// <summary>Échap ou B : ferme la fiche ouverte.</summary>
        public void Back() { if (menu == null || page == "home") return; if (page == "keys") { Settings(); return; } if (home) Title(); else Close(); }
    }
}
