using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>La grande carte : on la rapproche (pincer, molette, boutons), on la fait glisser, on touche un commerce ou n'importe quel point pour y aller, à pied, en voiture ou en taxi.</summary>
    public sealed partial class MiniMap
    {
        /// <summary>Familles de lieux affichées ; -1 : toutes.</summary>
        public int Only = -1; public float Zoom { get; private set; } = 1; public P2 Focus = new((Map.MinX + Map.MaxX) * .5f, (Map.MinZ + Map.MaxZ) * .5f); public Action Picked; public Lot Chosen; public const float MaxZoom = 16;
        bool Vast => Wide > 0 && Zoom < 3; float View => Wide / Zoom; readonly Dictionary<int, Vector2> touches = new(); Vector2 pressAt; bool pressed, dragged; readonly List<(Rect2 box, Lot lot)> icons = new(); public int Shown => icons.Count;
        public static readonly string[] Families = { "Shops", "Banks", "Going out", "Food", "Cars", "Weapons", "Services" };
        /// <summary>Famille d'un lieu, son pictogramme, sa couleur et sa priorité quand la place manque.</summary>
        public static (int family, string icon, int rgb, int rank)? Sort(Lot l) => Game.I?.City?.GarageAt(l) != null ? (4, "garage", 0xC98A1B, 2) : l.Kind switch
        {
            LotKind.Metro => (6, "map", 0xE85C3C, 1), LotKind.Bank => (1, "coin", 0x2D9D6E, 0), LotKind.Casino => (2, "diamond", 0xC9941B, 0), LotKind.Armory => (5, "gun", 0xB0453A, 1), LotKind.Hospital => (6, "heart", 0xD0405A, 2), LotKind.Police => (6, "shield", 0x3D6FD1, 2), LotKind.Dealership => (4, "ride", 0x2F8FA8, 2), LotKind.Garage => (4, "garage", 0x4E7282, 3),
            LotKind.Nightclub => (2, "music", 0x9A4BC4, 3), LotKind.Cinema => (2, "star", 0x7A5BC4, 3), LotKind.Stadium => (2, "race", 0x7A5BC4, 3), LotKind.Museum => (2, "eye", 0x7A5BC4, 4), LotKind.Mall => (0, "cart", 0xC98A1B, 3), LotKind.Clothes => (0, "shirt", 0xC24D73, 4), LotKind.Market => (0, "cart", 0xC98A1B, 5), LotKind.Barber => (0, "people", 0xC24D73, 5), LotKind.Shop => (0, "cart", 0xC98A1B, 7),
            LotKind.Hotel => (6, "home", 0x3C9AA6, 5), LotKind.Gym => (6, "bolt", 0x3C9AA6, 5), LotKind.Gas => (4, "gas", 0x4E7282, 5), LotKind.Restaurant => (3, "eat", 0xB8662A, 6), LotKind.Cafe => (3, "drink", 0xB8662A, 6), LotKind.Library or LotKind.School => (6, "news", 0x56707C, 7), LotKind.Beach => (2, "sun", 0xD9A53A, 6), _ => null
        };
        public void Scale(float by, Vector2 at)
        {
            float z = Mathf.Clamp(Zoom * by, 1, MaxZoom); if (z == Zoom) return; var under = Spot(at); Zoom = z; Focus += under - Spot(at); Keep(); QueueRedraw();
        }
        public void Look(P2 at, float zoom) { Focus = at; Zoom = Mathf.Clamp(zoom, 1, MaxZoom); Keep(); QueueRedraw(); }
        P2 Spot(Vector2 at) { var d = (at - Size / 2) / (Size.X / View); return new P2(Focus.X + d.X, Focus.Z - d.Y); }
        /// <summary>La carte ne sort pas de son cadre.</summary>
        void Keep() { float hx = Mathf.Max(0, Wide * .5f - View * .5f), hz = Mathf.Max(0, Wide * .5f * Size.Y / Mathf.Max(1, Size.X) - View * .5f * Size.Y / Mathf.Max(1, Size.X)); var c = new P2((Map.MinX + Map.MaxX) * .5f, (Map.MinZ + Map.MaxZ) * .5f); Focus = new P2(Mathf.Clamp(Focus.X, c.X - hx, c.X + hx), Mathf.Clamp(Focus.Z, c.Z - hz, c.Z + hz)); }
        void Drag(Vector2 by) { float k = Size.X / View; Focus += new P2(-by.X / k, by.Y / k); Keep(); QueueRedraw(); }

        public override void _GuiInput(InputEvent e)
        {
            if (Wide <= 0) return; switch (e)
            {
                case InputEventScreenTouch t: if (t.Pressed) touches[t.Index] = t.Position; else touches.Remove(t.Index); if (touches.Count > 1) dragged = true; break;
                case InputEventScreenDrag d:
                    if (touches.Count == 2 && touches.ContainsKey(d.Index)) { Vector2 other = default; foreach (var (i, p) in touches) if (i != d.Index) other = p; var was = touches[d.Index]; float a = was.DistanceTo(other), b = d.Position.DistanceTo(other); var mid = (d.Position + other) * .5f; if (a > 20 && b > 20) Scale(b / a, mid); Drag((d.Position - was) * .5f); }
                    if (touches.ContainsKey(d.Index)) touches[d.Index] = d.Position; break;
                case InputEventMagnifyGesture m: Scale(m.Factor, m.Position); break; case InputEventPanGesture p2: Drag(-p2.Delta * 18); break;
                case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp } w: Scale(1.25f, w.Position); break; case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown } w: Scale(.8f, w.Position); break;
                case InputEventMouseButton { ButtonIndex: MouseButton.Left } b: if (b.Pressed) { pressed = true; dragged = touches.Count > 1; pressAt = b.Position; } else if (pressed) { pressed = false; if (!dragged) Pick(b.Position); } break;
                case InputEventMouseMotion m when pressed && touches.Count < 2: if (!dragged && m.Position.DistanceTo(pressAt) > 14) { dragged = true; Drag(m.Position - pressAt); } else if (dragged) Drag(m.Relative); break;
            }
        }
        /// <summary>Un appui choisit le commerce touché, sinon le point ; le même appui une seconde fois retire le repère.</summary>
        public void Pick(Vector2 at)
        {
            Lot hit = null; float best = 34; foreach (var (box, lot) in icons) { float d = box.GetCenter().DistanceTo(at); if (d < best || box.HasPoint(at) && hit == null) { best = d; hit = lot; } } var p = hit?.Curb ?? Spot(at); if (G.Pin is { } old && P2.Distance(old, p) < 28 / (Size.X / View)) { G.Pin = null; Chosen = null; } else { G.Pin = p; Chosen = hit; } Sfx.Tick(); QueueRedraw(); Picked?.Invoke();
        }
        static int Shade(Lot l) => l.Open ? 0x6F9A5A : Sort(l) is { } s ? Art.Mix(s.rgb, 0x8C9CA0, .45f) : l.Kind is LotKind.House or LotKind.Villa or LotKind.Apartment ? 0x9AA39A : 0x8C9CA0;
        /// <summary>Pictogrammes des lieux : les plus utiles d'abord, sans chevauchement ; leur nom apparaît de près.</summary>
        void Places(Func<P2, Vector2> to)
        {
            icons.Clear(); var taken = new List<Rect2>(); var all = new List<(int rank, Lot l, string icon, int rgb)>(); foreach (var l in G.City.Lots) if (Sort(l) is { } s && (Only < 0 || s.family == Only)) { if (Only < 0 && s.rank > 1 + (Zoom - 1) * 1.4f) continue; var p = to(l.Curb); if (p.X < 14 || p.Y < 14 || p.X > Size.X - 14 || p.Y > Size.Y - 14) continue; all.Add((l == Chosen ? -1 : s.rank, l, s.icon, s.rgb)); } if (Only is < 0 or 4 && G.City.Terminal is { } air) all.Add((0, air, "fly", 0x3D7FC1));
            all.Sort((a, b) => a.rank != b.rank ? a.rank - b.rank : a.l.Id - b.l.Id); float r = Zoom < 2 ? 13 : 17; Pen.Begin(this); var names = new List<(Vector2, string)>();
            foreach (var (_, l, icon, rgb) in all) { var p = to(l.Curb); var box = new Rect2(p - Vector2.One * r, Vector2.One * r * 2); if (taken.Exists(b => b.Intersects(box))) continue; taken.Add(box); icons.Add((box, l)); Pen.Circle(p, r + 2.5f, l == Chosen ? Hud.Amber : new Color(1, 1, 1, .9f)); Pen.Circle(p, r, Art.Rgb(rgb)); if (!Icon.Draw(icon, p, r * .62f, Colors.White, .2f)) Pen.Circle(p, r * .35f, Colors.White); if (Zoom >= 5 || l == Chosen) names.Add((p + new Vector2(r + 6, 7), l.Name)); } Pen.End();
            foreach (var (p, n) in names) { float w = Ui.Wide(Ui.Bold, n, 20); var box = new Rect2(p.X, p.Y - 18, w, 24); if (taken.Exists(b => b.Intersects(box))) continue; taken.Add(box); DrawStringOutline(Ui.Bold, p, n, HorizontalAlignment.Left, -1, 20, 7, new Color(.05f, .1f, .12f, .9f)); DrawString(Ui.Bold, p, n, HorizontalAlignment.Left, -1, 20, Colors.White); }
        }
        /// <summary>Légende des points de couleur, dans un coin.</summary>
        void Legend()
        {
            var all = new[] { ("Main job", Hud.Amber), ("Side job", new Color(.56f, .85f, .35f)), ("Driving job", new Color(1, .42f, .24f)), ("Race track", new Color(.72f, .6f, 1)), ("Someone in need", Colors.White) }; float h = all.Length * 27 + 16; DrawStyleBox(Ui.Box(new Color(.04f, .085f, .11f, .72f), 14), new Rect2(12, Size.Y - h - 12, 196, h)); for (int i = 0; i < all.Length; i++) { var p = new Vector2(32, Size.Y - h + 10 + i * 27); DrawCircle(p, 7, all[i].Item2); DrawString(Ui.Regular, p + new Vector2(17, 7), all[i].Item1, HorizontalAlignment.Left, -1, 20, Hud.Ink); }
        }
    }

    public sealed partial class Hud
    {
        int family = -1;
        /// <summary>Plan de la ville : lieux par famille, zoom, repère et taxi. `cab` : ouverte pour choisir où le taxi nous mène.</summary>
        public void BigMap() => Atlas(false);
        void Atlas(bool cab)
        {
            badge = "map"; var box = Open(cab ? "Where should the cab go?" : "Marlow Bay", ""); page = "map"; MiniMap m = null; HBoxContainer Bar() { var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 10); return h; } Button B(string s, float w, Action a, bool on = false, string name = null) { var b = Tab(s, w, a, on); if (name != null) b.Name = name; return b; }
            var tabs = Bar(); box.AddChild(tabs); var picks = new List<Button>(); void Tabs() { foreach (var c in picks) { tabs.RemoveChild(c); c.QueueFree(); } picks.Clear(); for (int i = -1; i < MiniMap.Families.Length; i++) { int n = i; var b = B(i < 0 ? "All" : MiniMap.Families[i], i < 0 ? 90 : 143, () => { family = m.Only = n; m.QueueRedraw(); Tabs(); }, family == i, "Family" + (i + 1)); picks.Add(b); tabs.AddChild(b); } } Tabs();
            m = new MiniMap { G = g, Wide = 5000, Only = family, CustomMinimumSize = new Vector2(1160, 640), MouseFilter = Control.MouseFilterEnum.Stop, Name = "Atlas" }; m.Share(map); box.AddChild(m); if (g.Pin != null) m.Chosen = g.City.Lots.Find(l => P2.Distance(l.Curb, g.Pin.Value) < .5f); var foot = Bar(); box.AddChild(foot); var say = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(0, 66) }; say.AddThemeFontSizeOverride("font_size", 25); say.AddThemeColorOverride("font_color", Ink); foot.AddChild(say);
            var ride = B("", 250, () => { if (g.Pin is not { } p) return; if (CabStop() is { } no) { Toast(no); say.Text = no; return; } Close(); if (g.CabTo(p, m.Chosen?.Name)) g.Pin = null; }, true, "CabHere"); foot.AddChild(ride); foot.AddChild(B("-", 66, () => m.Scale(.625f, m.Size / 2), false, "ZoomOut")); foot.AddChild(B("+", 66, () => m.Scale(1.6f, m.Size / 2), false, "ZoomIn")); foot.AddChild(B("Me", 90, () => m.Look(g.Player.Pos, Mathf.Max(m.Zoom, 5)), false, "ZoomMe")); foot.AddChild(B("Back", 130, Close, false, "MapBack"));
            void Tell() { ride.Visible = g.Pin != null; if (g.Pin is not { } p) { say.Text = cab ? "Touch any place or point on the map." : "Touch a place or any point to get a route or a cab."; return; } ride.Text = $"Cab here  ${Game.Fare(P2.Distance(p, g.Player.Pos))}"; var l = m.Chosen; string when = ""; if (l != null && !l.Open && l.Id >= 0 && l.Id < g.Society.Venues.Count) { var v = g.Society.Venues[l.Id]; when = g.Society.IsOpen(l) ? ", open" : $", opens at {(int)v.Opens}:00"; } say.Text = $"{l?.Name ?? City.PlaceName(p)}\n{Far(p)}{when}. Route set."; } m.Picked = Tell; Tell();
        }
        /// <summary>Raison pour laquelle aucun taxi ne viendra, ou rien.</summary>
        string CabStop() => g.Engaged ? "Finish your job first." : g.Law.State != LawState.Clear ? "No cab will stop for you now." : null;
        static Button Tab(string s, float w, Action a, bool on) { var b = new Button { Text = s, CustomMinimumSize = new Vector2(w, 60), FocusMode = Control.FocusModeEnum.None, ClipText = true }; b.AddThemeFontOverride("font", Ui.Bold); b.AddThemeFontSizeOverride("font_size", 25); var ink = on ? new Color(.09f, .12f, .14f) : Ink; foreach (string k in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" }) b.AddThemeColorOverride(k, ink); var face = on ? Amber : new Color(.115f, .205f, .245f); foreach (var (state, c) in new[] { ("normal", face), ("hover", face.Lightened(.08f)), ("pressed", face.Lightened(.16f)) }) b.AddThemeStyleboxOverride(state, Ui.Box(c, 14, new Color(1, 1, 1, .09f))); b.Pressed += a; return b; }
    }

    public sealed partial class Game
    {
        public static int Fare(float far) => 20 + (int)(far * .04f);
        /// <summary>Bord de route le plus proche d'un point : c'est là qu'un taxi peut s'arrêter.</summary>
        public static P2 Kerb(P2 p)
        {
            var best = p; float bd = float.MaxValue; foreach (var r in Map.Roads) { if (r.Class >= RoadClass.Ramp) continue; for (float s = r.TrimA + 2; s < r.Length - r.TrimB - 2; s += 6) { if (r.Air != null && r.Air[Math.Min(r.Air.Length - 1, (int)(s / r.Step))]) continue; foreach (int e in new[] { -1, 1 }) { var q = r.At(s, e * (r.Half + (r.Urban ? .9f : 1.3f))); float d = P2.Distance(q, p); if (d < bd) { bd = d; best = q; } } } } return best;
        }
        /// <summary>Taxi vers un point quelconque de la carte.</summary>
        public bool CabTo(P2 to, string name = null)
        {
            var at = Kerb(to); float far = P2.Distance(at, Player.Pos); if (!Economy.Spend(Fare(far), "Cab fare")) { Hud.Toast("You can't afford that."); return false; } Ride(at, far); Hud.Fade(name ?? City.PlaceName(at)); if (P2.Distance(at, to) > 60) Hud.Toast($"This is as close as the road goes: {P2.Distance(at, to):0} m to walk."); return true;
        }
        void Ride(P2 at, float far) { if (Inn.Active) Inn.Leave(); Boarding.Clear(); if (Player.Lift != null) Player.Hopoff(); if (Player.Car != null) Player.Exit(); Cam.Interior = false; int d = Clock.Advance(far / 1500f); if (d > 0) Economy.CollectIncome(d); World.LoadAround(at, 150); Player.Teleport(U.V(at, U.GroundY(at) + .1f)); Cam.Snap(Player); }
    }
}
