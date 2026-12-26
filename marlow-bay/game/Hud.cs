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
        public Hud H; public bool Driving, Flying, Carried; public Vector2 Stick, Look; public readonly List<Key> Keys = new(); readonly Dictionary<int, object> fingers = new(); static readonly object StickRole = new(), LookRole = new(), ArrowRole = new(); Vector2 hub; /* centre du volant flottant */ Vector2 Arrow(int side) => StickAt + new Vector2(20 + side * 125, 40) * Zoom; float ArrowR => 108 * Zoom; public int Wheel; /* 0 volant, 1 flèches, 2 inclinaison */ bool Steers => Driving && !Flying && !Carried; static bool Pedal(Key k) => k.Name is "GAS" or "BRAKE" or "DRIFT"; float StickR => 160 * Zoom;
        public Key this[string n] => Keys.Find(k => k.Name == n); bool Live(Key k) => k.Shown && (k.Mode == 0 || k.Mode == (Driving ? 2 : 1) && !Carried);
        public void Add(string n, float x, float y, float r, int mode, Action press = null) => Keys.Add(new Key { Name = n, Label = n, Off = new Vector2(x, y), R = r, Mode = mode, Press = press });
        public void Reset() { fingers.Clear(); Stick = Look = Vector2.Zero; foreach (var k in Keys) k.Down = false; QueueRedraw(); }
        public override void _Input(InputEvent e)
        {
            if (H.MenuOpen || Pc.On) return;
            if (e is InputEventScreenTouch t)
            {
                var p = t.Position - GlobalPosition; if (!t.Pressed) { if (fingers.Remove(t.Index, out var r)) { if (r is Key k) k.Down = fingers.ContainsValue(k); else if (r == StickRole || r == ArrowRole) Stick = Vector2.Zero; QueueRedraw(); } return; }
                foreach (var k in Keys) if (Live(k) && p.DistanceTo(At(k)) < Radius(k) * 1.12f) { fingers[t.Index] = k; k.Down = true; k.Press?.Invoke(); QueueRedraw(); return; } if (OnStick(p) && !(Steers && Wheel == 2)) { fingers[t.Index] = Steers && Wheel == 1 ? ArrowRole : StickRole; hub = new Vector2(Lefty ? Mathf.Clamp(p.X, Size.X * .6f, Size.X - StickR * .7f) : Mathf.Clamp(p.X, StickR * .7f, Size.X * .4f), Mathf.Clamp(p.Y, Size.Y * .5f, Size.Y - 130)); Move(p); } else fingers[t.Index] = LookRole;
            }
            else if (e is InputEventScreenDrag d && fingers.TryGetValue(d.Index, out var role)) { if (role == StickRole || role == ArrowRole) Move(d.Position - GlobalPosition); else if (role is Key was && Steers && Pedal(was)) { /* le pouce glisse d'une pédale à l'autre sans se lever */ var p = d.Position - GlobalPosition; var to = Keys.Find(k => k != was && Pedal(k) && Live(k) && p.DistanceTo(At(k)) < Radius(k) * 1.05f); if (to != null && p.DistanceTo(At(was)) > Radius(was) * .9f) { fingers[d.Index] = to; was.Down = fingers.ContainsValue(was); to.Down = true; QueueRedraw(); } } else if (role == LookRole || role is Key { Name: "FIRE" }) Look += d.Relative; }
        }
        void Move(Vector2 p)
        {
            if (Steers && Wheel == 1) { Stick = new Vector2(p.X < Arrow(0).X ? -1 : 1, 0); QueueRedraw(); return; }
            if (Steers) { /* volant : part de là où le pouce se pose, et le suit s'il dépasse la butée */ float x = p.X - hub.X; if (Mathf.Abs(x) > StickR) { hub.X += x - Mathf.Sign(x) * StickR; x = Mathf.Sign(x) * StickR; } x /= StickR; Stick = new Vector2(Mathf.Abs(x) < .04f ? 0 : x, 0); QueueRedraw(); return; }
            var v = (p - StickAt) / StickR; v.Y = -v.Y; Stick = v.LimitLength(1); if (Stick.Length() < .12f) Stick = Vector2.Zero; QueueRedraw();
        }
        public override void _Draw()
        {
            if (Pc.On) return; Pen.Begin(this); if (Steers && Wheel == 1) foreach (int side in new[] { -1, 1 }) { var a = Arrow(side); bool on = Stick.X * side > 0; Pen.Circle(a, ArrowR, on ? new Color(Hud.Amber, .94f) : new Color(.04f, .085f, .11f, .5f)); Pen.Arc(a, ArrowR, 0, Mathf.Tau, on ? Hud.Amber : new Color(1, 1, 1, .38f), 3); Pen.Path(new[] { a + new Vector2(-side * 20, -46), a + new Vector2(side * 28, 0), a + new Vector2(-side * 20, 46) }, on ? new Color(.09f, .12f, .14f) : Hud.Ink, 13); }
            else if (Steers && Wheel == 2) { var a = StickAt; Pen.Line(a - new Vector2(StickR, 0), a + new Vector2(StickR, 0), new Color(1, 1, 1, .3f), 8); Pen.Circle(a + new Vector2(Stick.X * StickR, 0), 26, new Color(.93f, .95f, .95f, .8f)); }
            else Lever(); Keypad(); Pen.End();
        }
        void Lever()
        {
            bool held = Stick != Vector2.Zero, turning = Steers && fingers.ContainsValue(StickRole); var StickAt = turning ? hub : this.StickAt; Pen.Circle(StickAt, StickR, new Color(.04f, .085f, .11f, held ? .44f : .32f)); Pen.Arc(StickAt, StickR, 0, Mathf.Tau, new Color(1, 1, 1, held ? .5f : .3f), 3);
            for (int i = 0; i < 4; i++) { if (Driving && !Flying && i % 2 == 1) continue; var d = Vector2.FromAngle(i * Mathf.Pi / 2); var n = new Vector2(-d.Y, d.X); float on = Mathf.Clamp(new Vector2(Stick.X, -Stick.Y).Dot(d), 0, 1); var c = StickAt + d * (StickR - 22); Pen.Path(new[] { c - d * 9 + n * 13, c, c - d * 9 - n * 13 }, new Color(Hud.Ink, .45f).Lerp(Hud.Amber, on), 4); }
            var knob = StickAt + new Vector2(Stick.X, -Stick.Y) * StickR * .62f; Pen.Circle(knob + new Vector2(0, 4), 62 * Zoom, new Color(0, 0, 0, .22f)); Pen.Circle(knob, 60 * Zoom, new Color(.93f, .95f, .95f, held ? .82f : .55f)); Pen.Arc(knob, 48 * Zoom, 0, Mathf.Tau, new Color(.1f, .16f, .19f, .3f), 3);
        }
        void Keypad()
        {
            foreach (var k in Keys)
            {
                if (Live(k)) Paint(k, k.Label);
            }
        }
        void Paint(Key k, string label)
        {
            {
                var p = At(k); float R = Radius(k); bool use = k.Name is "USE" or "FIRE" or "SEA"; float r = k.Down ? R * .95f : R; var ink = k.Down ? new Color(.09f, .12f, .14f) : Hud.Ink; Pen.Circle(p, r, k.Down ? new Color(Hud.Amber, .94f) : use ? new Color(.30f, .20f, .05f, .72f) : new Color(.04f, .085f, .11f, .5f)); Pen.Arc(p, r, 0, Mathf.Tau, use || k.Down ? Hud.Amber : new Color(1, 1, 1, .38f), use ? 4 : 3);
                int fs = (int)(R * .27f); bool drawn = Icon.Draw(label.ToLowerInvariant(), p - new Vector2(0, R * .17f), R * .4f, ink, .15f); if (!drawn) fs = 30; Ui.Write(Ui.Bold, p + new Vector2(-R, drawn ? R * .63f : fs * .36f), label, Mathf.Max(18, fs), ink, HorizontalAlignment.Center, R * 2);
            }
        }
    }

    /// <summary>Mini-carte : nord en haut, centrée sur le joueur.</summary>
    public sealed partial class MiniMap : Control
    {
        readonly List<Vector2> line = new();
        const float Cell = 6; const int W = 700, H = 524; public Game G; Texture2D tex; System.Threading.Tasks.Task<byte[]> job; public float Wide; public void Share(MiniMap o) { tex = o.tex; job = o.job; places = o.places; guide = o.guide; ClipContents = true; } Guide guide = new();
        List<(string, P2)> places = new();
        /// <summary>Fond de carte (relief, eau, ville) calculé en arrière-plan ; les rues et les bâtiments sont tracés par-dessus.</summary>
        public void Build()
        {
            ClipContents = true; job = System.Threading.Tasks.Task.Run(() =>
            {
                var px = new byte[W * H * 3]; System.Threading.Tasks.Parallel.For(0, H, y =>
                {
                    for (int x = 0; x < W; x++) { var p = new P2(Map.MinX + (x + .5f) * Cell, Map.MinZ + (y + .5f) * Cell); float h = Map.Terrain(p), water = Map.WaterLevel(p); var d = City.DistrictAt(p); Map.River.Project(p, out float s, out float off); int c = h < water || Mathf.Abs(off) < Map.RiverHalf(s) - 3 && s > 1 && s < Map.River.Length - 1 ? 0x2C5F70 : City.OnBeach(p) ? 0xD8C79A : d is District.Countryside or District.River or District.Greens || City.PlaceName(p) != City.DistrictName(d) ? 0x6F8A5A : d is District.Residential or District.Villas or District.Campus or District.Cay ? 0x5F7560 : 0x4A5A60; float k = 1; if (h > water) { var e = new P2(9, -9); k = 1 + Mathf.Clamp((Map.Relief(p + e) - Map.Relief(p - e)) * -.028f, -.28f, .28f) + Mathf.Clamp(h / 300, 0, .3f); } int i = ((H - 1 - y) * W + x) * 3; for (int q = 0; q < 3; q++) px[i + q] = (byte)Mathf.Clamp((c >> (16 - q * 8) & 255) * k, 0, 255); }
                }); return px;
            });
            var sum = new Dictionary<string, (P2 at, int n)>(); for (float z = Map.MinZ + 60; z < Map.MaxZ; z += 90) for (float x = Map.MinX + 60; x < Map.MaxX; x += 90) { var p = new P2(x, z); string n = City.PlaceName(p); sum.TryGetValue(n, out var v); sum[n] = (v.at + p, v.n + 1); }
            foreach (var f in Map.Fields) sum[f.Name] = (f.Center * 2, 2); foreach (var (n, v) in sum) if (v.n > 1) places.Add((n, v.at * (1f / v.n)));
        }
        static Color Ink(Road r) => r.Class switch { RoadClass.Highway or RoadClass.Ramp => Art.Rgb(0xE0A030), RoadClass.Track when !r.Tar => Art.Rgb(0xB59B6E), _ => Art.Rgb(0xE9E6DB) };
        public override void _Draw() { long m0 = Meter.Go(); Paint(); Meter.End(Meter.Of.Map, m0); }
        /// <summary>Rues, bâtiments, eau et lieux : ils ne bougent pas. On les dessine une fois sur un cadre plus large que la carte, puis on fait glisser ce maillage.</summary>
        void Relay(P2 me, float k)
        {
            anchor = me; scale = k; Vector2 To(P2 p) => new Vector2(p.X - me.X, me.Z - p.Z) * k; float far = Mathf.Max(Size.X, Size.Y) / k * .5f + 30 + (Wide > 0 ? View * .3f : Slack); Pen.Begin(this);
            var water = Art.Rgb(0x2C5F70); if (!Vast) for (float s = 0; s < Map.River.Length - 8; s += 14) { float e = Mathf.Min(s + 14, Map.River.Length); if (!Near(me, far, Map.River.At(s), 60)) continue; float a = Map.RiverHalf(s), b = Map.RiverHalf(e); Pen.Quad(To(Map.River.At(s, -a)), To(Map.River.At(s, a)), To(Map.River.At(e, b)), To(Map.River.At(e, -b)), water); }
            if (!Vast) foreach (var l in G.City.Lots) if (Near(me, far, l.Center, 30) && l.Kind != LotKind.Beach) { float a = l.W * .5f, b = l.D * .5f; Pen.Quad(To(l.At(-a, -b)), To(l.At(a, -b)), To(l.At(a, b)), To(l.At(-a, b)), Art.Rgb(Shade(l))); }
            foreach (var f in Map.Fields) if (Near(me, far, f.Center, f.W * .5f)) { void Zone(float x0, float z0, float x1, float z1, Color c) => Pen.Quad(To(new P2(x0, z0)), To(new P2(x1, z0)), To(new P2(x1, z1)), To(new P2(x0, z1)), c); float a = f.W * .5f, b = f.D * .5f; if (!f.Hilly) Zone(f.Center.X - a, f.Center.Z - b, f.Center.X + a, f.Center.Z + b, f.Restricted ? new Color(.55f, .25f, .2f, .75f) : new Color(.45f, .5f, .52f, .8f)); if (f.Kind == Grounds.Neon) { Pen.Line(To(f.Gate), To(f.Center + Map.NeonStreets[0].A), Art.Rgb(0xE9E6DB), 11 * k); foreach (var (a0, b0, h0) in Map.NeonStreets) Pen.Line(To(f.Center + a0), To(f.Center + b0), Art.Rgb(0xE9E6DB), Mathf.Max(1.5f, h0 * 2 * k)); } if (f.RunwayW > 0) { Zone(f.RunwayX0, f.RunwayZ - f.RunwayW * .5f, f.RunwayX1, f.RunwayZ + f.RunwayW * .5f, Art.Rgb(0x2E3A40)); if (!Vast) Zone(f.RunwayX0 + 20, f.RunwayZ - 1, f.RunwayX1 - 20, f.RunwayZ + 1, Art.Rgb(0xE9E6DB)); } if (f.Kind is Grounds.Harbor or Grounds.Marina) foreach (var q in Map.Decks) if (q.Z1 < 0 == (f.Kind == Grounds.Harbor)) Zone(q.X0, q.Z0, q.X1, q.Z1, Art.Rgb(0xB9A98A)); if (f.Kind is Grounds.Circuit or Grounds.Cross) Trace(me, k, far, f.Kind == Grounds.Circuit ? Map.Lap.P : Map.Dirt.P, Vast ? 4 : 2, f.Kind == Grounds.Circuit ? Art.Rgb(0x2E3A40) : Art.Rgb(0x8F6F4B), Mathf.Max(2, 11 * k)); if (f.Kind == Grounds.Touge) { Trace(me, k, far, Map.Paddock, 1, Art.Rgb(0x6C757A), Mathf.Max(2, 9 * k)); Trace(me, k, far, Map.Minami.P, Vast ? 4 : 2, Art.Rgb(0x2E3A40), Mathf.Max(2, 13 * k)); } Pen.Line(To(f.Road), To(f.Gate), Art.Rgb(0xB59B6E), Mathf.Max(1.8f, 7 * k)); }
            for (int pass = 0; pass < 2; pass++) foreach (var r in Map.Roads) if (r.Class >= RoadClass.Ramp == (pass == 1) && !(Vast && r.Class == RoadClass.Lane)) Trace(me, k, far, r.P, Vast ? 6 : 2, Ink(r), Mathf.Max(Vast ? 1.8f : 2.5f, r.Half * 2 * k));
            ground = Pen.Keep();
        }
        const float Slack = 45; ArrayMesh ground; P2 anchor; float scale = 1; bool wasFine; readonly List<P2> rest = new();
        static bool Near(P2 me, float far, P2 a, float m) => Mathf.Abs(a.X - me.X) < far + m && Mathf.Abs(a.Z - me.Z) < far + m;
        void Trace(P2 me, float k, float far, IReadOnlyList<P2> q, int step, Color c, float w, Vector2 mid = default)
        {
            line.Clear(); void Flush() { if (line.Count > 1) Pen.Path(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(line), c, w); line.Clear(); }
            for (int i = 0; ; i += step) { if (i >= q.Count) i = q.Count - 1; if (Near(me, far, q[i], 25)) line.Add(mid + new Vector2(q[i].X - me.X, me.Z - q[i].Z) * k); else Flush(); if (i == q.Count - 1) break; } Flush();
        }
        void Paint()
        {
            if (tex == null && job is { IsCompletedSuccessfully: true }) tex = ImageTexture.CreateFromImage(Image.CreateFromData(W, H, false, Image.Format.Rgb8, job.Result));
            float view = Wide > 0 ? View : G.Player.Car != null ? 420 : 260, k = Size.X / view; var me = Wide > 0 ? Focus : G.Player.Pos; var mid = Size / 2; Vector2 To(P2 p) => mid + new Vector2(p.X - me.X, me.Z - p.Z) * k; DrawRect(new Rect2(Vector2.Zero, Size), Art.Rgb(0x2C5F70)); if (tex != null) DrawTextureRect(tex, new Rect2(To(new P2(Map.MinX, Map.MinZ + H * Cell)), new Vector2(W, H) * Cell * k), false);
            float grow = k / scale; bool fine = Zoom >= 3; if (ground == null || (Wide > 0 ? grow is > 1.3f or < .8f || fine != wasFine : grow != 1) || Mathf.Max(Mathf.Abs(me.X - anchor.X), Mathf.Abs(me.Z - anchor.Z)) > (Wide > 0 ? View * .28f : Slack - 3)) { Relay(me, k); grow = 1; wasFine = fine; } DrawMesh(ground, null, new Transform2D(0, Vector2.One * grow, 0, mid + new Vector2(anchor.X - me.X, me.Z - anchor.Z) * k));
            Pen.Begin(this); float far = Mathf.Max(Size.X, Size.Y) / k * .5f + 30;
            // Itinéraire jusqu'à l'objectif.
            var way = guide.To(G); if (way != null) { var c = G.Engaged ? Ui.Teal : Hud.Amber; rest.Clear(); rest.Add(G.Player.Pos); int from = 0; float best = 1e9f; for (int i = 0; i < way.Count; i++) { float d = P2.Distance(way[i], G.Player.Pos); if (d < best) { best = d; from = i; } } for (int i = from + 1; i < way.Count; i++) if (i == way.Count - 1 || P2.Distance(way[i], rest[^1]) > (Wide > 0 ? 14 : 5)) rest.Add(way[i]); if (rest.Count > 1) { float w = Wide > 0 ? 5 : 8; Trace(me, k, far, rest, 1, new Color(.03f, .08f, .1f), w + 4, mid); Trace(me, k, far, rest, 1, c, w, mid); } }
            void Blip(P2 p, Color c, float s, bool edge) { var d = new Vector2(p.X - me.X, me.Z - p.Z) * k; if (edge && Wide == 0) { float m = d.Length() / (mid.X - 20); if (m > 1) d /= m; } Pen.Circle(mid + d, s + 2.5f, new Color(.05f, .1f, .12f)); Pen.Circle(mid + d, s, c); }
            if (G.Law.State == LawState.Searching) { var z = mid + new Vector2(G.Law.LastSeen.X - me.X, me.Z - G.Law.LastSeen.Z) * k; Pen.Circle(z, G.Law.Zone * k, new Color(.95f, .3f, .2f, .16f)); Pen.Circle(z, 5, new Color(.95f, .35f, .25f)); }
            if (G.Law.State != LawState.Clear) foreach (var c in G.Police.Cars) if (IsInstanceValid(c.V)) { Blip(c.V.Pos, c.Block ? Ui.Red : new Color(.3f, .55f, 1), 7, false); foreach (var o in c.Team) if (!o.Down && IsInstanceValid(o.Look)) Pen.Circle(mid + new Vector2(o.Look.GlobalPosition.X - me.X, me.Z + o.Look.GlobalPosition.Z) * k, 4, new Color(.5f, .7f, 1)); } if (G.Police.Air is { } air && IsInstanceValid(air)) Blip(air.Pos, new Color(.75f, .85f, 1), 9, true); foreach (var f in G.Online.Friends) if (f.Here) Blip(f.Pos, f.Tone, Wide > 0 ? 11 : 9, true); foreach (var c in Racing.Courses) if (!G.Engaged) Blip(c.Desk, new Color(.72f, .6f, 1), 8, false); var t = G.Aim;
            if (t != null) Blip(t.Value, new Color(.2f, .95f, .82f), 10, true); else if (!G.Engaged) { var main = G.NextMain(); foreach (var m in G.Missions) if (m.Kind != MissionKind.Main && G.Available(m)) Blip(m.Start, m.Kind == MissionKind.Side ? new Color(.56f, .85f, .35f) : new Color(1, .42f, .24f), 7, false); if (G.RandomEvent != null) Blip(G.RandomEvent.Start, Colors.White, 8, true); if (main != null) Blip(main.Start, Hud.Amber, 10, true); }
            var here = Wide > 0 ? mid + new Vector2(G.Player.Pos.X - me.X, me.Z - G.Player.Pos.Z) * k : mid; var up = Vector2.FromAngle(Mathf.DegToRad(G.Player.Heading - 90)); var right = new Vector2(-up.Y, up.X); void Arrow(float z, Color c) => Pen.Poly(new[] { here + up * 17 * z, here + right * 12 * z - up * 13 * z, here - up * 6 * z, here - right * 12 * z - up * 13 * z }, c); Arrow(1.42f, new Color(.04f, .08f, .1f)); Arrow(1, Colors.White); Pen.End(); if (Wide == 0) return;
            if (Zoom >= 5) { Places(To); Legend(); return; } Places(To);
            // Noms des quartiers : décalés vers le haut ou le bas quand deux se touchent, sinon omis.
            var taken = new List<Rect2>(); foreach (var (n, at) in places) { float w = Ui.Wide(Ui.Bold, n, 22); foreach (float dy in new[] { 0, -24f, 24, -46, 46 }) { var o = To(at) + new Vector2(-w / 2, dy); var box = new Rect2(o.X - 4, o.Y - 21, w + 8, 27); if (taken.Exists(b => b.Intersects(box))) continue; taken.Add(box); DrawStringOutline(Ui.Bold, o, n, HorizontalAlignment.Left, -1, 22, 7, new Color(.05f, .1f, .12f, .85f)); DrawString(Ui.Bold, o, n, HorizontalAlignment.Left, -1, 22, new Color(1, .95f, .8f)); break; } } Legend();
        }
    }

    /// <summary>GPS : itinéraire en voiture vers l'objectif, refait seulement quand on s'en écarte ou quand la cible change.</summary>
    public sealed class Guide
    {
        List<P2> way; P2 goal; ulong next;
        public List<P2> To(Game g)
        {
            var t = g.Aim; if (t == null && !g.Engaged && g.NextMain() is { } m) t = m.Start; if (t == null) return way = null; var me = g.Player.Pos; if (P2.Distance(me, t.Value) < 25) return null; bool moved = way == null || P2.Distance(goal, t.Value) > 5; if (!moved && Time.GetTicksMsec() < next) return way; next = Time.GetTicksMsec() + (g.Player.Car != null ? 1000ul : 3000ul);
            if (!moved) { float d = 1e9f; foreach (var p in way) d = Mathf.Min(d, P2.Distance(p, me)); if (d < 30) return way; } goal = t.Value; way = Routes.Drive(me, goal, g.Player.Car?.Dir, g.Player.Car != null ? g.Player.GlobalPosition.Y : float.NaN).Points; return way;
        }
    }

    /// <summary>Anneau et nord de la mini-carte.</summary>
    public sealed partial class MapRim : Control
    {
        public override void _Draw() { Pen.Begin(this); var c = Size / 2; float r = c.X; Pen.Arc(c, r + 1, 0, Mathf.Tau, new Color(.03f, .07f, .09f, .85f), 10); Pen.Arc(c, r - 1, 0, Mathf.Tau, new Color(1, 1, 1, .75f), 3); var n = c - new Vector2(0, r); Pen.Circle(n, 17, new Color(.05f, .1f, .13f)); Pen.Arc(n, 17, 0, Mathf.Tau, new Color(1, 1, 1, .75f), 2.5f); Ui.Write(Ui.Bold, n + new Vector2(-17, 8), "N", 23, Hud.Amber, HorizontalAlignment.Center, 34); Pen.End(); }
    }

    /// <summary>Pictogramme posé dans un menu, avec un fond rond si on lui donne une couleur.</summary>
    public sealed partial class IconView : Control
    {
        public string Name3 = ""; public Color Tone = Hud.Ink, Disc = Colors.Transparent; public float R = 16;
        public override void _Draw() { Pen.Begin(this); var c = Size / 2; if (Disc.A > 0) Pen.Circle(c, Mathf.Min(c.X, c.Y), Disc); Icon.Draw(Name3, c, R, Tone); Pen.End(); }
    }

    /// <summary>Interface construite par code : commandes, tableau de bord, carte, menus.</summary>
    public sealed partial class Hud : CanvasLayer
    {
        public static readonly Color Panel = new(.06f, .12f, .15f, .6f), Amber = new(1, .75f, .3f), Ink = new(.95f, .95f, .9f); public static Font Bold => Ui.Bold; static Font kanji; // Police des enseignes japonaises, chargée seulement si une enseigne en a besoin.
        public static Font For(string text) { foreach (char c in text) if (c >= 0x3000) return kanji ??= GD.Load<Font>("res://assets/fonts/noto-jp-700.woff2"); return Ui.Bold; }
        Game g; Control root, menu; public TouchPad Pad; MiniMap map; ToastView toasts; TitleView titles; HudView[] views; TextureRect pain; ColorRect fade; string action = ""; float promptT, fadeT, ache, life = 100; public bool MenuOpen => menu != null; public string Action => action;

        public static Hud Create(Game g) { var h = new Hud { g = g, Name = "Hud", ProcessMode = ProcessModeEnum.Always }; g.AddChild(h); h.Build(); return h; }
        void Put(Control c, Control.LayoutPreset at, Vector2 pos, Vector2 size) { root.AddChild(c); c.SetAnchorsPreset(at); float ax = c.AnchorLeft, ay = c.AnchorTop; c.OffsetLeft = pos.X - ax * size.X; c.OffsetTop = pos.Y - ay * size.Y; c.OffsetRight = c.OffsetLeft + size.X; c.OffsetBottom = c.OffsetTop + size.Y; }
        void Build()
        {
            root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; AddChild(root); root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); Fit(); GetViewport().SizeChanged += Fit;
            Pad = new TouchPad { H = this, MouseFilter = Control.MouseFilterEnum.Ignore }; root.AddChild(Pad); Pad.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); Pad.Add("JUMP", 180, 180, 92, 1, () => g.Input.Jump()); Pad.Add("RUN", 390, 140, 76, 1); Pad.Add("GAS", 180, 190, 104, 2); Pad.Add("BRAKE", 400, 150, 82, 2); Pad.Add("DRIFT", 405, 335, 64, 2); Pad.Add("VIEW", 110, 560, 56, 2, () => g.Input.Cam()); Pad.Add("SLIDE", 262, 560, 52, 2, () => { if (g.Player.Car is { IsAir: true }) { Stunt(); return; } g.Save.Slide = !g.Save.Slide; g.Hud.Toast(g.Save.Slide ? "Slide mode: throw it in, hold the gas, steer the angle." : "Grip mode."); }); Pad.Add("USE", 190, 405, 82, 0, () => g.Input.Use()); Pad.Add("SAY", 110, 690, 50, 0, SayMenu); Pad["SAY"].Shown = false; Pad.Add("RADIO", 262, 684, 50, 2, () => g.Radio.Next()); Pad.Add("BITE", 408, 334, 76, 1, () => g.Inn.Taste()); Pad.Add("LAY", 592, 176, 62, 0, () => g.Inn.Shelve()); Pad["BITE"].Shown = Pad["LAY"].Shown = false;
            Pad.Add("FIRE", 412, 334, 84, 1); Pad.Add("AIM", 592, 176, 62, 1, () => g.Guns.ToggleZoom()); Pad.Add("RELOAD", 606, 330, 52, 1, () => g.Guns.Reload()); Pad.Add("GUN", 110, 560, 56, 1, () => g.Guns.Swap()); Pad.Add("SEA", 412, 334, 84, 1); Pad["SEA"].Shown = false; foreach (var n in new[] { "FIRE", "AIM", "RELOAD", "GUN" }) Pad[n].Shown = false; Pad.Fit(g.Save);
            pain = new TextureRect { Texture = new GradientTexture2D { Gradient = new Gradient { Offsets = new[] { .55f, 1f }, Colors = new[] { new Color(.75f, .05f, .03f, 0), new Color(.75f, .05f, .03f, .75f) } }, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(.5f, .5f), FillTo = new Vector2(1.08f, .5f), Width = 128, Height = 128 }, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false }; AddChild(pain); MoveChild(pain, 0); pain.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            // Mini-carte ronde : le disque sert de pochoir à la carte.
            var disc = new Panel { ClipChildren = CanvasItem.ClipChildrenMode.Only, MouseFilter = Control.MouseFilterEnum.Ignore }; disc.AddThemeStyleboxOverride("panel", Ui.Box(Colors.White, 150)); Put(disc, Control.LayoutPreset.TopLeft, new Vector2(38, 34), new Vector2(296, 296)); map = new MiniMap { G = g, MouseFilter = Control.MouseFilterEnum.Ignore }; map.Build(); disc.AddChild(map); map.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); Put(new MapRim { MouseFilter = Control.MouseFilterEnum.Ignore }, Control.LayoutPreset.TopLeft, new Vector2(38, 34), new Vector2(296, 296));
            T View<T>(T v, Control.LayoutPreset at, Vector2 pos, Vector2 size) where T : HudView { v.G = g; Put(v, at, pos, size); return v; } var mark = View(new TargetView(), Control.LayoutPreset.TopLeft, Vector2.Zero, Vector2.Zero); mark.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); root.MoveChild(mark, 0); var tags = View(new NamesView(), Control.LayoutPreset.TopLeft, Vector2.Zero, Vector2.Zero); tags.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); root.MoveChild(tags, 0); var gauge = View(new GaugeView(), Control.LayoutPreset.CenterTop, new Vector2(0, 4), new Vector2(620, 30)); titles = View(new TitleView(), Control.LayoutPreset.TopLeft, Vector2.Zero, Vector2.Zero); titles.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            View(new HandView(), Control.LayoutPreset.BottomRight, Pc.On ? new Vector2(-36, -36) : new Vector2(-36, -500), new Vector2(330, 340)); toasts = View(new ToastView(), Control.LayoutPreset.TopLeft, new Vector2(36, 446), new Vector2(480, 260)); var cross = View(new AimView(), Control.LayoutPreset.TopLeft, Vector2.Zero, Vector2.Zero); cross.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); root.MoveChild(cross, 0); views = new HudView[] { gauge, mark, tags, titles, cross, View(new DriftView(), Control.LayoutPreset.CenterTop, new Vector2(0, 150), new Vector2(760, 250)), View(new MatchView(), Control.LayoutPreset.CenterTop, new Vector2(0, 150), new Vector2(680, 120)), View(new SeaView(), Control.LayoutPreset.CenterTop, new Vector2(0, 150), new Vector2(520, 96)), View(new AmmoView(), Control.LayoutPreset.CenterBottom, new Vector2(0, -16), new Vector2(380, 84)), toasts, View(new StatusView(), Control.LayoutPreset.TopRight, new Vector2(-174, 28), new Vector2(376, 200)), View(new VitalsView(), Control.LayoutPreset.TopLeft, new Vector2(46, 346), new Vector2(280, 88)), View(new GoalView(), Control.LayoutPreset.CenterTop, new Vector2(0, 28), new Vector2(740, 220)), View(new SpeedView(), Pc.On ? Control.LayoutPreset.BottomRight : Control.LayoutPreset.CenterBottom, Pc.On ? new Vector2(-44, -30) : new Vector2(0, -14), new Vector2(300, 262)), View(new KeyView(), Control.LayoutPreset.CenterBottom, new Vector2(0, -118), new Vector2(700, 70)) };
            var m = new Button { FocusMode = Control.FocusModeEnum.None }; foreach (var (state, c) in new[] { ("normal", Ui.Dark), ("hover", new Color(.12f, .22f, .27f, .8f)), ("pressed", Amber) }) m.AddThemeStyleboxOverride(state, Ui.Box(c, 20, Ui.Edge, 2, 6)); m.Pressed += PauseMenu; Put(m, Control.LayoutPreset.TopRight, new Vector2(-34, 28), new Vector2(124, 92)); var bars = new IconView { Name3 = "menu", R = 27, MouseFilter = Control.MouseFilterEnum.Ignore }; m.AddChild(bars); bars.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); fade = new ColorRect { Color = Colors.Transparent, MouseFilter = Control.MouseFilterEnum.Ignore }; AddChild(fade); fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); BuildDown(); MoveChild(over, fade.GetIndex());
        }
        /// <summary>Évite les encoches et coins arrondis de l'écran.</summary>
        void Fit()
        {
            if (!OS.HasFeature("mobile")) return; var win = (Vector2)DisplayServer.WindowGetSize(); var safe = DisplayServer.GetDisplaySafeArea(); if (win.X < 1 || safe.Size.X < 1) return; var k = GetViewport().GetVisibleRect().Size / win; root.OffsetLeft = safe.Position.X * k.X; root.OffsetTop = safe.Position.Y * k.Y; root.OffsetRight = -Mathf.Max(0, win.X - safe.End.X) * k.X; root.OffsetBottom = -Mathf.Max(0, win.Y - safe.End.Y) * k.Y;
        }

        /// <summary>Bascule entre pilotage aidé et voltige, en avion.</summary>
        public void Stunt() { if (g.Player.Car is not { IsAir: true, Spec.Heli: false }) return; Vehicle.Stunts = !Vehicle.Stunts; Toast(Vehicle.Stunts ? "Stunt mode: the stick rolls and loops the plane freely. Keep your speed up." : "Easy flight: the plane levels itself. Hold the stick back up high to loop."); }
        void Relabel(string key, string label, bool shown) { var k = Pad[key]; if (k.Label == label && k.Shown == shown) return; k.Label = label; k.Shown = shown; k.Down = false; Pad.QueueRedraw(); }
        public void ReadInput(TouchState s)
        {
            if (MenuOpen || Covered || g.Ending != Game.Fate.None) { s.Clear(); return; } /* en ligne, la ville continue derrière un menu */ if (Pad["SAY"].Shown != g.Online.On) { Pad["SAY"].Shown = g.Online.On; Pad.QueueRedraw(); }
            bool lift = g.Player.Lift != null; if (Pad.Carried != lift) { Pad.Carried = lift; Pad["RUN"].Down = false; Pad.QueueRedraw(); } bool car = g.Player.Car != null, armed = g.Guns.Drawn && !lift, any = g.Save.Weapons.Count > 0 && !lift; if (Pad["GUN"].Shown != any || Pad["FIRE"].Shown != armed) { Pad["GUN"].Shown = any; foreach (var n in new[] { "FIRE", "AIM", "RELOAD" }) { Pad[n].Shown = armed; if (!armed) Pad[n].Down = false; } Pad.QueueRedraw(); } if (Pad.Driving != car) { Pad.Driving = car; Pad.QueueRedraw(); } var craft = g.Player.Car is { IsAir: true } c0 ? c0 : null; if (Pad.Flying != (craft != null)) { Pad.Flying = craft != null; Pad.QueueRedraw(); } bool heli = craft is { Spec.Heli: true }, gunship = craft is { Spec.Armed: true }; int wheel = g.Save.Wheel == 2 && !Tilts ? 0 : g.Save.Wheel; if (wheel != Pad.Wheel) { Pad.Wheel = wheel; Pad.Reset(); } Relabel("GAS", heli ? "UP" : "GAS", true); Relabel("BRAKE", heli ? "DOWN" : "BRAKE", true); Relabel("DRIFT", gunship ? "FIRE" : "DRIFT", craft == null || gunship); bool plane = craft != null && !heli; Relabel("SLIDE", plane ? Vehicle.Stunts ? "STUNT" : "EASY" : g.Save.Slide ? "SLIDE" : "GRIP", plane || g.Player.Car is { CanSlide: true }); bool sea = g.Player.Swimming && !car, pull = g.Angler.Fight != null, kick = g.Stadium.Playing; Relabel("SEA", kick ? "SHOOT" : pull ? "REEL" : "DIVE", sea || pull || kick); if (AutoTest.Driving) return; s.Look += Pad.Look; Pad.Look = Vector2.Zero; if (g.Pc != null) { g.Pc.Read(s, (float)GetPhysicsProcessDeltaTime()); return; } s.Move = Pad.Stick; s.Run = Pad["RUN"].Down; s.Steer = Turn(craft == null, (float)GetPhysicsProcessDeltaTime()); s.Gas = Pad["GAS"].Down; s.Brake = Pad["BRAKE"].Down; s.Handbrake = Pad["DRIFT"].Down; s.Fire = Pad["FIRE"].Down || Pad["SEA"].Down; if (OS.HasFeature("mobile")) return;
            float X(Godot.Key a, Godot.Key b) => (Input.IsPhysicalKeyPressed(b) ? 1 : 0) - (Input.IsPhysicalKeyPressed(a) ? 1 : 0); var k = new Vector2(X(Godot.Key.A, Godot.Key.D), X(Godot.Key.S, Godot.Key.W)); if (k != Vector2.Zero) { s.Move = k; s.Steer = k.X; if (craft == null) { s.Gas |= k.Y > 0; s.Brake |= k.Y < 0; } } bool shift = Input.IsPhysicalKeyPressed(Godot.Key.Shift), space = Input.IsPhysicalKeyPressed(Godot.Key.Space); if (craft != null) { s.Gas |= space; s.Brake |= shift; } else { s.Run |= shift; s.Handbrake |= space; } s.Fire |= Input.IsPhysicalKeyPressed(Godot.Key.F);
        }
        public override void _UnhandledKeyInput(InputEvent e) { if (Pc.On) return; if (e is not InputEventKey { Pressed: true, Echo: false } k) return; if (k.PhysicalKeycode == Godot.Key.Escape) PauseMenu(); else if (menu == null && g.Ending != Game.Fate.None) { if (k.PhysicalKeycode is Godot.Key.Enter or Godot.Key.E or Godot.Key.Space) g.Leave(0); } else if (menu == null) { if (k.PhysicalKeycode == Godot.Key.Space) g.Input.Jump(); if (k.PhysicalKeycode == Godot.Key.E) g.Input.Use(); if (k.PhysicalKeycode == Godot.Key.V) g.Input.Cam(); if (k.PhysicalKeycode == Godot.Key.G) Stunt(); if (k.PhysicalKeycode == Godot.Key.G && g.Player.Car is { CanSlide: true }) g.Save.Slide = !g.Save.Slide; if (k.PhysicalKeycode == Godot.Key.Q) g.Guns.Swap(); if (k.PhysicalKeycode == Godot.Key.C) g.Guns.ToggleZoom(); if (k.PhysicalKeycode == Godot.Key.R) g.Guns.Reload(); } }
        int frame;
        public override void _Process(double d) { long m0 = Meter.Go(); Refresh(d); Meter.End(Meter.Of.Hud, m0); }
        void Refresh(double d)
        {
            if (g.Player == null || views == null) return; Pace.Mark(menu == null && !g.Busy); float dt = (float)d; TickDown(dt); if ((promptT -= dt) <= 0) { promptT = .12f; action = g.Prompt(); var u = Pad["USE"]; if (u.Label != action || u.Shown != (action != "")) { u.Label = action; u.Shown = action != ""; Pad.QueueRedraw(); } void Offer(string key, string say) { var k = Pad[key]; if (k.Shown == (say != "") && (say == "" || k.Label == say)) return; k.Shown = say != ""; k.Label = say; Pad.QueueRedraw(); } Offer("BITE", g.Inn.Bite); Offer("LAY", g.Inn.Lay); }
            if (menu == null) foreach (var v in views) v.Tick(dt); if (g.Player.Health < life - .5f) ache = Mathf.Min(1, ache + (life - g.Player.Health) * .05f + .25f); life = g.Player.Health; ache = Mathf.Max(0, ache - dt * 1.1f); float glow = Mathf.Max(ache, life < 30 ? .32f + .14f * Mathf.Sin(Time.GetTicksMsec() * .006f) : 0); pain.Visible = glow > .01f; pain.Modulate = new Color(1, 1, 1, glow);
            if (fadeT > 0) { fadeT -= dt; fade.Color = new Color(0, 0, 0, Mathf.Clamp(fadeT, 0, 1)); } if (++frame % 2 == 0 && menu == null) map.QueueRedraw();
        }
        public void Toast(string t) => toasts.Add(t); public void Banner(string t) => titles.Show(t); /// <summary>Grand titre affiché en ce moment.</summary>
        public string Headline => titles.Shown; public void Say(string t) => titles.Say(t); public void Fade(string t) { fadeT = 2; Banner(t); } public void Blink() => fadeT = Mathf.Max(fadeT, .7f);

        // ---- Menus --------------------------------------------------------------
        string badge = "";
        /// <summary>Un écran plein (atelier, casino, création de personnage) cache les commandes de jeu.</summary>
        public bool Covered { get; private set; } public void Cover(bool on) { Covered = on; Pad.Reset(); g.Input.Clear(); root.Visible = !on && menu == null && g.Ending == Game.Fate.None; }
        public void Close() { if (home) { if (g.Busy || g.Online.On || AutoTest.Driving) home = false; else { Title(); return; } } menu?.QueueFree(); menu = null; root.Visible = !Covered && g.Ending == Game.Fate.None; GetTree().Paused = false; }
        /// <summary>Fiche au centre de l'écran : pictogramme, titre, texte, puis les choix sur deux colonnes.</summary>
        VBoxContainer Open(string title, string text, params (string label, Action act)[] items)
        {
            bool fresh = menu == null; menu?.QueueFree(); page = ""; Pad.Reset(); GetTree().Paused = !g.Online.On; root.Visible = false; menu = new ColorRect { Color = new Color(.02f, .05f, .07f, .62f) }; AddChild(menu); menu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); var mid = new CenterContainer(); menu.AddChild(mid); mid.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); var card = new PanelContainer { CustomMinimumSize = new Vector2(1240, 0) }; var st = Ui.Box(new Color(.055f, .11f, .14f, .97f), 28, new Color(1, 1, 1, .12f), 2, 22); st.SetContentMarginAll(42); card.AddThemeStyleboxOverride("panel", st); mid.AddChild(card); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 20); card.AddChild(v);
            if (fresh) { menu.Modulate = new Color(1, 1, 1, 0); menu.CreateTween().TweenProperty(menu, "modulate:a", 1f, .12f); }
            Label L(Node on, string s, Font f, int fs, Color c) { var l = new Label { Text = s, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center }; l.AddThemeFontOverride("font", f); l.AddThemeFontSizeOverride("font_size", fs); l.AddThemeColorOverride("font_color", c); on.AddChild(l); return l; }
            var top = new HBoxContainer(); top.AddThemeConstantOverride("separation", 22); v.AddChild(top); if (badge == "") badge = Icon.For(title); top.AddChild(new IconView { Name3 = badge == "" ? "diamond" : badge, R = 21, Tone = new Color(.09f, .12f, .14f), Disc = Amber, CustomMinimumSize = new Vector2(68, 68) }); badge = ""; L(top, title, Ui.Bold, 50, Ink); v.AddChild(new ColorRect { Color = Ui.Edge, CustomMinimumSize = new Vector2(0, 2) }); if (text != "") L(v, text, Ui.Regular, 30, Ui.Dim);
            if (items.Length == 0) return v; var grid = new GridContainer { Columns = 2 }; grid.AddThemeConstantOverride("h_separation", 16); grid.AddThemeConstantOverride("v_separation", 14); v.AddChild(grid); foreach (var (label, act) in items) { if (label == null) continue; var b = Row(label, act); if (items.Length > 15) b.CustomMinimumSize = new Vector2(570, 62); grid.AddChild(b); } if (items.Length > 15) grid.AddThemeConstantOverride("v_separation", 9); return v;
        }
        /// <summary>Un choix de menu. « Texte  valeur » (deux espaces) ou « Texte: valeur » : la valeur s'aligne à droite.</summary>
        static Button Row(string label, Action act, string pic = null, bool lead = false)
        {
            int cut = label.IndexOf("  ", StringComparison.Ordinal), skip = 2; if (cut < 0) { cut = label.IndexOf(": ", StringComparison.Ordinal); } string text = cut < 0 ? label : label[..cut], value = cut < 0 ? "" : label[(cut + skip)..].Trim(), icon = pic ?? Icon.For(text); bool main = pic != null ? lead : icon == "play", bad = pic == null && icon == "restart" || text is "Abandon job" or "Be rude", soft = icon == "back" || text == "Not now"; var ink = main ? new Color(.09f, .12f, .14f) : bad ? new Color(1, .68f, .62f) : Ink;
            var b = new Button { Text = text, CustomMinimumSize = new Vector2(570, 82), FocusMode = Control.FocusModeEnum.None, ClipText = true, Alignment = HorizontalAlignment.Left }; b.AddThemeFontOverride("font", Ui.Bold); b.AddThemeFontSizeOverride("font_size", 30); foreach (string k in new[] { "font_color", "font_hover_color", "font_hover_pressed_color" }) b.AddThemeColorOverride(k, ink); b.AddThemeColorOverride("font_pressed_color", new Color(.09f, .12f, .14f)); float right = value == "" ? 24 : Ui.Wide(Ui.Bold, value, 29) + 44;
            var face = main ? Amber : bad ? new Color(.30f, .11f, .10f) : soft ? new Color(1, 1, 1, .03f) : new Color(.115f, .205f, .245f); foreach (var (state, c) in new[] { ("normal", face), ("hover", face.Lightened(.08f)), ("pressed", new Color(1, .82f, .48f)) }) { var s = Ui.Box(c, 16, new Color(1, 1, 1, soft ? .28f : .09f)); s.ContentMarginLeft = icon == "" ? 26 : 82; s.ContentMarginRight = right; b.AddThemeStyleboxOverride(state, s); }
            if (icon != "") { var i = new IconView { Name3 = icon, R = 17, Tone = main || bad ? ink : Amber, MouseFilter = Control.MouseFilterEnum.Ignore }; b.AddChild(i); i.SetAnchorsPreset(Control.LayoutPreset.LeftWide); i.OffsetLeft = 18; i.OffsetRight = 70; }
            if (value != "") { var r = new Label { Text = value, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore }; r.AddThemeFontOverride("font", Ui.Bold); r.AddThemeFontSizeOverride("font_size", 29); r.AddThemeColorOverride("font_color", Amber); b.AddChild(r); r.SetAnchorsPreset(Control.LayoutPreset.RightWide); r.OffsetLeft = -right; r.OffsetRight = -24; }
            b.Pressed += act; return b;
        }
        /// <summary>Chiffre du tableau de progression, avec sa jauge quand il y a un total.</summary>
        static Control Tile(string name, int n, int of)
        {
            var p = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; var s = Ui.Box(new Color(1, 1, 1, .045f), 16); s.SetContentMarginAll(16); p.AddThemeStyleboxOverride("panel", s); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 2); p.AddChild(v); foreach (var (t, f, fs, c) in new[] { (of > 0 ? $"{n} / {of}" : $"{n}", Ui.Bold, 38, Ink), (name, Ui.Regular, 24, Ui.Dim) }) { var l = new Label { Text = t }; l.AddThemeFontOverride("font", f); l.AddThemeFontSizeOverride("font_size", fs); l.AddThemeColorOverride("font_color", c); v.AddChild(l); }
            var bar = new ColorRect { Color = new Color(1, 1, 1, of > 0 ? .12f : 0), CustomMinimumSize = new Vector2(0, 6) }; v.AddChild(bar); if (of > 0) bar.AddChild(new ColorRect { Color = Amber, AnchorRight = Mathf.Clamp(n / (float)of, 0, 1), AnchorBottom = 1 }); return p;
        }
        public void MissionCard(Mission m, Action go) { badge = "start"; Open(m.Title, $"{m.Brief}\nReward: ${m.Reward:N0}", ("Take the job", () => { Close(); go(); }), ("Not now", Close)); }
        public Control Menu(string title, string text, params (string, Action)[] items) => Open(title, text, items); public void PauseMenuBack() { Close(); PauseMenu(); }
        public void PauseMenu()
        {
            if (menu != null) { Close(); return; } var l = new List<(string, Action)> { ("Resume", Close), ("Save", () => { g.SaveNow(true); Close(); }), ("Phone", Phone), ("Map", BigMap), (g.Online.On ? "Online game  " + g.Online.Code : "Play online", OnlineMenu), ("Settings", Settings) }; if (!g.Online.On && g.Duty == null) l.Insert(4, (g.Save.Plan != null ? "Heist plan" : "Heists", g.Heists.Board)); if (g.Duty != null) l.Add(("Abandon job", () => { Close(); g.Quit(); })); if (g.Runner.Active != null) l.Add(("Abandon job", () => { Close(); g.CancelMission(); })); if (g.Race.Active) l.Add(("Quit the race", () => { Close(); g.Race.Quit("You retired."); })); if (g.Drift.Active) l.Add(("Quit the run", () => { Close(); g.Drift.Quit("You retired."); })); l.Add(("Main menu", Homeward)); badge = "diamond"; var v = Open("Marlow Bay", "", l.ToArray()); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 14); foreach (var t in new[] { Tile("Jobs done", g.Save.MissionsDone.Count, g.Missions.Count), Tile("Tide markers", g.Save.Markers.Count, g.City.TideMarkers.Count), Tile("Vehicles", g.Save.Vehicles.Count, 0), Tile("Properties", g.Save.Properties.Count, Catalog.Properties.Length) }) row.AddChild(t); v.AddChild(row); v.MoveChild(row, 2);
        }
        void Cab()
        {
            if (g.Engaged || g.Law.State != LawState.Clear) { Close(); Toast(g.Engaged ? "Finish your job first." : "No cab will stop for you now."); return; } var l = new List<(string, Action)> { ("Pick a point on the map", () => Atlas(true)) }; if (g.Pin is { } pin) l.Add(($"My marker  ${Game.Fare(P2.Distance(pin, g.Player.Pos))}", () => { Close(); if (g.CabTo(pin)) g.Pin = null; }));
            foreach (var (k, d) in new[] { (LotKind.Garage, District.Residential), (LotKind.Market, District.OldTown), (LotKind.Factory, District.Industrial), (LotKind.Garage, District.Port), (LotKind.Tower, District.Downtown), (LotKind.Nightclub, District.Nightlife), (LotKind.Casino, District.Nightlife), (LotKind.Bank, District.Downtown), (LotKind.Museum, District.Campus), (LotKind.Mall, District.Shopping), (LotKind.Stadium, District.Greens), (LotKind.Villa, District.Villas), (LotKind.Hotel, District.Cay), (LotKind.Garage, District.Rust), (LotKind.Armory, District.Downtown), (LotKind.Farm, District.Countryside), (LotKind.Beach, District.Countryside) }) { var x = g.City.Lots.Find(o => o.Kind == k && o.District == d) ?? g.City.Lots.Find(o => o.Kind == k); if (x != null) l.Add(($"{x.Name}  ${20 + (int)(P2.Distance(x.Curb, g.Player.Pos) * .04f)}", () => { Close(); g.CabTo(x); })); }
            { var x = g.City.Terminal; l.Add(($"{x.Name}  ${20 + (int)(P2.Distance(x.Curb, g.Player.Pos) * .04f)}", () => { Close(); g.CabTo(x); })); }
            l.Add(("Back", Close)); Open("Call a cab", "Where to?", l.ToArray());
        }
        public void News() { var t = new List<string>(); if (g.Visitors.News is { } odd) t.Add("Now: " + odd); if (g.Around.News is { } hot) t.Add("Now: " + hot); for (int i = g.Society.Wire.Count - 1; i >= 0 && t.Count < 9; i--) { var n = g.Society.Wire[i]; int ago = (int)(g.Clock.Total - n.At); t.Add($"{(ago < 1 ? "Just now" : ago < 24 ? ago + " h ago" : ago / 24 + " d ago")}: {n.Text}"); } Open("Town news", t.Count == 0 ? "A quiet day so far." : string.Join("\n", t), ("Back", Close)); }
        public void Life(Citizen c)
        {
            var p = g.Society.People; Citizen friend = null; foreach (var kv in c.Relations) if (kv.Key >= 0 && kv.Key != c.Partner && (friend == null || kv.Value > c.OpinionOf(friend.Id))) friend = p[kv.Key]; string need = c.Hunger > .7f ? "hungry" : c.Fatigue > .7f ? "tired" : c.Injury > .3f ? "hurt" : c.Loneliness > .7f ? "lonely" : c.Boredom > .7f ? "bored" : "doing fine";
            var t = $"{c.GoalLine()}\nWork: {(c.Job == Job.Retired ? "retired" : c.Job.ToString().ToLowerInvariant() + " at " + c.Work.Name)}. Home: {c.Home.Name}.\nFeeling {need}. {(c.Partner >= 0 ? "In love with " + p[c.Partner].Name + ". " : "")}{(friend != null ? "Close to " + friend.Name + ". " : "")}{(c.Rival >= 0 ? "Can't stand " + p[c.Rival].Name + "." : "")}\n\nLately:\n"; for (int i = Mathf.Max(0, c.Diary.Count - 6); i < c.Diary.Count; i++) t += c.Diary[i] + "\n"; if (c.Diary.Count == 0) t += "Nothing much yet."; badge = "heart"; Open(c.Name, t.TrimEnd(), ("Back", () => Talk(c)), ("Leave", Close));
        }
        /// <summary>Inclinaison simulée par les essais ; sinon, celle que mesure le téléphone.</summary>
        public static Vector3? Feigned; static Vector3 Gravity { get { if (Feigned is { } f) return f; var v = Godot.Input.GetGravity(); return v == Vector3.Zero ? Godot.Input.GetAccelerometer() : v; } }
        /// <summary>L'appareil sait-il dire comment on le tient ?</summary>
        public static bool Tilts => Gravity.LengthSquared() > 1; float turn;
        /// <summary>Volant demandé, selon la commande choisie : direct au pouce, progressif aux flèches, adouci à l'inclinaison.</summary>
        public float Turn(bool road, float dt)
        {
            if (!road || !Pad.Driving || Pad.Wheel == 0) return turn = Pad.Stick.X; if (Pad.Wheel == 1) return turn = Mathf.MoveToward(turn, Pad.Stick.X, dt * (Pad.Stick.X == 0 || Pad.Stick.X * turn < 0 ? 7 : 2.6f));
            var g3 = Gravity; float a = Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(g3.X / Mathf.Max(1, g3.Length()), -1, 1))), to = Mathf.Sign(a) * Mathf.Clamp((Mathf.Abs(a) - 1.5f) / 26, 0, 1); turn = Mathf.Lerp(turn, to, U.Exp(14, dt)); if (Mathf.Abs(Pad.Stick.X - turn) > .01f) { Pad.Stick = new Vector2(turn, 0); Pad.QueueRedraw(); } return turn;
        }
        /// <summary>Auteurs des modèles sous licence CC BY : les nommer est la condition pour s'en servir. Liste complète : README.</summary>
        public static readonly string[] Authors = { "\"Blonde-Bob Cyber Detective\" and \"Red-Haired Street Brawler\" by NiloJoe", "\"anime character\" by Matrix Tent", "\"Lowpoly casual girl\" by maryssoul24", "\"Cyberpunk City\" by mortalityrexotable", "\"asset pack part 2\" (restaurant furniture) by PepeGames", "\"Metro\" (station and train) and \"Pizzeria\" (Little Verona) by Elbolillo", "Cars: \"Tiara GT '83 Tuned\", \"JDM Sport '99\", \"Saba V12 '95\", \"Illinois '90 Taxi\", \"Illinois '90 Police Cruiser\", \"Shvan '92 Ambulance\", \"LCT 3000 '07\", \"Trinity '03\", \"Stinger '96\", \"Thunderbolt '96\", \"Kiri '94 Racemod\", \"Tozzo '98 Tuned\", \"Cheetah '84\" by Daniel Zhabotinsky; \"Fictional supercar - V12 Goblin\" by ollitei; \"Generic passenger car pack\" by Comrade1280", "Outfits by Elvaerwyn, Punkduck, Mindfront, culturalibre, DredNicolson and the MakeHuman community" };
        public void Credits() => Open("Credits", "3D models from sketchfab.com and the MakeHuman community, licensed CC BY 4.0 (creativecommons.org/licenses/by/4.0) and modified for this game:\n\n" + string.Join("\n", Authors) + "\n\nLinks and every other source: github.com/OffNorth/battle-launch, marlow-bay/README.md", ("Back", Settings));
        public void Settings()
        {
            var s = g.Save; void Set(Action a) { a(); g.ApplySettings(); Settings(); } static float Next(float v, float step, float min, float max) => v + step > max + .01f ? min : v + step;
            Open("Settings", $"{g.Quality.Fps:0} FPS, internal resolution {g.Quality.Scale * 100:0}%", ("Graphics: " + (s.AutoGfx ? "automatic, " : "") + Quality.Title(s), Graphics), ("Render distance: " + (s.View > 0 ? $"{g.World.Radius:0} m" : "automatic"), Distance), ("Frame rate: " + Pc.Rate(s), () => Set(() => Pc.Faster(s))), ($"{(Pc.On ? "Mouse" : "Camera")} sensitivity: {s.LookSensitivity:0.0}", () => Set(() => s.LookSensitivity = Next(s.LookSensitivity, .2f, .4f, 2.4f))), Pc.On ? ("Full screen: " + (s.Full ? "on" : "off"), () => Set(() => { s.Full = !s.Full; Pc.Window(s); })) : ("Steering: " + (s.Wheel switch { 1 => "arrows", 2 => "tilt the phone", _ => "thumb wheel" }), () => Set(() => { s.Wheel = (s.Wheel + 1) % (Tilts ? 3 : 2); Pad.Reset(); })), Pc.On ? ("Controls", Controls) : ("Camera: " + (g.Cam.Interior ? "from the driver's seat" : "behind the car"), () => Set(() => g.Cam.Interior = !g.Cam.Interior)), ("Steering help: " + (s.SteerHelp ? "on" : "off"), () => Set(() => s.SteerHelp = !s.SteerHelp)), ($"Steering sensitivity: {s.SteerSensitivity:0.0}", () => Set(() => s.SteerSensitivity = Next(s.SteerSensitivity, .1f, .5f, 1.5f))), ("Sound", Sounds), ("People and traffic", Streets), ("Performance", Speeds), Pc.On ? ("Back", () => { g.SaveNow(false); Close(); }) : ("Touch controls", Touches), ("Credits", Credits), Pc.On ? (null, null) : ("Back", () => { g.SaveNow(false); Close(); }));
        }
        /// <summary>Choix direct du niveau : passer par les niveaux intermédiaires referait la ville pour rien.</summary>
        public void Graphics()
        {
            int fit = Quality.Suggest(); var s = g.Save; void Pick(int q, int x) { g.PickQuality(q, x); if (!g.Busy) Settings(); } var l = new List<(string, Action)> { ("Best for this " + Pc.Device + (s.AutoGfx ? "  current" : ""), () => Pick(-1, 0)), ("Potato" + (s.Extra < 0 ? "  current" : "  lightest"), () => Pick(0, -1)) }; for (int i = 0; i < 4; i++) { int q = i; l.Add((Quality.Names[q] + (q == s.Quality && s.Extra == 0 ? s.AutoGfx ? "  in use" : "  current" : q == fit ? "  recommended" : q > fit ? "  heavy for this " + Pc.Device : ""), () => Pick(q, 0))); } l.Add(("Cinematic" + (s.Extra > 0 ? "  current" : fit == 3 && Pc.On ? "  needs a strong card" : "  very heavy"), () => Pick(3, 1)));
            l.Add(("Back", Settings)); badge = "gear"; Open("Graphics", $"\"Best for this {Pc.Device}\" climbs as high as your {Pc.Device} stays smooth. Potato is made for old hardware, Cinematic for screenshots and strong machines. If the game ever stops after a change, it comes back on a lighter level.", l.ToArray());
        }
        void Contacts() { var t = new List<string>(); foreach (var c in g.Society.People) { float o = c.OpinionOf(Citizen.PlayerId); if (Mathf.Abs(o) > .05f && t.Count < 8) t.Add($"{c.Name}, {c.Job.ToString().ToLowerInvariant()}: {(o > .5f ? "friend" : o > 0 ? "friendly" : o > -.4f ? "wary" : "hostile")}"); } Open("People I know", t.Count == 0 ? "Nobody yet. Go say hello." : string.Join("\n", t), ("Back", Close)); }

        /// <summary>Quelqu'un qui accompagne le joueur.</summary>
        public void Company(Mate m) { var c = m.Who; badge = "talk"; Open(c.Name, "\"" + (c.Traits.Outgoing > .5f ? "I like this. What's next?" : "Where to now?") + "\"", ("Stay with me", Close), ("How's life?", () => Life(c)), ("See you around", () => { Close(); m.Say("See you!"); c.Remember(MemoryKind.ChattedWith, Citizen.PlayerId, g.Clock.Total); g.Mates.Part(m); })); }
        public void Talk(Citizen c)
        {
            float now = g.Clock.Total; string line = c.ReplyToPlayer(now); void End(MemoryKind k, string reply) { c.Remember(k, Citizen.PlayerId, now); Close(); Say(reply); }
            badge = "talk"; Open($"{c.Name}, {c.Age}", $"{c.Job}. \"{line}\"", ("Say hello", () => End(MemoryKind.Greeted, c.Traits.Warmth > .4f ? "Nice to see a friendly face." : "Yeah. Hi.")), ("What are you up to?", () => End(MemoryKind.ChattedWith, g.Society.Clash(c) ? "None of your business." : c.Thought())), ("Heard anything?", () => { News n = null; foreach (var x in c.Heard) if (x.About != c.Id && (n == null || x.At > n.At)) n = x; End(MemoryKind.ChattedWith, g.Society.Clash(c) ? "Not from you." : n == null ? "Nothing worth repeating." : (n.About == Citizen.PlayerId ? "About you, actually. " : "") + n.Text); }), ("How's life?", () => { if (g.Society.Clash(c)) End(MemoryKind.ChattedWith, "I don't talk to you."); else Life(c); }), ("Give $20", () => { if (g.Economy.Spend(20, "Gift to " + c.Name)) End(MemoryKind.Helped, "Really? Thank you!"); else { Close(); Toast("You can't afford that."); } }), ("Come for a ride", () => { var a = g.Mates.Ask(c, out bool yes); Close(); if (yes) { c.Remember(MemoryKind.ChattedWith, Citizen.PlayerId, now); g.Mates.Join(c).Say(a); Toast(c.First + " comes with you. Get in a vehicle."); } else Say(a); }), ("Be rude", () => { bool hit = c.Traits.Courage > .7f && c.Traits.Warmth < .45f; End(MemoryKind.Insulted, hit ? "Say that again? I dare you!" : c.Traits.Courage > .5f ? "Say that again?" : "Wow. Okay."); if (hit) { g.Player.Hurt(12); Toast(c.First + " shoves you hard."); Sfx.Crash(g.Player.GlobalPosition, .4f); } }), ("Leave", Close));
        }

        public void Shop(Lot l)
        {
            var e = g.Economy; var it = new List<(string, Action)>(); string text = $"You have ${g.Save.Money:N0}."; void Buy(Func<bool> f, string ok) { bool done = f(); if (done) { Toast(ok); g.SaveNow(false); } else Toast("Not possible right now."); Shop(l); }
            switch (l.Kind)
            {
                case LotKind.Dealership: case LotKind.Airfield: foreach (var v in Catalog.Vehicles) if (v.Price > 0 && v.Flies == (l.Kind == LotKind.Airfield)) { var x = v; it.Add(($"{x.Name}  ${x.Price:N0}", () => Buy(() => { if (!e.BuyVehicle(x.Id, g.Save.Vehicles.Count % 8)) return false; g.Retrieve(g.Save.Vehicles[g.Save.Vehicles.Count - 1]); return true; }, x.Name + " is yours"))); } if (l.Kind == LotKind.Airfield) foreach (var o in g.Save.Vehicles) if (Catalog.Vehicle(o.Id).Flies) { var y = o; it.Add(("Bring out " + Catalog.Vehicle(y.Id).Name, () => { Close(); g.Retrieve(y); })); } break;
                case LotKind.Clothes: it.Add(("Mix and match", () => { Close(); Dresser.Open(g, "Clothes"); })); foreach (var o in Catalog.Outfits) { var x = o; bool own = g.Save.Outfits.Contains(x.Id); it.Add((x.Name + (own ? g.Save.Outfit == x.Id ? "  (worn)" : "  (owned)" : $"  ${x.Price:N0}"), () => Buy(() => { if (!e.BuyOutfit(x.Id)) return false; Self.Dress(g.Save.Me, x); g.Save.Me = Self.Clean(g.Save.Me); g.Player.Look.WearMe(g.Save.Me); g.Law.ChangeOfLook(); return true; }, "Looking good"))); } break;
                case LotKind.Armory: text += " Holster your weapon in the street: the constables shoot back."; foreach (var w in Arsenal.All) { var x = w; var own = g.Save.Weapons.Find(o => o.Id == x.Id); it.Add((own == null ? $"{x.Name}  ${x.Price:N0}" : own.Ammo >= x.MaxAmmo ? $"{x.Name} ammo  (full)" : $"{x.Name} ammo x{x.Pack}  ${x.PackPrice}", () => Buy(() => e.BuyWeapon(x.Id), own == null ? x.Name + " is yours" : "Ammunition restocked"))); } break;
                case LotKind.Garage:
                    var car = g.Player.Car; if (car != null)
                    {
                        it.Add(($"Repair  ${Catalog.RepairPrice}", () => Buy(() => { if (car.Health >= 100 && !car.Punctured || !e.Spend(Catalog.RepairPrice, "Repair")) return false; car.Repair(); return true; }, "Good as new"))); it.Add(($"New paint  ${Catalog.PaintPrice}", () => Buy(() => { if (!e.Spend(Catalog.PaintPrice, "Paint job")) return false; car.Repaint((car.Paint + 1) % 8); if (g.Law.State != LawState.Pursuit) g.Law.ChangeOfLook(); return true; }, "Fresh coat")));
                        if (car.Owned != null) it.Add(("Workshop: parts and paint", () => { Close(); Workshop.Enter(g, car); })); if (car.Owned != null) it.Add((car.Owned.Engine >= Catalog.MaxEngine ? "Engine fully tuned" : $"Tune engine {car.Owned.Engine + 1}/{Catalog.MaxEngine}  ${Catalog.EnginePrice * (car.Owned.Engine + 1):N0}", () => Buy(() => e.UpgradeEngine(car.Owned), "More power"))); else text += " Stolen vehicles can be repaired and painted, not tuned.";
                    }
                    else { text += g.Save.Vehicles.Count == 0 ? " Drive in to repair or customize a vehicle. You own none yet." : " Pick a vehicle to bring out, or drive in to customize."; var here = g.Save.Vehicles.FindAll(o => o.Garage == null); for (int i = Mathf.Max(0, here.Count - 9); i < here.Count; i++) { var o = here[i]; it.Add(("Bring out " + Catalog.Vehicle(o.Id).Name, () => { Close(); g.Retrieve(o); })); } } break;
                case LotKind.Cinema: case LotKind.Museum: it.Add(("Take your time  $12", () => Buy(() => { if (!e.Spend(12, "Ticket")) return false; int d = g.Clock.Advance(2); if (d > 0) e.CollectIncome(d); g.Player.Health = Mathf.Min(100, g.Player.Health + 20); return true; }, "Two hours well spent"))); break;
                case LotKind.Gym: case LotKind.Stadium: if (l.Kind == LotKind.Stadium) { text += " The pitch is open to everyone: go in through the tunnel, the ball is on the spot."; if (g.Kickabout.Pitch?.Lot == l && g.Kickabout.Score.Total > 0) it.Add(("New match, back to 0 - 0", () => { g.Kickabout.Restart(); Close(); Toast("New match. Nil-nil."); })); } it.Add(("Train for an hour  $10", () => Buy(() => { if (!e.Spend(10, "Training")) return false; int d = g.Clock.Advance(1); if (d > 0) e.CollectIncome(d); g.Player.Health = 100; g.Player.Stamina = 1; return true; }, "You feel stronger"))); break;
                case LotKind.Hotel: it.Add(("Rent a room until morning  $80", () => { if (!e.Spend(80, "Hotel room")) { Close(); Toast("You can't afford that."); return; } int d = g.Clock.Advance((31 - g.Clock.Hour) % 24); if (d > 0) e.CollectIncome(d); g.Player.Health = 100; Close(); Fade("Good morning."); g.SaveNow(true); })); break;
                case LotKind.School: case LotKind.Library: { int n = 0; foreach (var c in g.Society.People) if (!c.Travelling && c.At == l) n++; text += $" {n} people are studying or working here right now."; break; }
                case LotKind.Restaurant: case LotKind.Cafe: case LotKind.Market: case LotKind.Gas: case LotKind.Shop: case LotKind.Mall: it.Add(($"Eat something  ${Catalog.MealPrice}", () => Buy(() => { if (!e.Spend(Catalog.MealPrice, "Meal")) return false; g.Player.Health = Mathf.Min(100, g.Player.Health + 40); g.Save.Food = Mathf.Min(100, g.Save.Food + 35); return true; }, "You feel better"))); break;
                case LotKind.Nightclub: it.Add(("Dance for a while  $30", () => Buy(() => { if (!e.Spend(30, "Cover charge")) return false; g.Clock.Advance(1); foreach (var c in g.Society.People) if (!c.Travelling && c.At == l) c.Remember(MemoryKind.Greeted, Citizen.PlayerId, g.Clock.Total); return true; }, "You met a few regulars"))); break;
                case LotKind.Hospital: it.Add(("Treatment  $100", () => Buy(() => { if (!e.Spend(100, "Treatment")) return false; g.Player.Health = 100; return true; }, "Patched up"))); break;
                case LotKind.Police: text = g.Law.CrimesOnRecord == 0 ? "Your record is clean." : $"Incidents on file today: {g.Law.CrimesOnRecord}."; break;
            }
            if (g.Society.Venues.TryGetValue(l.Id, out var ven) && ven.Sells) text += $"  {ven.Served} customers today, shelves {(ven.Stock < 1 ? "empty" : ven.Stock < 14 ? "nearly empty" : "stocked")}.";
            foreach (var p in Catalog.Properties)
            {
                if (g.Home(p.Id) != l) continue; var x = p; if (!g.Save.Properties.Contains(x.Id)) it.Add(($"Buy {x.Name}  ${x.Price:N0}" + (x.DailyIncome > 0 ? $" (+${x.DailyIncome:N0}/day)" : ""), () => Buy(() => e.BuyProperty(x.Id), "You own " + x.Name)));
                else if (x.Kind == LotKind.House || x.Kind == LotKind.Villa) it.Add(("Sleep until morning", () => { Close(); Sleep(); }));
            }
            it.Add(("Leave", Close)); badge = "cart"; Open(l.Name, text, it.ToArray());
        }
    }
}
