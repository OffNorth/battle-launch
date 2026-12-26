using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Vie de Neon Quarter : Lantern Market (huit étals sous la tour est, où l'on commande et mange) et Pulse Arcade (bornes jouables sous la tour du milieu).
    /// Le décor est dessiné plus bas par World3D.
    /// </summary>
    public sealed class NeonLife
    {
        public sealed class Stall { public P2 At; public int Face; public string Name; public int Rgb; public string[] Dishes; public P2 Counter => At + new P2(Face * 2.1f, 0); public P2 Cook => At - new P2(Face * .3f, 0); }
        static P2 L(float x, float z) => Map.Neon.Center + new P2(x, z);
        public static readonly Stall[] Stalls =
        {
            new Stall { At = L(57, -20), Face = 1, Name = "ORBIT RAMEN", Rgb = 0xC8321F, Dishes = new[] { "ramen", "greens", "oolong" } }, new Stall { At = L(80, -20), Face = -1, Name = "BUBBLE TEA", Rgb = 0xD0559A, Dishes = new[] { "tea", "latte", "mochi" } },
            new Stall { At = L(57, -26.6f), Face = 1, Name = "CURRY 9", Rgb = 0xE08A1E, Dishes = new[] { "curry", "greens", "oolong" } }, new Stall { At = L(80, -26.6f), Face = -1, Name = "BAY GRILL", Rgb = 0x1F7FA8, Dishes = new[] { "fish", "chowder", "water" } },
            new Stall { At = L(57, -33.2f), Face = 1, Name = "MOCHI MOON", Rgb = 0x3F9F6C, Dishes = new[] { "mochi", "cake", "tea" } }, new Stall { At = L(80, -33.2f), Face = -1, Name = "NIGHT BURGER", Rgb = 0xB03A2A, Dishes = new[] { "burger", "crisps", "cola" } },
            new Stall { At = L(57, -39.8f), Face = 1, Name = "JUICE LAB", Rgb = 0xE0B030, Dishes = new[] { "juice", "lemonade", "salad" } }, new Stall { At = L(80, -39.8f), Face = -1, Name = "SLICE CITY", Rgb = 0x7A4AC8, Dishes = new[] { "margherita", "redpepper", "lemonsoda" } },
        };
        /// <summary>Bornes : place de l'écran et côté où l'on se tient (vers le nord ou le sud).</summary>
        public static readonly List<(P2 At, int Face)> Cabinets = Lay(); static List<(P2, int)> Lay() { var l = new List<(P2, int)>(); foreach (float z in new[] { -22f, -30, -38 }) for (int i = 0; i < 8; i++) { float x = 10 + i * 3.1f + (i >= 4 ? 3 : 0); l.Add((L(x, z), 1)); l.Add((L(x, z - .9f), -1)); } return l; }
        readonly Game g; Dish dish; MeshInstance3D plate; float bite; int left; bool told; const int Bites = 4; static readonly People.Hold Tray = new() { L = new Vector3(-.13f, 1.08f, -.3f), R = new Vector3(.13f, 1.08f, -.3f) };
        public NeonLife(Game g) => this.g = g; public Dish Held => dish;
        bool Free => g.Player.Aboard == null && g.Duty == null && !g.Inn.Active && !g.Player.Falling && !g.Player.Flung && g.Ending == Game.Fate.None && g.Law.State is LawState.Clear or LawState.Investigating;
        public Stall Near() { foreach (var s in Stalls) if (P2.Distance(s.Counter, g.Player.Pos) < 1.5f) return s; return null; }
        public int Cabinet() { int b = -1; float d = 1.15f; for (int i = 0; i < Cabinets.Count; i++) { var (at, f) = Cabinets[i]; float q = P2.Distance(at + new P2(0, f * .95f), g.Player.Pos); if (q < d) { d = q; b = i; } } return b; }
        public string Prompt() { if (P2.Distance(g.Player.Pos, Map.Neon.Center) > 110 || !Free) return null; if (dish != null) return ""; return Near() != null ? "ORDER" : Cabinet() >= 0 ? "PLAY" : null; }
        public bool Use() { var p = Prompt(); if (string.IsNullOrEmpty(p)) return false; if (p == "ORDER") g.Hud.StallMenu(Near()); else g.Hud.Arcade(); return true; }
        public bool Buy(Dish d) { if (dish != null || !g.Economy.Spend(d.Price, d.Name)) return false; g.Guns.PutAway(); dish = d; left = Bites; bite = 1.6f; g.Player.Look.Hands = Tray; Serve(); return true; }
        void Serve() { plate?.QueueFree(); var k = new MeshKit { Bevel = 0 }; k.Meal(dish, left / (float)Bites); plate = k.Spawn("Dish", g.Player, false); plate.Position = new Vector3(0, 1.09f, -.36f); }
        public void Drop() { if (dish == null) return; dish = null; plate?.QueueFree(); plate = null; if (g.Player.Look.Hands == Tray) g.Player.Look.Hands = null; }
        public void Tick(float dt)
        {
            bool here = Map.Neon.Has(g.Player.Pos); if (here && !told && !g.Busy) { told = true; g.Hud.Toast("Neon Quarter: Lantern Market and Pulse Arcade are open, south of the avenue."); } if (dish == null) return;
            if (g.Player.Aboard != null || g.Player.Health <= 0 || g.Player.Falling || g.Player.Flung || g.Guns.Drawn || g.Inn.Active || g.Player.Swimming) { Drop(); return; }
            g.Player.Look.Hands = Tray; if ((bite -= dt) > 0) return; bite = 1.5f; left--; Needs.Take(g.Save, dish, 1f / Bites); g.Player.Health = Mathf.Min(100, g.Player.Health + dish.Health / (float)Bites); if (left > 0) Serve(); else { g.Hud.Toast(dish.Drink ? "Refreshing." : "That hit the spot."); Drop(); }
        }
    }

    /// <summary>L'écran de la borne : « Neon Rider ». On touche la gauche ou la droite, ou les flèches.</summary>
    public sealed partial class RiderView : Control
    {
        public Rider Run; public Action<Rider> Done; public int Best; bool ended; float glow; double t;
        public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } b) { Run.Steer(b.Position.X < Size.X * .5f ? -1 : 1); AcceptEvent(); } }
        public override void _UnhandledKeyInput(InputEvent e) { if (e is not InputEventKey { Pressed: true, Echo: false } k) return; int s = k.PhysicalKeycode is Godot.Key.Left or Godot.Key.A ? -1 : k.PhysicalKeycode is Godot.Key.Right or Godot.Key.D ? 1 : 0; if (s != 0) { Run.Steer(s); GetViewport().SetInputAsHandled(); } }
        public override void _Process(double d) { t += d; glow = Mathf.Max(0, glow - (float)d * 3); if (Run.Tick((float)d)) { glow = 1; Sfx.Tick(); } QueueRedraw(); if (Run.Over && !ended) { ended = true; Sfx.Boom(Game.I.Player.GlobalPosition); Done?.Invoke(Run); } }
        Vector2 At(float lane, float z, float up = 0) { float k = 7 / (z + 7); return new Vector2(Size.X * (.5f + (lane - 1) * .27f * k), Size.Y * (.3f + (.62f - up * .2f) * k)); }
        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color o) => DrawColoredPolygon(new[] { a, b, c, d }, o);
        public override void _Draw()
        {
            var pink = new Color(1, .2f, .6f); var ice = new Color(.25f, .9f, 1); DrawRect(new Rect2(Vector2.Zero, Size), new Color(.035f, .01f, .09f)); float hor = Size.Y * .3f; for (int i = 0; i < 9; i++) DrawRect(new Rect2(0, hor * i / 9, Size.X, hor / 9 + 1), new Color(.06f + i * .035f, .015f, .14f + i * .03f)); DrawCircle(new Vector2(Size.X * .5f, hor), Size.Y * .15f, new Color(1, .55f, .3f)); for (int i = 0; i < 4; i++) DrawRect(new Rect2(Size.X * .3f, hor - Size.Y * (.03f + i * .032f), Size.X * .4f, Size.Y * (.012f - i * .002f)), new Color(.3f, .07f, .32f)); DrawRect(new Rect2(0, hor, Size.X, Size.Y - hor), new Color(.05f, .015f, .12f));
            for (int i = 0; i < 26; i++) { float x = (i * 37 % 100) / 100f, h = .05f + (i * 53 % 11) / 100f; DrawRect(new Rect2(Size.X * x, hor - Size.Y * h, Size.X * .034f, Size.Y * h), new Color(.045f, .02f, .11f)); }
            Quad(At(-.5f, 130), At(2.5f, 130), At(2.5f, -4), At(-.5f, -4), new Color(.09f, .03f, .19f)); float off = Run.Way % 6; for (float z = 126 - off; z > -4; z -= 6) { float a = Mathf.Clamp(1.1f - z / 110, .08f, 1); DrawLine(At(-4, z), At(6, z), new Color(pink, a * .35f), 2); } for (int l = 0; l < 4; l++) DrawLine(At(l - .5f, 130), At(l - .5f, -4), l is 0 or 3 ? ice : new Color(pink, .75f), l is 0 or 3 ? 6 : 3, true);
            for (int i = Run.Things.Count - 1; i >= 0; i--) { var o = Run.Things[i]; float z = o.Z - Run.Way; if (z is < -4 or > 125) continue; float a = Mathf.Clamp((125 - z) / 30, 0, 1); if (o.Orb) { var p = At(o.Lane, z, .55f); float r = Size.X * .22f / (z + 7); DrawCircle(p, r * 1.7f, new Color(ice, .22f * a)); DrawCircle(p, r, new Color(ice, a)); DrawCircle(p, r * .5f, new Color(1, 1, 1, a)); } else { Vector2 b0 = At(o.Lane - .4f, z), b1 = At(o.Lane + .4f, z), t0 = At(o.Lane - .4f, z, 1.1f), t1 = At(o.Lane + .4f, z, 1.1f); Quad(t0, t1, b1, b0, new Color(.75f, .06f, .3f, a)); DrawPolyline(new[] { t0, t1, b1, b0, t0 }, new Color(1, .55f, .75f, a), 3, true); DrawLine(t0, b1, new Color(1, .55f, .75f, a), 2, true); } }
            var c = At(Run.X, 0); float w = Size.X * .06f; float tip = (Run.Lane - Run.X) * w * .5f; var ship = new[] { c + new Vector2(tip, -w * 1.15f), c + new Vector2(w * .85f, w * .28f), c + new Vector2(0, 0), c + new Vector2(-w * .85f, w * .28f) }; DrawCircle(c + new Vector2(0, -w * .2f), w * (1.3f + glow * .5f), new Color(ice, .12f + glow * .2f)); Quad(ship[0], ship[1], ship[2], ship[3], Run.Over ? new Color(1, .3f, .2f) : new Color(.85f, .97f, 1)); if (!Run.Over) DrawCircle(c + new Vector2(0, w * .12f), w * (.16f + .05f * Mathf.Sin((float)t * 40)), new Color(1, .7f, .3f));
            DrawString(Ui.Bold, new Vector2(34, 62), $"SCORE {Run.Score:N0}", HorizontalAlignment.Left, -1, 48, Colors.White); DrawString(Ui.Bold, new Vector2(0, 62), $"BEST {Mathf.Max(Best, Run.Score):N0}", HorizontalAlignment.Right, Size.X - 34, 48, ice); if (Run.Time < 3) DrawString(Ui.Bold, new Vector2(0, Size.Y * .52f), Pc.On ? "LEFT / RIGHT TO CHANGE LANE" : "TOUCH LEFT OR RIGHT TO CHANGE LANE", HorizontalAlignment.Center, Size.X, 44, Colors.White);
        }
    }

    public sealed partial class Hud
    {
        public void StallMenu(NeonLife.Stall s)
        {
            var it = new List<(string, Action)>(); foreach (var n in s.Dishes) { var d = Menus.Find(n); if (d == null) continue; it.Add(($"{d.Name}  ${d.Price}", () => { Close(); if (g.Neon.Buy(d)) Say("Careful, it's fresh. Enjoy!"); else Toast("You can't afford that."); })); } it.Add(("Leave", Close)); badge = "cart"; Open(s.Name, $"Lantern Market. You have ${g.Save.Money:N0}.", it.ToArray());
        }
        public void Arcade()
        {
            var s = g.Save; string goals = ""; for (int i = 0; i < Rider.Marks.Length; i++) goals += $"\n{Rider.Marks[i]:N0} points: ${Rider.Prizes[i]}{(i < s.ArcadeWon ? "  won" : "")}"; badge = "race"; Open("Pulse Arcade: Neon Rider", $"Dodge the barriers, catch the orbs. ${Rider.Coin} a game.\nYour best: {s.ArcadeBest:N0}.{(g.InOnlineLife ? "" : " House prizes, once each:" + goals)}", ("Insert coin", () => { if (!g.Economy.Spend(Rider.Coin, "Arcade")) { Close(); Toast("You can't afford that."); return; } Ride(); }), ("Leave", Close));
        }
        public RiderView Ride(int seed = 0)
        {
            Open("", ""); foreach (var c in menu.GetChildren()) { menu.RemoveChild(c); c.QueueFree(); } page = "rider"; var v = new RiderView { Name = "Rider", Best = g.Save.ArcadeBest, Run = new Rider(seed != 0 ? seed : (int)(Time.GetTicksUsec() & 0xFFFFFF) + 1), ProcessMode = Node.ProcessModeEnum.Always, MouseFilter = Control.MouseFilterEnum.Stop }; menu.AddChild(v); v.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            v.Done = r => { var s = g.Save; bool record = r.Score > s.ArcadeBest; if (record) s.ArcadeBest = r.Score; int win = g.InOnlineLife ? 0 : /* primes : jeu solo seulement */ Rider.Reward(r.Score, ref s.ArcadeWon); if (win > 0) { g.Economy.Earn(win, "Pulse Arcade prize"); Sfx.Chime(); } g.SaveNow(false); var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", 14); var card = new PanelContainer(); var look = new StyleBoxFlat { BgColor = new Color(.04f, .02f, .1f, .94f), BorderColor = new Color(.25f, .9f, 1) }; look.SetBorderWidthAll(3); look.SetCornerRadiusAll(18); look.SetContentMarginAll(36); card.AddThemeStyleboxOverride("panel", look); menu.AddChild(card); card.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center); card.GrowHorizontal = card.GrowVertical = Control.GrowDirection.Both; card.AddChild(box); /* le doigt qui jouait ne doit pas choisir à la place du joueur */ var shield = new Control { MouseFilter = Control.MouseFilterEnum.Stop }; menu.AddChild(shield); shield.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); shield.CreateTween().TweenCallback(Callable.From(shield.QueueFree)).SetDelay(.7f); var l = new Label { Text = (record ? "NEW RECORD  " : "GAME OVER  ") + $"{r.Score:N0}" + (win > 0 ? $"\nHouse prize: ${win}" : ""), HorizontalAlignment = HorizontalAlignment.Center }; l.AddThemeFontOverride("font", Ui.Bold); l.AddThemeFontSizeOverride("font_size", 56); box.AddChild(l); box.AddChild(Row($"Play again: ${Rider.Coin}", () => { if (g.Economy.Spend(Rider.Coin, "Arcade")) Ride(); else { Close(); Toast("You can't afford that."); } })); box.AddChild(Row("Leave", Close)); }; return v;
        }
    }

    public sealed partial class World3D
    {
        static Vector3 NeonAt(float x, float y, float z) => new(Map.Neon.Center.X + x, y, Map.Neon.Center.Z + z); static readonly int[] Signs4 = { 0xFF3D9A, 0x35D6FF, 0xFFC24A, 0x8C6BFF, 0x4DFFB0 };
        static void Lantern(MeshKit k, Vector3 p, int rgb, float r = .21f) { k.Ball(p, new Vector3(r, r * 1.15f, r), rgb, 8, true); k.Tube(p + Vector3.Up * r * 1.05f, p + Vector3.Up * r * 1.3f, r * .45f, r * .45f, 0x1A1416, 6); k.Tube(p - Vector3.Up * r * 1.3f, p - Vector3.Up * r * 1.05f, r * .4f, r * .4f, 0x1A1416, 6); }
        /// <summary>Fil tendu entre deux points, chargé de lanternes.</summary>
        static void Strung(MeshKit k, Vector3 a, Vector3 b, int n, params int[] tones) { var last = a; float len = a.DistanceTo(b); for (int i = 1; i <= n; i++) { float t = i / (float)n; var p = a.Lerp(b, t) + Vector3.Down * Mathf.Sin(t * Mathf.Pi) * len * .05f; k.Tube(last, p, .014f, .014f, 0x15181A, 3, false); if (i < n) Lantern(k, p + Vector3.Down * .3f, tones[i % tones.Length]); last = p; } }
        /// <summary>Porte du quartier, lanternes des ruelles, distributeurs, bancs lumineux, socle de l'hologramme.</summary>
        void NeonStreet(Draft d, float y)
        {
            var k = d.K; k.Bevel = 0; /* petits objets nombreux : pas de chanfrein */ var iron = new Ink(0x1B1E22, Surf.PaintMetal, .7f, .4f);
            // Porte ouest, à cheval sur l'avenue : un tableau tourné vers chaque côté.
            foreach (float z in new[] { 6.4f, -9.4f }) { k.Stand(NeonAt(-147.4f, y, z), East); k.Box(new Vector3(0, 4.4f, 0), new Vector3(.8f, 8.8f, .8f), iron); foreach (int e in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 }) k.Box(new Vector3(e * .42f, 4.4f, f * .42f), new Vector3(.07f, 8.4f, .07f), z > 0 ? 0xFF3D9A : 0x35D6FF, true); d.Solid(0, 4.4f, 0, .9f, 8.8f, .9f); k.Rest(); }
            k.Stand(NeonAt(-147.4f, y, -1.5f), East); k.Box(new Vector3(0, 8.3f, 0), new Vector3(17.4f, 2.4f, .5f), iron); foreach (float h in new[] { 7.05f, 9.55f }) k.Box(new Vector3(0, h, 0), new Vector3(17.6f, .1f, .62f), h > 8 ? 0xFF3D9A : 0x35D6FF, true); d.Solid(0, 8.3f, 0, 17.4f, 2.4f, .5f); k.Rest(); d.Signs.Add(("NEON QUARTER", NeonAt(-147.72f, y + 8.3f, -1.5f), West, -13, true)); d.Signs.Add(("SEE YOU TOMORROW NIGHT", NeonAt(-147.08f, y + 8.3f, -1.5f), East, -14, true));
            // Lanternes au-dessus des ruelles.
            int n = 0; foreach (var (x0, x1, z0, z1) in new[] { (-6.8f, 3.2f, 14f, 56f), (-7.8f, 4f, -24f, -58f), (40.4f, 51.8f, 16f, 60f), (40.9f, 53.6f, -30f, -58f), (88.7f, 99.8f, 20f, 60f), (88f, 99f, -18f, -44f), (-53.4f, -44.1f, 12f, 40f), (-55.4f, -42.4f, -36f, -58f), (-109.4f, -91.4f, -52f, -70f) }) { int[][] sets = { new[] { 0xFF6A3A, 0xFFB45A }, new[] { 0xFF3D9A, 0xFFD0E4 }, new[] { 0x35D6FF, 0xB8F2FF } }; int c = Mathf.RoundToInt(Mathf.Abs(z1 - z0) / 8); for (int i = 0; i <= c; i++) { float z = Mathf.Lerp(z0, z1, i / (float)c); Strung(k, NeonAt(x0, y + 6.4f, z), NeonAt(x1, y + 6.4f, z + (i % 2 == 0 ? 2 : -2)), 6, sets[n % 3]); } n++; }
            // Distributeurs adossés aux façades nord, éclairés.
            for (int i = 0; i < 9; i++) { float x = new[] { -132f, -129.6f, -72f, -34f, -31.6f, -16f, 58f, 60.4f, 78f }[i], z = new[] { 7.4f, 7.4f, 6.4f, 6.7f, 6.7f, 6.7f, 11.7f, 12.2f, 14.9f }[i]; int t = Signs4[i % 5]; k.Stand(NeonAt(x, y, z), South); k.Box(new Vector3(0, .98f, 0), new Vector3(1.1f, 1.9f, .8f), new Ink(new[] { 0xB8283A, 0x2A5FA8, 0xE8E6E0 }[i % 3], Surf.Plain, .35f)); k.Box(new Vector3(-.12f, 1.25f, .4f), new Vector3(.76f, 1.05f, .03f), 0xF4FBFF, true); for (int r = 0; r < 3; r++) for (int q = 0; q < 5; q++) k.Tube(new Vector3(-.42f + q * .15f, .84f + r * .33f, .44f), new Vector3(-.42f + q * .15f, 1.02f + r * .33f, .44f), .045f, .045f, new[] { 0xC8321F, 0x2F9F5C, 0xE0B030, 0x1F6FA8 }[(q + r + i) % 4], 6); k.Box(new Vector3(0, 1.98f, .02f), new Vector3(1.1f, .1f, .82f), t, true); d.Solid(0, 1, 0, 1.1f, 2, .8f); k.Rest(); }
            // Bancs et jardinières à liseré lumineux au bord de l'avenue.
            foreach (float x in new[] { -122f, -80, -62, -24, 14, 30, 66, 112, 126 }) { k.Stand(NeonAt(x, y, x is -24 or 66 ? -9.4f : 6.1f - (x is 14 or 30 ? 0 : .4f)), x is -24 or 66 ? North : South); int t = Signs4[Mathf.Abs((int)x) % 5]; k.Box(new Vector3(0, .24f, 0), new Vector3(3.2f, .42f, .62f), new Ink(0x2B2E33, Surf.Concrete, .8f)); k.Box(new Vector3(0, .05f, 0), new Vector3(3.26f, .06f, .68f), t, true); k.Box(new Vector3(-.5f, .48f, 0), new Vector3(2.1f, .06f, .56f), MeshKit.Wood(0x8A5E3A)); for (int i = 0; i < 4; i++) k.Ball(new Vector3(.8f + i * .2f, .62f + i % 2 * .08f, i % 2 * .1f - .05f), new Vector3(.24f, .26f, .24f), new Ink(0x3E6B3A, Surf.Forest, 1), 7); d.Solid(0, .24f, 0, 3.2f, .5f, .62f); k.Rest(); }
            // Socle du projecteur.
            k.O = NeonAt(-25, y, -14.5f); k.Tube(Vector3.Zero, Vector3.Up * .5f, 1.9f, 1.6f, iron, 20); k.Tube(Vector3.Up * .5f, Vector3.Up * .56f, 1.25f, 1.25f, 0x35D6FF, 20, true, true); for (int i = 0; i < 8; i++) { float a = i * Mathf.Tau / 8; k.Ball(new Vector3(Mathf.Cos(a) * 1.78f, .3f, Mathf.Sin(a) * 1.78f), Vector3.One * .09f, 0xFF3D9A, 6, true); } d.Solid(0, .28f, 0, 3.2f, .56f, 3.2f); k.Rest(); foreach (var (at, yaw, _) in Map.NeonMeet) { float a = Mathf.DegToRad(yaw); k.Stand(V3(at, y), new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a))); foreach (int e in new[] { -1, 1 }) k.Box(new Vector3(e * 1.45f, .02f, 0), new Vector3(.09f, .03f, 5.2f), 0xFF3D9A, true); k.Rest(); }
        }
        /// <summary>Lantern Market : huit étals, tables et lanternes sous la tour.</summary>
        void NeonMarket(Draft d, float y)
        {
            var k = d.K; k.Bevel = 0; var wood = MeshKit.Wood(0x6B4528); foreach (var s in NeonLife.Stalls)
            {
                k.Stand(V3(s.At, y), s.Face > 0 ? East : West); var cloth = new Ink(s.Rgb, Surf.Cotton, 1); k.Box(new Vector3(0, .5f, 1.15f), new Vector3(5.2f, 1, .6f), wood); k.Box(new Vector3(0, 1.03f, 1.2f), new Vector3(5.4f, .07f, .86f), MeshKit.Wood(0xA87848)); k.Box(new Vector3(0, .12f, 1.47f), new Vector3(5.2f, .06f, .04f), s.Rgb, true); k.Box(new Vector3(0, 1.4f, -1.35f), new Vector3(5.2f, 2.8f, .12f), wood); foreach (int e in new[] { -1, 1 }) foreach (float z in new[] { -1.3f, 1.4f }) k.Box(new Vector3(e * 2.55f, 1.5f, z), new Vector3(.12f, 3, .12f), wood);
                k.Loft(new Vector3(0, 2.95f, .1f), new Vector2(5.8f, 3.7f), new Vector2(5.2f, 2.6f), .5f, Vector2.Zero, cloth); for (int i = 0; i < 6; i++) k.Box(new Vector3(-2.2f + i * .88f, 2.62f, 1.62f), new Vector3(.82f, .62f, .03f), i % 2 == 0 ? cloth : new Ink(0xF0E6D2, Surf.Cotton, 1)); k.Box(new Vector3(0, 2.86f, 0), new Vector3(3.6f, .06f, .16f), 0xFFE0A8, true);
                // Marmites, bocaux et étagère du fond.
                for (int i = 0; i < 3; i++) { var p = new Vector3(-1.7f + i * .75f, 1.07f, 1.05f); k.Tube(p, p + Vector3.Up * .24f, .2f, .22f, new Ink(0x9AA0A4, Surf.Plain, .35f, .55f), 12); k.Tube(p + Vector3.Up * .19f, p + Vector3.Up * .2f, .19f, .19f, Art.Mix(s.Rgb, 0xD8A060, .5f), 12); } for (int i = 0; i < 5; i++) k.Ball(new Vector3(.7f + i * .34f, 1.15f, 1.1f), Vector3.One * .11f, new[] { 0xE08A2C, 0xC2392B, 0x7F9B3A, 0xE0C04A, 0xF0E6D2 }[i], 7); foreach (float h in new[] { 1.5f, 2.05f }) { k.Box(new Vector3(0, h, -1.15f), new Vector3(4.8f, .05f, .3f), wood); for (int i = 0; i < 11; i++) k.Tube(new Vector3(-2.2f + i * .44f, h + .03f, -1.15f), new Vector3(-2.2f + i * .44f, h + .25f + i % 3 * .05f, -1.15f), .07f, .05f, new[] { 0x9A4A2A, 0x3F7F5C, 0xE8E1D0, 0x2F5F8A }[i % 4], 7); }
                k.Box(new Vector3(0, 3.85f, 1.5f), new Vector3(4.6f, .8f, .14f), 0x14161A); foreach (int e in new[] { -1, 1 }) k.Box(new Vector3(0, 3.85f + e * .43f, 1.5f), new Vector3(4.7f, .06f, .2f), s.Rgb, true); d.Signs.Add((s.Name, k.M * new Vector3(0, 3.85f, 1.6f) + k.O, s.Face > 0 ? East : West, -3.9f, true)); foreach (int e in new[] { -1, 1 }) Lantern(k, new Vector3(e * 2.75f, 2.35f, 1.85f), 0xFF8A3A, .24f); for (int i = 0; i < 4; i++) { var p = new Vector3(-1.8f + i * 1.2f, 0, 2.85f); if (i == 1 || i == 2) continue; k.Tube(p, p + Vector3.Up * .62f, .04f, .04f, 0x2A2D30, 6); k.Tube(p + Vector3.Up * .62f, p + Vector3.Up * .7f, .2f, .2f, s.Rgb, 12); }
                d.Solid(0, .53f, 1.2f, 5.4f, 1.06f, .86f); d.Solid(0, 1.4f, -1.35f, 5.2f, 2.8f, .14f); foreach (int e in new[] { -1, 1 }) d.Solid(e * 2.6f, 1.5f, 0, .14f, 3, 2.7f); k.Rest();
            }
            k.Flat(Map.Neon.Center.X + 53.8f, Map.Neon.Center.Z - 43.6f, Map.Neon.Center.X + 83.2f, Map.Neon.Center.Z - 16, y + .07f, new Ink(0x6E5040, Surf.Plaza, .8f));
            // Tables rondes au milieu.
            for (int i = 0; i < 8; i++) { var p = NeonAt(65.6f + i % 2 * 5.6f, y, -21 - i / 2 * 5.8f); k.O = p; k.Tube(Vector3.Zero, Vector3.Up * .72f, .06f, .06f, 0x2A2D30, 8); k.Tube(Vector3.Up * .72f, Vector3.Up * .77f, .55f, .55f, MeshKit.Wood(0xA87848), 16); Lantern(k, Vector3.Up * .9f, 0xFFB45A, .09f); for (int s = 0; s < 3; s++) { float a = s * 2.1f + i; var q = new Vector3(Mathf.Cos(a) * .95f, 0, Mathf.Sin(a) * .95f); k.Tube(q, q + Vector3.Up * .42f, .05f, .05f, 0x2A2D30, 6); k.Tube(q + Vector3.Up * .42f, q + Vector3.Up * .48f, .19f, .19f, Signs4[(i + s) % 5], 12); } d.Solid(0, .4f, 0, 1, .8f, 1); k.Rest(); }
            for (int i = 0; i < 7; i++) { float z = -14 - i * 4.3f; Strung(k, NeonAt(54.5f, y + 5.9f, z), NeonAt(82.5f, y + 5.9f, z - 2.2f), 11, 0xFF6A3A, 0xFFB45A, 0xFF8A3A); }
            k.Stand(NeonAt(68, y, -11.6f), North); k.Box(new Vector3(0, 6.2f, 0), new Vector3(15, 1.5f, .3f), 0x14161A); foreach (int e in new[] { -1, 1 }) { k.Box(new Vector3(0, 6.2f + e * .8f, 0), new Vector3(15.2f, .09f, .42f), 0xFF6A3A, true); k.Tube(new Vector3(e * 6, 6.9f, 0), new Vector3(e * 6, 10.8f, 0), .03f, .03f, 0x2A2D30, 4); } d.Signs.Add(("LANTERN MARKET", NeonAt(68, y + 6.2f, -11.42f), North, -13, true)); d.Signs.Add(("LANTERN MARKET", NeonAt(68, y + 6.2f, -11.78f), South, -13, true)); k.Rest();
        }
        /// <summary>Pulse Arcade : trois doubles rangées de bornes, comptoir des lots, enseigne.</summary>
        void NeonArcade(Draft d, float y)
        {
            var k = d.K; k.Bevel = 0; for (int i = 0; i < NeonLife.Cabinets.Count; i++)
            {
                var (at, face) = NeonLife.Cabinets[i]; k.Stand(V3(at, y), face > 0 ? North : South); int t = Signs4[(i * 7 / 3) % 5], u = Signs4[(i * 3 + 2) % 5]; var body = new Ink(0x1C1A2A, Surf.Plain, .4f); k.Box(new Vector3(0, .5f, 0), new Vector3(.82f, 1, .72f), body); k.Loft(new Vector3(0, 1, -.06f), new Vector2(.82f, .6f), new Vector2(.82f, .34f), .85f, new Vector2(0, -.1f), body); k.Box(new Vector3(0, 1.94f, .02f), new Vector3(.82f, .26f, .5f), t, true); foreach (int e in new[] { -1, 1 }) { k.Box(new Vector3(e * .43f, .96f, -.04f), new Vector3(.03f, 1.84f, .6f), new Ink(Art.Mix(u, 0x14101E, .55f), Surf.Plain, .35f)); k.Box(new Vector3(e * .445f, .96f, .27f), new Vector3(.035f, 1.84f, .035f), u, true); k.Box(new Vector3(e * .45f, 1.05f + i % 3 * .12f, -.05f), new Vector3(.012f, .09f, .5f), t, true); }
                k.Quad(new Vector3(.34f, 1.08f, .25f), new Vector3(.34f, 1.72f, .1f), new Vector3(-.34f, 1.72f, .1f), new Vector3(-.34f, 1.08f, .25f), new Ink(0x241048, Surf.Plain, .3f, 0, true)); for (int s = 0; s < 4; s++) { float h = 1.18f + s * .13f, w = .5f - (i + s) % 3 * .13f; k.Box(new Vector3(((i * 5 + s * 3) % 5 - 2) * .05f, h, .262f - s * .03f), new Vector3(w, .05f, .02f), Signs4[(i + s) % 5], true); }
                k.Box(new Vector3(0, .98f, .42f), new Vector3(.8f, .06f, .3f), 0x2A2838); k.Tube(new Vector3(-.2f, 1, .44f), new Vector3(-.2f, 1.13f, .44f), .015f, .015f, 0xD0D4D8, 5); k.Ball(new Vector3(-.2f, 1.15f, .44f), Vector3.One * .035f, 0xC8321F, 7); for (int b = 0; b < 3; b++) k.Tube(new Vector3(.05f + b * .1f, 1.005f, .44f), new Vector3(.05f + b * .1f, 1.03f, .44f), .03f, .03f, Signs4[b], 7, true, true); d.Solid(0, 1, .02f, .84f, 2, .8f); k.Rest();
            }
            k.Flat(Map.Neon.Center.X + 3.4f, Map.Neon.Center.Z - 65, Map.Neon.Center.X + 40.6f, Map.Neon.Center.Z - 20.6f, y + .07f, new Ink(0x15121F, Surf.Plain, .35f)); for (float x = 4.8f; x < 40; x += 4.8f) k.Box(NeonAt(x, y + .07f, -42.8f), new Vector3(.05f, .012f, 44), 0xD0247A, true); for (float z = -21.6f; z > -65; z -= 4.8f) k.Box(NeonAt(22, y + .07f, z), new Vector3(37, .012f, .05f), 0x1A8FC0, true);
            // Comptoir des lots, au fond.
            k.Stand(NeonAt(22, y, -48), North); k.Box(new Vector3(0, .55f, 0), new Vector3(9, 1.1f, .8f), 0x1C1A2A); k.Box(new Vector3(0, 1.12f, 0), new Vector3(9.2f, .07f, .95f), 0xE8E6E0); k.Box(new Vector3(0, .1f, .43f), new Vector3(9, .07f, .04f), 0xFF3D9A, true); k.Box(new Vector3(0, 1.6f, -2.6f), new Vector3(9, 3.2f, .3f), 0x241A38); for (int r = 0; r < 3; r++) { k.Box(new Vector3(0, .9f + r * .75f, -2.3f), new Vector3(8.6f, .05f, .4f), 0x35D6FF, true); for (int i = 0; i < 12; i++) k.Ball(new Vector3(-3.9f + i * .71f, 1.1f + r * .75f, -2.3f), Vector3.One * (.17f - i % 3 * .02f), new[] { 0xE08AB0, 0xF0E6D2, 0x6FB0D8, 0xE0B030, 0x8A6AC8 }[(i + r) % 5], 8); } d.Solid(0, .57f, 0, 9.2f, 1.15f, .95f); d.Solid(0, 1.6f, -2.5f, 9, 3.2f, .6f); d.Signs.Add(("PRIZES", NeonAt(22, y + 3.9f, -50.4f), North, -4, true)); k.Rest();
            // Tubes au plafond et enseigne d'entrée.
            for (int i = 0; i < 6; i++) k.Box(NeonAt(8 + i * 5.7f, y + 6.6f, -33), new Vector3(.12f, .12f, 28), Signs4[i % 5], true); k.Stand(NeonAt(30.5f, y, -20.4f), North); k.Box(new Vector3(0, 5.4f, 0), new Vector3(14, 1.5f, .3f), 0x140E22); foreach (int e in new[] { -1, 1 }) { k.Box(new Vector3(0, 5.4f + e * .8f, 0), new Vector3(14.2f, .09f, .42f), e > 0 ? 0x35D6FF : 0xFF3D9A, true); k.Tube(new Vector3(e * 6, 6.1f, 0), new Vector3(e * 6, 8.4f, 0), .03f, .03f, 0x2A2D30, 4); } d.Signs.Add(("PULSE ARCADE", NeonAt(30.5f, y + 5.4f, -20.22f), North, -11, true)); d.Signs.Add(("PULSE ARCADE", NeonAt(30.5f, y + 5.4f, -20.58f), South, -11, true)); k.Rest();
        }
    }

    public sealed partial class SiteLife
    {
        Node3D gull, wingL, wingR; MultiMesh drones; const int Drones = 9;
        /// <summary>Hologramme de mouette au-dessus de la place, et drones de livraison entre les tours.</summary>
        void NeonSky()
        {
            float y = U.City.Bed(Map.Neon.Center, out _); var light = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/shaders/holo.gdshader") }; var at = Map.Neon.Center + new P2(-25, -14.5f); AddChild(gull = new Node3D { Name = "Hologram", Position = Real(V(at, y + 7.2f)) });
            Node3D Part(Action<MeshKit> draw, Vector3 p) { var k = new MeshKit { Bevel = 0 }; draw(k); var n = new MeshInstance3D { Mesh = k.Build(), MaterialOverride = light, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 420, Position = p }; gull.AddChild(n); return n; }
            Part(k => { k.Ball(Vector3.Zero, new Vector3(.95f, .85f, 2.3f), 0xFFFFFF, 14); k.Ball(new Vector3(0, .7f, 2.35f), Vector3.One * .72f, 0xFFFFFF, 12); k.Tube(new Vector3(0, .62f, 2.95f), new Vector3(0, .45f, 3.8f), .22f, .03f, 0xFFFFFF, 7); k.Loft(new Vector3(0, -.1f, -2.7f), new Vector2(.7f, 1.6f), new Vector2(1.5f, .5f), .12f, Vector2.Zero, 0xFFFFFF); }, Vector3.Zero);
            Node3D Wing(int e) => Part(k => { for (int i = 0; i < 6; i++) { float a = i / 6f, b = (i + 1) / 6f; Vector3 F(float t) => new(e * t * 5.6f, Mathf.Sin(t * 2.6f) * .9f, 1.7f - t * t * 2.3f); Vector3 B(float t) => new(e * t * 5.6f, Mathf.Sin(t * 2.6f) * .9f, -1.5f - t * .9f); k.Quad(F(a), F(b), B(b), B(a), new Ink(0xFFFFFF)); k.Quad(B(a), B(b), F(b), F(a), new Ink(0xFFFFFF)); } }, new Vector3(e * .5f, .25f, 0)); wingL = Wing(-1); wingR = Wing(1);
            var cone = new MeshInstance3D { Mesh = new CylinderMesh { BottomRadius = 1.1f, TopRadius = 4.2f, Height = 6, RadialSegments = 20, Rings = 1, CapTop = false, CapBottom = false }, MaterialOverride = new ShaderMaterial { Shader = light.Shader }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 300, Position = Real(V(at, y + 3.6f)) }; ((ShaderMaterial)cone.MaterialOverride).SetShaderParameter("strength", .1f); AddChild(cone);
            var body = new MeshKit { Skin = Art.City }; body.Box(Vector3.Zero, new Vector3(.5f, .16f, .5f), 0x22252A); body.Box(new Vector3(0, -.24f, 0), new Vector3(.34f, .28f, .34f), 0xA87848); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { body.Tube(new Vector3(a * .2f, .04f, b * .2f), new Vector3(a * .55f, .08f, b * .55f), .025f, .025f, 0x22252A, 4); body.Tube(new Vector3(a * .55f, .1f, b * .55f), new Vector3(a * .55f, .11f, b * .55f), .26f, .26f, 0x55606A, 10); } body.Ball(new Vector3(0, .02f, .3f), Vector3.One * .11f, 0xFF3D4A, 6, true); body.Ball(new Vector3(0, .02f, -.3f), Vector3.One * .11f, 0x4DFFB0, 6, true); drones = Many(this, body.Build(), Drones, 420, Real(V(Map.Neon.Center, y + 26)), 165).Multimesh;
        }
        void NeonPose(float s)
        {
            gull.Rotation = new Vector3(0, s * .35f, Mathf.Sin(s * .7f) * .08f); float flap = Mathf.Sin(s * 2.1f) * .38f; wingL.Rotation = new Vector3(0, 0, -flap); wingR.Rotation = new Vector3(0, 0, flap); float y = 3;
            for (int i = 0; i < Drones; i++) { float u = (s * (5.5f + i % 3 * 1.6f) / 290 + i * .137f) % 1; bool back = i % 2 == 1; float x = (back ? 1 - u : u) * 290 - 145, z = back ? 2.8f : -5.6f, h = y + 13.5f + i % 4 * 2.6f + Mathf.Sin(s * 1.1f + i) * .5f; drones.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, back ? Mathf.Pi / 2 : -Mathf.Pi / 2) * new Basis(Vector3.Right, -.12f), new Vector3(Map.Neon.Center.X + x, h, -(Map.Neon.Center.Z + z)))); }
        }
    }
}
