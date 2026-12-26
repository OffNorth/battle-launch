using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Place et taille des commandes tactiles : celles d'origine, puis ce que le joueur a déplacé.</summary>
    public sealed partial class TouchPad
    {
        public const string Lever1 = "STICK"; public float Zoom { get; private set; } = 1; public bool Lefty { get; private set; } List<int> moved; /* numéro, x, y, taille en % ; le rond a le numéro 99 */
        /// <summary>Bouton en cours de déplacement et sa place sous le doigt.</summary>
        public string Held; public Vector2 HeldAt;
        static readonly Dictionary<string, Vector2> Mirrored = new() { ["SAY"] = new(600, 470), ["RADIO"] = new(600, 330) }; // à gauche, la mini-carte et les jauges prennent leur place
        public void Fit(SaveData s) { Zoom = s.PadSize; Lefty = s.Lefty; moved = s.Pads; SelfModulate = new Color(1, 1, 1, s.PadInk); QueueRedraw(); H.Sides(s.Lefty && !Pc.On); }
        static string Same(string n) => n switch { "BITE" or "SEA" => "FIRE", "LAY" => "AIM", _ => n }; // jamais montrés en même temps
        int Number(string n) => n == Lever1 ? 99 : Keys.FindIndex(k => k.Name == n);
        int Slot(string n) { if (moved == null) return -1; int id = Number(n); for (int i = 0; i + 3 < moved.Count; i += 4) if (moved[i] == id) return i; return -1; }
        /// <summary>Distance au coin de l'écran, avant agrandissement.</summary>
        Vector2 Off(string n) { n = Same(n); int i = Slot(n); return i >= 0 ? new Vector2(moved[i + 1], moved[i + 2]) : n == Lever1 ? new Vector2(250, 240) : Lefty && Mirrored.TryGetValue(n, out var m) ? m : this[n].Off; }
        public float Scaled(string n) { int i = Slot(Same(n)); return i >= 0 ? moved[i + 3] / 100f : 1; }
        public float Radius(string n) => (n == Lever1 ? 160 : this[n].R * Scaled(n)) * Zoom; float Radius(Key k) => Radius(k.Name);
        public Vector2 At(string n) { if (Held != null && Same(n) == Held) return HeldAt; var o = Off(n) * Zoom; bool left = n == Lever1 != Lefty; return Inside(new Vector2(left ? o.X : Size.X - o.X, Size.Y - o.Y), Radius(n)); } Vector2 At(Key k) => At(k.Name);
        Vector2 StickAt => At(Lever1);
        /// <summary>Dans l'écran, et sous le bouton du menu.</summary>
        Vector2 Inside(Vector2 p, float r) => new(Mathf.Clamp(p.X, r + 6, Mathf.Max(r + 6, Size.X - r - 6)), Mathf.Clamp(p.Y, r + 136, Mathf.Max(r + 136, Size.Y - r - 6)));
        /// <summary>Le pouce se pose dans la zone du rond : son quart d'écran, ou le rond lui-même s'il a été déplacé.</summary>
        bool OnStick(Vector2 p) => p.Y > Size.Y * .4f && (Lefty ? p.X > Size.X * .6f : p.X < Size.X * .4f) || p.DistanceTo(StickAt) < StickR * 1.1f;
        /// <summary>Commandes réglables, à pied ou en véhicule.</summary>
        public IEnumerable<string> Movable(bool drive) { yield return Lever1; foreach (var k in Keys) if (Same(k.Name) == k.Name && (k.Mode == 0 || k.Mode == (drive ? 2 : 1))) yield return k.Name; }
        /// <summary>Une autre commande visible en même temps est-elle recouverte ?</summary>
        public string Clash(string n)
        {
            int mode = n == Lever1 ? 0 : this[n].Mode; foreach (bool drive in new[] { false, true }) { if (mode == (drive ? 1 : 2)) continue; foreach (string o in Movable(drive)) if (o != n && At(o).DistanceTo(At(n)) < (Radius(o) + Radius(n)) * .95f) return o; } return null;
        }
        /// <summary>Pose une commande. Rien ne change si elle en recouvrirait une autre.</summary>
        public bool Place(SaveData s, string n, Vector2 at, float size)
        {
            Held = null; var kept = s.Pads == null ? null : new List<int>(s.Pads); size = n == Lever1 ? 1 : Mathf.Clamp(size, .7f, 1.5f); float r = (n == Lever1 ? 160 : this[n].R * size) * Zoom; at = Inside(at, r); bool left = n == Lever1 != Lefty; var o = new Vector2(left ? at.X : Size.X - at.X, Size.Y - at.Y) / Zoom;
            s.Pads ??= new List<int>(); moved = s.Pads; int i = Slot(n); if (i < 0) { i = moved.Count; moved.AddRange(new[] { Number(n), 0, 0, 0 }); } moved[i + 1] = Mathf.RoundToInt(o.X); moved[i + 2] = Mathf.RoundToInt(o.Y); moved[i + 3] = Mathf.RoundToInt(size * 100); if (Clash(n) == null) { QueueRedraw(); return true; } s.Pads = moved = kept; return false;
        }
        /// <summary>Dessine les commandes d'une page pour l'éditeur, même celles qui sont cachées en ce moment.</summary>
        public void Preview(bool drive, string chosen) { Lever(); foreach (string n in Movable(drive)) { if (n != Lever1) Paint(this[n], n is "USE" ? "ACTION" : n == "SLIDE" ? "GRIP" : n); if (n == chosen) Pen.Arc(At(n), Radius(n) + 7, 0, Mathf.Tau, Held != null && Clash(n) != null ? Ui.Red : Ui.Teal, 5); } }
    }

    /// <summary>Déplacer et redimensionner les commandes tactiles, par-dessus la ville à l'arrêt.</summary>
    public sealed partial class PadEditor : Control
    {
        public TouchPad Pad; public SaveData Save; public bool Drive; public string Chosen; public Action<string> Told; Vector2 grip; bool held;
        public override void _GuiInput(InputEvent e)
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
            {
                if (b.Pressed) { string best = null; float d = 1e9f; foreach (string n in Pad.Movable(Drive)) { float q = Pad.At(n).DistanceTo(b.Position) / Pad.Radius(n); if (q < 1.15f && q < d) { d = q; best = n; } } Chosen = best; held = best != null; if (held) { grip = Pad.At(best) - b.Position; Pad.HeldAt = Pad.At(best); Pad.Held = best; } Told?.Invoke(best == null ? "" : null); }
                else if (held) { held = false; bool ok = Pad.Place(Save, Chosen, b.Position + grip, Pad.Scaled(Chosen)); Sfx.Tick(); Told?.Invoke(ok ? null : "Two buttons cannot overlap. It went back to its place."); }
                QueueRedraw();
            }
            else if (e is InputEventMouseMotion m && held) { Pad.HeldAt = m.Position + grip; QueueRedraw(); }
        }
        public void Grow(float by) { if (Chosen == null || Chosen == TouchPad.Lever1) { Told?.Invoke(Chosen == null ? "Touch a button first." : "The thumb stick follows the general button size."); return; } bool ok = Pad.Place(Save, Chosen, Pad.At(Chosen), Pad.Scaled(Chosen) + by); Told?.Invoke(ok ? null : "No room to make it bigger here."); QueueRedraw(); }
        public override void _ExitTree() { Pad.Held = null; }
        public override void _Draw() { Pen.Begin(this); Pad.Preview(Drive, Chosen); Pen.End(); }
    }

    /// <summary>Durées réelles des dernières images, menus et chargements exclus.</summary>
    public static class Pace
    {
        static readonly float[] ring = new float[3600]; static int at; public static int Count { get; private set; } static long last; public static float Loading;
        public static void Clear() { at = Count = 0; last = 0; }
        public static void Mark(bool playing) { long t = System.Diagnostics.Stopwatch.GetTimestamp(); if (playing && last != 0) Add((t - last) / (float)System.Diagnostics.Stopwatch.Frequency); last = playing ? t : 0; }
        public static void Add(float s) { if (s is <= 0 or > 2) return; ring[at] = s; at = (at + 1) % ring.Length; Count = Math.Min(Count + 1, ring.Length); }
        /// <summary>Moyenne, puis moyenne du centième d'images le plus lent, en images par seconde ; et part des images en retard d'une moitié.</summary>
        public static (float mean, float low, float late) Read()
        {
            if (Count == 0) return default; var a = new float[Count]; Array.Copy(ring, a, Count); Array.Sort(a); float sum = 0, worst = 0; foreach (float x in a) sum += x; int n = Math.Max(1, Count / 100), late = 0; for (int i = Count - n; i < Count; i++) worst += a[i]; float mid = a[Count / 2]; foreach (float x in a) if (x > mid * 1.5f) late++; return (Count / sum, n / worst, late / (float)Count);
        }
        public static float Ram { get { try { return System.Environment.WorkingSet / 1048576f; } catch { return 0; } } }
        public static float Video => RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576f;
    }

    /// <summary>Mesure affichée en haut de l'écran, si le joueur la demande.</summary>
    public sealed partial class GaugeView : HudView
    {
        string line = ""; float t; public string Line => line;
        protected override string State(float dt) { if (!G.Save.Gauge) return line = ""; if ((t -= dt) <= 0) { t = .5f; var (_, low, _) = Pace.Read(); line = $"{G.Quality.Fps:0} FPS   slowest {low:0}   {Pace.Ram:0} MB   3D {G.Quality.Scale * 100:0}%"; } return line; }
        protected override void Paint() { if (line == "") return; float w = Ui.Wide(Ui.Bold, line, 22) + 28; DrawStyleBox(Ui.Box(new Color(.03f, .07f, .09f, .72f), 8), new Rect2(Size.X * .5f - w * .5f, 0, w, 30)); Ui.Write(Ui.Bold, new Vector2(Size.X * .5f - w * .5f, 23), line, 22, Hud.Ink, HorizontalAlignment.Center, w); }
    }

    public sealed partial class Hud
    {
        /// <summary>Mains inversées : les boutons passent à gauche, les messages à droite.</summary>
        public void Sides(bool lefty) { if (toasts == null) return; toasts.SetAnchorsPreset(lefty ? Control.LayoutPreset.TopRight : Control.LayoutPreset.TopLeft); toasts.OffsetLeft = lefty ? -860 : 36; toasts.OffsetRight = toasts.OffsetLeft + 480; toasts.OffsetTop = lefty ? 240 : 446; toasts.OffsetBottom = toasts.OffsetTop + 260; }
        public void Touches()
        {
            var s = g.Save; void Set(Action a) { a(); Pad.Fit(s); Touches(); } static float Next(float v, float step, float min, float max) => v + step > max + .01f ? min : v + step; badge = "gear";
            Open("Touch controls", "", ("Move and resize the buttons", () => PadMaker(false)), ($"Size of everything: {s.PadSize * 100:0}%", () => Set(() => s.PadSize = Next(s.PadSize, .05f, .8f, 1.2f))), ("Buttons on the: " + (s.Lefty ? "left" : "right"), () => Set(() => { s.Lefty = !s.Lefty; s.Pads = null; })), ($"Visibility: {s.PadInk * 100:0}%", () => Set(() => s.PadInk = Next(s.PadInk, .1f, .3f, 1))), ("Original layout", () => Set(() => { s.Pads = null; s.PadSize = s.PadInk = 1; s.Lefty = false; })), ("Back", () => { g.SaveNow(false); Settings(); }));
        }
        public PadEditor PadMaker(bool drive)
        {
            var box = Open("", ""); foreach (var c in menu.GetChildren()) { menu.RemoveChild(c); c.QueueFree(); } ((ColorRect)menu).Color = new Color(.02f, .05f, .07f, .45f); page = "pad";
            var ed = new PadEditor { Pad = Pad, Save = g.Save, Drive = drive, Name = "PadEditor", MouseFilter = Control.MouseFilterEnum.Stop }; menu.AddChild(ed); ed.Position = Pad.GlobalPosition; ed.Size = Pad.Size; var bar = new HBoxContainer(); bar.AddThemeConstantOverride("separation", 10); menu.AddChild(bar); bar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop); bar.GrowHorizontal = Control.GrowDirection.Both; bar.OffsetTop = 28;
            void B(string t, float w, Action a, bool on, string n) { var b = Tab(t, w, a, on); b.Name = n; bar.AddChild(b); } B("On foot", 150, () => PadMaker(false), !drive, "PadFoot"); B("In a vehicle", 190, () => PadMaker(true), drive, "PadDrive"); B("-", 66, () => ed.Grow(-.1f), false, "PadLess"); B("+", 66, () => ed.Grow(.1f), false, "PadMore"); B("Reset", 130, () => { g.Save.Pads = null; Pad.Fit(g.Save); ed.Chosen = null; ed.QueueRedraw(); }, false, "PadReset"); B("Done", 130, () => { g.SaveNow(false); Touches(); }, true, "PadDone");
            const string Help = "Drag a button where you want it. Touch one, then - or + to resize it."; var say = new Label { Text = Help, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore }; say.AddThemeFontOverride("font", Ui.Bold); say.AddThemeFontSizeOverride("font_size", 27); say.AddThemeColorOverride("font_color", Ink); menu.AddChild(say); say.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide); say.OffsetTop = 104; ed.Told = t => say.Text = string.IsNullOrEmpty(t) ? Help : t; return ed;
        }
        /// <summary>Mesures prises pendant le jeu, sur la dernière minute environ.</summary>
        public void Speeds()
        {
            var (mean, low, late) = Pace.Read(); var s = g.Save; badge = "gear"; string t = Pace.Count < 60 ? "Play for a minute, then come back: the figures are measured on real play." : $"Average: {mean:0} FPS, aiming for {Engine.MaxFps}\nSlowest moments: {low:0} FPS\nUneven frames: {late * 100:0.0}%"; if (g.Quality.Strain > .05f) t += $"\nThis {Pc.Device} is struggling or warm: streets thinned by {g.Quality.Strain * 50:0}% for now";
            Open("Performance", $"{t}\nMemory: {Pace.Ram:0} MB, graphics {Pace.Video:0} MB\nLoading at start: {Pace.Loading:0.0} s\n{Quality.Title(s)}, 3D resolution {g.Quality.Scale * 100:0}%, {RenderingServer.GetVideoAdapterName()}", ("Show on screen: " + (s.Gauge ? "on" : "off"), () => { s.Gauge = !s.Gauge; Speeds(); }), ("Measure again", () => { Pace.Clear(); g.SaveNow(false); Close(); }), ("Back", () => { g.SaveNow(false); Settings(); }));
        }
    }
}
