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

        /// <summary>Commandes tenues, lues à chaque pas.</summary>
        public void Read(TouchState s, float dt)
        {
            float X(Key a, Key b, Key c, Key d) => (Key(b) || Key(d) ? 1 : 0) - (Key(a) || Key(c) ? 1 : 0); var k = new Vector2(X(Godot.Key.A, Godot.Key.D, Godot.Key.Left, Godot.Key.Right), X(Godot.Key.S, Godot.Key.W, Godot.Key.Down, Godot.Key.Up)); var l = Dead(new Vector2(Axis(JoyAxis.LeftX), -Axis(JoyAxis.LeftY))); var car = g.Player.Car; bool air = car is { IsAir: true }, armed = air && car.Spec.Armed; float rt = Axis(JoyAxis.TriggerRight), lt = Axis(JoyAxis.TriggerLeft); bool click = Seized && Input.IsMouseButtonPressed(MouseButton.Left), space = Key(Godot.Key.Space), shift = Key(Godot.Key.Shift);
            s.Move = k != Vector2.Zero ? k.LimitLength(1) : l; if (l != Vector2.Zero) steer = l.X * Mathf.Lerp(.55f, 1, Mathf.Abs(l.X)); else steer = Mathf.MoveToward(steer, k.X, dt * (k.X == 0 || k.X * steer < 0 ? 7 : 2.8f)); s.Steer = air ? s.Move.X : steer; if (car == null) steer = 0;
            s.Run = shift || Joy(JoyButton.LeftStick) || Joy(JoyButton.RightShoulder); s.Fire = car == null && (click || Key(Godot.Key.F) || rt > .4f);
            if (air) { s.Gas = space || rt > .3f; s.Brake = shift || lt > .3f; s.Handbrake = armed && (click || Key(Godot.Key.F) || Joy(JoyButton.RightShoulder)); } else { s.Gas = k.Y > 0 || rt > .12f; s.Brake = k.Y < 0 || lt > .12f; s.Handbrake = space || Joy(JoyButton.A) || Joy(JoyButton.RightShoulder); }
            if (car == null && g.Guns.Drawn) { bool aim = Seized && Input.IsMouseButtonPressed(MouseButton.Right) || lt > .4f; if (aim != g.Guns.Zoom && (aim || aimed)) g.Guns.ToggleZoom(); aimed = aim; }
        }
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
            switch (e)
            {
                case InputEventMouseMotion m: if (m.ScreenRelative.LengthSquared() > 4) Stick = false; if (Seized) g.Hud.Pad.Look += m.ScreenRelative * .62f; break;
                case InputEventMouseButton { Pressed: true } b when Seized: if (b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && g.Player.Car == null) g.Guns.Swap(); break;
                case InputEventJoypadMotion j when Mathf.Abs(j.AxisValue) > .4f: Stick = true; break;
                case InputEventJoypadButton j: Stick = true; Button(j.ButtonIndex, j.Pressed); break;
                case InputEventKey { Pressed: true, Echo: false } k: Stick = false; Down(k); break;
            }
        }
        void Button(JoyButton b, bool down)
        {
            if (!Seized) { if (b == JoyButton.A) Click(down); else if (down && b is JoyButton.B or JoyButton.Start && down && g.Hud.MenuOpen) g.Hud.Back(); return; } if (!down) return; bool foot = g.Player.Car == null;
            switch (b) { case JoyButton.A: if (foot) g.Input.Jump(); break; case JoyButton.X: g.Input.Use(); break; case JoyButton.Y: if (foot) g.Guns.Swap(); else Slide(); break; case JoyButton.B: if (foot) g.Guns.Reload(); break; case JoyButton.RightStick: g.Input.Cam(); break; case JoyButton.Start: g.Hud.PauseMenu(); break; case JoyButton.Back: g.Hud.BigMap(); break; case JoyButton.DpadUp: g.Hud.SayMenu(); break; case JoyButton.DpadDown: g.Hud.Phone(); break; }
        }
        void Slide() { if (g.Player.Car is not { CanSlide: true }) return; g.Save.Slide = !g.Save.Slide; g.Hud.Toast(g.Save.Slide ? "Slide mode: throw it in, hold the gas, steer the angle." : "Grip mode."); }
        void Down(InputEventKey k)
        {
            var c = k.PhysicalKeycode; if (c == Godot.Key.F11 || c == Godot.Key.Enter && k.AltPressed) { g.Save.Full = !g.Save.Full; Window(g.Save); return; } if (g.Hud.Typing) return;
            if (g.Ending != Game.Fate.None) { if (c is Godot.Key.Enter or Godot.Key.E or Godot.Key.Space) g.Leave(0); return; } if (c == Godot.Key.Escape) { if (g.Hud.MenuOpen) g.Hud.Back(); else if (Seized) g.Hud.PauseMenu(); return; } if (c == Godot.Key.M && g.Hud.MapOpen) { g.Hud.Close(); return; } if (!Seized) return;
            switch (c) { case Godot.Key.Space: g.Input.Jump(); break; case Godot.Key.E: g.Input.Use(); break; case Godot.Key.V: g.Input.Cam(); break; case Godot.Key.G: Slide(); break; case Godot.Key.Q: g.Guns.Swap(); break; case Godot.Key.R: g.Guns.Reload(); break; case Godot.Key.M: g.Hud.BigMap(); break; case Godot.Key.T: g.Hud.SayMenu(); break; case Godot.Key.Tab: g.Hud.Phone(); break; }
        }
        /// <summary>Fenêtre ou plein écran, retenu dans la sauvegarde.</summary>
        public static void Window(SaveData s) { if (On && DisplayServer.GetName() != "headless") DisplayServer.WindowSetMode(s.Full ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed); }
        /// <summary>Images par seconde : au rythme de l'écran sur ordinateur.</summary>
        public static int Rate(bool fast) => !fast ? 30 : !On ? 60 : Mathf.Clamp(Mathf.RoundToInt(DisplayServer.ScreenGetRefreshRate()), 60, 240);
        public string Name3(string act) => act switch { "use" => Stick ? "X" : "E", _ => "" };
        public static readonly (string What, string Keys, string Pad)[] Table = { ("Move, steer", "WASD or arrows", "Left stick"), ("Look around", "Mouse", "Right stick"), ("Use, get in, talk", "E", "X"), ("Run", "Shift", "RB"), ("Jump", "Space", "A"), ("Fire", "Left click", "RT"), ("Aim", "Right click", "LT"), ("Change weapon", "Q or wheel", "Y"), ("Reload", "R", "B"), ("Gas and brake", "W and S", "RT and LT"), ("Handbrake, drift", "Space", "A or RB"), ("Slide or grip mode", "G", "Y"), ("Change view", "V", "Right stick click"), ("Aircraft up and down", "Space and Shift", "RT and LT"), ("Map", "M", "Back"), ("Phone", "Tab", "D-pad down"), ("Talk to players", "T", "D-pad up"), ("Menu", "Esc", "Start"), ("Full screen", "F11", "") };
    }

    /// <summary>Sur ordinateur, l'action possible s'affiche avec sa touche.</summary>
    public sealed partial class KeyView : HudView
    {
        string act = "", cap = "";
        protected override string State(float dt) { act = G.Hud.Doing; cap = G.Pc?.Name3("use") ?? ""; Visible = Pc.On && act != ""; return act + cap; }
        protected override void Paint() { if (act == "") return; string t = act[..1] + act[1..].ToLowerInvariant(); float w = Ui.Wide(Ui.Bold, t, 32) + 104, x = (Size.X - w) / 2; DrawStyleBox(Ui.Box(new Color(.04f, .085f, .11f, .72f), 18), new Rect2(x, 0, w, 70)); DrawStyleBox(Ui.Box(Hud.Amber, 11), new Rect2(x + 11, 11, 48, 48)); Ui.Write(Ui.Bold, new Vector2(x + 11, 47), cap, 32, new Color(.09f, .12f, .14f), HorizontalAlignment.Center, 48); Ui.Write(Ui.Bold, new Vector2(x + 78, 46), t, 32, Hud.Ink, HorizontalAlignment.Left, w); }
    }
    public sealed partial class Hud
    {
        public string Doing => action; /// <summary>Un champ de texte a la main : les lettres vont au texte, pas au jeu.</summary>
        public bool Typing => GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit; public bool MapOpen => menu != null && page == "map";
        /// <summary>Échap ou B : ferme la fiche ouverte.</summary>
        public void Back() { if (menu == null || page == "home") return; if (home) Title(); else Close(); }
        public void Controls() { bool pad = g.Pc?.Stick ?? false; badge = "gear"; Open("Controls", "", Pc.Table.Where(t => !pad || t.Pad != "").Select(t => (t.What + "  " + (pad ? t.Pad : t.Keys), (Action)Controls)).Append(("Back", Settings)).ToArray()); }
    }
}
