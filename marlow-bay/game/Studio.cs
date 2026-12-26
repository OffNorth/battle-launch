using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Banc photo pour juger le rendu : godot --path . -- --studio=vues.txt . Une vue par ligne :
    /// nom ; x y z de la caméra (ou « @House:3 » et « recul hauteur côté ») ; x y z visé ; heure ; météo ; qualité 0-3 ; [champ] ; [véhicule ou « people »]. z = nord. Images dans user://shots.
    /// </summary>
    public sealed partial class Studio : Node
    {
        Game g; Camera3D cam; IEnumerator<double> run; double wait; readonly List<Node> props = new();
        public override void _Ready() { ProcessMode = ProcessModeEnum.Always; g = Game.I; cam = new Camera3D { Near = .1f, Far = 2200, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }; AddChild(cam); run = Go(FileAccess.GetFileAsString(OS.GetCmdlineUserArgs().First(a => a.StartsWith("--studio="))[9..])); }
        public override void _Process(double d) { if ((wait -= d) > 0) return; if (run.MoveNext()) wait = run.Current; else { SetProcess(false); GetTree().Quit(); } }
        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        /// <summary>« x y z » ; « x +y z » : hauteur au-dessus du sol.</summary>
        static Vector3 At(string s) { var q = s.Trim().Split(' ', System.StringSplitOptions.RemoveEmptyEntries); var p = q.Select(F).ToArray(); return new Vector3(p[0], p[1] + (q[1][0] == '+' ? U.GroundY(new P2(p[0], p[2])) : 0), -p[2]); }
        /// <summary>« @House:3 » : face au quatrième lieu de ce type ; le second champ donne alors recul, hauteur et décalage latéral.</summary>
        (Vector3, Vector3) Facing(string s, Vector3 how) { var q = s[1..].Split(':'); var kind = System.Enum.Parse<LotKind>(q[0]); var l = g.City.Lots.Where(x => x.Kind == kind).ElementAt(int.Parse(q[1])); return (U.V(l.At(how.Z, l.D * .5f + how.X), l.Y + how.Y), U.V(l.At(0, l.Open ? 0 : l.D * .5f), l.Y + Mathf.Min(l.H * .5f, 3.2f) + (l.Open ? .2f : 0))); }
        /// <summary>« %Street:OldTown:2 » : dans l'axe de la troisième rue de ce quartier ; second champ : part de sa longueur (0 à 1), hauteur, écart à l'axe.</summary>
        static (Vector3, Vector3) Along(string s, Vector3 how)
        {
            var q = s[1..].Split(':'); var kind = System.Enum.Parse<RoadClass>(q[0]); var all = Map.Roads.Where(r => (q.Length > 1 && r.Name == q[1] || r.Class == kind) && (q.Length < 2 || q[1] == "" || City.DistrictAt(r.At(r.Length * .5f)).ToString() == q[1] || r.Name == q[1])).OrderByDescending(r => r.Length).ToArray(); var o = all[(q.Length > 2 ? int.Parse(q[2]) : 0) % all.Length];
            float a = Mathf.Clamp(how.X, 0, 1) * o.Length, b = Mathf.Min(o.Length, a + 45); Vector3 P(float x, float d, float h) { var p = o.At(x, d); return U.V(p, U.GroundY(p, o.Y != null ? o.Level(x) + .3f : float.NaN) + h); } var from = P(a, -how.Z, how.Y); return (from, b - a < 5 ? from + U.V(o.Dir(a), 0) * 20 : P(b, 0, 1.6f));
        }
        void Stage(string scene, P2 me)
        {
            var h = g.Hud; h.Close(); g.Player.Health = 100; if (scene is not ("pause" or "map")) g.CancelMission(); g.Law.ClearAll(); g.Player.Look.Visible = true; if (g.Player.Car != null) g.Player.Exit(); var road = Map.Nearest(me, out float s, out _); var lane = road.At(s, road.Lane(0)); float cap = Mathf.RadToDeg(Mathf.Atan2(road.Dir(s).X, road.Dir(s).Z)); g.Player.Teleport(U.V(me, U.GroundY(me) + .05f)); var job = g.Missions.First(m => m.Kind == MissionKind.Main);
            Vehicle Ride(string id) { var v = g.Population.Spawn(id, 1, lane, cap); g.Population.Adopt(v); props.Add(v); g.Player.Teleport(U.V(lane, U.GroundY(lane) + .1f)); g.Player.Enter(v); v.LinearVelocity = U.V(road.Dir(s), 0) * 24; return v; }
            switch (scene)
            {
                case "walk": h.Toast("Welcome to Marlow Bay. Walk to the amber light to start your first job."); h.Toast("Game saved."); break;
                case "drive": Ride("kestrel"); break; case "arrows": g.Save.Wheel = 1; Ride("kestrel"); g.Hud.Pad.Stick = Vector2.Right; break; case "job": Ride("minnow").Health = 54; g.Runner.Begin(g.Missions.First(m => m.Steps.Any(x => x.TimeLimit > 0))); h.Say("\"Two boxes for the harbor. Keep them upright and keep it quiet.\""); break;
                case "wanted": Ride("vesper"); for (int i = 0; i < 3; i++) g.Law.Report(Crime.HitPedestrian, me, true, 2, -1); h.Toast("Constables are after you!"); h.Toast("-$120  Repair"); break; case "hurt": g.Player.Health = 22; h.Toast("You can't afford that."); g.Save.Money += 1250; break;
                case "pause": h.PauseMenu(); break; case "settings": h.Settings(); break; case "graphics": h.Graphics(); break; case "map": h.BigMap(); break; case "shop": h.Shop(g.City.Lots.First(l => l.Kind == LotKind.Dealership)); break; case "clothes": h.Shop(g.City.Lots.First(l => l.Kind == LotKind.Clothes)); break; case "talk": h.Talk(g.Society.People[12]); break; case "card": h.MissionCard(job, () => { }); break; case "done": h.Banner("Job done: " + job.Title); break; case "news": h.News(); break; case "dressBody": case "dressFace": case "dressHair": case "dressClothes": case "dressExtras": Dresser.Open(g, Dresser.Place.New, scene[5..])?.Look(scene switch { "dressExtras" => Trait.Watch, "dressClothes" => Trait.Top, "dressFace" => Trait.Skin, _ => Trait.Hair }); break; case "slots": case "blackjack": case "roulette": case "holdem": case "baccarat": case "wheel": { var t = Tables.Open(g, scene); for (int i = 0; i < 9 && t.Won == 0; i++) { if (scene == "wheel") t.Act("wheel"); else t.Deal(); t._Process(5); t.Act(scene == "holdem" ? "call" : "stand"); } break; } case "dish": h.DishMenu(g.Inn.Lot, _ => { }); break; case "account": h.BankMenu(g.Inn.Lot); break; case "workshop": case "dyno": { var v = Ride("sable"); v.LinearVelocity = Vector3.Zero; v.Owned = new OwnedVehicle { Id = "sable", Paint = 1 }; g.Save.Money = 64000; var w = Workshop.Enter(g, v); foreach (var (a, b) in new[] { (Part.Body, 3), (Part.Wing, 3), (Part.Rims, 2), (Part.Turbo, 2), (Part.Color, 8), (Part.Vinyl, 4), (Part.VinylTone, 9), (Part.Height, 3), (Part.Body, 3) }) w.Try(a, b); w.Show(scene == "dyno" ? "Engine" : "Body"); if (scene == "dyno") w.Run(); break; }
            }
        }
        /// <summary>« Body3+Wing2 » : une préparation écrite en clair.</summary>
        public static List<int> Recipe(VehicleSpec s, string text) { var l = Tuning.Clean(s, null); foreach (var x in text.Split('+')) { int n = x.Length; while (n > 0 && char.IsDigit(x[n - 1])) n--; l[(int)System.Enum.Parse<Part>(x[..n])] = int.Parse(x[n..]); } return Tuning.Clean(s, l); }
        /// <summary>Met en place une scène animée et rend la façon de la filmer.</summary>
        System.Func<(Vector3 eye, Vector3 at)> Scene(string what, P2 me)
        {
            var q = what.Split(':'); g.Player.Look.Visible = true; if (g.Player.Car != null) g.Player.Exit(); var road = Map.Nearest(me, out float s, out _); var lane = road.At(s, road.Lane(0)); float cap = U.Yaw(road.Dir(s)); g.Law.ClearAll(); g.Police.Enabled = false; float N(int i, float d) => q.Length > i && q[i] != "" ? F(q[i]) : d; Vehicle v;
            switch (q[0])
            {   // jack:modèle:allure:recul:hauteur:côté — le joueur prend une voiture occupée ; exit:modèle — il en descend.
                case "jack": case "enter": v = g.Population.Spawn(q[1], 3, lane, cap); g.Population.Loose.Add(v); props.Add(v); if (q[0] == "jack") v.Crew((int)N(2, 14)); g.Player.Teleport(v.GlobalTransform * new Vector3(-v.Spec.Width * .5f - 1.6f, .1f, 1.6f)); g.Input.Use(); break;
                // aim:arme:allure:recul:hauteur:côté — le joueur vise ; fight:arme — il tire sur des passants ; cop:arme — un agent riposte.
                case "aim": case "carry": case "gunrun": case "strafe": { Arsenal.Give(g.Save, q[1], 3); g.Player.Teleport(U.V(lane, U.GroundY(lane) + .05f)); g.Player.GlobalBasis = new Basis(Vector3.Up, -Mathf.DegToRad(cap)); g.Cam.Snap(g.Player); g.Cam.Yaw = cap; g.Cam.Pitch = 0; g.Guns.Equip(q[1]); if (q[0] is "aim" or "strafe") g.Guns.ToggleZoom(); Force(q[0] switch { "gunrun" => new Vector2(0, 1), "strafe" => new Vector2(1, 0), _ => Vector2.Zero }, N(2, 0) > 0, q[0] == "gunrun"); var pl = g.Player; return () => { var x = pl.GlobalTransform; return (x * new Vector3(N(5, 1.5f), N(4, 1.5f), N(3, -2.2f)), x * new Vector3(0, 1.15f, -.15f)); }; }
                // move:geste:recul:hauteur:côté — le joueur saute, court, tourne, s'arrête, se relève… vu d'une caméra qui le suit.
                case "visitors": { g.Visitors.Start(lane); float wait = N(1, 11); for (float w = 0; w < wait; w += 1 / 60f) { g.Visitors.Tick(1 / 60f); foreach (var a in g.Visitors.Crew) a.Tick(1 / 60f); } if (N(2, 0) > 0) g.Visitors.Expose(); for (int w = 0; w < 200; w++) g.Visitors.Tick(1 / 60f); var o = U.V(lane, U.GroundY(lane)); var back = U.V(road.Dir(s), 0) * -N(3, 26); return () => (o + back + Vector3.Up * N(4, 3), o + Vector3.Up * N(5, 9)); }
                case "move":
                {
                    var pl = g.Player; var o = U.V(lane, U.GroundY(lane) + .05f); pl.Teleport(o + Vector3.Up * (q[1] == "roll" ? 4 : 0)); pl.GlobalBasis = new Basis(Vector3.Up, -Mathf.DegToRad(cap)); g.Cam.Snap(pl); g.Cam.Yaw = cap; double t0 = g.LightTime; bool done = false; pl.Look.Force = null;
                    return () =>
                    {
                        float t = (float)(g.LightTime - t0); g.Cam.Yaw = cap; bool run = q[1] is "leap" or "roll" or "turn" or "stop" or "sprint"; var m = q[1] switch { "jump" or "pivot" or "down" or "downf" => Vector2.Zero, "turn" => t < 1.2f ? new Vector2(0, 1) : new Vector2(1, .15f), "stop" => t < 1.2f ? new Vector2(0, 1) : Vector2.Zero, "walk" => new Vector2(0, .45f), _ => new Vector2(0, 1) }; Force(m, false, run);
                        if (!done && t > 1.2f) { done = true; if (q[1] is "jump" or "leap") g.Input.Jump(); if (q[1] is "down" or "downf") { pl.Look.Flinch(q[1] == "down" ? pl.GlobalBasis.Z : -pl.GlobalBasis.Z, 1.5f); pl.Hurt(200); } }
                        if (q[1] == "pivot" && t > .4f) pl.GlobalBasis = pl.GlobalBasis.Rotated(Vector3.Up, .075f); var p = pl.GlobalPosition; var b = new Basis(Vector3.Up, -Mathf.DegToRad(cap)); return (p + b * new Vector3(N(4, 3), N(3, 1.1f), N(2, -.4f)), p + Vector3.Up * .9f);
                    };
                }
                default: v = g.Population.Spawn(q[1], 3, lane, cap); g.Population.Loose.Add(v); props.Add(v); g.Player.Teleport(v.GlobalPosition); g.Player.Enter(v); g.Input.Use(); break;
            }
            var rig = v.GlobalTransform; Vector3 eye = rig * new Vector3(N(5, -4.2f), N(4, 1.9f), N(3, 3.4f)), at = rig * new Vector3(-v.Spec.Width * .4f, .85f, -.1f); return () => (eye, at);
        }
        void Force(Vector2 move, bool fire, bool run) { AutoTest.Driving = true; g.Input.Move = move; g.Input.Fire = fire; g.Input.Run = run; }
        IEnumerator<double> Go(string text)
        {
            g.Hud.Visible = false; RenderingServer.RenderLoopEnabled = false; /* seules les images gardées sont dessinées */ foreach (var line in text.Split('\n'))
            {
                if (line.Trim() == "" || line[0] == '#') continue; var p = line.Split(';').Select(s => s.Trim()).ToArray(); Vector3 from, to; if (p[1][0] == '@') (from, to) = Facing(p[1], At(p[2])); else if (p[1][0] == '%') (from, to) = Along(p[1], At(p[2])); else { from = At(p[1]); to = At(p[2]); } foreach (var n in props) n.QueueFree(); props.Clear();
                if (OS.HasEnvironment("STUDIO_SEASON")) Seasons.Share(F(OS.GetEnvironment("STUDIO_SEASON")));
                g.SetQuality(int.Parse(p[5])); while (g.Busy) yield return 0; g.Quality.MaxCars = g.Quality.MaxPeople = 0; string extra = p.Length > 7 ? p[7] : ""; if (extra == "people") { { bool real = OS.HasEnvironment("STUDIO_REAL"); g.Quality.MaxPeople = real ? 17 : 30; g.Quality.MaxCars = real ? 10 : 14; } }
                if (extra == "people") { g.Clock.Advance((F(p[3]) - 2 - g.Clock.Hour + 48) % 24); g.Society.Tick(g.Clock.Total, g.Society.People.Count); for (int i = 0; i < 100; i++) { g.Clock.Advance(.02f); g.Society.Tick(g.Clock.Total, g.Society.People.Count); } } g.Clock.Hour = F(p[3]); for (int i = 0; i < 60; i++) { g.Weather.Force(System.Enum.Parse<Weather>(p[4])); g.Weather.Tick(.05f); } var me = U.P(to); g.World.LoadAround(me, 220); g.World.LoadAround(U.P(from), 170); g.Player.Teleport(U.V(me, U.GroundY(me) + .05f)); g.Player.Look.Visible = extra == "player"; g.Player.Hurt(-100);
                if (extra != "" && Catalog.Vehicle(extra) is { } spec) { var v = g.Population.Spawn(extra, p.Length > 8 ? int.Parse(p[8]) : 1, me, p.Length > 9 ? F(p[9]) : 30); props.Add(v); g.Population.Adopt(v); g.Player.Look.Visible = false; }
                // Intérieur : « inside » ; type:numéro ; étage ; caméra x y z ; cible x y z, dans le repère de la pièce (z vers la rue). « me » en dernier : la vue du joueur.
                if (g.Inn.Active) g.Inn.Leave(); bool inside = extra == "inside", own = inside && p.Length > 12;
                if (inside)
                {
                    var q = p[8].Split(':'); var kind = System.Enum.Parse<LotKind>(q[0]); var lot = g.City.Lots.Where(l => l.Kind == kind).ElementAt(q.Length > 1 ? int.Parse(q[1]) : 0); g.Clock.Advance((F(p[3]) - 1.5f - g.Clock.Hour + 48) % 24); g.Society.Tick(g.Clock.Total, g.Society.People.Count); for (int i = 0; i < 50; i++) { g.Clock.Advance(.03f); g.Society.Tick(g.Clock.Total, g.Society.People.Count); } g.Clock.Hour = F(p[3]);
                    if (!g.Inn.Enter(lot, int.Parse(p[9]))) GD.Print("VUE fermé ", lot.Name); else { Vector3 L(string s) { var v = s.Split(' ').Select(F).ToArray(); return g.Inn.Now.ToGlobal(new Vector3(v[0], v[1], v[2])); } from = L(p[10]); to = L(p[11]); g.Player.Look.Visible = own; if (own && p[12] != "me") Stage(p[12], g.Player.Pos); GD.Print($"VUE {p[0]} {lot.Name} : {g.Inn.Now.People.Count(a => a.Who != null)} habitants, {g.Inn.Now.People.Count} personnes, {g.Inn.Now.Spots.Count} actions, {g.Inn.Now.Chairs.Count} places"); }
                }
                // Parc : « cars:id,id… » ; écart ; cap. Des véhicules côte à côte, couleurs successives.
                if (extra.StartsWith("cars:"))
                {
                    var ids = extra[5..].Split(','); float gap = p.Length > 8 ? F(p[8]) : 3, yaw = p.Length > 9 ? F(p[9]) : 30; var side = (to - from).Cross(Vector3.Up); side.Y = 0; side = side.Normalized(); g.Player.Look.Visible = false; for (int i = 0; i < ids.Length; i++) { var q = ids[i].Split('/'); var at = U.P(to + side * (i - (ids.Length - 1) * .5f) * gap); int hue = q.Length > 1 ? int.Parse(q[1]) : i + 1; var v = Catalog.Vehicle(q[0]).Class == VehicleClass.Boat ? g.Population.Boat(hue, at, q[0]) : g.Population.Spawn(q[0], hue, at, yaw); if (v.IsBoat) v.Basis = new Basis(Vector3.Up, -Mathf.DegToRad(yaw)); props.Add(v); g.Population.Adopt(v); if (q.Length > 2 && q[2] != "") v.Crew(int.Parse(q[2])); if (q.Length > 3) v.Fit(Recipe(v.Stock, q[3])); } g.Player.Teleport(from + (from - to).Normalized() * 8);
                }
                // Troupe : « cast » ; geste ; premier numéro ; rangée(s). Des habitants alignés face à la caméra.
                if (extra == "cast")
                {
                    float gy = U.GroundY(U.P(to)); from.Y += gy; to.Y += gy; cam.LookAtFromPosition(from, to); int first = p.Length > 9 ? int.Parse(p[9]) : 0, count = p.Length > 10 ? int.Parse(p[10]) : 8, per = p.Length > 11 ? int.Parse(p[11]) : 8; float gap = p.Length > 12 ? F(p[12]) : .95f, turn = p.Length > 13 ? F(p[13]) : 0; var back = from - to; back.Y = 0; back = back.Normalized(); var side = Vector3.Up.Cross(back); var moves = p[8].StartsWith("clip:") ? p[8][5..].Split(',') : null;
                    g.Player.Teleport(from + back * 6); for (int i = 0; i < count; i++)
                    {
                        var h = Human.Create(this); props.Add(h); if (first <= -100) h.WearBather(i - first - 100); else if (first < -50) { var q = new Rng(i * 97 - first * 13); var m = Self.Clean(null); foreach (var r in Self.Rows) m[(int)r.Id] = r.Id is Trait.Hat && first < -60 ? 0 : q.Range(0, r.Count); h.WearMe(Self.Clean(m)); } else if (first < 0) h.WearOutfit(Catalog.Outfits[i % Catalog.Outfits.Length], first < -1 ? i : 0); else h.Wear(g.Society.People[first + i]); if (moves != null) h.Force = moves[i % moves.Length]; else { h.Pose = System.Enum.Parse<Pose>(p[8].Split('@')[0]); if (p[8].Contains('@')) h.Speed = F(p[8].Split('@')[1]); if (turn == 0) h.Watch = from; }
                        var at = to + side * ((i % per) - (per - 1) * .5f) * gap - back * (i / per) * 1.6f; at.Y = U.GroundY(U.P(at)); h.GlobalPosition = at; h.GlobalBasis = new Basis(Vector3.Up, Mathf.Atan2(-back.X, -back.Z) + Mathf.DegToRad(turn)); h.ResetPhysicsInterpolation(); h.Settle(1.3f + i * .37f);
                    }
                }
                // Séquence : « film » ; scène ; instants en secondes (séparés par des virgules). La caméra reste où la vue la place, relative au véhicule si la scène en a un.
                if (extra == "film")
                {
                    var times = p[9].Split(',').Select(F).ToArray(); var aim = Scene(p[8], me); double began = g.LightTime; cam.Fov = p[6] != "" ? F(p[6]) : 50; cam.MakeCurrent(); int shot = 0; g.Clock.Hour = F(p[3]); while (shot < times.Length)
                    {
                        var c = aim(); cam.LookAtFromPosition(c.eye, c.at); bool now = g.LightTime - began >= times[shot]; GetViewport().Scaling3DScale = 1; RenderingServer.RenderLoopEnabled = now; if (now) { GetTree().Paused = true; yield return 0; yield return 0; } else { yield return 0; continue; } GetTree().Paused = false; DirAccess.MakeDirRecursiveAbsolute("user://shots"); GetViewport().GetTexture().GetImage().SavePng($"user://shots/{p[0]}_{shot}.png"); GD.Print($"VUE {p[0]}_{shot} t={g.LightTime - began:0.00} {g.Boarding.Stage}"); shot++;
                    }
                    g.Boarding.Finish(); continue; /* le dessin reste coupé jusqu'à la prochaine image utile */
                }
                // Interface : « hud » ; scène (walk, drive, job, wanted, hurt, pause, settings, map, shop, clothes, talk, card, done, news). La vue est celle du joueur.
                bool hud = extra == "hud" || own; if (hud && !own) Stage(p[8], me);
                cam.LookAtFromPosition(from, to); cam.Fov = p.Length > 6 && p[6] != "" ? F(p[6]) : 62; if (p.Length > 10 && p[10] == "eye" && props.OfType<Vehicle>().FirstOrDefault() is { } ride) { ride.SetInterior(true); cam.GlobalTransform = new Transform3D(ride.GlobalBasis.Orthonormalized() * U.Eul(2, p.Length > 11 ? F(p[11]) : 0), ride.GlobalTransform * ride.Eye.Position); cam.Fov = 72; cam.Near = .12f; } cam.MakeCurrent(); cam.Far = g.Cam.Far;
                int frames = extra == "people" ? 100 : extra == "cast" ? 7 : inside && !own ? 16 : hud ? 24 : 12; while (frames-- > 0) { RenderingServer.RenderLoopEnabled = frames < 6; GetViewport().Scaling3DScale = frames > 0 ? .25f : 1; if (OS.HasEnvironment("STUDIO_FLAT")) { GetViewport().DebugDraw = Viewport.DebugDrawEnum.Unshaded; g.Env.E.TonemapMode = Godot.Environment.ToneMapper.Linear; g.Env.E.TonemapExposure = 1; } g.Clock.Hour = F(p[3]); g.Hud.Visible = hud; if (hud) { g.Cam.MakeCurrent(); g.Cam.Yaw = g.Player.Heading; } else cam.MakeCurrent(); if (OS.HasEnvironment("STUDIO_TIME")) GD.Print("image ", frames, " à ", Time.GetTicksMsec(), " ms"); yield return 0; }
                DirAccess.MakeDirRecursiveAbsolute("user://shots"); GetViewport().GetTexture().GetImage().SavePng("user://shots/" + p[0] + ".png"); RenderingServer.RenderLoopEnabled = OS.HasEnvironment("STUDIO_COST");
                if (OS.HasEnvironment("STUDIO_WEIGHT"))
                {   // Triangles par famille de maillages, pour savoir quoi alléger.
                    var sum = new Dictionary<string, (long, int)>(); void Walk(Node n) { if (n is MeshInstance3D { Mesh: ArrayMesh a } mi) { long t = 0; for (int i = 0; i < a.GetSurfaceCount(); i++) t += a.SurfaceGetArrayIndexLen(i) / 3; string key = (n.GetParent() is MeshInstance3D ? "Near" : "") + new string(n.Name.ToString().TakeWhile(char.IsLetter).ToArray()) + (n.Name.ToString().StartsWith("Detail") ? n.Name.ToString()[6..] : ""); bool on = mi.IsVisibleInTree() && (mi.VisibilityRangeEnd <= 0 || (mi.GlobalTransform * mi.GetAabb().GetCenter()).DistanceTo(cam.GlobalPosition) < mi.VisibilityRangeEnd); if (on) { sum.TryGetValue(key, out var v); sum[key] = (v.Item1 + t, v.Item2 + 1); } } foreach (var c in n.GetChildren()) Walk(c); }
                    Walk(g); foreach (var e in sum.OrderByDescending(e => e.Value.Item1).Take(14)) GD.Print($"  POIDS {p[0]} {e.Key} : {e.Value.Item1 / 1000}k triangles, {e.Value.Item2} maillages");
                }
                if (extra == "people") GD.Print($"VUE {p[0]} passants : {g.Population.Bodies.Count} corps, {g.Society.People.Count(c => (c.Travelling && !c.Driving || c.Outside) && P2.Distance(c.Position, me) < 95)} dehors à moins de 95 m, {g.Population.Traffic.Count} voitures ; {string.Join(", ", g.Population.Bodies.GroupBy(b => b.Who.Travelling ? "marche" : b.Who.Doing?.Id ?? "?").Select(k => k.Key + " " + k.Count()))}");
                if (OS.HasEnvironment("STUDIO_COUNT"))
                {   // Ce qui compose les appels de dessin : maillages dans le champ et à portée, par famille.
                    var sum = new Dictionary<string, (int n, int shade, long tris, long dark)>(); long Tris(Mesh m) { long t = 0; if (m is ArrayMesh a) for (int i = 0; i < a.GetSurfaceCount(); i++) t += (a.SurfaceGetArrayIndexLen(i) > 0 ? a.SurfaceGetArrayIndexLen(i) : a.SurfaceGetArrayLen(i)) / 3; return t; }; void Walk(Node n) { if (n is GeometryInstance3D mi && mi.IsVisibleInTree()) { var mid = mi.GlobalTransform * mi.GetAabb().GetCenter(); float far = mid.DistanceTo(cam.GlobalPosition), r = mi.GetAabb().Size.Length() * .5f; if ((mi.VisibilityRangeEnd <= 0 || far < mi.VisibilityRangeEnd) && far >= mi.VisibilityRangeBegin) { bool seen = r > far; foreach (var pl in cam.GetFrustum()) if (pl.DistanceTo(mid) > r) goto Out; seen = true; Out: string key = $"{mi.GetType().Name}/{new string(mi.Name.ToString().TakeWhile(char.IsLetter).ToArray())}<{mi.GetParent().GetType().Name}<{mi.GetParent().GetParent()?.GetType().Name}<{mi.GetParent().GetParent()?.GetParent()?.GetType().Name}"; int k = mi is MeshInstance3D { Mesh: { } me2 } ? me2.GetSurfaceCount() : 1; long w = mi is MeshInstance3D m3 ? Tris(m3.Mesh) : mi is MultiMeshInstance3D { Multimesh: { } mu } ? Tris(mu.Mesh) * (mu.VisibleInstanceCount < 0 ? mu.InstanceCount : mu.VisibleInstanceCount) : 0; sum.TryGetValue(key, out var v); sum[key] = (v.n + (seen ? k : 0), v.shade + (mi.CastShadow != GeometryInstance3D.ShadowCastingSetting.Off && far < 130 ? k : 0), v.tris + (seen ? w : 0), v.dark + (mi.CastShadow != GeometryInstance3D.ShadowCastingSetting.Off && far < 75 ? w : 0)); } } foreach (var c in n.GetChildren()) Walk(c); }
                    Walk(g); foreach (var e in sum.OrderByDescending(e => e.Value.tris + e.Value.dark).Take(16)) GD.Print($"  POIDS {p[0]} {e.Key} : {e.Value.n} dessins, {e.Value.shade} à l'ombre, {e.Value.tris / 1000}k triangles vus, {e.Value.dark / 1000}k à l'ombre");
                }
                if (OS.HasEnvironment("STUDIO_COST"))
                {   // Coût du dessin : ce que voit la caméra, ce que voit le soleil (ombres), et temps d'une image pleine résolution sur ce processeur.
                    var vr = GetViewport().GetViewportRid(); RenderingServer.ViewportSetMeasureRenderTime(vr, true); GetViewport().Scaling3DScale = 1; for (int i = 0; i < 2; i++) yield return 0; double cpu = 0, best = 1e9; ulong t0 = Time.GetTicksUsec(); const int Turns = 6;
                    for (int i = 0; i < Turns; i++) { yield return 0; ulong t1 = Time.GetTicksUsec(); best = System.Math.Min(best, (t1 - t0) / 1000.0); t0 = t1; cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(vr) + RenderingServer.GetFrameSetupTimeCpu(); }
                    long I(RenderingServer.ViewportRenderInfoType t, RenderingServer.ViewportRenderInfo i) => RenderingServer.ViewportGetRenderInfo(vr, t, i); string Of(RenderingServer.ViewportRenderInfoType t) => $"{I(t, RenderingServer.ViewportRenderInfo.ObjectsInFrame)} objets, {I(t, RenderingServer.ViewportRenderInfo.DrawCallsInFrame)} dessins, {I(t, RenderingServer.ViewportRenderInfo.PrimitivesInFrame) / 1000}k triangles";
                    GD.Print($"VUE {p[0]} COÛT caméra : {Of(RenderingServer.ViewportRenderInfoType.Visible)} ; ombres : {Of(RenderingServer.ViewportRenderInfoType.Shadow)} ; image {best:0} ms, préparation {cpu / Turns:0.0} ms");
                }
                double M(Performance.Monitor m) => Performance.GetMonitor(m); GD.Print($"VUE {p[0]} ({Time.GetTicksMsec() / 1000} s) : {M(Performance.Monitor.RenderTotalDrawCallsInFrame):0} dessins, {M(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1000:0}k triangles, textures {M(Performance.Monitor.RenderTextureMemUsed) / 1e6:0} Mo, tampons {M(Performance.Monitor.RenderBufferMemUsed) / 1e6:0} Mo");
            }
        }
    }
}
