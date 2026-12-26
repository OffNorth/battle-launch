using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Genres de contrats. L'ordre voyage sur le réseau : n'ajouter qu'à la fin.</summary>
    public enum Gig { Bank, Casino, Boost, Getaway, Convoy, Courier, Escape, Street, Circuit, Drag, Touge, Sprint, TeamRace, Endurance, TimeAttack, DriftJam, DriftTeam, DriftBattle, Tournament, Custom }
    public enum Role { Leader, Driver, Tech, Support, Escape }
    /// <summary>Ce qu'il faut faire : s'y rendre, y travailler, ramasser, amener un véhicule, semer la police, passer des portes, glisser.</summary>
    public enum Do { Reach, Work, Take, Bring, Evade, Race, Drift }

    public sealed class Goal
    {
        public Do Kind; public string Text = "", Puzzle, Car; public P2 At; public float Y = float.NaN, Radius = 14, Need = 1; public int Role = -1, Laps = 1, Lot = -1; public bool Each, Cargo; public VehicleClass? Class; public P2[] Gates; public P2[] From; /// <summary>Route suivie par la course, pour la grille et pour écarter la circulation.</summary>
        public Road Road;
        /// <summary>À l'intérieur d'un bâtiment (la pièce est montée au-dessus de l'immeuble).</summary>
        public bool Inside => !float.IsNaN(Y);
    }
    public sealed class Stage
    {
        public readonly List<Goal> Goals = new List<Goal>(); public float Time; public string Line = ""; /// <summary>L'alarme sonne ; départ en grille ; la durée écoulée termine l'étape au lieu de la perdre ; classement au meilleur tour ; manche courue seulement en cas d'égalité.</summary>
        public bool Alarm, Grid, Lasts, ByLap, Decider; public bool Versus { get { foreach (var g in Goals) if (g.Kind == Do.Race || g.Kind == Do.Drift) return true; return false; } }
    }
    public sealed class GigInfo { public Gig Id; public string Name, Brief, Fail; public int Min, Best, Max, Pay; public bool Crew; public string Group; }

    /// <summary>Un contrat précis : genre, graine, difficulté et approche donnent toujours les mêmes étapes, sur le serveur comme sur chaque téléphone.</summary>
    public sealed class Contract
    {
        public GigInfo Info; public Gig Gig; public int Seed, Level, Way; public string Title = "", Brief = ""; public bool Teams, Night; public P2 Meet; public Lot Lot; public readonly List<Stage> Stages = new List<Stage>(); public int Pay; public int Lives => new[] { 6, 4, 3, 2 }[Level];
        public static readonly string[] Levels = { "Easy", "Normal", "Hard", "Expert" }, Ways = { "Quiet", "Bluff", "Loud" }, WayNotes = { "Cut the alarm first. Slow, but nobody runs.", "Walk in as inspectors. The leader keeps them talking.", "No subtlety. The constables come at once." }, RoleNames = { "Team leader", "Driver", "Technical specialist", "Support", "Escape coordinator" }, RoleNotes = { "Handles the staff and calls the shots", "Brings the car and gets everyone out", "Opens what is locked", "Cameras, lookout and bags", "Prepares the way out" };
        public static readonly float[] Worth = { 1, 1.5f, 2.1f, 3 };
        static GigInfo I(Gig g, string group, bool crew, int min, int best, int pay, string name, string brief, string fail) => new GigInfo { Id = g, Group = group, Crew = crew, Min = min, Best = best, Max = 8, Pay = pay, Name = name, Brief = brief, Fail = fail };
        public static readonly GigInfo[] All =
        {
            I(Gig.Bank, "Heists", true, 2, 4, 24000, "Bank Job", "Get in, open the vault, fill the bags and vanish. Everyone has a part to play.", "Out of time, or too many of you taken down."),
            I(Gig.Casino, "Heists", true, 2, 5, 38000, "House Money", "The Golden Heron counts its takings once a night. Be there when it does.", "Out of time, or too many of you taken down."),
            I(Gig.Boost, "Heists", true, 2, 3, 14000, "Showroom Run", "Four rare cars are parked behind one gate. Drive them to the harbor without a scratch.", "A car is wrecked, or time runs out."),
            I(Gig.Getaway, "Crew jobs", true, 2, 3, 9000, "Getaway", "Pick up the crew, thread the city and lose the constables together.", "Out of time, or too many of you taken down."),
            I(Gig.Convoy, "Crew jobs", true, 2, 4, 13000, "Convoy", "One truck, a crooked patrol that wants it, and you in between.", "The truck is wrecked, or time runs out."),
            I(Gig.Courier, "Crew jobs", true, 2, 3, 7000, "Rush Orders", "Parcels all over town, one van, one deadline. Split up.", "Time runs out."),
            I(Gig.Escape, "Crew jobs", true, 2, 4, 8000, "Everyone Out", "The constables have the whole crew's names. Nobody gets left behind.", "Out of time, or too many of you taken down."),
            I(Gig.Street, "Races", false, 2, 4, 3000, "Street Race", "City streets, open traffic, first one home.", "Time runs out."),
            I(Gig.Circuit, "Races", false, 2, 6, 3600, "Circuit Race", "Clean laps at Cape Speedway.", "Time runs out."),
            I(Gig.Drag, "Races", false, 2, 2, 1800, "Drag Race", "A straight line and a light. Nothing to hide behind.", "Time runs out."),
            I(Gig.Touge, "Races", false, 2, 2, 3200, "Touge", "Raven Pass after dark. Race up, race down. One win each? One last run decides it.", "Time runs out."),
            I(Gig.Sprint, "Races", false, 2, 4, 3400, "Point to Point", "From one side of the bay to the other. Any road will do.", "Time runs out."),
            I(Gig.TeamRace, "Races", false, 4, 6, 3800, "Team Race", "Two teams, one track. Every place counts.", "Time runs out."),
            I(Gig.Endurance, "Races", false, 2, 6, 7000, "Endurance", "Eight laps. Look after your tyres and your temper.", "Time runs out."),
            I(Gig.TimeAttack, "Races", false, 2, 4, 3000, "Time Attack", "Three laps of Ebisu Minami. Only your best one counts.", "Time runs out."),
            I(Gig.DriftJam, "Drift", false, 2, 5, 3000, "Drift Jam", "Two and a half minutes at Ebisu Minami. Highest score takes it.", "Nobody scores."),
            I(Gig.DriftTeam, "Drift", false, 4, 6, 3600, "Team Drift", "Two teams share the track. All points are added up.", "Nobody scores."),
            I(Gig.DriftBattle, "Drift", false, 2, 2, 3400, "Tandem Battle", "Two rounds, door to door. Close pays more.", "Nobody scores."),
            I(Gig.Tournament, "Special", false, 2, 6, 12000, "Bay Cup", "Drag, circuit and drift, back to back. Points decide.", "Time runs out."),
            I(Gig.Custom, "Special", false, 2, 4, 2600, "Custom Race", "A route drawn by the host.", "Time runs out."),
        };
        public static GigInfo Of(Gig g) => All[(int)g];
        /// <summary>Largeur utile de l'intérieur : point de la pièce (x à droite en regardant la porte depuis le fond, z vers la rue) dans la ville.</summary>
        public static P2 Within(Lot l, float x, float z) => l.Center + new P2(-l.Front.Z, l.Front.X) * x + l.Front * z; public const float Lift = 300;
        public static float FloorY(Lot l, int floor = 0) => l.Y + Lift + floor * 12;

        public static Contract Make(City c, Gig gig, int seed, int level, int way, P2[] custom = null)
        {
            var k = new Contract { Info = Of(gig), Gig = gig, Seed = seed, Level = Math.Max(0, Math.Min(3, level)), Way = Math.Max(0, Math.Min(2, way)) }; var r = new Rng(seed * 31 + (int)gig); k.Title = k.Info.Name; k.Brief = k.Info.Brief; k.Pay = (int)(k.Info.Pay * Worth[k.Level]); float slack = new[] { 1.5f, 1.2f, 1, .86f }[k.Level], hard = new[] { .8f, 1, 1.2f, 1.45f }[k.Level];
            Stage St(float time, string line, bool alarm, params Goal[] g) { var s = new Stage { Time = time <= 0 ? 0 : (float)Math.Ceiling(time * slack / 5) * 5, Line = line, Alarm = alarm }; s.Goals.AddRange(g); k.Stages.Add(s); return s; }
            List<Lot> Lots(LotKind q) => c.Lots.FindAll(l => l.Kind == q); Lot Some(params LotKind[] q) => r.Pick(c.Lots.FindAll(l => Array.IndexOf(q, l.Kind) >= 0 && !l.Open));
            Lot Far(P2 from, float min, float max, params LotKind[] q) { var a = c.Lots.FindAll(l => Array.IndexOf(q, l.Kind) >= 0 && !l.Open && P2.Distance(l.Curb, from) > min && P2.Distance(l.Curb, from) < max); return a.Count > 0 ? r.Pick(a) : c.Nearest(q[0], from); }
            Goal Each(Lot l, string t, float rad = 45) => new Goal { Kind = Do.Reach, At = l.Curb, Radius = rad, Text = t, Each = true }; Goal Car(Lot l, string t, int role, VehicleClass? cls = null) => new Goal { Kind = Do.Bring, At = l.Stop, Radius = l.Reach + 10, Role = role, Text = t, Class = cls };
            Goal In(Lot l, float x, float z, Do kind, int role, float need, string t, string puzzle = null, float rad = 1.9f) => new Goal { Kind = kind, At = Within(l, x, z), Y = FloorY(l), Lot = l.Id, Radius = rad, Role = role, Need = need * (kind == Do.Work ? hard : 1), Text = t, Puzzle = puzzle }; Goal Lose(P2 from, float sec) => new Goal { Kind = Do.Evade, At = from, Radius = 260, Need = sec * hard, Text = "Lose the constables, all of you" };
            float Way2(P2 a, P2 b) => Routes.Drive(a, b).Length;

            switch (gig)
            {
                case Gig.Bank: case Gig.Casino:
                {
                    bool bank = gig == Gig.Bank; var l = k.Lot = bank ? r.Pick(Lots(LotKind.Bank)) : Lots(LotKind.Casino)[0]; k.Title += ": " + l.Name; k.Meet = l.Curb; var hide = Far(l.Curb, 700, 2600, LotKind.Warehouse, LotKind.Garage, LotKind.Factory); var (lob, box, desk, gate, safe) = bank ? (new P2(0, 1.4f), new P2(-7.2f, -1.4f), new P2(5.1f, 3.8f), new P2(5.2f, -4f), new P2(5, -6.1f)) : (new P2(0, 7), new P2(-12.1f, -4), new P2(-.9f, -13.8f), new P2(4.6f, -13), new P2(5.8f, -13));
                    St(420, bank ? "Take your places. We go in together." : "Look rich. We go in together.", false, Each(l, "Meet at " + l.Name), Car(l, "Park the getaway car outside", (int)Core.Role.Driver)); string staff = bank ? "manager" : "pit boss";
                    if (k.Way == 0) St(150, "Cameras are blind. Nobody saw a thing.", false, In(l, box.X, box.Z, Do.Work, 2, 9, "Cut the alarm at the wall box", "wires"), In(l, desk.X, desk.Z, Do.Work, 3, 8, bank ? "Loop the cameras from the desk" : "Loop the cameras by the elevator", "memory"));
                    else if (k.Way == 1) St(150, "They bought it. Move.", false, In(l, lob.X, lob.Z, Do.Work, 0, 14, $"Keep the {staff} talking in the lobby"), In(l, desk.X, desk.Z, Do.Work, 2, 8, "Copy the key card", "memory"));
                    else St(60, "Lobby is ours. Clock is running!", true, In(l, lob.X, lob.Z, Do.Work, 0, 6, "Take control of the lobby"), In(l, box.X, box.Z, Do.Work, 3, 5, "Block the shutters open", "wires"));
                    St(140, "Cage is open.", k.Way == 2, In(l, gate.X, gate.Z, Do.Work, 2, 10, bank ? "Open the cage" : "Open the cashier's cage", "dial"), In(l, lob.X, lob.Z, Do.Work, 0, 7, "Watch the lobby"));
                    if (bank) St(150, "There it is. Fill the bags!", k.Way == 2, In(l, safe.X, safe.Z, Do.Work, 2, 13, "Crack the vault", "dial")); St(75, "Alarm! Everybody out!", true, In(l, safe.X, safe.Z, Do.Take, -1, 26, "Bag the money. More hands, more bags", null, 2.4f)); St(0, "We're clear. Get to the drop.", true, Lose(l.Curb, 6)); St(60 + Way2(l.Curb, hide.Curb) / 7, "That's the last of it. Nice work.", false, Each(hide, "Regroup at " + hide.Name, 30)); break;
                }
                case Gig.Boost:
                {
                    var l = k.Lot = r.Pick(c.Lots.FindAll(x => x.Kind == LotKind.Dealership)); var port = c.Nearest(LotKind.Warehouse, Map.Harbor.Center); k.Meet = l.Curb; St(300, "One gate. Four sets of keys.", false, Each(l, "Meet at " + l.Name)); St(90, "They're ours. Go, go!", false, new Goal { Kind = Do.Work, At = l.Door, Radius = 4, Role = 2, Need = 9 * hard, Text = "Open the lot", Puzzle = "wires" }, new Goal { Kind = Do.Work, At = l.Curb, Radius = 12, Role = 3, Need = 7 * hard, Text = "Keep an eye on the street" });
                    var from = new P2[8]; for (int i = 0; i < 8; i++) { float s = l.S + (i - 3.5f) * 9; s = Math.Max(l.Road.TrimA + 6, Math.Min(l.Road.Length - l.Road.TrimB - 6, s)); from[i] = l.Road.At(s, l.Side * (l.Road.Half - 1.6f)); } St(70 + Way2(l.Curb, port.Curb) / 9.5f, "Not a scratch. The buyer is smiling.", true, new Goal { Kind = Do.Bring, Each = true, Cargo = true, At = port.Stop, Radius = port.Reach + 24, Car = "kestrel", From = from, Text = "Drive your car to " + port.Name }); St(0, "Nobody followed us. Paid in full.", true, Lose(port.Curb, 5)).Goals[0].Radius = 0; break;
                }
                case Gig.Getaway:
                {
                    var l = k.Lot = Some(LotKind.Tower, LotKind.Mall, LotKind.Museum, LotKind.Hotel); k.Meet = l.Curb; St(300, "Doors open. Engines running.", false, Each(l, "Meet at " + l.Name), Car(l, "Bring a car with free seats", 1)); var a = Far(l.Curb, 500, 1500, LotKind.Gas, LotKind.Garage, LotKind.Market); var b = Far(a.Curb, 600, 2200, LotKind.Farm, LotKind.Warehouse, LotKind.Factory); St(40 + Way2(l.Curb, a.Curb) / 9, "Plates changed. Again!", true, Each(a, "Swap the plates at " + a.Name, 26)); St(0, "They lost us.", true, Lose(a.Curb, 8)); St(50 + Way2(a.Curb, b.Curb) / 8, "Home. Engines off.", false, Each(b, "Lie low at " + b.Name, 30)); break;
                }
                case Gig.Convoy:
                {
                    var l = k.Lot = c.Nearest(LotKind.Warehouse, Map.Harbor.Center + new P2(r.Range(-300, 300), r.Range(-300, 300))); var b = Far(l.Curb, 1300, 4000, LotKind.Farm, LotKind.Hospital, LotKind.Factory, LotKind.Mall); var mid = Far((l.Curb + b.Curb) * .5f, 0, 900, LotKind.Gas, LotKind.Market, LotKind.Garage); k.Meet = l.Curb; Goal Truck(Lot to, string t, bool spawn) => new Goal { Kind = Do.Bring, At = to.Stop, Radius = to.Reach + 14, Role = 1, Class = VehicleClass.Truck, Cargo = true, Car = "mule", From = spawn ? new[] { l.Stop } : null, Text = t };
                    St(300, "Loaded. Stay close to the truck.", false, Each(l, "Meet at " + l.Name)); St(60 + Way2(l.Curb, mid.Curb) / 8, "Halfway. They know the route now.", false, Truck(mid, "Bring the truck to " + mid.Name, true), Each(mid, "Escort it to " + mid.Name, 60)); St(80 + Way2(mid.Curb, b.Curb) / 7, "Delivered. All of it.", true, Truck(b, "Bring the truck to " + b.Name, false), Each(b, "Keep them off the truck", 80)); break;
                }
                case Gig.Courier:
                {
                    var l = k.Lot = Some(LotKind.Market, LotKind.Mall); k.Meet = l.Curb; St(300, "Four addresses. Split up.", false, Each(l, "Meet at " + l.Name)); int n = 3 + k.Level; var g = new List<Goal>(); var used = new List<Lot> { l }; float far = 0; for (int i = 0; i < n; i++) { Lot q = null; for (int t = 0; t < 40 && (q == null || used.Contains(q)); t++) q = Far(l.Curb, 250, 1500, LotKind.Cafe, LotKind.Clothes, LotKind.School, LotKind.Restaurant, LotKind.Office); used.Add(q); far = Math.Max(far, Way2(l.Curb, q.Curb)); g.Add(new Goal { Kind = Do.Work, At = q.Curb, Radius = 7, Need = 2.5f, Text = "Parcel at " + q.Name }); }
                    var to = Far(l.Curb, 600, 1800, LotKind.Hospital, LotKind.Tower, LotKind.Stadium); St(60 + far * n / 2 / 9, "All picked up. Bring them home.", false, g.ToArray()); St(60 + far * 1.6f / 8, "Signed for. Good crew.", false, Each(to, "Everyone to " + to.Name, 32)); break;
                }
                case Gig.Escape: { var l = k.Lot = Some(LotKind.Museum, LotKind.Tower, LotKind.Hotel, LotKind.Cinema); k.Meet = l.Curb; St(240, "They have our names. Run!", false, Each(l, "Meet at " + l.Name)); St(0, "That's the first wave.", true, Lose(l.Curb, 6)); var b = Far(l.Curb, 1200, 4000, LotKind.Farm, LotKind.Factory, LotKind.Gas); St(60 + Way2(l.Curb, b.Curb) / 8.5f, "Someone talked. More of them!", false, Each(b, "Regroup at " + b.Name, 30)); St(0, "Not a siren left. Everyone's out.", true, Lose(b.Curb, 10)); break; }
                case Gig.DriftJam: case Gig.DriftTeam: Skid(150, "Time! Judges are counting."); k.Teams = gig == Gig.DriftTeam; break;
                case Gig.DriftBattle: Skid(80, "Round one in the books."); Skid(80, "What a battle."); break;
                case Gig.Tournament: Strip("Drag done. On to the speedway."); Loop(Map.Lap, 0, 2, "Circuit done. Last one: drift."); Skid(100, "That's the cup!"); break;
                case Gig.Drag: Strip("What a run."); break;
                case Gig.Circuit: case Gig.TeamRace: Loop(Map.Lap, 0, 2 + k.Level, "Checkered flag!"); k.Teams = gig == Gig.TeamRace; break;
                case Gig.Endurance: Loop(Map.Lap, 0, 8, "Eight laps. Respect."); break;
                case Gig.TimeAttack: Loop(Map.Minami, Map.MinamiLine, 3, "Clocks stopped.").ByLap = true; break;
                case Gig.Touge: Hill(true, "Top of the pass. Turn around."); Hill(false, "Down in one piece."); Hill(true, "That settles it.").Decider = true; k.Title += ": Raven Pass"; k.Night = true; break;
                case Gig.Sprint: { var a = Some(LotKind.Gas, LotKind.Garage, LotKind.Dealership); var b = Far(a.Curb, 1800, 6000, LotKind.Farm, LotKind.Factory, LotKind.Stadium, LotKind.Villa, LotKind.Hospital); k.Title += ": " + b.Name; Run(Trail(a.Stop, b.Stop), 1, "First ones home."); break; }
                case Gig.Street: { var a = Some(LotKind.Nightclub, LotKind.Cinema, LotKind.Mall, LotKind.Gas); var pts = new List<P2>(); var at = a.Stop; for (int i = 0; i < 3 + k.Level; i++) { var q = Far(at, 350, 1100, LotKind.Gas, LotKind.Cafe, LotKind.Office, LotKind.Tower, LotKind.Restaurant, LotKind.Garage); var leg = Trail(at, q.Stop); if (pts.Count > 0) pts.RemoveAt(pts.Count - 1); pts.AddRange(leg); at = q.Stop; } Run(pts.ToArray(), 1, "Street's yours."); break; }
                case Gig.Custom: { var p = custom != null && custom.Length >= 2 ? custom : Trail(City.Start, c.Nearest(LotKind.Gas, City.Start).Stop); Run(p, 1, "Route complete."); break; }
            }
            return k;

            Stage Run(P2[] p, int laps, string line) { float far = 0; for (int i = 1; i < p.Length; i++) far += P2.Distance(p[i - 1], p[i]); if (k.Stages.Count == 0) k.Meet = p[0]; var s = St(40 + far * laps / 9, line, false, new Goal { Kind = Do.Race, Gates = p, At = p[0], Laps = laps, Radius = 15, Text = laps > 1 ? $"{laps} laps" : "First to the finish" }); s.Grid = true; return s; }
            // Portes serrées : impossible de couper d'un lacet à l'autre.
            Stage Hill(bool climb, string line) { var road = climb ? Map.RavenUp : Map.RavenDown; float a = Map.RavenGrid, b = road.Length - Map.RavenRun; int n = (int)((b - a) / 45); var p = new P2[n + 1]; for (int i = 0; i <= n; i++) p[i] = road.At(a + (b - a) * i / n); var s = Run(p, 1, line); s.Goals[0].Road = road; s.Goals[0].Text = climb ? "First to the top" : "First to the bottom"; return s; }
            Stage Loop(Road road, float line, int laps, string say) { int n = Math.Max(5, (int)(road.Length / 95)); var p = new P2[n]; for (int i = 0; i < n; i++) p[i] = road.At(Map.Wrap(line + i * road.Length / n, road.Length)); return Run(p, laps, say); }
            void Strip(string line) { Road best = null; float at = 0, bend = 1e9f; foreach (var q in Map.Roads) { if (q.Class == RoadClass.Ramp || q.Half < 5) continue; for (float s = q.TrimA + 10; s + 430 < q.Length - q.TrimB - 60; s += 30) { var a = q.At(s); var m = q.At(s + 215); var b = q.At(s + 430); float e = P2.Distance(m, (a + b) * .5f); bool flat = true; for (float d = 0; d <= 430 && flat; d += 6) flat = !q.Bridge(s + d); /* le départ se prend au sol : jamais sur un pont */ if (flat && e < bend) { bend = e; best = q; at = s; } } } if (best == null) { best = Map.Motorway; at = 200; } var p = new P2[5]; float mid = best.Class == RoadClass.Highway ? (best.Lane(0) + best.Lane(1)) * .5f : 0; /* pas sur le muret central */ for (int i = 0; i < 5; i++) p[i] = best.At(at + i * 100.6f, mid); Run(p, 1, line); }
            void Skid(float time, string line) { k.Meet = k.Stages.Count == 0 ? Map.Minami.At(Map.MinamiLine) : k.Meet; k.Stages.Add(new Stage { Time = time, Lasts = true, Grid = true, Line = line, Goals = { new Goal { Kind = Do.Drift, At = Map.Minami.At(Map.MinamiLine), Radius = 230, Need = 0, Text = "Score as many drift points as you can" } } }); }
            P2[] Trail(P2 a, P2 b) { var t = Routes.Drive(a, b).Points; var p = new List<P2> { t[0] }; float run = 0; for (int i = 1; i < t.Count; i++) { run += P2.Distance(t[i - 1], t[i]); if (run > 120 || i == t.Count - 1) { p.Add(t[i]); run = 0; } } return p.ToArray(); }
        }
    }
}
