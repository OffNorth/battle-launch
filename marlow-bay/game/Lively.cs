using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Réflexes et petites habitudes des passants : s'écarter d'une voiture qui fonce, lever les mains devant une arme, râler quand on les bouscule,
    /// s'attrouper autour d'un accident, ouvrir un parapluie, suivre des yeux ce qui passe vite, saluer de la main ceux qu'ils apprécient.
    /// </summary>
    public sealed partial class Body
    {
        float leap, raised, bump, gawk, hail, gaze; Vector3 aside, scene; int part; Vehicle passing; MeshInstance3D brolly; static ArrayMesh[] brollies; bool shade, armsUp;
        static readonly string[] Dodged = { "Whoa!", "Watch where you're going!", "Are you out of your mind?!", "Hey! Slow down!" }, Begging = { "Don't shoot! Please!", "Okay, okay! Take it easy!", "I don't want any trouble!" }, Bumped = { "Watch it!", "Excuse you!", "Hey, mind the elbows!", "Oh! Sorry." };
        static readonly People.Hold Up = new() { L = new Vector3(-.36f, 1.76f, -.14f), R = new Vector3(.36f, 1.76f, -.14f) }, Handle = new() { R = new Vector3(.2f, 1.2f, -.24f) };
        public bool Startled => leap > 0 || raised > 0; public bool Watching => gawk > 0; public bool Sheltered => shade;
        void Reset2() { leap = raised = bump = gawk = hail = gaze = 0; passing = null; armsUp = false; look.Hands = null; look.Force = null; Shelter(false); }
        /// <summary>Quelque chose se passe là : cette personne s'approche et regarde.</summary>
        public bool Gather(Vector3 at, float time, int place, string line) { if (Busy || helping != null || gawk > 0 || Who.Hold != 0 || Startled) return false; scene = at; gawk = time; part = place; if (line != null) Say(line); return true; }
        void Shelter(bool on)
        {
            if (shade == on) return; shade = on; if (on && brolly == null) AddChild(brolly = new MeshInstance3D { VisibilityRangeEnd = 110 }); if (brolly != null) { brolly.Visible = on; if (on) { brollies ??= new[] { Brolly(0x24323A, 0x24323A), Brolly(0xB8433A, 0xE8E1D0), Brolly(0x2F6F73, 0x2F6F73), Brolly(0xE0A030, 0x24323A) }; brolly.Mesh = brollies[Who.Id % 4]; brolly.Position = new Vector3(.2f, .02f, -.24f); } } if (!on && look.Hands == Handle) look.Hands = null;
        }
        static ArrayMesh Brolly(int a, int b)
        {
            var k = new MeshKit(); k.Tube(new Vector3(0, 1.12f, 0), new Vector3(0, 2.18f, 0), .011f, .011f, 0x2A2D30, 5); for (int i = 0; i < 8; i++) { float p = i * Mathf.Tau / 8, q = p + Mathf.Tau / 8; var ink = new Ink(i % 2 == 0 ? a : b, Surf.Cotton, 1); Vector3 P(float g, float r, float y) => new(Mathf.Cos(g) * r, y, Mathf.Sin(g) * r); var top = new Vector3(0, 2.16f, 0); Vector3 m0 = P(p, .38f, 2.09f), m1 = P(q, .38f, 2.09f), e0 = P(p, .62f, 1.92f), e1 = P(q, .62f, 1.92f); k.Quad(top, m1, m0, top, ink); k.Quad(top, m0, m1, top, ink); k.Quad(m0, m1, e1, e0, ink); k.Quad(e0, e1, m1, m0, ink); } return k.Build();
        }
        /// <summary>Réflexes immédiats ; vrai si la personne est tout entière à ce qui lui arrive.</summary>
        bool React(float dt, Game g, Vector3 pos, Vector3 me)
        {
            var car = g.Player.Car; float near = pos.DistanceTo(me); hail -= dt; bool rain = g.Weather.Current is Weather.Rain or Weather.Storm; Shelter(rain && Who.Id % 5 < 3 && down <= 0 && flee <= 0 && raised <= 0 && Who.Now is not (Activity.Work or Activity.Exercise) && look.Pose is Pose.Move or Pose.Talk && shade | rain);
            if (shade && !armsUp) look.Hands = Handle;
            // Une voiture arrive droit dessus : un bond de côté, sauf pour les distraits.
            if (leap <= 0 && car != null && !car.IsAir && !car.IsBoat && car.Speed > 5.5f && near < 34 && Who.Id % 7 != 0 && down <= 0)
            {
                var v = car.LinearVelocity; v.Y = 0; float s = v.Length(); if (s > 4) { v /= s; var d = pos - car.GlobalPosition; d.Y = 0; float a = d.Dot(v), b = d.X * v.Z - d.Z * v.X; if (a > 0 && a < 2.5f + s * .95f && Mathf.Abs(b) < car.Spec.Width * .5f + .75f) { leap = .62f; aside = new Vector3(v.Z, 0, -v.X) * (b >= 0 ? 1 : -1); gawk = 0; helping = null; if (sayT < 1) Say(Dodged[(Who.Id + heard) % 4]); Who.Remember(MemoryKind.SawCrime, Citizen.PlayerId, g.Clock.Total); } }
            }
            if (leap > 0)
            {
                leap -= dt; var e = pos + Vector3.Up; if (!U.Ray(this, e, e + aside * .9f, U.World, out _)) { var p = pos + aside * 5.4f * Mathf.Clamp(leap / .4f, .25f, 1) * dt; p.Y = Mathf.Lerp(pos.Y, U.GroundY(p), Mathf.Min(1, dt * 12)); GlobalPosition = p; } look.Pose = Pose.Move; look.Speed = 4.6f; Face(aside, Mathf.Min(1, dt * 12)); if (leap <= 0) { look.Speed = 0; if (car != null) { danger = car.GlobalPosition; if (Who.Traits.Courage < .45f) flee = Mathf.Max(flee, 2.5f); } } return true;
            }
            // On la met en joue : elle lève les mains, puis s'enfuit dès que l'arme se détourne.
            bool aimed = car == null && g.Guns.Ready && near < 15 && down <= 0; if (aimed) { var d = pos + Vector3.Up * 1.2f - g.Cam.GlobalPosition; aimed = (-g.Cam.GlobalBasis.Z).AngleTo(d) < .16f; }
            if (aimed && raised <= 0 && flee <= 0) { Say(Begging[Who.Id % 3]); gawk = 0; Who.Remember(MemoryKind.SawCrime, Citizen.PlayerId, g.Clock.Total); } if (aimed && flee <= 0) raised = .9f;
            if (raised > 0) { raised -= dt; if (!armsUp) { armsUp = true; look.Hands = Up; } look.Pose = Pose.Move; look.Speed = 0; look.Act = null; look.Watch = me + Vector3.Up * 1.5f; Face(me - pos, Mathf.Min(1, dt * 7)); if (raised <= 0) { armsUp = false; look.Hands = null; danger = me; flee = 6; } return true; }
            // Bousculée par le joueur.
            if (bump > 0) { bump -= dt; look.Speed = 0; look.Pose = Pose.Move; if (bump <= 0) look.Force = null; return true; } if (car == null && near < .8f && g.Player.Speed > 3.6f && flee <= 0 && down <= 0 && Mathf.Abs(pos.Y - me.Y) < 1) { bump = .8f; Say(Bumped[Who.Id % 4]); Face(me - pos, .5f); look.Play("stagger", 1.15f, .12f); var o = pos - me; o.Y = 0; GlobalPosition = pos + o.Normalized() * .25f; return true; }
            if (gawk > 0 && flee <= 0 && down <= 0)
            {
                gawk -= dt; var from = pos - scene; from.Y = 0; float d = from.Length(), ring = 3.1f + part * .45f, a = part * 1.15f + 1; var goal = d > ring + 4 ? scene + from / d * ring : scene + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * ring; var to = goal - pos; to.Y = 0; float left = to.Length(); if (left > .4f && d > 1.8f) { to /= left; float s = Mathf.Min(left > 6 ? 3.2f : 1.6f, left / dt); var p = pos + to * s * dt; p.Y = Mathf.Lerp(pos.Y, U.GroundY(p), Mathf.Min(1, dt * 12)); GlobalPosition = p; Face(to, Mathf.Min(1, dt * 8)); look.Pose = Pose.Move; look.Speed = s; look.Act = null; }
                else { Face(scene - pos, Mathf.Min(1, dt * 5)); look.Speed = 0; look.Pose = part % 3 == 1 ? Pose.Phone : part % 3 == 0 ? Pose.Talk : Pose.Move; look.Act = part % 3 == 2 ? "look" : null; look.Watch = scene + Vector3.Up * .5f; } return true;
            }
            return false;
        }
        /// <summary>Regard attiré par un véhicule rapide, signe de la main à qui l'on aime bien.</summary>
        void Notice(float dt, Game g, Vector3 pos, float speed)
        {
            if ((gaze -= dt) <= 0) { gaze = .6f; passing = g.Population.Passing(U.P(pos), 20); } if (passing != null && IsInstanceValid(passing) && look.Watch == null) look.Watch = passing.GlobalPosition + Vector3.Up * .8f; if (hail > 0 && speed < .1f && !shade) { look.Pose = Pose.Wave; look.Act = null; }
        }
    }

    public sealed partial class Population
    {
        /// <summary>Le plus proche des véhicules qui passent vite.</summary>
        public Vehicle Passing(P2 p, float r) { Vehicle best = null; foreach (var v in near) { float d; if (v.Speed > 13 && (d = P2.Distance(v.Pos, p)) < r) { r = d; best = v; } } return best; }
        static readonly string[] Down1 = { "Are you alright? Can you hear me?", "Somebody call a doctor!", null, "Give them some air!", null }, Busted1 = { "What did they do?", null, "Looks like they got someone.", null, "Keep walking, nothing to see..." }, Smash1 = { "Did you see that?!", null, "Is anyone hurt?", null, null };
        /// <summary>Quelques passants s'approchent et regardent. `kind` : 0 quelqu'un à terre, 1 arrestation, 2 accident.</summary>
        public int Attract(Vector3 at, int kind, float time = 14) { int n = 0; var l = kind == 0 ? Down1 : kind == 1 ? Busted1 : Smash1; foreach (var b in Bodies) if (n < 5 && b.GlobalPosition.DistanceTo(at) is > 1.5f and < 45 && b.Gather(at, time - n * .7f, n, l[n])) n++; return n; }
        readonly List<Actor> staff = new(); Grounds here = (Grounds)(-1); public IReadOnlyList<Actor> Staff => staff;
        /// <summary>Gens attachés à un lieu : dockers, plaisanciers, mécaniciens, commissaires de piste, visiteurs. Ils n'existent que près du joueur.</summary>
        void Keepers()
        {
            staff.RemoveAll(a => !IsInstanceValid(a) || a.Finished); Field f = null; float best = 120; foreach (var x in Map.Fields) { if (!Posts.ContainsKey(x.Kind)) continue; float d = x.Edge(g.Player.Pos); if (d < best) { best = d; f = x; } } bool high = g.Player.Aboard is { IsAir: true } a1 && a1.Alt > 70;
            if (f == null || high || g.Quality.MaxPeople == 0) { if (staff.Count > 0 && (high || g.Quality.MaxPeople == 0 || !Posts.ContainsKey(here) || Array.Find(Map.Fields, x => x.Kind == here).Edge(g.Player.Pos) > 170)) { foreach (var a in staff) a.Finished = true; staff.Clear(); here = (Grounds)(-1); } return; }
            if (f.Kind == here) return; foreach (var a in staff) a.Finished = true; staff.Clear(); here = f.Kind; var posts = Posts[here]; int most = Mathf.Min(posts.Length, Mathf.Max(5, g.Quality.MaxPeople * 2 / 3)); for (int i = 0; i < most; i++) { var a = Cast(Actor.Create(g, 11 + (int)here * 31 + i * 5, false, null)); a.Staff(posts[i]); staff.Add(a); }
        }
        public sealed record Post(P2 A, P2 B, float Yaw, string Act, Job? Work, params string[] Lines) { /// <summary>Personnage invité, de 1 à 4.</summary>
            public int Star { get; init; } public Post(float x, float z, float yaw, string act, Job? job, params string[] lines) : this(new P2(x, z), new P2(x, z), yaw, act, job, lines) { } }
        static Post Walk(float x, float z, float x1, float z1, string act, Job? job, params string[] lines) => new(new P2(x, z), new P2(x1, z1), 0, act, job, lines);
        static readonly Dictionary<Grounds, Post[]> Posts = new()
        {
            [Grounds.Harbor] = new[] { new Post(2322, -352, 90, "direct", Job.Docker, "Bring it down slow!", "Two more on the left!"), new(2322, -290, 90, "direct", Job.Docker, "Easy, easy... Set it down.", "Hold it there!"), Walk(2316, -330, 2316, -262, "arms", Job.Docker, "Tide turns at six."), new(2137, -170, 180, "look", Job.Officer, "Mind the trucks on your way in.", "Papers in order?"), Walk(2224, -196, 2262, -196, "pick", Job.Worker, "One more pallet and I'm off."), new(2219, -194, 0, "fix", Job.Mechanic, "Hydraulics again..."), Walk(2150, -190, 2205, -196, "use", Job.Clerk, "Manifest says forty. I count thirty-nine."), new(2326, -224, 90, "talk", Job.Docker, "You ever sail on one of those?"), new(2327.2f, -223, 235, "talk", Job.Docker, "Once. Never again."), Walk(2300, -240, 2322, -240, "drink", Job.Docker) },
            [Grounds.Marina] = new[] { Walk(2310, 1842, 2380, 1842, "look", null, "Lovely day for a sail."), new Post(2296, 1788, 90, "fix", Job.Mechanic, "She'll float. Probably."), Walk(2296, 1770, 2296, 1920, "drink", null, "I could live on one of these."), new(2360, 1788.4f, 0, "pick", null, "Pass me that line, will you?"), new(2286, 1850, 90, "talk", null, "Is that one yours?"), new(2287.2f, 1851, 235, "talk", null, "I wish. I just clean it."), Walk(2310, 1896, 2390, 1896, "arms", Job.Docker, "Fuel dock closes at eight."), new(2284, 1880, 90, "phone", null, "I'm by the boats. Where are you?"), new(2270, 1868, 0, "drink", Job.Cook, "Fried clams, best on the coast."), Walk(2225, 1820, 2280, 1815, "look", null) },
            [Grounds.Circuit] = new[] { new Post(-212, -103, 180, "yes", Job.Clerk, "Race entries right here. Got a helmet?", "Three laps, no mercy."), new(-226, -148.5f, 180, "wave", Job.Worker, "Keep it on the grey bit!"), new(-370, -145.5f, 0, "fix", Job.Mechanic, "Who overheated this thing?"), new(-345, -145.5f, 0, "pick", Job.Mechanic, "Fresh tyres, coming up."), new(-321, -145.5f, 0, "use", Job.Mechanic, "Timing's off by a hair."), Walk(-300, -143, -240, -143, "look", Job.Worker, "Quiet in the pits, please."), new(-350, -118, 90, "talk", null, "Did you see that last lap?"), new(-348.8f, -117, 235, "talk", null, "They braked way too late."), Walk(-290, -112, -240, -108, "drink", null, "Best seats are above the hairpin."), new(-262, -112, 180, "phone", null, "You can hear the engines, right?") },
            [Grounds.Touge] = new[] { new Post(-631.5f, 1593.5f, 150, "yes", Job.Clerk, "Judged run or tandem?", "Loaner's warm if you need it.", "Angle first. Speed second. Tyres last."), new(-661, 1613, 60, "fix", Job.Mechanic, "Diff's making that noise again.", "Who drove this one?"), new(-655, 1604, 60, "pick", Job.Mechanic, "More camber? Always more camber."), new(-647, 1594, 60, "use", Job.Mechanic, "Second hand tyres, first class smoke."), new(-642, 1606, 120, "talk", null, "Did you see that entry?"), new(-641, 1605.4f, 300, "talk", null, "He nearly kissed the wall!"), new(-636, 1602, 200, "drink", null, "Hot coffee from a machine. In the mountains!"), Walk(-650, 1614, -624, 1588, "look", null, "I could listen to this all day."), new(-614, 1590, 20, "arms", null, "Next run in five."), new(-626, 1580, 30, "wave", Job.Worker, "Watch the paddock lane!") },
            [Grounds.Cross] = new[] { new Post(-684, -217, 180, "yes", Job.Clerk, "Bikes are gassed up. Sign here.", "Lean back on the landing!"), new(-650, -222, 0, "fix", Job.Mechanic, "Mud in everything. Everything!"), new(-640, -222, 0, "pick", Job.Mechanic), new(-762, -239, 180, "wave", Job.Worker, "Yellow flag! Yellow flag!"), new(-700, -226, 180, "look", null, "Here they come!"), new(-703, -226, 180, "arms", null, "That jump is bigger than it looks."), new(-706, -226, 180, "drink", null), Walk(-720, -222, -670, -224, "look", null, "I used to ride, you know.") },
            [Grounds.Fair] = new[] { new Post(1952, 1890, 180, "wave", Job.Clerk, "Welcome to the Northcape Fair!", "Step right up!"), Walk(1960, 1896, 1960, 1975, "look", null, "Where do we start?"), Walk(1925, 1930, 1990, 1932, "drink", null, "I think I ate too much."), new(1931, 1925, 90, "talk", null, "Wheel first, then the carousel."), new(1932.2f, 1926, 235, "talk", null, "You said that last time."), new(1900, 1956, 200, "wave", null, "Look at me! No hands!"), new(1986, 1968, 180, "look", null, "It goes up how high?!"), new(1975, 1950, 60, "dance", null), new(1977, 1951, 300, "dance", null, "I love this song!"), new(1996, 1922, 180, "phone", null, "Meet me by the bumper cars."), Walk(1930, 1965, 1980, 1964, "drink", null, "Two tickets, please."), new(1945, 1950, 0, "sit", null) },
            [Grounds.Football] = new[] { Walk(626, -92, 634, -88, "look", null, "Rovers have not won since spring."), new Post(622, -88, 120, "drink", null, "Is it half time yet?"), new(620.6f, -89, 60, "talk", null, "My cousin plays for Union. We don't talk about it."), new(575, -108.8f, 180, "wave", null, "Shoot! Just shoot!"), Walk(571, -108.8f, 558, -108.8f, "look", null, "Mind the paint, the line is still wet."), Walk(638, -86, 618, -86, "phone", null, "I am at the gate. Which gate? THE gate."), new(633, -90.5f, 300, "talk", null, "Scarves! Rovers, Union, both if you can't decide!"), new(617, -90.5f, 90, "look", null, "Row F, seat 12. Best view in the bay.") },
            [Grounds.Neon] = new[] { new Post(1352, 1917, 20, "look", null, "They never turn these signs off. Ever.", "Someone in this street is lying to me.") { Star = 1 }, new(1386, 1914, 330, "arms", null, "You lost, or looking for trouble?", "Best arcade score on the block. Mine.") { Star = 2 }, Walk(1312, 1940.6f, 1288, 1940.6f, "look", null, "Can't stop, I'm on a streak!") with { Star = 3 }, new(1356, 1912, 60, "phone", null, "Meet me under the big screens!", "No, the OTHER big screens.") { Star = 4 }, Walk(1336, 1920, 1368, 1920, "drink", null, "Noodles first, then karaoke."), new(1386.7f, 1914, 90, "use", Job.Cook, "Ramen! Hot ramen!", "Extra egg? Of course extra egg."), new(1410.3f, 1914, 270, "yes", Job.Clerk, "Bubble tea, any colour you like!"), new(1386.7f, 1907.4f, 90, "use", Job.Cook, "Curry number nine. Don't ask about eight."), new(1410.3f, 1907.4f, 270, "use", Job.Cook, "Caught this morning, grilled right now!"), new(1342, 1913.1f, 180, "use", null, "One more go. Just one more.", "Left, left, LEFT!"), new(1386.7f, 1900.8f, 90, "yes", Job.Clerk, "Mochi! Soft as a pillow!"), new(1352.6f, 1913.1f, 180, "use", null, "That score is not human."), new(1410.3f, 1900.8f, 270, "use", Job.Cook, "Night Burger. Yes, also by day."), new(1352, 1885, 0, "yes", Job.Clerk, "Four hundred points gets you started.", "No, you can't buy the big plush."), new(1396.5f, 1910, 40, "drink", null, "I could live in this market."), new(1399.8f, 1905.6f, 200, "talk", null, "Third bowl. No regrets."), new(1386.7f, 1894.2f, 90, "yes", Job.Clerk, "Fresh juice! It glows a little!"), new(1410.3f, 1894.2f, 270, "use", Job.Cook, "Pizza by the slice, straight from the oven!"), new(1344, 1902.1f, 0, "use", null, "Who designed this level?!"), new(1294.2f, 1922.5f, 200, "look", null, "That one has more neon than the street."), new(1315.6f, 1922.5f, 150, "pick", null, "Take her for a spin. Just bring her back."), new(1360, 1909, 90, "talk", null, "It looks like the future in here."), new(1361.2f, 1910, 235, "talk", null, "It smells like fried noodles."), Walk(1382, 1921, 1414, 1921, "look", null, "I could read by this light."), new(1392, 1912, 200, "dance", null), new(1394, 1913, 300, "dance", null, "Turn it up!"), Walk(1290, 1924, 1322, 1924, "phone", null, "I'm by the clock tower."), new(1262, 1922, 0, "look", null, "Is that sign new?") }
        };
    }

    public sealed partial class Actor
    {
        Population.Post spot; float lull, chat; bool there;
        public bool Posted => spot != null && mode == Mode.Stay;
        public void Staff(Population.Post p) { spot = p; mode = Mode.Stay; Dress(); var at = Clear(p.A + (p.B - p.A) * (seed % 9 / 9f)); GlobalPosition = U.V(at, U.GroundY(at)); GlobalBasis = new Basis(Vector3.Up, -Mathf.DegToRad(p.Yaw)); ResetPhysicsInterpolation(); chat = 3 + seed % 9; }
        /// <summary>Le point libre le plus proche : jamais au milieu d'une caisse ou d'un mur.</summary>
        P2 Clear(P2 p) { for (int i = 0; i < 12; i++) { float a = i * 2.4f, r = i * .45f; var q = p + new P2(Mathf.Cos(a), Mathf.Sin(a)) * r; float gy = U.GroundY(q); if (!U.Ray(this, U.V(q, gy + 2.2f), U.V(q, gy + .25f), U.World | U.Vehicles, out _)) return q; } return p; }
        /// <summary>Installe quelqu'un en maillot au bord d'une piscine ; allongé, il a sa serviette.</summary>
        public void Bathe(Population.Post p) { Bather = true; Staff(p); if (p.Act != "lie") return; towel = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(.95f, .02f, 2), Material = new StandardMaterial3D { AlbedoColor = Art.Rgb(new[] { 0xD9552B, 0xE0A030, 0x2F6F73, 0xB8508A }[seed % 4]), Roughness = 1 } }, Position = new Vector3(0, .012f, 0) }; AddChild(towel); }
        void Stay(float dt)
        {
            Look.Watch = null; var me = g.Player.GlobalPosition; float d = me.DistanceTo(GlobalPosition); if ((chat -= dt) <= 0) { chat = 11 + seed % 10; if (d < 15 && spot.Lines.Length > 0) Say(spot.Lines[(int)(age / 9) % spot.Lines.Length]); }
            var car = g.Player.Car; if (car != null && d < 14 && car.Speed > 7) { var v = car.LinearVelocity.Normalized(); var o = GlobalPosition - car.GlobalPosition; if (o.Dot(v) is > 0 and < 13 && Mathf.Abs(o.X * v.Z - o.Z * v.X) < 2.2f) { Scare(car.GlobalPosition, 5); return; } } if (g.Guns.Ready && d < 13) { Scare(me, 6); return; } if (sport) { Look.Pose = Pose.Move; Look.Speed = Pace; return; }
            if (lull > 0 || P2.Distance(spot.A, spot.B) < 1) { lull -= dt; if (spot.Act != "lie" && d < 3.2f && g.Player.Car == null) { Look.Watch = me + Vector3.Up * 1.6f; Face(me - GlobalPosition, dt); } else if (P2.Distance(spot.A, spot.B) < 1) Face(new Basis(Vector3.Up, -Mathf.DegToRad(spot.Yaw)) * Vector3.Forward, dt); Look.Pose = spot.Act switch { "lie" => Pose.Lie, "talk" => Pose.Talk, "wave" => age % 9 < 3.5f ? Pose.Wave : Pose.Move, "dance" => Pose.Dance, "phone" => Pose.Phone, _ => Pose.Move }; Look.Act = spot.Act is "lie" or "talk" or "wave" or "dance" or "phone" ? null : spot.Act; return; }
            Look.Act = null; Look.Pose = Pose.Move; var goal = there ? spot.A : spot.B; if (P2.Distance(Pos, goal) < .8f) { there = !there; lull = 5 + seed % 6; return; } var dir = U.V(goal) - GlobalPosition; dir.Y = 0; dir = dir.Normalized(); if ((probe -= dt) <= 0) { probe = .25f; var e = GlobalPosition + Vector3.Up; wall = U.Ray(this, e, e + dir * 1.6f, U.World | U.Vehicles, out _); if (wall) clear = 1.1f; } if ((clear -= dt) > 0) dir = dir.Rotated(Vector3.Up, seed % 2 == 0 ? 1.3f : -1.3f);
            float s = 1.25f + seed % 4 * .08f; var p = GlobalPosition + dir * s * dt; p.Y = Mathf.Lerp(p.Y, U.GroundY(p), Mathf.Min(1, dt * 12)); GlobalPosition = p; Face(dir, dt); Look.Speed = s;
        }
    }

    public sealed partial class Human
    {
        /// <summary>Tenue de travail d'un figurant.</summary>
        public void WearJob(int look, Job job)
        {
            var r = new Rng(look % 36 + 1); int skin = r.Pick(Skins), hair = r.Pick(Hairs), style = r.Range(0, 3); if (style == 2) style = 1; var (top, legs, hat, e) = job switch { Job.Docker or Job.Worker => (r.Pick(Tops), 0x33475B, 0xE0A030, Extra.Vest), Job.Mechanic => (0x3F5F7F, 0x3F5F7F, -1, Extra.None), Job.Cook => (0xF1F1EC, 0x3E4246, 0xF1F1EC, Extra.Apron), _ => (0xE8EEF2, 0x2B3A4A, -1, Extra.Tie) };
            Put(Design(look, look % 3 == 0, 34, 1, job, null, skin, hair, top, legs, 0x2A2522, hat, style, e), look, 34, 1);
        }
    }
}
