using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Station de métro : on descend l'escalier, on passe les portillons, la rame arrive, on monte et elle emmène vraiment ailleurs.
    /// Modèle préparé par tools/assets/metro.py (auteur et licence : README). Quai à y = 0, hall à 4,19, rue à 9,9 ; la voie est du côté des x négatifs.
    /// Quand le joueur est à bord, c'est la station qui recule : il peut marcher dans la voiture sans secousse.
    /// </summary>
    public sealed partial class Room
    {
        public enum Run { Away, Coming, Open, Shut, Going, Tunnel }
        const float Hall1 = 4.19f, Street1 = 9.91f, Far1 = 72, Dock = -17.5f; public const int Fare = 3;
        static Dictionary<string, ArrayMesh> metro; static readonly float[] DoorsZ = { 3.6f, 10.6f, 17.6f };
        public Run Line { get; private set; } public float Phase { get; private set; } public Lot Goal; public bool Paid, Riding;
        /// <summary>Glissement de la rame, ou de la station si le joueur est à bord.</summary>
        public float Slip { get; private set; }
        Node3D hall, train, night; readonly Node3D[] leaves = new Node3D[2]; readonly List<Node3D> bars = new(); StaticBody3D edge, cabin; CollisionShape3D gate; readonly List<CollisionShape3D> panels = new(); readonly List<Chair> seats = new(); readonly List<Patron> riders = new(); readonly List<Node3D> lamps2 = new(); AudioStreamPlayer rumble; float ajar, near, cruise; bool called, metroOn;
        public IReadOnlyList<Patron> Riders => riders; public IReadOnlyList<Chair> TrainSeats => seats; public float Ajar => ajar;
        static bool Cabin(Vector3 p) => p.X < -5.3f && p.X > -9.4f && p.Z > Dock - 1.2f && p.Z < Dock + 22.4f;

        static void Station1()
        {
            if (metro != null) return; var all = new Dictionary<string, ArrayMesh>(); var b = FileAccess.GetFileAsBytes("res://assets/metro.bin"); int o = 4; int I() { int v = BitConverter.ToInt32(b, o); o += 4; return v; } string T() { int c = b[o++]; string s = System.Text.Encoding.ASCII.GetString(b, o, c); o += c; return s; }
            var mats = new StandardMaterial3D[I()]; var names = new string[mats.Length]; for (int i = 0; i < mats.Length; i++)
            {
                string n = names[i] = T(); int len = I(); var m = new StandardMaterial3D { Roughness = n is "tile_tile" ? .35f : n.StartsWith("metal") ? .5f : .8f, Metallic = n.StartsWith("metal") ? .35f : 0, CullMode = BaseMaterial3D.CullModeEnum.Disabled, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };
                if (len > 0) { var im = new Image(); im.LoadJpgFromBuffer(b.AsSpan(o, len).ToArray()); o += len; im.GenerateMipmaps(); m.AlbedoTexture = ImageTexture.CreateFromImage(im); }
                if (n == "Glass") { m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha; m.AlbedoColor = new Color(.55f, .66f, .7f, .22f); m.Roughness = .1f; } if (n == "dark") { m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded; m.AlbedoColor = new Color(.012f, .013f, .016f); } if (n is "light" or "Posters" or "metro_map") { m.EmissionEnabled = true; m.EmissionTexture = m.AlbedoTexture; m.EmissionEnergyMultiplier = n == "light" ? 1.1f : .22f; } mats[i] = m;
            }
            for (int n = I(); n > 0; n--)
            {
                string name = T(); var m = new ArrayMesh(); for (int s = I(); s > 0; s--)
                {
                    int mt = I(), v = I(), t = I(); var q = MemoryMarshal.Cast<byte, float>(b.AsSpan(o, v * 32)); o += v * 32; var ix = MemoryMarshal.Cast<byte, ushort>(b.AsSpan(o, t * 2)); o += t * 2; var p = new Vector3[v]; var nr = new Vector3[v]; var uv = new Vector2[v]; for (int i = 0; i < v; i++) { p[i] = new(q[i * 8], q[i * 8 + 1], q[i * 8 + 2]); nr[i] = new(q[i * 8 + 3], q[i * 8 + 4], q[i * 8 + 5]); uv[i] = new(q[i * 8 + 6], q[i * 8 + 7]); }
                    var tri = new int[t]; for (int i = 0; i < t; i += 3) { tri[i] = ix[i]; tri[i + 1] = ix[i + 2]; tri[i + 2] = ix[i + 1]; } var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = p; a[(int)Mesh.ArrayType.Normal] = nr; a[(int)Mesh.ArrayType.TexUV] = uv; a[(int)Mesh.ArrayType.Index] = tri; m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); int k = m.GetSurfaceCount() - 1; m.SurfaceSetMaterial(k, mats[mt]); m.SurfaceSetName(k, names[mt]);
                }
                all[name] = m;
            }
            metro = all;
        }
        static MeshInstance3D Piece(Node p, string name) { var m = new MeshInstance3D { Name = name, Mesh = metro[name], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; p.AddChild(m); return m; }
        static void Block1(StaticBody3D b, float x0, float x1, float y0, float y1, float z0, float z1) => b.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(x1 - x0, y1 - y0, z1 - z0) }, Position = new Vector3(x0 + x1, y0 + y1, z0 + z1) * .5f });
        /// <summary>Rampe invisible posée sur les marches.</summary>
        static void Ramp(StaticBody3D b, Vector3 a, Vector3 c, float wide) { var d = c - a; float l = d.Length(); var up = d.Cross(d.Cross(Vector3.Up)).Normalized() * -1; if (up.Y < 0) up = -up; b.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(wide, .4f, l) }, Transform = new Transform3D(Basis.LookingAt(d.Normalized(), up), (a + c) * .5f - up * .2f) }); }

        void Metro()
        {
            Station1(); metroOn = true; W = 23; D = 68; H = 14; aisle = 0; Fill3 = new(.84f, .9f, .94f); Bright = .74f; Dim = .5f; hall = new Node3D { Name = "Hall" }; AddChild(hall); Piece(hall, "station"); train = new Node3D { Name = "Train" }; AddChild(train); Piece(train, "train"); for (int i = 0; i < 2; i++) leaves[i] = Piece(train, "door" + i); for (int i = 0; i < 4; i++) { var n = Piece(hall, "bar" + i); bars.Add(n); }
            Start = new Vector3(11.7f, Street1 + .05f, 31.1f); Ahead = O; day = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled }; foreach (float z in new[] { 29.95f, 31.1f, 32.25f }) hall.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.05f, 2.15f), Material = day }, Position = new Vector3(12.55f, Street1 + 1.12f, z), Rotation = new Vector3(0, -Mathf.Pi / 2, 0) });
            foreach (var (x, y, z) in new[] { (-1.2f, 4.1f, -20f), (-1.2f, 4.1f, -9), (-1.2f, 4.1f, 3), (-.4f, 7.6f, 21), (-.6f, 7.6f, 30), (8, 11.6f, 31.1f) }) Lamp(x, y, z, 12, 1.35f, 0xF2F6FF); foreach (var l in lamps) l.Reparent(hall); if (g.Quality.Level > 0) foreach (float z in new[] { 5f, 16 }) train.AddChild(new OmniLight3D { Position = new Vector3(-8, 1.9f, z), OmniRange = 7, LightEnergy = .8f, LightColor = Art.Rgb(0xFFF6E4), LightSpecular = .2f });
            // Murs et plafonds : la vraie forme du modèle ; sols et escaliers : des plans lisses.
            var mesh = metro["station"]; var faces = new List<Vector3>(); for (int s = 0; s < mesh.GetSurfaceCount(); s++) { if (mesh.SurfaceGetName(s) is not ("tile_tile" or "ConcreteBare")) continue; var a = mesh.SurfaceGetArrays(s); var p = (Vector3[])a[(int)Mesh.ArrayType.Vertex]; foreach (int i in (int[])a[(int)Mesh.ArrayType.Index]) faces.Add(p[i]); }
            walls.AddChild(new CollisionShape3D { Shape = new ConcavePolygonShape3D { Data = faces.ToArray(), BackfaceCollision = true } }); Block1(walls, -5.2f, 3.4f, -.5f, 0, -33.4f, 11); Block1(walls, -6.4f, 2.3f, Hall1 - .5f, Hall1, 16.85f, 33.8f); Block1(walls, 11.75f, 13, Street1 - .5f, Street1, 28.6f, 33.7f); Ramp(walls, V(-.3f, 9.7f), V(-.3f, 16.9f, Hall1), 5); Ramp(walls, V(1.95f, 31.1f, Hall1), V(11.85f, 31.1f, Street1), 5);
            Block1(walls, 12.55f, 13, Street1, 12.4f, 28.6f, 33.7f); Block1(walls, -6.3f, -2.7f, Hall1, 8.7f, 21.1f, 28); Block1(walls, -3.7f, 3.3f, 0, 4.7f, -33.3f, -29);
            foreach (float x in new[] { -2.4f, -1.3f, -.05f, 1.1f }) Block1(props, x - .2f, x + .2f, Hall1, Hall1 + 1.1f, 18, 19.4f); gate = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(5, 1.6f, .3f) }, Position = V(-.35f, 18.7f, Hall1 + .8f) }; props.AddChild(gate);
            Block1(props, 2.3f, 3.2f, 0, 2.4f, -13.2f, -11.7f); Block1(props, -6.2f, -5.7f, Hall1, Hall1 + 2.4f, 28, 31.6f); foreach (float z in new[] { -22.7f, -10.5f, 2 }) Block1(props, -3, -2, 0, 1.3f, z - .5f, z + .5f);
            foreach (var (a, b) in new[] { (-18.9f, -16.3f), (-7.8f, -5.2f), (3.8f, 7) }) for (int i = 0; i < 4; i++) Chairs.Add(new Chair { At = V(2.72f, Mathf.Lerp(a + .3f, b - .3f, i / 3f)), Face = O });
            // Bord du quai, fermé hors arrêt ; voiture, avec ses places.
            edge = new StaticBody3D { CollisionLayer = U.Props, CollisionMask = 0 }; AddChild(edge); cabin = new StaticBody3D { CollisionLayer = U.World, CollisionMask = 0 }; AddChild(cabin); void Side(float z0, float z1) => Block1(edge, -5.6f, -5.35f, 0, 3, z0, z1); float at = -33.4f; foreach (float q in DoorsZ) { float c = Dock + q; Side(at, c - .82f); at = c + .82f; var s = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(.25f, 3, 1.7f) }, Position = V(-5.47f, c, 1.5f) }; edge.AddChild(s); panels.Add(s); } Side(at, 11);
            Block1(cabin, -9.6f, -5.1f, -.5f, 0, Dock - 1.2f, Dock + 22.4f); Block1(cabin, -9.6f, -9.15f, 0, 3, Dock - 1.2f, Dock + 22.4f); Block1(cabin, -9.6f, -5.1f, 2.75f, 3.2f, Dock - 1.2f, Dock + 22.4f); foreach (float z in new[] { Dock - 1, Dock + 22.2f }) Block1(cabin, -9.6f, -5.1f, 0, 3, z - .15f, z + .15f);
            foreach (var (a, b, n) in new[] { (4.8f, 9.3f, 3), (11.8f, 16.3f, 3), (1.1f, 2.4f, 1), (18.8f, 20.1f, 1) }) for (int e = 0; e < 2; e++) for (int i = 0; i < n; i++) seats.Add(new Chair { At = V(e == 0 ? -8.68f : -6.0f, Dock + Mathf.Lerp(a, b, (i + .5f) / n)), Face = e == 0 ? E : O });
            // Tunnel : lueurs qui défilent derrière les vitres.
            night = new Node3D { Name = "Tunnel", Visible = false }; AddChild(night); var glow = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Art.Rgb(0xFFE2B0) }; for (int i = 0; i < 6; i++) foreach (float x in new[] { -10.4f, -4.6f }) { var m = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(.08f, .14f, .9f), Material = glow }, Position = V(x, i * 14 - 42, 2.1f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; night.AddChild(m); lamps2.Add(m); }
            void Tell(string s, Vector3 p, float turn, int size, Color c) => hall.AddChild(new Label3D { Text = s, Font = Ui.Bold, FontSize = size, PixelSize = .005f, OutlineSize = 0, Modulate = c, Position = p, Rotation = new Vector3(0, turn, 0) }); var ink = Art.Rgb(0x16404A); string here = Lot.Name.Replace(" Metro", "").ToUpperInvariant(); foreach (float z in new[] { -20f, -8, 4 }) Tell(here, V(-10.04f, z, 2.2f), Mathf.Pi / 2, 120, ink); foreach (float z in new[] { -2f, -14.6f }) Tell(here, V(3.12f, z, 2.7f), -Mathf.Pi / 2, 72, ink); Tell("LOOP LINE  -  TRAINS", V(-.35f, 17.5f, 7.35f), 0, 72, Art.Rgb(0xE85C3C)); Tell("STREET", V(1.93f, 27.6f, 7.2f), -Mathf.Pi / 2, 72, Art.Rgb(0xE85C3C));
            foreach (var (x, z, act) in new[] { (-1.6f, -16f, "phone"), (.8f, -10.4f, "look"), (-2.2f, -5.4f, "arms"), (.4f, 1.6f, "phone"), (-1.8f, -24f, "idle5"), (1.4f, -25.6f, "look"), (-.6f, 6.4f, "arms"), (-3.4f, -13.4f, "phone") }) Idle(x, z, O, act); posts.Add(new Post { A = V(-1.6f, 25.4f, Hall1), B = V(-1.6f, 29, Hall1), Face = E, Job = Job.Officer, Act = "arms" });
            Do(V(12, 31.1f, Street1), "LEAVE", inn.Leave, 1.3f); foreach (float z in new[] { 28.6f, 29.8f, 31 }) Do(V(-5.2f, z, Hall1), "TICKET $3", Ticket, 1.2f, () => !Paid); Do(V(-.35f, 19.7f, Hall1), "TICKET $3", Ticket, 2.4f, () => !Paid); Do(V(-5.4f, 32.6f, Hall1), "MAP", () => g.Hud.LineMap(null), 1.2f); Do(V(2, -12.4f), "SNACK $2", Snack, 1.3f, () => inn.Held == null); foreach (float q in DoorsZ) Do(V(-7.3f, Dock + q), "CHOOSE STOP", () => g.Hud.LineMap(this), 1.7f, () => Riding || Line == Run.Open);
            rumble = Sfx.Loop(this, Sfx.Noise(.035f), Sfx.Ambience); Sfx.Volume(rumble, 0); Set(Run.Away); Phase = 5; Place1();
        }
        public Vector3? Start; public Vector3 Ahead = Vector3.Forward;
        void Ticket() { if (!g.Economy.Spend(Fare, "Metro ticket")) { g.Hud.Toast("You can't afford that."); return; } Paid = true; Sfx.Chime(); g.Hud.Toast("Ticket bought. The gates are open."); }
        void Snack() { if (!g.Economy.Spend(2, "Snack")) { g.Hud.Toast("You can't afford that."); return; } Sfx.Chime(); inn.Give(new Dish("crisps", "Bag of crisps", 2, 14, 0, 2, Plate.Sandwich, 0xE0A030)); }
        void Empty1() { foreach (var p in riders) { if (p.Chair != null) p.Chair.Taken = null; People.Remove(p); p.QueueFree(); } riders.Clear(); }
        void Set(Run r)
        {
            Line = r; Phase = 0; if (r == Run.Coming) Board(); if (r == Run.Open) { Sfx.Chime(); Swap(); } if (r == Run.Shut) { Sfx.Chime(); called = false; } if (r == Run.Away) { Empty1(); Newcomers(); }
            bool docked = r is Run.Open or Run.Shut || Riding; foreach (var s in cabin.GetChildren()) ((CollisionShape3D)s).SetDeferred("disabled", !docked); foreach (var s in panels) s.SetDeferred("disabled", r == Run.Open); foreach (var c in seats) if (docked && !Chairs.Contains(c)) Chairs.Add(c); else if (!docked) Chairs.Remove(c);
        }
        /// <summary>Entrée en gare avec le joueur à bord : il garde sa place, les voyageurs aussi.</summary>
        public void Aboard(List<(int look, int seat)> with) { Riding = Paid = true; Set(Run.Coming); Empty1(); foreach (var (look, seat) in with) Rider(look, seat); Slip = Far1; foreach (var p in People) if (!riders.Contains(p)) p.Position += Vector3.Forward * Slip; Place1(); }
        public List<(int, int)> Company() { var l = new List<(int, int)>(); foreach (var p in riders) if (p.Chair != null) l.Add((p.Seed, seats.IndexOf(p.Chair))); return l; }
        Patron Rider(int look, int seat) { var p = Patron.Create(this, null, look, null); p.Sit(seats[seat]); p.Position += Vector3.Back * (Riding ? 0 : Slip); p.ResetPhysicsInterpolation(); People.Add(p); riders.Add(p); return p; }
        void Board() { if (Riding) return; Slip = Far1; var r = new Rng((int)(g.Clock.Total * 7) + seed); int n = g.Quality.Level == 0 ? 2 : 5; for (int i = 0; i < n; i++) { int s = (i * 5 + r.Range(0, 3)) % seats.Count; if (seats[s].Taken == null) Rider(r.Range(1, 9000), s); } }
        /// <summary>Portes ouvertes : deux voyageurs descendent et remontent vers la rue, deux personnes du quai montent.</summary>
        void Swap()
        {
            int n = 0; for (int i = riders.Count - 1; i >= 0 && n < 2; i--) { var p = riders[i]; riders.RemoveAt(i); float d = Door1(p.Position.Z); p.Leaving = true; p.Go(V(-7.3f, d), V(-4.6f, d), V(-.4f, 8.6f)); n++; }
            n = 0; foreach (var p in People) { if (n >= 2) break; if (p.Job != null || p.Leaving || p.Chair != null || p.Who != null || riders.Contains(p) || !p.Idle || p.Position.X < -5) continue; float d = Door1(p.Position.Z); var c = seats.Find(x => x.Taken == null); if (c == null) break; c.Taken = Patron.Me; p.Go(V(-4.6f, d + .4f), V(-7.3f, d + .4f), V(-7.3f, c.At.Z)); p.Chair = c; riders.Add(p); n++; }
        }
        static float Door1(float z) { float b = 0, bd = 1e9f; foreach (float q in DoorsZ) { float d = Mathf.Abs(Dock + q - z); if (d < bd) { bd = d; b = Dock + q; } } return b; }
        void Newcomers() { int here = 0; foreach (var p in People) if (p.Job == null) here++; if (here >= Room4 || clock < 2) return; var r = new Rng((int)(g.Clock.Total * 3) + seed); for (int i = 0; i < 2; i++) { var p = Patron.Create(this, null, r.Range(1, 9000), null); p.Stand(V(-.4f + i * .7f, 9.2f), N, r.Chance(.5f) ? "phone" : "look"); p.Go(V(r.Range(-2.6f, 1.6f), r.Range(-22f, 5f))); People.Add(p); } }
        void Place1() { train.Position = new Vector3(.6f, .33f, Dock + (Riding ? 0 : Slip)); train.Visible = Riding || Line != Run.Away; hall.Position = new Vector3(0, 0, Riding ? -Slip : 0); hall.Visible = !Riding || Line != Run.Tunnel; night.Visible = Riding && (Line == Run.Tunnel || Mathf.Abs(Slip) > 30); }
        /// <summary>Déroulement d'un passage : attente, entrée en gare, portes ouvertes, départ ; à bord, le trajet jusqu'à l'arrêt choisi.</summary>
        void Rails(float dt)
        {
            if (!metroOn) return; Phase += dt; float was = Slip, speed = 0; var me = ToLocal(g.Player.GlobalPosition); bool inside = Cabin(me); uint solid = inside ? U.World : U.Props; if (edge.CollisionLayer != solid) edge.CollisionLayer = solid;
            switch (Line)
            {
                case Run.Away: if (Phase > 13) Set(Run.Coming); break;
                case Run.Coming: { float k = Mathf.Min(1, Phase / 7); Slip = Far1 * (1 - k) * (1 - k); speed = 1 - k; if (k >= 1) { Slip = 0; Riding = false; Set(Run.Open); if (inside) g.Hud.Banner(Lot.Name.Replace(" Metro", "")); } break; }
                case Run.Open: ajar = Mathf.MoveToward(ajar, 1, dt * 1.1f); if (inside && !called) { called = true; g.Hud.Toast("Next stop: " + Short(Goal ?? g.City.NextStop(Lot)) + ". Use the map to go further."); } if (Phase > (inside && inn.Lot == Lot ? 14 : 18)) Set(Run.Shut); break;
                case Run.Shut: ajar = Mathf.MoveToward(ajar, 0, dt * 1.1f); if (Phase > 1.4f) { ajar = 0; Riding = me.X < -5.25f; if (Riding && me.X > -5.95f) g.Player.Teleport(ToGlobal(new Vector3(-6.6f, .05f, me.Z))); foreach (var p in riders) if (p.Chair != null && !p.Idle) p.Sit(p.Chair); Set(Run.Going); } break;
                case Run.Going: { float k = Phase / 7; Slip = -Far1 * k * k; speed = k; if (k >= 1) { if (Riding) { Goal ??= g.City.NextStop(Lot); cruise = 6 + 2.5f * g.City.StopsTo(Lot, Goal); Set(Run.Tunnel); } else Set(Run.Away); } break; }
                case Run.Tunnel: speed = 1; if (Phase > cruise) { inn.Ride(Goal); return; } break;
            }
            if (Riding && !inside && Line is not (Run.Open or Run.Shut)) g.Player.Teleport(ToGlobal(new Vector3(-7.3f, .05f, Mathf.Clamp(me.Z, Dock, Dock + 21)))); float d = Slip - was; if (Line is Run.Coming or Run.Going || was != Slip) foreach (var p in People) { bool on = riders.Contains(p); if (Riding ? !on : on) p.Position += new Vector3(0, 0, Riding ? -d : d); }
            foreach (var p in People) p.Visible = !Riding || riders.Contains(p) || Line != Run.Tunnel && Mathf.Abs(Slip) < 40; for (int i = 0; i < lamps2.Count; i++) { var q = lamps2[i].Position; q.Z += dt * 26; if (q.Z > 42) q.Z -= 84; lamps2[i].Position = q; if (night.Visible) lamps2[i].ResetPhysicsInterpolation(); }
            leaves[0].Position = new Vector3(0, 0, -.8f * Mathf.SmoothStep(0, 1, ajar)); leaves[1].Position = new Vector3(0, 0, .8f * Mathf.SmoothStep(0, 1, ajar)); near = Mathf.MoveToward(near, Paid ? 1 : 0, dt * 2.5f); gate.Disabled = Paid; for (int i = 0; i < 4; i++) { float s = 1 - .92f * near, x = -2.37f + i * 1.145f; bars[i].Transform = new Transform3D(Basis.FromScale(new Vector3(s, 1, 1)), new Vector3(x * (1 - s), 0, 0)); }
            float loud = Riding ? .12f + .3f * speed : Line is Run.Coming or Run.Going ? .34f * Mathf.Clamp(1 - Mathf.Abs(Slip) / 90, 0, 1) * (.35f + speed) : 0; Sfx.Volume(rumble, loud); rumble.PitchScale = .6f + speed * .7f; Place1();
        }
        public static string Short(Lot l) => l.Name.Replace(" Metro", "");
    }
}
