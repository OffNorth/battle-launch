using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Une pièce : murs, meubles, lumières, places assises, postes de travail et points d'action.
    /// Repère : x vers la droite en regardant la porte depuis le fond, z vers la rue (la porte est en +z), y = 0 au sol.
    /// </summary>
    public sealed partial class Room : Node3D
    {
        public sealed class Spot { public Vector3 At; public float R = 1.3f; public string Label; public Action Go; public Func<bool> If; }
        public sealed class Chair { public Vector3 At, Face; public Vector3? Table; public object Taken; public bool Served; public float Side; }
        /// <summary>Poste d'un employé, qui va et vient de A à B. `Meets` : il se tourne vers le client ; `Waits` : il attend qu'on l'appelle.</summary>
        public sealed class Post { public Vector3 A, B, Face; public string Act; public Job Job; public bool Meets, Waits; }
        public Lot Lot; public int Floor; public LotKind Kind; public Vector3 Gate; public readonly List<Spot> Spots = new(); public readonly List<Chair> Chairs = new(); public readonly List<Patron> People = new(); public Patron Waiter; public bool Waits; public Color Fill3 = new(.86f, .82f, .76f); public float Bright = .62f, Dim = .45f;
        Game g; Interior inn; MeshKit k; StaticBody3D walls; readonly List<Post> posts = new(); readonly List<(Vector3 at, Vector3 dir, string act)> stands = new(); readonly List<OmniLight3D> lamps = new(); StandardMaterial3D day; float W, D, H, sync = 2, clock; AudioStreamPlayer tune; float aisle; Vector3 kitchen; bool club; int seed; MeshInstance3D floorLit; readonly StandardMaterial3D[] disco = new StandardMaterial3D[4];
        static readonly Vector3 N = Vector3.Forward, S = Vector3.Back, E = Vector3.Right, O = Vector3.Left;

        public static Room Create(Game g, Interior inn, Lot l, int floor)
        {
            var r = new Room { g = g, inn = inn, Lot = l, Floor = floor, Kind = l.Kind, seed = l.Style + floor * 31, Name = "Room" }; g.AddChild(r); r.GlobalTransform = new Transform3D(l.Kind == LotKind.Metro ? Basis.Identity : Basis.LookingAt(-U.V(l.Front), Vector3.Up), U.V(l.Center, l.Y + Interior.Up + floor * 12)); r.Raise(); return r;
        }
        void Raise()
        {
            k = new MeshKit { Inner = true }; walls = new StaticBody3D { CollisionLayer = U.World, CollisionMask = 0 }; AddChild(walls); props = new StaticBody3D { CollisionLayer = U.Props, CollisionMask = 0 }; AddChild(props); Plan(); Gate = Start ?? new Vector3(gateX, .05f, D * .5f - 1.3f); if (!Spots.Exists(s => s.Label == "LEAVE")) Do(new Vector3(gateX, 0, D * .5f - .3f), "LEAVE", inn.Leave, 1.25f); if (!metroOn) k.Spawn("Furniture", this, false); k = null;
        }
        StaticBody3D props; float gateX;
        // ---- Outils de plan ------------------------------------------------------------------------------
        static Vector3 V(float x, float z, float y = 0) => new(x, y, z);
        void Solid(Vector3 c, Vector3 s, bool wall = false) => (wall ? walls : props).AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = s }, Position = c });
        /// <summary>Pose un meuble tourné vers `dir` ; `size` (large, haut, profond) le rend solide.</summary>
        void Put(float x, float z, Vector3 dir, Action draw, float w = 0, float h = 1, float d = 0) { k.In(V(x, z), dir, draw); if (w > 0) Solid(V(x, z, h * .5f), Mathf.Abs(dir.X) > .5f ? new Vector3(d, h, w) : new Vector3(w, h, d)); }
        void Do(Vector3 at, string label, Action go, float r = 1.3f, Func<bool> when = null) => Spots.Add(new Spot { At = at, Label = label, Go = go, R = r, If = when });
        void Seat(float x, float z, Vector3 dir, int style, int cloth, Vector3? table = null, float side = 0) { k.In(V(x, z), dir, () => { if (style == 9) k.Stool(cloth); else if (style >= 0) k.Seat(cloth, style); }); Chairs.Add(new Chair { At = V(x, z) + (style == 9 ? Vector3.Up * .3f : Vector3.Zero), Face = dir, Table = table, Side = side }); }
        void Work(float x, float z, Vector3 dir, Job job, string act = "use", float x2 = float.NaN, float z2 = float.NaN, bool meets = true, bool waits = false) => posts.Add(new Post { A = V(x, z), B = float.IsNaN(x2) ? V(x, z) : V(x2, z2), Face = dir, Job = job, Act = act, Meets = meets, Waits = waits });
        void Idle(float x, float z, Vector3 dir, string act = "look") => stands.Add((V(x, z), dir, act));
        void Lamp(float x, float y, float z, float range, float energy, int rgb = 0xFFE8CC) { if (g.Quality.Level == 0 && lamps.Count >= 2) return; var l = new OmniLight3D { Position = new Vector3(x, y, z), OmniRange = range, LightEnergy = energy * (g.Quality.Level == 0 ? .8f : 1), LightColor = Art.Rgb(rgb), OmniAttenuation = .8f, LightSpecular = .4f }; AddChild(l); lamps.Add(l); }
        /// <summary>Sol, plafond, quatre murs, plinthes, porte vitrée et vitrines éclairées par le jour.</summary>
        void Shell(float w, float d, float h, Ink floor, Ink wall, int trim, int ceiling = 0xF0EDE6, bool glass = true, int door = 0x2A2D33)
        {
            W = w; D = d; H = h; float x = w * .5f, z = d * .5f; k.Flat(-x, -z, x, z, 0, floor.S == Surf.Slabs ? new Ink(floor.Rgb, Surf.Plain, .55f) : floor); if (floor.S == Surf.Slabs) { var joint = new Ink(Art.Mix(floor.Rgb, 0x5A5650, .45f), Surf.Plain, 1); float step = w > 15 ? 1.2f : .8f; for (float a = -x + step; a < x - .1f; a += step) k.Flat(a - .006f, -z, a + .006f, z, .003f, joint); for (float a = -z + step; a < z - .1f; a += step) k.Flat(-x, a - .006f, x, a + .006f, .003f, joint); } var up = new Ink(ceiling, Surf.Plaster, 1.3f); k.Quad(new Vector3(-x, h, -z), new Vector3(x, h, -z), new Vector3(x, h, z), new Vector3(-x, h, z), up);
            void Wall(Vector3 a, Vector3 b) { int n = 4; for (int i = 0; i < n; i++) { var p = a.Lerp(b, i / (float)n); var q = a.Lerp(b, (i + 1f) / n); k.Quad(p, p + Vector3.Up * h, q + Vector3.Up * h, q, wall); } } Wall(V(x, -z), V(-x, -z)); Wall(V(-x, -z), V(-x, z)); Wall(V(x, z), V(x, -z)); Wall(V(-x, z), V(x, z));
            Solid(new Vector3(0, -.25f, 0), new Vector3(w + 2, .5f, d + 2), true); Solid(new Vector3(0, h + .25f, 0), new Vector3(w + 2, .5f, d + 2), true); foreach (int a in new[] { -1, 1 }) { Solid(new Vector3(a * (x + .25f), h * .5f, 0), new Vector3(.5f, h, d + 1), true); Solid(new Vector3(0, h * .5f, a * (z + .25f)), new Vector3(w + 1, h, .5f), true); }
            var t = new Ink(trim, Surf.WoodPainted, .9f); foreach (int a in new[] { -1, 1 }) { k.Box(new Vector3(a * (x - .015f), .07f, 0), new Vector3(.03f, .14f, d), t); k.Box(new Vector3(0, .07f, a * (z - .015f)), new Vector3(w, .14f, .03f), t); k.Box(new Vector3(a * (x - .03f), h - .06f, 0), new Vector3(.06f, .12f, d), t); k.Box(new Vector3(0, h - .06f, a * (z - .03f)), new Vector3(w, .12f, .06f), t); }
            // Ombre douce au pied des murs et sous le plafond.
            foreach (int a in new[] { -1, 1 }) { k.Contact(a * x, -z, a * x + .01f, z, .008f, .55f, .4f, true); k.Contact(-x, a * z, x, a * z + .01f, .008f, .55f, .4f, true); }
            var iron = MeshKit.Metal(door); day = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Colors.White, VertexColorUseAsAlbedo = false, CullMode = BaseMaterial3D.CullModeEnum.Disabled }; void Pane(float px, float py, float pw, float ph) { AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(pw, ph), Material = day }, Position = new Vector3(px, py, z - .05f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); k.Box(new Vector3(px, py + ph * .5f, z - .06f), new Vector3(pw + .12f, .08f, .1f), iron); k.Box(new Vector3(px, py - ph * .5f, z - .06f), new Vector3(pw + .12f, .08f, .1f), iron); foreach (int a in new[] { -1, 1 }) k.Box(new Vector3(px + a * pw * .5f, py, z - .06f), new Vector3(.08f, ph, .1f), iron); }
            Pane(gateX - .5f, 1.1f, .92f, 2.2f); Pane(gateX + .5f, 1.1f, .92f, 2.2f); foreach (int a in new[] { -1, 1 }) k.Box(new Vector3(gateX + a * .1f, 1.1f, z - .13f), new Vector3(.03f, .5f, .03f), new Ink(0xC9CED1, Surf.Steel, 1, .9f)); k.Box(new Vector3(gateX, .012f, z - 1), new Vector3(1.8f, .02f, 1.1f), new Ink(0x3A3634, Surf.Cotton, 1.3f));
            if (!glass) return; float g0 = 1.35f, room = x - g0 - .5f; if (room > 1.2f) foreach (int a in new[] { -1, 1 }) { int n = Mathf.Max(1, Mathf.RoundToInt(room / 2.4f)); for (int i = 0; i < n; i++) Pane(a * (g0 + (i + .5f) * room / n), 1.65f, room / n - .16f, 1.9f); }
        }
        void Panels(int nx, int nz) { for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) k.In(V(-W * .5f + (i + .5f) * W / nx, -D * .5f + (j + .5f) * D / nz), S, () => k.Panel(1.2f, .35f, H)); }
        /// <summary>Un point libre à côté d'un siège.</summary>
        public static Vector3 Free(Chair c) { var right = c.Face.Cross(Vector3.Up); float s = c.Side != 0 ? c.Side : 1; var p = c.Side == 0 && c.Table != null ? c.At - c.Face * .75f : c.At + (c.Table == null ? c.Face * .75f : right * s * .7f); p.Y = .05f; return p; }
        public Vector3[] Path(Vector3 from, Chair c) => new[] { V(aisle, from.Z), V(aisle, c.At.Z + .1f), V(c.At.X + (aisle > c.At.X ? .75f : -.75f), c.At.Z + .1f) };
        public Vector3[] Home(Patron p) => new[] { V(aisle, p.Position.Z), V(aisle, kitchen.Z), kitchen };

        // ---- Vie de la pièce ------------------------------------------------------------------------------
        bool Inside(Citizen c) => c.At == Lot && !c.Travelling && !c.Outside && c.Now != Activity.Jailed && c.JailUntil <= g.Clock.Total && c.Hold == 0;
        int Room4 => new[] { 7, 11, 16, 22 }[Mathf.Clamp(g.Quality.Level, 0, 3)] * (club ? 3 : 2) / 2; public bool Party => club;
        /// <summary>Le personnel à son poste, puis les habitants présents ; quelques inconnus pour qu'une salle ouverte ne soit jamais vide.</summary>
        public void Fill()
        {
            var r = new Rng(seed + (int)(g.Clock.Total * .5f)); var staff = new List<Citizen>(); var guests = new List<Citizen>(); foreach (var c in g.Society.People) if (Floor == 0 && Inside(c)) (c.Work == Lot && c.WorksAt(g.Clock.Hour) ? staff : guests).Add(c); int s = 0; foreach (var p in posts) { var who = s < staff.Count ? staff[s++] : null; var a = Patron.Create(this, who, who?.Look ?? r.Range(1, 9000), p.Job); a.Job = p; a.Position = p.A; a.Basis = Basis.LookingAt(p.Face, Vector3.Up); a.ResetPhysicsInterpolation(); People.Add(a); if (p.Waits) Waiter = a; }
            foreach (var c in guests) if (!Welcome(c, r)) break; int want = Mathf.Min(Room4, (Chairs.Count + stands.Count * (club ? 2 : 1)) / (Kind is LotKind.House or LotKind.Villa || Floor >= 3 ? 99 : 2)); for (int i = 0; People.Count < posts.Count + want && i < 40; i++) Welcome(null, r); foreach (var p in People) p.Look.Settle(.5f + r.Value() * 2);
        }
        bool Welcome(Citizen c, Rng r)
        {
            if (People.Count >= Room4 + posts.Count) return false; var free = Chairs.FindAll(x => x.Taken == null && x.Side != 9); bool sit = free.Count > 2 && (stands.Count == 0 || r.Chance(club ? .22f : .6f)); if (!sit && stands.Count == 0) return false; var a = Patron.Create(this, c, c?.Look ?? r.Range(1, 9000), null);
            if (sit) { var s = r.Pick(free); a.Sit(s); if (s.Table is { } t && Menus.For(Kind, Lot.Style) is { Length: > 0 } menu && !s.Served) { s.Served = true; var d = r.Pick(menu); var m = new MeshKit { Bevel = 0 }; m.Meal(d, r.Range(.4f, 1f)); m.Spawn("Plate", this, false).Position = t; } } else { int i = r.Range(0, stands.Count); var p = stands[i]; stands.RemoveAt(i); a.Stand(p.at, p.dir, p.act); } People.Add(a); return true;
        }
        /// <summary>Ceux qui s'en vont se lèvent et sortent ; ceux qui arrivent entrent par la porte.</summary>
        void Sync()
        {
            foreach (var p in People) if (p.Who != null && p.Job == null && !p.Leaving && !Inside(p.Who)) { p.Leaving = true; p.Go(V(aisle, p.Position.Z), V(gateX, D * .5f - .6f)); }
            if (Floor != 0) return; int n = 0; foreach (var c in g.Society.People) { if (!Inside(c) || c.Work == Lot && c.WorksAt(g.Clock.Hour) || People.Exists(p => p.Who == c)) continue; if (n++ > 0) break; var r = new Rng(c.Id + seed); if (!Welcome(c, r)) break; var a = People[^1]; var chair = a.Chair; var at = a.Position; if (chair != null) a.Go(); a.Position = V(gateX, D * .5f - .7f); a.ResetPhysicsInterpolation(); a.Go(V(aisle, D * .5f - 1.5f), V(aisle, at.Z), chair != null ? Free(chair) : at); if (chair != null) { a.Chair = chair; chair.Taken = Patron.Me; } }
        }
        public void Scare(float t) { foreach (var p in People) p.Fear = Mathf.Max(p.Fear, t); }
        public void Tick(float dt)
        {
            clock += dt; var me = ToLocal(g.Player.GlobalPosition); if ((sync -= dt) <= 0) { sync = 2.5f; Sync(); } for (int i = People.Count - 1; i >= 0; i--) { var p = People[i]; p.Tick(dt, me); if (p.Dead) { People.RemoveAt(i); p.QueueFree(); } } if (g.Guns.Ready) Scare(4);
            float hour = g.Clock.Hour, sun = Mathf.Clamp(Mathf.Sin((hour - 6) / 24 * Mathf.Tau) * 4 + .25f, 0, 1); var glass = new Color(.05f, .07f, .12f).Lerp(new Color(.86f, .93f, 1), sun); if (day != null && day.AlbedoColor != glass) day.AlbedoColor = glass; if (views.Count > 0) Dusk(sun);
            if (club) for (int i = 0; i < lamps.Count; i++) { float b = Mathf.PosMod(clock * 2.07f + i * .5f, 1); lamps[i].LightColor = Color.FromHsv(Mathf.PosMod(clock * .06f + i * .23f, 1), .75f, 1); lamps[i].LightEnergy = 1.1f + 2.2f * Mathf.Exp(-b * 4); } if (disco[0] != null) for (int i = 0; i < 4; i++) disco[i].AlbedoColor = Color.FromHsv(Mathf.PosMod(clock * .1f + i * .25f, 1), .8f, .25f + .75f * Mathf.Exp(-Mathf.PosMod(clock * 2.07f + i * .25f, 1) * 3));
            Extra(dt);
        }
        void Music(string id, float v) { tune = Sfx.Loop(this, Sfx.Tune(id), Sfx.Music); Sfx.Volume(tune, v); }
        Lot Shop => Lot; void Menu() => g.Hud.Shop(Lot); Patron Clerk => People.Find(p => p.Job is { Meets: true });
    }
}
