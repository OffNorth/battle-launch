using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Monde continu, sans écran de chargement. Le monde est découpé en carreaux de 120 m : une version lointaine toujours prête (relief,
    /// rues et volumes simples), et une version détaillée avec collisions, dessinée en arrière-plan quand le joueur approche.
    /// </summary>
    public sealed partial class World3D : Node3D
    {
        /// <summary>Hauteur du trottoir au-dessus de la chaussée.</summary>
        public const float Plate = .12f; public City City; public float Radius = 260;
        sealed class Chunk { public Block B; public Area A; public MeshInstance3D Far; public Node3D Near; public Task<Draft> Job; }
        /// <summary>Neuf carreaux lointains réunis en un seul maillage tant qu'aucun n'est affiché en détail.</summary>
        sealed class Area { public readonly List<Chunk> Tiles = new(); public MeshInstance3D All; public int Near; public MeshKit Kit; }
        readonly List<Chunk> chunks = new(); readonly List<Area> areas = new(); MeshInstance3D sea; static Net fine, coarse; readonly List<(P2 at, P2 sea)> cranes = new();
        public event Action<Block> BlockLoaded, BlockUnloaded;

        public static World3D Create(City c)
        {
            U.City = c; return new World3D { City = c, Name = "World" };
        }
        /// <summary>Reste à construire, calculs d'abord (hors du fil principal), puis pose par petites étapes : l'écran de chargement reste vivant.</summary>
        public static int Steps => 14;
        /// <summary>Tous les calculs du décor. Peut tourner dans une tâche.</summary>
        public void Reckon()
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); long last = 0; void Lap(string n) { if (OS.HasEnvironment("STUDIO_TIME")) GD.Print($"  décor, {n} : {w.ElapsedMilliseconds - last} ms"); last = w.ElapsedMilliseconds; }
            Map.Ready(); if (fine == null) Parallel.Invoke(() => fine = new Net(true), () => coarse = new Net(false)); Lap("réseaux"); if (lamps.Count == 0) { PlaceLamps(); PlaceCranes(); } Lap("lampadaires"); Parallel.Invoke(() => { if (Art.Rich && glare == null) Lighting(); }, Survey, DraftSites); Lap("lumière et horizon");
        }
        /// <summary>Pose du décor calculé, étape par étape.</summary>
        public IEnumerable<int> Raise()
        {
            if (Art.Rich && glare != null && !lampsLit) { lampsLit = true; Art.Light(Map3(glare[0], 1050, 785, Image.Format.Rgba8), Map3(glare[1], 1050, 785, Image.Format.Rgh), Map3(glare[2], 525, 393, Image.Format.Rgh)); } yield return 0;
            Saplings(); yield return 1; Waters(); BuildDocks(); BuildSignals(); Mast(); BayBridge(); RaiseSites(); yield return 2; int n = 0, per = areas.Count / (Steps - 3) + 1; foreach (var a in areas) { Horizon(a); if (++n % per == 0) yield return 2 + n / per; } kits = null;
        }
        static ImageTexture Map3(byte[] d, int w, int h, Image.Format f) => ImageTexture.CreateFromImage(Image.CreateFromData(w, h, false, f, d));
        /// <summary>Calculs de carreaux encore en cours.</summary>
        public Task Settle() { var l = new List<Task>(); foreach (var c in chunks) if (c.Job != null) l.Add(c.Job); return Task.WhenAll(l); }
        /// <summary>Retire tout le décor, avant de le refaire avec l'autre jeu de matériaux. À appeler une fois les calculs finis.</summary>
        public void Clear() { foreach (var c in chunks) if (c.Near != null) BlockUnloaded?.Invoke(c.B); chunks.Clear(); areas.Clear(); foreach (var n in GetChildren()) { RemoveChild(n); n.QueueFree(); } }
        /// <summary>Assembleur pour le décor posé sur le sol.</summary>
        static MeshKit Kit() => new() { Skin = Art.City };

        // ---- Chargement -------------------------------------------------------------------
        /// <summary>Charge tout de suite ce qui entoure un point : départ, réapparition, taxi.</summary>
        public void LoadAround(P2 p, float r) { var l = chunks.FindAll(c => c.Near == null && Gap(c.B, p) < r - City.Size * .5f); foreach (var c in l) Begin(c); foreach (var c in l) Finish(c); }
        /// <summary>La même chose sans bloquer : lance les calculs, puis pose un carreau dès qu'il est prêt. Rend faux quand tout est posé.</summary>
        public bool Fill(P2 p, float r) { Chunk go = null; bool left = false; foreach (var c in chunks) { if (c.Near != null || Gap(c.B, p) >= r - City.Size * .5f) continue; left = true; Begin(c); if (c.Job.IsCompleted) go ??= c; } if (go != null) Finish(go); return left; }
        /// <summary>Distance d'un point au bord d'un carreau.</summary>
        static float Gap(Block b, P2 p) { float x = Mathf.Max(0, Mathf.Abs(p.X - b.Center.X) - City.Size * .5f), z = Mathf.Max(0, Mathf.Abs(p.Z - b.Center.Z) - City.Size * .5f); return Mathf.Sqrt(x * x + z * z); }
        void Begin(Chunk c) { if (c.Job == null) { var b = c.B; c.Job = Task.Run(() => Sketch(b)); } }
        /// <summary>Charge et retire les carreaux autour du joueur. `high` : hauteur de vol ; vu de haut, la version légère suffit.</summary>
        public void Refresh(P2 p, double time, float high = 0)
        {
            Chunk next = null, ready = null; float nd = float.MaxValue, rd = float.MaxValue, reach = Radius - City.Size * .5f; int busy = 0; if (high > 40) reach = Mathf.Min(reach, high > 190 ? 5 : Mathf.Lerp(reach, 45, Mathf.Min(1, (high - 40) / 50)));
            foreach (var c in chunks)
            {
                float d = Gap(c.B, p); if (c.Near != null) { if (d > reach + 50) Drop(c); continue; }
                if (c.Job != null) { if (!c.Job.IsCompleted) { busy++; continue; } if (d > reach + 50) { c.Job = null; continue; } if (d < rd) { rd = d; ready = c; } } else if (d < reach && d < nd) { nd = d; next = c; }
            }
            // Le sol sous les pieds du joueur passe avant tout.
            if (ready != null) Finish(ready); else if (next != null && nd < 12 && high < 25) { Begin(next); Finish(next); next = null; } if (next != null && busy < 2) Begin(next);
            sea.Position = new Vector3(p.X, City.SeaLevel, -p.Z); UpdateSignals(p, time);
        }
        void Drop(Chunk c) { BlockUnloaded?.Invoke(c.B); c.Near.QueueFree(); c.Near = null; if (--c.A.Near == 0) { c.A.All.Visible = true; foreach (var t in c.A.Tiles) if (t.Far != null) t.Far.Visible = false; } else if (c.Far != null) c.Far.Visible = true; }
        void Finish(Chunk c)
        {
            Draft d; try { d = c.Job.Result; } catch (AggregateException e) { GD.PushError(e.InnerException?.ToString() ?? e.Message); d = new Draft(c.B, fine) { K = Kit(), G = Kit() }; } c.Job = null; c.Near = Place(d);
            if (c.A.Near++ == 0) { c.A.All.Visible = false; foreach (var t in c.A.Tiles) if (t.Far != null && t.Near == null) t.Far.Visible = true; } if (c.Far != null) c.Far.Visible = false; BlockLoaded?.Invoke(c.B);
        }

        // ---- Dessin d'un carreau ----------------------------------------------------------
        Draft Sketch(Block b)
        {
            var d = new Draft(b, fine) { K = Kit(), G = Kit(), R = new Rng(b.Id * 31 + 9) }; d.K.Grove = new(); Ground(d); Streets(d); Paint(d); Bridges(d); Lamps(d); Gantries(d); Furnish(d); Isles(d); Lots(d); Fields(d); Wilds(d); foreach (var (at, to) in cranes) if (d.Has(at)) { d.K.Stand(V3(at, City.Bed(at, out _)), new Vector3(-to.Z, 0, to.X)); Quarter(d, d.K.O); Crane(d.K, Vector3.Zero, d.Solid); d.K.Rest(); }
            d.K.Cook(); d.G.Cook(); return d;
        }
        /// <summary>Contrôle : le sol solide doit suivre la hauteur calculée sur toutes les voies. Rend les bosses et les trous (écart, lieu).</summary>
        public List<(float gap, P2 at, string road)> Bumps(float limit = .06f)
        {
            const float C = 4; int w = (int)(City.BlocksX * City.Size / C) + 2, h = (int)(City.BlocksZ * City.Size / C) + 2; var bins = new List<(Vector3 p, Vector3 q, Vector3 r)>[w * h]; float x0 = Map.MinX, z0 = Map.MinZ; int X(float v) => Math.Clamp((int)((v - x0) / C), 0, w - 1); int Z(float v) => Math.Clamp((int)((v - z0) / C), 0, h - 1);
            Parallel.ForEach(City.Blocks, b =>
            {
                if (!b.Land) return; var f = Sketch(b).Faces; lock (bins) for (int i = 0; i + 2 < f.Count; i += 3) { Vector3 p = f[i], q = f[i + 1], r = f[i + 2]; for (int z = Z(Math.Min(p.Z, Math.Min(q.Z, r.Z))); z <= Z(Math.Max(p.Z, Math.Max(q.Z, r.Z))); z++) for (int x = X(Math.Min(p.X, Math.Min(q.X, r.X))); x <= X(Math.Max(p.X, Math.Max(q.X, r.X))); x++) (bins[z * w + x] ??= new()).Add((p, q, r)); }
            });
            var bad = new System.Collections.Concurrent.ConcurrentBag<(float gap, P2, string)>(); Parallel.ForEach(Map.Roads, road =>
            {
                for (int k = 0; k < road.Lanes; k++) foreach (int e in road.OneWay ? new[] { 1 } : new[] { 1, -1 }) for (float s = road.TrimA + 1; s < road.Length - road.TrimB - 1; s += 1.5f) for (int o = -1; o < 2; o++)
                {
                    var c = road.At(s, road.Lane(k) * e + o * .8f); float want = road.Y != null ? City.Height(c, road.Level(s) + .5f, out _) : City.Bed(c, out _), best = -99; if (bins[Z(c.Z) * w + X(c.X)] is { } l) foreach (var (p, q, r) in l)
                    {
                        float det = (q.Z - r.Z) * (p.X - r.X) + (r.X - q.X) * (p.Z - r.Z); if (Math.Abs(det) < 1e-6f) continue; float u = ((q.Z - r.Z) * (c.X - r.X) + (r.X - q.X) * (c.Z - r.Z)) / det, v = ((r.Z - p.Z) * (c.X - r.X) + (p.X - r.X) * (c.Z - r.Z)) / det; if (u < -1e-3f || v < -1e-3f || u + v > 1.001f) continue; float y = u * p.Y + v * q.Y + (1 - u - v) * r.Y; if (y < want + 1.2f && y > best) best = y;
                    }
                    // Petit mur en travers : on avance le long de la voie à 8, 40 et 90 cm du sol.
                    if (road.Y != null) { var n2 = road.At(s + 1.5f, road.Lane(k) * e + o * .8f); float w2 = City.Height(n2, road.Level(s + 1.5f) + .5f, out _); foreach (float up in new[] { .08f, .4f, .9f }) { Vector3 from = V3(c, want + up), dir = V3(n2, w2 + up) - from; foreach (int cell in new HashSet<int> { Z(c.Z) * w + X(c.X), Z(n2.Z) * w + X(n2.X) }) if (bins[cell] is { } m) foreach (var (p, q, r) in m) { Vector3 e1 = q - p, e2 = r - p, nn = e1.Cross(e2); if (Math.Abs(nn.Normalized().Y) > .75f) continue; var g = dir.Cross(e2); float det = e1.Dot(g); if (Math.Abs(det) < 1e-7f) continue; var t0 = from - p; float u = t0.Dot(g) / det; if (u < 0 || u > 1) continue; var q0 = t0.Cross(e1); float v = dir.Dot(q0) / det, t = e2.Dot(q0) / det; if (v < 0 || u + v > 1 || t < 0 || t > 1) continue; bad.Add((9 + up, c, $"{road.Class} {road.Name} s={s:0.0}/{road.Length:0} voie {k * e} bord {o} MUR {p} {q} {r}")); goto done; } } done:; }
                    if (Math.Abs(best - want) > limit) bad.Add((best - want, c, $"{road.Class} {road.Name} s={s:0.0}/{road.Length:0} voie {k * e} bord {o}"));
                }
            });
            var all = new List<(float gap, P2 at, string road)>(bad); all.Sort((a, b) => Math.Abs(b.gap).CompareTo(Math.Abs(a.gap))); return all;
        }
        Node3D Place(Draft d, string name = null)
        {
            var g = d.K.Spawn(name ?? "Near" + d.B.Id, this); d.G.Spawn("Ground", g, false); var body = new StaticBody3D { CollisionLayer = U.World, CollisionMask = 0 };
            if (d.Faces.Count > 0) { var f = d.Faces.ToArray(); for (int i = 0; i < f.Length; i++) f[i].Z = -f[i].Z; var s = new ConcavePolygonShape3D { BackfaceCollision = true }; s.SetFaces(f); body.AddChild(new CollisionShape3D { Shape = s }); }
            Solids(body, d.Boxes); g.AddChild(body); if (d.K.Grove is { Count: > 0 }) Plant(g, d.K.Grove, d.B, true); foreach (var (text, at, dir, width, dark) in d.Signs) g.AddChild(new Label3D { Text = text, Font = Hud.For(text), FontSize = 64, PixelSize = width < 0 ? -width / (text.Length * 33f) /* enseigne : elle remplit son tableau */ : Mathf.Min(.011f, width / (text.Length * 44f)), Modulate = dark ? new Color(1, .95f, .82f) : new Color(.08f, .12f, .15f), OutlineSize = dark ? 12 : 0, OutlineModulate = new Color(.08f, .12f, .15f), VisibilityRangeEnd = width is > 8 or < -8 ? 170 : 70, DoubleSided = false, Transform = new Transform3D(Mirror(new Basis(Vector3.Up.Cross(dir), Vector3.Up, dir)) * new Basis(Vector3.Up, Mathf.Pi), new Vector3(at.X, at.Y, -at.Z)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            return g;
        }
        /// <summary>Même rotation, du repère de dessin (z nord) au repère du moteur (z sud).</summary>
        static Basis Mirror(Basis m) { Vector3 F(Vector3 v) => new(v.X, v.Y, -v.Z); return new Basis(F(m.X), F(m.Y), -F(m.Z)); }
        static Transform3D Frame(Basis m, Vector3 p) => new(Mirror(m), new Vector3(p.X, p.Y, -p.Z));
        /// <summary>Collisions en repère de dessin ; les gros volumes cachent aussi ce qui est derrière eux.</summary>
        static void Solids(StaticBody3D body, List<(Vector3 c, Vector3 s, Basis b)> boxes)
        {
            foreach (var (c, s, b) in boxes) { var t = Frame(b, c); body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = s }, Transform = t }); if (s.Y > 9 && s.X > 12 && s.Z > 6) body.AddChild(new OccluderInstance3D { Occluder = new BoxOccluder3D { Size = s * new Vector3(.72f, .95f, .72f) }, Transform = t }); }
        }

        // ---- Horizon ----------------------------------------------------------------------
        /// <summary>Version lointaine de tout le monde, préparée sur tous les cœurs.</summary>
        (MeshKit k, List<MeshKit.Sapling> trees)[] kits;
        void Survey()
        {
            kits = new (MeshKit k, List<MeshKit.Sapling> trees)[City.Blocks.Count]; Parallel.For(0, kits.Length, i => { var b = City.Blocks[i]; if (!b.Land) return; var k = Kit(); k.Bevel = 0; k.Grove = new(); var d = new Draft(b, coarse) { K = k, G = k, R = new Rng(b.Id * 31 + 9) }; Ground(d); Streets(d); Bridges(d); Furnish(d); Lots(d); Fields(d); Wilds(d); kits[i] = (k, k.Grove); });
            var at = new Dictionary<int, Area>(); foreach (var b in City.Blocks) { int id = b.I / 3 + b.J / 3 * 100; if (!at.TryGetValue(id, out var a)) { at[id] = a = new Area { Kit = Kit() }; areas.Add(a); } var c = new Chunk { B = b, A = a }; a.Tiles.Add(c); chunks.Add(c); if (kits[b.Id].k != null) a.Kit.Merge(kits[b.Id].k); }
            Parallel.ForEach(areas, a => { a.Kit.Cook(); foreach (var t in a.Tiles) kits[t.B.Id].k?.Cook(); });
        }
        void Horizon(Area a)
        {
            { a.All = a.Kit.Spawn("Area", this, false); a.Kit = null; var all = new List<MeshKit.Sapling>(); foreach (var t in a.Tiles) { var (k, trees) = kits[t.B.Id]; if (k == null) continue; t.Far = k.Spawn("Far" + t.B.Id, this, false); t.Far.Visible = false; Plant(t.Far, trees, t.B, false); all.AddRange(trees); } Plant(a.All, all, a.Tiles[a.Tiles.Count / 2].B, false); }
        }

        // ---- Arbres partagés ----------------------------------------------------------------
        const int Variants = 3; readonly Mesh[,,] sapling = new Mesh[3, Variants, 2]; readonly Mesh[] distant = new Mesh[3];
        void Saplings()
        {
            for (int s = 0; s < 3; s++)
            {
                for (int v = 0; v < Variants; v++) { var k = Kit(); var r = new Rng(900 + s * 31 + v * 7); if (s == 2) { if (k.Rich) k.Conifer(Vector3.Zero, r); else { k.Tube(Vector3.Zero, Vector3.Up * 1.4f, .16f, .14f, 0x6B4E36, 5, false); for (int l = 0; l < 3; l++) k.Tube(Vector3.Up * (1.1f + l * 1.5f), Vector3.Up * (3.3f + l * 1.5f), 1.9f - l * .5f, .05f, l % 2 == 0 ? 0x3E6B41 : 0x467548, 7, false); } } else k.Tree(Vector3.Zero, s == 1, r); var (near, detail) = k.Pair(); sapling[s, v, 0] = near; sapling[s, v, 1] = detail; }
                var f = Kit(); f.Bevel = 0; var leaf = f.Rich ? new Ink(new[] { 0x55713A, 0x587A3C, 0x33502F }[s], Surf.Forest, 1) : new Ink(new[] { 0x4C7F3C, 0x3F7D3A, 0x3E6B41 }[s]); f.Ao = .8f;
                if (s == 1) { f.Tube(Vector3.Zero, Vector3.Up * 7.4f, .18f, .12f, 0x8A6B4A, 3, false); for (int i = 0; i < 5; i++) { float g = i * Mathf.Tau / 5; var o = new Vector3(Mathf.Cos(g), 0, Mathf.Sin(g)); var w = new Vector3(-o.Z, 0, o.X) * .55f; Vector3 a = Vector3.Up * 7.4f, m = a + o * 1.5f + Vector3.Up * .3f, t = a + o * 2.9f - Vector3.Up * .9f; f.Quad(a, m - w, t, m + w, leaf); f.Quad(a, m + w, t, m - w, leaf); } }
                else if (s == 2) f.Tube(Vector3.Up * .7f, Vector3.Up * 6.2f, 1.9f, .05f, leaf, 5, false); else { f.Tube(Vector3.Up * 1.5f, Vector3.Up * 3.6f, .9f, 2.3f, leaf, 6, false); f.Tube(Vector3.Up * 3.6f, Vector3.Up * 5.9f, 2.3f, .6f, leaf, 6, false); f.Tube(Vector3.Zero, Vector3.Up * 1.6f, .16f, .13f, 0x6B4E36, 3, false); }
                distant[s] = f.Build();
            }
        }
        /// <summary>Pose les arbres d'un carreau par lots d'instances : un seul dessin par espèce.</summary>
        void Plant(Node3D g, List<MeshKit.Sapling> trees, Block b, bool near)
        {
            if (trees.Count == 0) return; void Lay(Mesh m, List<MeshKit.Sapling> l, float end, bool shadow)
            {
                if (m == null || l.Count == 0) return; var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = m, InstanceCount = l.Count }; var buf = new float[l.Count * 12]; for (int i = 0; i < l.Count; i++) { var t = l[i]; float c = Mathf.Cos(t.Turn) * t.Size, s = Mathf.Sin(t.Turn) * t.Size; int o = i * 12; buf[o] = c; buf[o + 2] = s; buf[o + 3] = t.P.X; buf[o + 5] = t.Size; buf[o + 7] = t.P.Y; buf[o + 8] = -s; buf[o + 10] = c; buf[o + 11] = -t.P.Z; } mm.Buffer = buf;
                g.AddChild(new MultiMeshInstance3D { Multimesh = mm, VisibilityRangeEnd = end, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off });
            }
            for (int s = 0; s < 3; s++)
            {
                var all = trees.FindAll(t => t.Kind == s); if (all.Count == 0) continue; if (!near) { Lay(distant[s], all, 1100, false); continue; } int v = (b.I * 7 + b.J * 3 + s) % Variants; Lay(sapling[s, v, 0], all, 0, true); if (sapling[s, v, 1] == null) continue;
                for (int q = 0; q < 4; q++) Lay(sapling[s, v, 1], all.FindAll(t => (t.P.X < b.Center.X ? 0 : 1) + (t.P.Z < b.Center.Z ? 0 : 2) == q), 125, false);
            }
        }

        // ---- Nature -----------------------------------------------------------------------
        /// <summary>Tout ce qui pousse entre les bâtiments : bois sur les collines, haies, rochers, herbes hautes.</summary>
        void Wilds(Draft d)
        {
            var b = d.B; bool fine = d.Net.Fine; var k = d.K; var lots = City.Close(b); const float G = 8.6f; int i0 = Mathf.FloorToInt((b.Center.X - 60) / G), i1 = Mathf.CeilToInt((b.Center.X + 60) / G), j0 = Mathf.FloorToInt((b.Center.Z - 60) / G), j1 = Mathf.CeilToInt((b.Center.Z + 60) / G);
            bool Free(P2 p, float m) { if (Map.Verona.Has(p, m)) return false; foreach (var f in Map.Fields) if (f.Hilly ? f.Has(p, 30) && EbisuBare(p, m) || f.Track(p) < 5 + m : f.Has(p, m + 3) || f.Track(p) < 5 + m) return false; foreach (var l in lots) { var q = l.Local(p); if (Math.Abs(q.X) < l.W * .5f + l.Flank + m && q.Z < l.D * .5f + m + Math.Min(l.Setback, 5) && q.Z > -l.D * .5f - l.Yard - m) return false; } foreach (var (at, _) in cranes) if (P2.Distance(at, p) < 12) return false; return P2.Distance(Map.Lady, p) > 13 + m; }
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
            {
                var r = new Rng((i * 73856093 ^ j * 19349663) & 0x7FFFFFFF); r.Value(); var p = new P2((i + r.Range(.08f, .92f)) * G, (j + r.Range(.08f, .92f)) * G); float roll = r.Value(), what = r.Value(); if (!d.Has(p)) continue; var dis = City.DistrictAt(p); bool wild = dis is District.Countryside or District.River; double shore = Map.Shore(p.X, p.Z);
                float wood = wild ? Wood(p) : dis switch { District.Residential => .42f, District.Campus => .42f, District.Villas => .42f, District.Cay => .3f, District.Rust => .12f, District.Greens => .55f, District.OldTown => .16f, District.Downtown or District.Shopping or District.Nightlife => .1f, District.Halo => .16f, _ => .05f }; if (roll > wood || shore < 30 || City.OnBeach(p)) { if (!wild || !fine || roll < .93f || shore < 12) continue; what = .99f; }
                float y = City.Bed(p, out var s); if (s.Zone != Zone.Ground || s.Edge < 3.2f || !Free(p, 2.4f) || y < Map.WaterLevel(p) + .7f || Map.Clear(p, 3) < 2.6f) continue; var o = V3(p, y - .08f); Quarter(d, o); float slope = Math.Abs(Map.Relief(p + new P2(2, 0)) - Map.Relief(p + new P2(-2, 0))) + Math.Abs(Map.Relief(p + new P2(0, 2)) - Map.Relief(p + new P2(0, -2)));
                if (what > .9f || slope > 2.6f) { if (!fine) continue; float z = r.Range(.45f, 1.5f); var at = o; float turn = r.Range(0f, 6.28f); k.At(z > .9f ? 0 : 1, true, () => { k.Stand(at, new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn))); if (wild || y > 20) { k.Ball(Vector3.Zero, new Vector3(z * 1.35f, z * .8f, z), new Ink(0x8E8778, Surf.Rock, 1), 9); k.Ball(new Vector3(z * .9f, -.1f, z * .4f), new Vector3(z * .7f, z * .5f, z * .6f), new Ink(0x857E70, Surf.Rock, 1), 7); } else k.Bush(Vector3.Up * .3f, new Vector3(.8f, .7f, .8f), 0x4C7F3C); k.Rest(); }); if (wild && z > .9f) { k.Stand(o, Vector3.Back); d.Solid(0, z * .3f, 0, z * 1.6f, z, z * 1.4f); k.Rest(); } continue; }
                int kind = y > 34 || wild && y > 16 && what < .5f ? 2 : shore < 330 && what < .6f && p.X > 900 || Palms(dis) && what < .7f ? 1 : 0; k.Plant(o, kind, r); if (fine) { k.Stand(o, Vector3.Back); d.Solid(0, 1.6f, 0, .4f, 3.4f, .4f); k.Rest(); }
            }
            if (!fine || !k.Rich) return; if (Paved(b.District) && b.District != District.Industrial) return; var g = new Rng(b.Id * 977 + 5); k.At(2, true, () =>
            {
                for (int q = 0; q < 520; q++) { var p = b.Center + new P2(g.Range(-60f, 60f), g.Range(-60f, 60f)); float size = g.Range(.16f, .36f), tone = g.Value(); var s = Map.Bed(p); if (s.Zone != Zone.Ground || s.Edge < .4f || !Free(p, .9f) || City.OnBeach(p) || Paved(City.DistrictAt(p))) continue; float y = City.Bed(p, out _); if (y < Map.WaterLevel(p) + .5f) continue; var at = V3(p, y - .02f); Quarter(d, at); k.Tuft(at, size * (b.District == District.Countryside ? 1.5f : 1), Art.Mix(0xC4CCA8, 0xD8CFA0, tone), g); }
            });
        }
        /// <summary>Densité des bois : grandes taches, plus serrées en altitude, clairières au bord de l'eau.</summary>
        static float Wood(P2 p) { float a = Mathf.Sin(p.X * .0131f + 1.7f * Mathf.Sin(p.Z * .0077f)) + Mathf.Sin(p.Z * .0147f + 1.3f * Mathf.Sin(p.X * .0093f + 2)), y = Map.Relief(p); return Mathf.Clamp(.2f + a * .22f + Mathf.SmoothStep(8, 40, y) * .28f - Mathf.SmoothStep(85, 120, y) * .4f, .04f, .72f); }

        // ---- Eaux et repères ----------------------------------------------------------------
        void Waters()
        {
            sea = new MeshInstance3D { Name = "Sea", Mesh = new PlaneMesh { Size = new Vector2(5000, 5000), Material = Art.Water }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }; AddChild(sea);
            foreach (var l in Map.Lakes)
            {
                if (l.Level == Map.Sea) continue; const int N = 48; var v = new Vector3[N + 1]; var n = new Vector3[N + 1]; var t = new int[N * 3]; v[0] = new Vector3(l.Center.X, l.Level, -l.Center.Z); for (int i = 0; i < N; i++) { var p = l.Shore(i * Mathf.Tau / N, 1.1f); v[i + 1] = new Vector3(p.X, l.Level, -p.Z); t[i * 3] = 0; t[i * 3 + 1] = 1 + (i + 1) % N; t[i * 3 + 2] = 1 + i; } Array.Fill(n, Vector3.Up);
                if ((v[t[1]] - v[0]).Cross(v[t[2]] - v[0]).Y > 0) for (int i = 0; i < N; i++) (t[i * 3 + 1], t[i * 3 + 2]) = (t[i * 3 + 2], t[i * 3 + 1]); var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = v; a[(int)Mesh.ArrayType.Normal] = n; a[(int)Mesh.ArrayType.Index] = t; var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); m.SurfaceSetMaterial(0, Art.Water); AddChild(new MeshInstance3D { Name = l.Name, Mesh = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            }
        }
        void BuildDocks()
        {
            foreach (var d in City.Docks)
            {
                var k = Kit(); var boxes = new List<(Vector3, Vector3, Basis)>(); var wood = MeshKit.Wood(0x9A7B55); k.Stand(V3(d.Root, 0), V3(d.Dir, 0)); float L = d.Length, H = Dock.Half; void S(float x, float y, float z, float sx, float sy, float sz) => boxes.Add((k.M * new Vector3(x, y, z) + k.O, new Vector3(sx, sy, sz), k.M));
                if (k.Rich) { k.At(0, true, () => { for (float z = .15f; z < L; z += .3f) k.Box(new Vector3(0, .185f, z), new Vector3(H * 2, .08f, .27f), wood); }); foreach (int e in new[] { -1, 1 }) k.Box(new Vector3(e * (H - .3f), .05f, L * .5f), new Vector3(.2f, .2f, L), wood); } else k.Box(new Vector3(0, .1f, L * .5f), new Vector3(H * 2, .25f, L), wood); S(0, .1f, L * .5f, H * 2, .25f, L);
                for (float z = 3; z < L; z += 7) foreach (float e in new[] { -H, H }) { k.Tube(new Vector3(e, -6, z), new Vector3(e, 1, z), .16f, .16f, new Ink(0x6B4E36, Surf.Bark, 1), 6); k.Tube(new Vector3(e, .98f, z), new Vector3(e, 1.06f, z), .18f, .12f, 0xE8E1D0, 6); } k.Rest(); var g = k.Spawn("Dock", this); var body = new StaticBody3D { CollisionLayer = U.World, CollisionMask = 0 }; Solids(body, boxes); g.AddChild(body);
            }
        }
        /// <summary>Relais radio de Beacon Ridge, visible de toute la ville.</summary>
        void Mast()
        {
            var w = Kit(); var p = City.Summit; float top = 0; P2 best = p; for (int i = 0; i < 24; i++) { float a = i * Mathf.Tau / 24; var q = p + new P2(Mathf.Cos(a), Mathf.Sin(a)) * 17; if (Map.Clear(q, 8) < 6) continue; float y = Map.Relief(q); if (y > top) { top = y; best = q; } } var m = V3(best, Map.Terrain(best) + Map.Curb); var red = K(0xD9552B); var white = K(0xF1ECE0); w.O = m;
            for (int s = 0; s < 3; s++) { float g = s * Mathf.Tau / 3, h = (s + 1) * Mathf.Tau / 3; Vector3 P(float a, float y) => new(Mathf.Cos(a) * 2.2f * (1 - y / 46), y, Mathf.Sin(a) * 2.2f * (1 - y / 46)); for (int q = 0; q < 8; q++) { float y0 = q * 5, y1 = y0 + 5; w.Tube(P(g, y0), P(g, y1), .13f, .12f, q % 2 == 0 ? red : white, 6, false); if (w.Rich) { w.Tube(P(g, y0), P(h, y1), .05f, .05f, q % 2 == 0 ? red : white, 4, false); w.Tube(P(g, y1), P(h, y1), .05f, .05f, white, 4, false); } } }
            w.Ball(Vector3.Up * 40.6f, Vector3.One * .5f, 0xFF4433, 6, true); foreach (float y in new[] { 22f, 31f }) w.Tube(new Vector3(.6f, y, 1), new Vector3(.9f, y, 1.5f), .9f, .75f, white, 14); w.Box(new Vector3(6, 1.1f, -1), new Vector3(3.4f, 2.6f, 2.8f), 0xC9CED1); var boxes = new List<(Vector3, Vector3, Basis)> { (m + new Vector3(6, 1.1f, -1), new Vector3(3.4f, 2.6f, 2.8f), Basis.Identity), (m + Vector3.Up * 5, new Vector3(2.6f, 12, 2.6f), Basis.Identity) }; var n = w.Spawn("Mast", this); var body = new StaticBody3D { CollisionLayer = U.World, CollisionMask = 0 }; Solids(body, boxes); n.AddChild(body);
        }
        /// <summary>Portiques du port, là où le quai est dégagé.</summary>
        void PlaceCranes()
        {
            cranes.Clear(); foreach (var b in City.Blocks) { if (cranes.Count >= 5 || !b.Land) continue; for (int q = 0; q < 16; q++) { var p = b.Center + new P2((q % 4 - 1.5f) * 28, (q / 4 - 1.5f) * 28); if (City.DistrictAt(p) != District.Port || cranes.Exists(c => P2.Distance(c.at, p) < 105) || Map.Look(p).Zone != Zone.Ground || Map.Clear(p, 14) < 11 || City.OnBeach(p)) continue; double s = Map.Shore(p.X, p.Z); if (s < 40) continue; bool free = true; foreach (var l in City.Lots) { var u = l.Local(p); if (Math.Abs(u.X) < l.W * .5f + l.Flank + 10 && Math.Abs(u.Z) < l.D * .5f + l.Yard + 10) { free = false; break; } } if (!free) continue; var g = new P2((float)(Map.Shore(p.X + 5, p.Z) - Map.Shore(p.X - 5, p.Z)), (float)(Map.Shore(p.X, p.Z + 5) - Map.Shore(p.X, p.Z - 5))); float len = Mathf.Max(.01f, g.Length); cranes.Add((p, g * (-1 / len))); } }
        }

        // ---- Éclairage calculé ----------------------------------------------------------------
        /// <summary>
        /// Trois cartes lues par les matériaux : les deux lampes les plus proches de chaque case de 4 m, la hauteur de leurs têtes,
        /// et la hauteur du sol (poussière au pied des murs) avec la part de ville.
        /// </summary>
        static bool lampsLit; static byte[][] glare;
        void Lighting()
        {
            const int W = 1050, H = 785; const float C = 4, R = 31; var best = new float[W * H * 2]; Array.Fill(best, R * R); var who = new int[W * H * 2]; Array.Fill(who, -1); var head = new Vector3[lamps.Count];
            for (int i = 0; i < head.Length; i++) { var l = lamps[i]; head[i] = l.Foot + l.Dir * (l.Tall ? 2.9f : 1.2f) + Vector3.Up * (l.Tall ? 8.8f : 5.9f); float x = (head[i].X - Map.MinX) / C, z = (head[i].Z - Map.MinZ) / C; for (int b = Math.Max(0, (int)(z - 8)); b <= Math.Min(H - 1, (int)(z + 8)); b++) for (int a = Math.Max(0, (int)(x - 8)); a <= Math.Min(W - 1, (int)(x + 8)); a++) { float dx = (a + .5f - x) * C, dz = (b + .5f - z) * C, q = dx * dx + dz * dz; int o = (b * W + a) * 2; if (q < best[o]) { best[o + 1] = best[o]; who[o + 1] = who[o]; best[o] = q; who[o] = i; } else if (q < best[o + 1]) { best[o + 1] = q; who[o + 1] = i; } } }
            var at = new byte[W * H * 4]; var up = new byte[W * H * 4]; for (int o = 0; o < W * H; o++) for (int s = 0; s < 2; s++) { int i = who[o * 2 + s]; if (i < 0) continue; float dx = head[i].X - Map.MinX - (o % W + .5f) * C, dz = head[i].Z - Map.MinZ - (o / W + .5f) * C; at[o * 4 + s * 2] = (byte)Mathf.Clamp(Mathf.RoundToInt(dx * 4) + 128, 1, 255); at[o * 4 + s * 2 + 1] = (byte)Mathf.Clamp(Mathf.RoundToInt(dz * 4) + 128, 1, 255); BitConverter.TryWriteBytes(new Span<byte>(up, o * 4 + s * 2, 2), (Half)head[i].Y); }
            const int LW = 525, LH = 393; var land = new byte[LW * LH * 4]; Parallel.For(0, LH, j => { for (int i = 0; i < LW; i++) { var p = new P2(Map.MinX + (i + .5f) * 8, Map.MinZ + (j + .5f) * 8); int o = (j * LW + i) * 4; float y = City.Bed(p, out _); Map.Plan(p, out float u, out float v); float town = City.DistrictAt(p) == District.Countryside || u < 0 || v < 0 || u > Map.U || v > Map.V ? 0 : 1; BitConverter.TryWriteBytes(new Span<byte>(land, o, 2), (Half)y); BitConverter.TryWriteBytes(new Span<byte>(land, o + 2, 2), (Half)town); } });
            glare = new[] { at, up, land };
        }
    }
}
