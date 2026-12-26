using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Ce que le joueur peut faire sur ordinateur. L'ordre est enregistré : ajouter seulement à la fin.</summary>
    public enum Act { Forward, Back, Left, Right, Run, Jump, Fire, Aim, Swap, Reload, Gas, Brake, SteerLeft, SteerRight, Handbrake, Slide, Up, Down, Cannon, Use, View, Map, Phone, Say, Bite, Lay, Radio, Stunt }

    /// <summary>Touches choisies par le joueur : deux au clavier ou à la souris, deux à la manette, par action.
    /// Codes : touche physique (positif), bouton de souris (négatif, molette = -4) ; manette : 1 + bouton, ou 100 + axe d'une gâchette ; 0 : rien.</summary>
    public sealed class Binds
    {
        public enum When { Foot, Car, Air, Always } public const int Slots = 4, Wheel = -4; public static readonly string[] Groups = { "On foot", "Driving", "Aircraft", "Everywhere" };
        public sealed record Deed(Act A, When On, string Name, bool Hold, int K1, int K2, int P1, int P2);
        static int K(Key k) => (int)k; static int J(JoyButton b) => 1 + (int)b; const int LT = 100 + (int)JoyAxis.TriggerLeft, RT = 100 + (int)JoyAxis.TriggerRight;
        public static readonly Deed[] All = {
            new(Act.Forward, When.Foot, "Walk forward", true, K(Key.W), K(Key.Up), 0, 0), new(Act.Back, When.Foot, "Walk back", true, K(Key.S), K(Key.Down), 0, 0), new(Act.Left, When.Foot, "Walk left", true, K(Key.A), K(Key.Left), 0, 0), new(Act.Right, When.Foot, "Walk right", true, K(Key.D), K(Key.Right), 0, 0),
            new(Act.Run, When.Foot, "Run", true, K(Key.Shift), 0, J(JoyButton.RightShoulder), J(JoyButton.LeftStick)), new(Act.Jump, When.Foot, "Jump", false, K(Key.Space), 0, J(JoyButton.A), 0), new(Act.Fire, When.Foot, "Fire", true, -1, K(Key.F), RT, 0), new(Act.Aim, When.Foot, "Aim", true, -2, 0, LT, 0),
            new(Act.Swap, When.Foot, "Change weapon", false, K(Key.Q), Wheel, J(JoyButton.Y), 0), new(Act.Reload, When.Foot, "Reload", false, K(Key.R), 0, J(JoyButton.B), 0),
            new(Act.Gas, When.Car, "Gas", true, K(Key.W), K(Key.Up), RT, 0), new(Act.Brake, When.Car, "Brake, reverse", true, K(Key.S), K(Key.Down), LT, 0), new(Act.SteerLeft, When.Car, "Steer left", true, K(Key.A), K(Key.Left), 0, 0), new(Act.SteerRight, When.Car, "Steer right", true, K(Key.D), K(Key.Right), 0, 0),
            new(Act.Handbrake, When.Car, "Handbrake, drift", true, K(Key.Space), 0, J(JoyButton.A), J(JoyButton.RightShoulder)), new(Act.Slide, When.Car, "Slide or grip", false, K(Key.G), 0, J(JoyButton.Y), 0),
            new(Act.Up, When.Air, "Climb, power", true, K(Key.Space), 0, RT, 0), new(Act.Down, When.Air, "Descend, slow", true, K(Key.Shift), 0, LT, 0), new(Act.Cannon, When.Air, "Cannon", true, -1, K(Key.F), J(JoyButton.RightShoulder), 0),
            new(Act.Use, When.Always, "Use, get in, talk", false, K(Key.E), 0, J(JoyButton.X), 0), new(Act.View, When.Always, "Change view", false, K(Key.V), 0, J(JoyButton.RightStick), 0), new(Act.Map, When.Always, "Map", false, K(Key.M), 0, J(JoyButton.Back), 0), new(Act.Phone, When.Always, "Phone", false, K(Key.Tab), 0, J(JoyButton.DpadDown), 0), new(Act.Say, When.Always, "Talk to players", false, K(Key.T), 0, J(JoyButton.DpadUp), 0),
            new(Act.Bite, When.Foot, "Eat or drink", false, K(Key.C), 0, J(JoyButton.DpadLeft), 0), new(Act.Lay, When.Foot, "Put down", false, K(Key.X), 0, J(JoyButton.DpadRight), 0), new(Act.Radio, When.Car, "Radio station", false, K(Key.N), 0, J(JoyButton.DpadRight), 0),
            new(Act.Stunt, When.Air, "Stunts or easy flight", false, K(Key.G), 0, J(JoyButton.Y), 0) };
        readonly int[] v = All.SelectMany(i => new[] { i.K1, i.K2, i.P1, i.P2 }).ToArray(); public int this[Act a, int slot] => v[(int)a * Slots + slot];

        /// <summary>Relit la sauvegarde ; une valeur absurde laisse la touche d'origine.</summary>
        public Binds(List<int> saved) { if (saved != null) for (int i = 0; i < Math.Min(saved.Count, v.Length); i++) if (Fits(All[i / Slots], saved[i], i % Slots > 1)) v[i] = saved[i]; }
        public List<int> Pack() => v.ToList();
        /// <summary>Échap, F11, Start et le bouton de la console restent au jeu : on peut toujours rouvrir le menu.</summary>
        public static bool Fits(Deed it, int c, bool pad) => c == 0 || (pad ? c is LT or RT || c >= 1 && c <= 21 && c != J(JoyButton.Start) && c != J(JoyButton.Guide) : c < 0 ? c is -1 or -2 or -3 or -8 or -9 || c == Wheel && !it.Hold : c < 1 << 24 && c != K(Key.Escape) && c != K(Key.F11) && c != K(Key.Backspace));
        /// <summary>Deux actions ne se gênent que si elles servent au même moment. En vol, on se dirige avec les touches de marche.</summary>
        public static bool Clash(Deed a, Deed b) => a.A != b.A && (a.On == b.On || a.On == When.Always || b.On == When.Always || a.On == When.Air && b.A <= Act.Right || b.On == When.Air && a.A <= Act.Right);
        bool Free(Deed it, int code, int from) { for (int i = 0; i < All.Length; i++) if (Clash(it, All[i])) for (int s = from; s < from + 2; s++) if (v[i * Slots + s] == code) return false; return true; }

        /// <summary>Donne une touche à une action. Si une autre s'en servait au même moment, elle reçoit l'ancienne. Rend ce qui a changé ailleurs.</summary>
        public string Give(Act a, int slot, int code)
        {
            var me = All[(int)a]; int from = slot / 2 * 2, at = (int)a * Slots + slot, old = v[at]; if (!Fits(me, code, slot > 1) || code == old) return ""; if (code == 0) { v[at] = 0; return ""; }
            int twin = (int)a * Slots + (slot ^ 1); if (v[twin] == code) { v[twin] = old; v[at] = code; return ""; } v[at] = code; var said = new List<string>();
            foreach (var o in All) if (Clash(me, o)) for (int s = from; s < from + 2; s++)
                    { int i = (int)o.A * Slots + s; if (v[i] != code) continue; v[i] = 0; if (old != 0 && Fits(o, old, slot > 1) && Free(o, old, from) && v[(int)o.A * Slots + (s ^ 1)] != old) v[i] = old; bool none = v[(int)o.A * Slots + from] == 0 && v[(int)o.A * Slots + from + 1] == 0; said.Add(v[i] != 0 ? $"{o.Name} is now {Label(old, slot > 1)}." : none ? $"{o.Name} has no key left." : $"{Label(code, slot > 1)} removed from {o.Name}."); }
            return string.Join(" ", said);
        }
        /// <summary>Nom de la touche telle qu'elle est écrite sur ce clavier : W se lit Z sur un clavier français.</summary>
        public static string Label(int c, bool pad)
        {
            if (c == 0) return "-"; if (pad) return c == LT ? "LT" : c == RT ? "RT" : (JoyButton)(c - 1) switch { JoyButton.LeftShoulder => "LB", JoyButton.RightShoulder => "RB", JoyButton.LeftStick => "LS click", JoyButton.RightStick => "RS click", JoyButton.DpadUp => "D-pad up", JoyButton.DpadDown => "D-pad down", JoyButton.DpadLeft => "D-pad left", JoyButton.DpadRight => "D-pad right", JoyButton.Back => "Back", JoyButton.A or JoyButton.B or JoyButton.X or JoyButton.Y => ((JoyButton)(c - 1)).ToString(), _ => "Button " + (c - 1) };
            if (c < 0) return c switch { -1 => "Left click", -2 => "Right click", -3 => "Middle click", Wheel => "Wheel", _ => "Mouse " + (-c - 4) }; var k = (Key)c; string s = OS.GetKeycodeString(k); if (DisplayServer.GetName() == "headless") return s;
            string own = OS.GetKeycodeString(DisplayServer.KeyboardGetLabelFromPhysical(k)); return own != "" && own.All(x => Ui.Bold.HasChar(x)) ? own : s;
        }
    }

    public sealed partial class Hud
    {
        int keyGroup; bool keyPad; string keyNote = ""; (Act A, int Slot)? asking;
        public void Controls() { keyPad = g.Pc?.Stick ?? false; keyNote = ""; asking = null; KeysPage(); }
        /// <summary>Réglage des touches : on clique une case, puis on appuie sur la touche voulue.</summary>
        void KeysPage()
        {
            var pc = g.Pc; if (pc == null) { Settings(); return; } badge = "gear"; var v = Open("Controls", keyPad ? "Click a box, then press a button on the controller. The left stick always moves and steers, the right stick looks around, Start opens the menu." : "Click a box, then press a key or a mouse button. Esc always opens the menu and F11 switches full screen."); Keep("keys");
            Button Small(string s, float w, Action a, bool on, string name = null) { var b = new Button { Text = s, CustomMinimumSize = new Vector2(w, 62), FocusMode = Control.FocusModeEnum.None, ClipText = true }; if (name != null) b.Name = name; b.AddThemeFontOverride("font", Ui.Bold); b.AddThemeFontSizeOverride("font_size", 27); var ink = on ? new Color(.09f, .12f, .14f) : s == "-" ? new Color(1, .68f, .62f) : Ink; foreach (string k in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" }) b.AddThemeColorOverride(k, ink); var face = on ? Amber : new Color(.115f, .205f, .245f); foreach (var (state, c) in new[] { ("normal", face), ("hover", face.Lightened(.08f)), ("pressed", face.Lightened(.16f)) }) b.AddThemeStyleboxOverride(state, Ui.Box(c, 14, new Color(1, 1, 1, .09f))); b.Pressed += a; return b; }
            HBoxContainer Line(int gap) { var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", gap); return h; }
            var tabs = Line(12); v.AddChild(tabs); for (int i = 0; i < Binds.Groups.Length; i++) { int n = i; tabs.AddChild(Small(Binds.Groups[i], 280, () => { keyGroup = n; keyNote = ""; KeysPage(); }, i == keyGroup, "Group" + i)); }
            var grid = new GridContainer { Columns = 2 }; grid.AddThemeConstantOverride("h_separation", 28); grid.AddThemeConstantOverride("v_separation", 10); v.AddChild(grid);
            foreach (var it in Binds.All.Where(x => (int)x.On == keyGroup))
            {
                if (keyPad && it.A is <= Act.Right or Act.SteerLeft or Act.SteerRight) continue; var h = Line(8); grid.AddChild(h); var l = new Label { Text = it.Name, CustomMinimumSize = new Vector2(216, 62), VerticalAlignment = VerticalAlignment.Center, ClipText = true }; l.AddThemeFontOverride("font", Ui.Regular); l.AddThemeFontSizeOverride("font_size", 28); l.AddThemeColorOverride("font_color", Ink); h.AddChild(l);
                for (int s = 0; s < 2; s++) { int slot = (keyPad ? 2 : 0) + s; bool now = asking == (it.A, slot); int code = pc.Keys[it.A, slot]; var b = Small(now ? "Press..." : Binds.Label(code, keyPad), 165, () => AskKey(it, slot), now, $"Key{it.A}{slot}"); if (code == 0 && !now && pc.Keys[it.A, slot ^ 1] != 0) b.AddThemeColorOverride("font_color", Ui.Dim); h.AddChild(b); }
            }
            var note = new Label { Text = asking != null ? keyPad ? "Press a button. Esc or Start cancels, Backspace empties the box." : "Press a key. Esc cancels, Backspace empties the box." : keyNote != "" ? keyNote : keyGroup == 2 ? "Aircraft turn and tilt with the walking keys." : "If a key is already taken, the two actions swap.", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(0, 40) }; note.AddThemeFontOverride("font", Ui.Regular); note.AddThemeFontSizeOverride("font_size", 27); note.AddThemeColorOverride("font_color", asking != null || keyNote != "" ? Amber : Ui.Dim); v.AddChild(note);
            var foot = Line(12); v.AddChild(foot); foot.AddChild(Small(keyPad ? "Keyboard and mouse" : "Controller", 377, () => { keyPad = !keyPad; keyNote = ""; KeysPage(); }, false, "KeyDevice")); foot.AddChild(Small("Reset all keys", 377, () => { g.Save.Keys = null; g.SaveNow(false); keyNote = "All keys are back to their first setting."; KeysPage(); }, false, "KeyReset")); foot.AddChild(Small("Back", 377, Settings, false, "KeyBack"));
        }
        void AskKey(Binds.Deed it, int slot)
        {
            asking = (it.A, slot); keyNote = ""; KeysPage(); g.Pc.Listen(it, slot > 1, code =>
            {
                asking = null; if (code is { } c) { var b = new Binds(g.Save.Keys); keyNote = b.Give(it.A, slot, c); g.Save.Keys = b.Pack(); g.SaveNow(false); } if (MenuOpen && page == "keys") KeysPage();
            });
        }
    }
}
