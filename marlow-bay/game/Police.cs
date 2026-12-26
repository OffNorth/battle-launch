using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Patrouilles, contrôles routiers, enquêtes et poursuites. Les agents vont par deux et montent la pression par paliers : gyrophare et contravention,
    /// poursuite sans contact, encerclement, barrages et herses, hélicoptère. Ils somment avant de tirer, et n'ouvrent pas le feu sur quelqu'un qui se rend.
    /// </summary>
    public sealed partial class Police : Node3D
    {
        public sealed class Cop { public Unit U; public Human Look; public float Life = 100, Shot, Warn; public bool Down; public int Side; }
        public sealed class Unit
        {
            public Vehicle V; public readonly List<Cop> Team = new(); public int Crew = 2; public float Stuck, Reverse, Think, Gone, Scene, BlockT; public P2 Goal, Spot; public bool Foot, Block, Told; public readonly Pilot Pilot = new(); public bool Down => Crew <= 0;
            public Cop Lead { get { foreach (var c in Team) if (!c.Down && Ok(c.Look)) return c; return null; } }
        }
        Game g; public bool Enabled = true; /* ronde : une seule voiture, de temps en temps */ float beat = 60; bool about; public readonly List<Unit> Cars = new(); float spawn = 3, sight, radio, search, wall = 12, sky, stopT; int line; bool unseen; Unit stopper; public bool SeesPlayer { get; private set; } public float Nearest { get; private set; } = 999; readonly Rng rng = new(5);
        public Vehicle Air { get; private set; } float orbit, high = 90; SpotLight3D beam; MeshInstance3D cone; readonly List<(Node3D n, P2 at, P2 dir, float half, float t)> spikes = new();
        public static Police Create(Game g) { var p = new Police { g = g, Name = "Police" }; g.AddChild(p); return p; }
        static bool Ok(GodotObject o) => o != null && IsInstanceValid(o) && !(o is Node n && n.IsQueuedForDeletion());
        void Drop(int i, bool free) { var c = Cars[i]; foreach (var o in c.Team) if (Ok(o.Look)) o.Look.QueueFree(); c.Team.Clear(); if (c == stopper) stopper = null; if (IsInstanceValid(c.V)) { c.V.SetSiren(false); if (free) c.V.QueueFree(); } Cars.RemoveAt(i); }
        bool Chase => g.Law.State is LawState.Pursuit or LawState.Searching; bool Armed => g.Law.Heat >= 3 || g.Guns.Hot > 0;
        /// <summary>Le joueur ne menace plus personne : il ne bouge pas et n'a rien en main.</summary>
        bool Quiet => Yielded || g.Player.Speed < .6f && !g.Guns.Drawn && g.Guns.Hot < 50;
        /// <summary>Mains en l'air.</summary>
        public bool Yielded { get; private set; }
        public bool CanYield => Chase && !Yielded && !Cuffing && g.Player.Aboard == null && !g.Player.Swimming && !g.Player.Falling && Nearest < 22 && SeesPlayer;
        public void Yield() { Yielded = true; g.Guns.Equip(""); g.Input.Clear(); g.Player.Look.Hands = Raised; g.Hud.Toast("You put your hands up."); }
        static readonly People.Hold Raised = new() { L = new Vector3(-.36f, 1.78f, -.12f), R = new Vector3(.36f, 1.78f, -.12f) }, Bound = new() { L = new Vector3(-.09f, .93f, .2f), R = new Vector3(.09f, .93f, .2f) };

        public void Tick(float dt)
        {
            if (!Enabled) { SeesPlayer = false; Nearest = 999; if (Air != null) Leave(dt, true); return; } var law = g.Law; bool chase = Chase, stop = law.State == LawState.Stop; if (!chase && (beat -= dt) <= 0) { about = !about; beat = about ? rng.Range(40f, 65f) : rng.Range(150f, 280f); } int want = chase ? law.Heat >= 6 ? 5 : law.Heat >= 4 ? 3 : law.Heat >= 2 ? 2 : 1 : about || law.State is LawState.Investigating or LawState.Stop ? 1 : 0; var me = g.Player.Pos; var mp = g.Player.GlobalPosition; radio -= dt; if (Cuffing) { TickCuffs(dt); if (!Cuffing) return; }
            if ((spawn -= dt) <= 0) { spawn = chase ? 6 : 8; int able = 0; foreach (var c in Cars) if (!c.Down && !c.Block) able++; if (able < want && Cars.Count < want + 2) Add(me); } Nearest = 999; bool look = (sight -= dt) <= 0; if (look) { sight = .2f; SeesPlayer = g.Population.OfficerSees(mp); }
            if (law.State == LawState.Searching) search += dt; else search = 0; int slot = 0; stopper = stop ? Stopper() : null;
            for (int i = Cars.Count - 1; i >= 0; i--)
            {
                var c = Cars[i]; if (!IsInstanceValid(c.V) || c.V.PlayerDriven) { Drop(i, false); continue; } float d = P2.Distance(c.V.Pos, me); if (d > (chase ? 260 : 220) || c.V.Wrecked && d > 60 || want == 0 && d > 70 && (!g.Cam.IsPositionInFrustum(c.V.GlobalPosition) || look && U.Ray(this, g.Cam.GlobalPosition, c.V.GlobalPosition + Vector3.Up * 1.4f, U.World, out _)) /* ronde finie : elle disparaît hors de vue */) { Drop(i, true); continue; }
                foreach (var o in c.Team) if (o.Down && Ok(o.Look)) { o.Look.Speed = 0; o.Look.Aiming = false; o.Look.Pose = Pose.Down; }
                if (c.Down) { c.V.SetSiren(false); if ((c.Gone += dt) > 25 && d > 55 || d > 140) Drop(i, true); continue; }
                var eye = (c.Foot && c.Lead != null ? c.Lead.Look.GlobalPosition : c.V.GlobalPosition) + Vector3.Up * 1.6f; float dist = eye.DistanceTo(mp); if (c.Foot) { foreach (var o in c.Team) if (!o.Down && Ok(o.Look)) Nearest = Mathf.Min(Nearest, o.Look.GlobalPosition.DistanceTo(mp)); } else Nearest = Mathf.Min(Nearest, dist - 2);
                if (look && dist < (chase ? 95 : 55) && !U.Ray(this, eye, mp + Vector3.Up, U.World, out _)) SeesPlayer = true;
                c.V.SetSiren((chase || Cuffing || c == stopper || c.Scene > 0) && !c.V.Wrecked, chase && !c.Foot && !c.Block); if (c.Foot || chase || c == stopper) c.V.Rouse();
                if (c.Foot) { Shut(c, dt); foreach (var o in c.Team) if (!o.Down) OnFoot(c, o, dt); Regroup(c); } else if (chase) { if (c.Block) Get(c); else Pursue(c, dt, slot++, false); } else if (c == stopper) Pursue(c, dt, 0, true); else Patrol(c, dt);
            }
            if (Yielded && (!Chase && !Cuffing || g.Player.Aboard != null || g.Input.Move.Length() > .5f && !Cuffing)) { Yielded = false; g.Player.Look.Hands = null; }
            Barrier(dt); Spike(dt); Sky(dt, look); if (chase) Dispatch();
        }

        // ---- Voitures ----------------------------------------------------------------------
        void Add(P2 me)
        {
            for (int t = 0; t < 6; t++) if (g.Population.Lane(me, 100, 190, out var at, out var dir, out float y)) { var v = g.Population.Spawn("warden", 0, at, U.Yaw(dir), y); v.BrakeInput = 0; v.SetRail(Routes.Drive(at, rng.Pick(g.City.Lots), dir, y)); v.Crew(v.Id); Cars.Add(new Unit { V = v }); return; }
        }
        void Patrol(Unit c, float dt)
        {
            bool inv = g.Law.State == LawState.Investigating; var v = c.V; if (inv && !c.Told && P2.Distance(v.Pos, g.Law.LastSeen) < 24 && Cars[0] == c) { c.Told = true; c.Scene = 14; Radio("on scene, having a look around."); if (v.Rail != null) v.Halt(); Get(c); return; } if (!inv) c.Told = false;
            if (v.Rail == null) { v.Throttle = 0; v.BrakeInput = 1; if (!v.Wrecked && (c.Stuck += dt) > 3) { c.Stuck = 0; v.SetRail(NewRoute(c, inv)); } return; }
            if (inv && P2.Distance(v.Rail.Target, g.Law.LastSeen) > 60 && Cars[0] == c) v.SetRail(NewRoute(c, true)); if (v.Rail.Done) { if (!inv) v.SetRail(NewRoute(c, false)); return; } g.Population.Roll(v, inv, dt);
        }
        RouteFollower NewRoute(Unit c, bool scene) => scene ? Routes.Drive(c.V.Pos, g.Law.LastSeen, c.V.Dir, c.V.GlobalPosition.Y) : Routes.Drive(c.V.Pos, rng.Pick(g.City.Lots), c.V.Dir, c.V.GlobalPosition.Y);
        /// <summary>La patrouille la plus proche se charge du contrôle, et le garde jusqu'au bout.</summary>
        Unit Stopper() { if (stopper != null && Cars.Contains(stopper) && !stopper.Down && !stopper.V.Wrecked) return stopper; Unit best = null; float d = 220; foreach (var c in Cars) { float q = P2.Distance(c.V.Pos, g.Player.Pos); if (!c.Down && !c.V.Wrecked && q < d) { d = q; best = c; } } return best; }

        /// <summary>
        /// Où va cette voiture ? La première suit, la deuxième prend les devants, les autres se portent sur les côtés ; à l'arrêt, elles encadrent.
        /// Pendant les recherches, chacune ratisse un secteur de la zone, qui grandit avec le temps.
        /// </summary>
        P2 Post(Unit c, int slot, bool stop, float dt)
        {
            var last = g.Law.LastSeen; if (g.Law.State == LawState.Searching) { if ((c.Scene -= dt) <= 0 || P2.Distance(c.V.Pos, c.Spot) < 14) { c.Scene = 9; float a = slot * 2.4f + rng.Range(-.6f, .6f), r = g.Law.Zone * rng.Range(.35f, .95f); c.Spot = last + new P2(Mathf.Cos(a), Mathf.Sin(a)) * r; if (slot == 0 && search < 6) c.Spot = last; } return c.Spot; }
            var car = g.Player.Car; if (car == null || car.IsAir || car.IsBoat) return last; var f = car.Dir; var right = new P2(f.Z, -f.X); float v = car.Speed; if (stop) return last - f * (v < 3 ? 8.5f : 10); if (v > 8) return slot == 0 ? last : slot == 1 ? last + f * Mathf.Min(v * 2.1f, 55) : last + f * 5 + right * (slot % 2 == 0 ? 4.4f : -4.4f); return slot switch { 0 => last - f * 7.5f, 1 => last + f * 8.5f, 2 => last + f * 5 + right * 6, 3 => last - f * 4 - right * 6.5f, _ => last - f * 15 };
        }
        void Pursue(Unit c, float dt, int slot, bool stop)
        {
            var v = c.V; if (v.Rail != null) { v.Knock(); v.BrakeInput = 0; } var last = g.Law.LastSeen; var post = Post(c, slot, stop, dt); float d = P2.Distance(last, v.Pos), near = P2.Distance(post, v.Pos); bool hunt = g.Law.State == LawState.Searching;
            if ((c.Think -= dt) <= 0) { c.Think = near < 40 ? .2f : .45f; if (near < 90 && !U.Ray(this, v.GlobalPosition + Vector3.Up * 1.2f, U.V(post, U.GroundY(post, g.Player.GlobalPosition.Y) + 1.2f), U.World, out _)) c.Goal = post; else c.Goal = c.Pilot.Aim(v, post, 8 + v.Speed * .5f); }
            float ang = U.Delta(U.Yaw(v.Dir), U.Yaw(c.Goal - v.Pos)); if (c.Reverse > 0) { c.Reverse -= dt; v.Throttle = -1; v.Steer = -Mathf.Sign(ang); v.BrakeInput = 0; v.Handbrake = false; return; }
            float pace = g.Player.Speed, bend = Mathf.Abs(ang), top = hunt ? d > 60 ? 28 : 15 /* on fonce vers le lieu, puis on ratisse */ : bend < 5 ? 46 : 34; v.Steer = Mathf.Clamp(ang / 24, -1, 1); float cap = Mathf.Lerp(top, 8, Mathf.Clamp(bend / 60, 0, 1)); bool foot = !hunt && (g.Player.Car == null || pace < 2);
            // Pas de contact volontaire tant que la situation ne l'exige pas.
            if (!hunt && !foot && (stop || g.Law.Heat < 3)) { float a = U.Delta(U.Yaw(v.Dir), U.Yaw(g.Player.Pos - v.Pos)); if (Mathf.Abs(a) < 28 && d < 45) cap = Mathf.Min(cap, pace + Mathf.Max(0, d - (stop ? 11 : 8)) * .55f); }
            if (foot) { float gap = Mathf.Min(near, P2.Distance(v.Pos, g.Player.Pos)); /* on freine selon la distance d'arrêt : un joueur à pied n'est pas percuté */ cap = Mathf.Min(cap, near < 24 ? Mathf.Max(near < 2.5f || d < 6 ? 0 : 2.4f, near * .5f) : 46); if (g.Player.Car == null) cap = Mathf.Min(cap, Mathf.Sqrt(16 + 12 * Mathf.Max(0, gap - 5))); } v.Throttle = v.Forward < cap ? .95f : 0; v.BrakeInput = v.Forward > cap + 2.5f || cap < .1f ? .8f : 0; v.Handbrake = bend > 75 && v.Speed > 10;
            c.Stuck = v.Speed < 1.2f && d > 12 && near > 5 ? c.Stuck + dt : 0; if (c.Stuck > 1.6f) { c.Stuck = 0; c.Reverse = 1.4f; c.Pilot.Reset(); }
            if (foot && (d < 13 || near < 4 && d < 20) && v.Speed < 3 && !v.Wrecked) Get(c);
        }

        // ---- À pied ----------------------------------------------------------------------------
        /// <summary>L'équipage descend, chacun de son côté.</summary>
        void Get(Unit c)
        {
            var v = c.V; if (c.Foot) return; c.Foot = true; v.Throttle = v.Steer = 0; v.BrakeInput = 1; v.Handbrake = true; v.Aboard(false); foreach (var o in c.Team) if (Ok(o.Look) && !o.Down) o.Look.QueueFree(); c.Team.RemoveAll(o => !o.Down);
            for (int i = 0; i < c.Crew; i++) { int s = i == 0 ? -1 : 1; var h = Human.Create(this); h.WearRandom(v.Id + i * 13, true); var at = v.GlobalPosition + v.GlobalBasis.X * s * (v.Spec.Width * .5f + .7f); at.Y = U.GroundY(at); h.GlobalTransform = new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(v.Dir))), at); h.ResetPhysicsInterpolation(); c.Team.Add(new Cop { U = c, Look = h, Side = s, Shot = rng.Range(0, .6f) }); v.Swing(s, 1); }
        }
        void Shut(Unit c, float dt) { if (c.BlockT < 2 && (c.BlockT += dt) >= 1.4f) { c.V.Swing(-1, 0); c.V.Swing(1, 0); c.BlockT = 9; } }
        /// <summary>Tout l'équipage revenu à la voiture, elle repart.</summary>
        void Regroup(Unit c) { foreach (var o in c.Team) if (!o.Down && Ok(o.Look)) return; c.Team.RemoveAll(o => !o.Down); c.Foot = false; c.Block = false; c.BlockT = 0; c.Stuck = 0; c.Scene = 0; c.V.Handbrake = false; c.V.Aboard(true); }
        static P2 Unit1(P2 p) { float l = p.Length; return l < .01f ? new P2(0, 1) : p * (1 / l); }
        static void Face(Human o, P2 dir, float dt) => o.GlobalBasis = o.GlobalBasis.Orthonormalized().Slerp(new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(dir))), Mathf.Min(1, dt * 9)).Orthonormalized();
        /// <summary>Marche vers un point en contournant ce qui gêne ; rend la distance qui reste.</summary>
        float Walk(Human o, Vector3 goal, float speed, float dt, float reach = .35f)
        {
            var dir = goal - o.GlobalPosition; dir.Y = 0; float d = dir.Length(); if (d < reach) { o.Speed = 0; return d; } dir /= d; var e = o.GlobalPosition + Vector3.Up; if (d > 1.2f && U.Ray(this, e, e + dir * 1.4f, U.World | U.Vehicles, out _)) { var l = dir.Rotated(Vector3.Up, 1.25f); dir = U.Ray(this, e, e + l * 1.4f, U.World | U.Vehicles, out _) ? dir.Rotated(Vector3.Up, -1.25f) : l; }
            float s = Mathf.Min(speed, d / dt); var p = o.GlobalPosition + dir * s * dt; p.Y = U.GroundY(p); o.GlobalPosition = p; if (!o.Aiming) Face(o, U.P(dir), dt); o.Speed = s; o.Pose = Pose.Move; return d;
        }
        static readonly string[] Halt = { "Stop! Constables!", "Stay where you are!", "Don't make me run!", "Halt!" }, Drop1 = { "Drop it! Hands up!", "On the ground, now!", "Show me your hands!" }, Out1 = { "Step out of the vehicle!", "Engine off! Out of the car!" }, Easy = { "Easy now. Don't move.", "Keep those hands up." }, Hunt = { "They can't be far.", "Check over there.", "Anyone see where they went?" };
        void OnFoot(Unit c, Cop k, float dt)
        {
            var o = k.Look; if (!Ok(o)) return; var law = g.Law; bool stop = c == stopper, chase = Chase; float gap = o.GlobalPosition.DistanceTo(g.Player.GlobalPosition); var me = g.Player.GlobalPosition; var to = U.P(me) - U.P(o.GlobalPosition); o.Watch = null; if (Cuffing) { if (k != captor) { o.Aiming = Armed && gap < 14; if (gap > 4.5f) Walk(o, me + new Vector3(k.Side * 2.2f, 0, 2), 3, dt); else { o.Speed = 0; o.Pose = Pose.Move; Face(o, to, dt); } } return; }
            if (stop) { Ticket(c, k, dt); return; } bool hot = chase && Armed && SeesPlayer; o.Arm(hot ? "pistol" : null); if (hot && gap < (c.Block ? 32 : 26)) { if (Duel(c, k, gap, dt)) return; } else { o.Aiming = false; k.Warn = 0; }
            if (c.Scene > 0 && !chase) { c.Scene -= dt * .5f; if (rng.Chance(dt * .06f)) o.Say(rng.Pick(Hunt)); var q = g.Law.LastSeen; float a = Time.GetTicksMsec() * .00012f + k.Side * 1.5f; if (Walk(o, U.V(q + new P2(Mathf.Cos(a), Mathf.Sin(a)) * 5, me.Y), 1.4f, dt) < .5f) o.Pose = Pose.Talk; return; }
            bool away = g.Player.Speed > 7.5f || gap > 45, back = !chase || (c.Block ? gap > 60 && c.Gone > 0 : away && (g.Player.Car != null || gap > 45)) || law.State == LawState.Searching && search > 7; if (c.Block && gap < 40) c.Gone = 1;
            if (back) { var seat = c.V.GlobalTransform * new Vector3(k.Side * (c.V.Spec.Width * .5f + .5f), 0, -.2f); if (Walk(o, seat, away ? 5 : 3, dt, .9f) < 1 || o.GlobalPosition.DistanceTo(c.V.GlobalPosition) < 1.9f) { o.QueueFree(); k.Look = null; } return; }
            if (c.Block && gap > 14) { o.Speed = 0; o.Pose = Pose.Move; Face(o, to, dt); return; } if (law.State == LawState.Searching) { if (Walk(o, U.V(law.LastSeen + new P2(k.Side * 3, k.Side * -2), me.Y), 4.5f, dt) < 1 && rng.Chance(dt * .3f)) o.Say(rng.Pick(Hunt)); return; }
            // À portée de voix : sommation, puis l'un saisit pendant que l'autre couvre.
            o.Watch = me + Vector3.Up * 1.6f; if (gap < 16 && (k.Warn -= dt) <= 0) { k.Warn = rng.Range(3.5f, 7); if (k == c.Lead) o.Say(rng.Pick(g.Player.Car != null ? Out1 : Yielded ? Easy : Halt)); }
            Vector3 goal = me; if (g.Player.Car is { } car) goal = car.GlobalTransform * new Vector3(k.Side * (car.Spec.Width * .5f + .8f), 0, 0); else if (k.Side > 0) goal = me + g.Player.GlobalBasis.X * 1.6f; if (Walk(o, goal, 5.9f, dt, 1.1f) < 1.2f) { o.Speed = 0; o.Pose = g.Player.Car != null ? Pose.Move : Pose.Talk; Face(o, to, dt); }
        }
        /// <summary>
        /// Arme au poing : à couvert derrière la voiture si elle est là, sommation d'abord, tir au coup par coup ensuite. Personne ne tire sur quelqu'un qui se rend.
        /// Rend faux quand l'agent peut s'approcher pour arrêter le joueur.
        /// </summary>
        bool Duel(Unit c, Cop k, float gap, float dt)
        {
            var o = k.Look; var me = g.Player.GlobalPosition; var to = me + Vector3.Up * 1.1f - (o.GlobalPosition + Vector3.Up * 1.42f); bool quiet = Quiet && g.Player.Car == null || g.Player.Car != null && g.Player.Speed < 1 && g.Law.Heat < 4; o.Aiming = true; o.AimPitch = Mathf.Atan2(to.Y, new Vector2(to.X, to.Z).Length()); if (quiet && k == c.Lead && !c.Block) { o.Aiming = false; k.Warn = Mathf.Min(k.Warn, .5f); return false; }
            var away = Unit1(U.P(o.GlobalPosition) - U.P(me)); var cover = U.V(c.V.Pos + away * (c.V.Spec.Width * .5f + 1) + new P2(away.Z, -away.X) * k.Side * 1.1f, me.Y); bool hide = o.GlobalPosition.DistanceTo(c.V.GlobalPosition) < 9 && c.V.GlobalPosition.DistanceTo(me) > 5; float left = hide ? Walk(o, cover, 3.4f, dt, .5f) : 0; if (left < .6f) { o.Speed = 0; o.Pose = Pose.Move; } Face(o, U.P(to), dt); if (!hide && gap > 17) return false;
            if (k.Warn < 2.2f) { if (k.Warn <= 0 && k == c.Lead) o.Say(rng.Pick(Drop1)); k.Warn = Mathf.Max(0, k.Warn) + dt; return true; } if (quiet || (k.Shot -= dt) > 0 || o.AimWeight < .95f || gap > 28) return true; k.Shot = rng.Range(.6f, 1.35f); g.Guns.Against(o, Arsenal.Of("pistol"), .45f); return true;
        }

        // ---- Contrôle routier --------------------------------------------------------------------
        /// <summary>Un agent vient à la vitre, l'autre reste en retrait derrière la voiture.</summary>
        void Ticket(Unit c, Cop k, float dt)
        {
            var o = k.Look; o.Arm(null); o.Aiming = false; var car = g.Player.Car; var me = g.Player.GlobalPosition; bool lead = k == c.Lead; Vector3 goal = car != null ? car.GlobalTransform * (lead ? car.Beside(-1, .55f) : new Vector3(car.Spec.Width * .5f + .7f, 0, car.Spec.Length * .5f + .9f)) : me + new Vector3(lead ? 1.1f : -2.4f, 0, lead ? 0 : 2); if (g.Player.Speed > 4) { stopT = 0; if (Walk(o, c.V.GlobalTransform * new Vector3(k.Side * 1.5f, 0, 0), 5, dt, .9f) < 1.2f) { o.QueueFree(); k.Look = null; } return; }
            float d = Walk(o, goal, 1.7f, dt, .3f); o.Watch = me + Vector3.Up * 1.2f; if (d > .6f) return; o.Speed = 0; Face(o, U.P(me) - U.P(o.GlobalPosition), dt); o.Pose = lead ? Pose.Talk : Pose.Move; if (!lead) return; if (stopT == 0) o.Say("Good " + (g.Clock.Hour < 12 ? "morning" : g.Clock.Hour < 18 ? "afternoon" : "evening") + ". Do you know why I stopped you?"); if ((stopT += dt) > 2.4f && stopT < 90) { stopT = 100; g.Hud.Ticket(); }
        }
        /// <summary>Réponse du joueur : il paie, il discute ou il refuse.</summary>
        public void Answer(int how)
        {
            if (g.Law.State != LawState.Stop) return; int fine = Fine; var o = stopper?.Lead?.Look; if (how == 2) { o?.Say("Hey! Stop right there!"); g.Law.Refuse(g.Player.Pos); return; }
            if (how == 1 && rng.Chance(g.Save.TalkedOut % 3 == 0 ? .6f : .3f)) { g.Save.TalkedOut++; o?.Say("Just a warning this time. Drive safely."); g.Law.Settle(); return; } if (how == 1) { g.Save.TalkedOut++; fine += fine / 2; o?.Say("Nice try. That will cost you extra."); } else o?.Say("Thank you. Slow down out there."); g.Economy.Fine(fine, "Traffic ticket"); g.Law.Settle();
        }
        public int Fine => Mathf.Min(g.Save.Money, 90 + g.Law.Stops * 40);

        // ---- Arrestation -----------------------------------------------------------------------------
        public bool Cuffing { get; private set; } Cop captor; float cuffT; bool held;
        /// <summary>L'agent le plus proche passe les menottes ; faux s'il n'y en a aucun à pied tout près.</summary>
        public bool Cuff()
        {
            captor = null; float d = 7; foreach (var c in Cars) if (c.Foot) foreach (var o in c.Team) if (!o.Down && Ok(o.Look)) { float q = o.Look.GlobalPosition.DistanceTo(g.Player.GlobalPosition); if (q < d) { d = q; captor = o; } } if (captor == null || g.Player.Swimming) { captor = null; return false; }
            g.Boarding.Clear(); if (g.Player.Car != null) g.Player.Exit(); g.Player.Script(true); g.Player.Look.Speed = 0; g.Player.Look.Pose = Pose.Move; g.Player.Look.Arm(null); g.Player.Look.Hands = Raised; captor.Look.Aiming = false; captor.Look.Arm(null); captor.Look.Say("You're under arrest. Hands behind your back."); Cuffing = true; cuffT = 0; g.Population.Attract(g.Player.GlobalPosition, 1); held = false; return true;
        }
        void TickCuffs(float dt)
        {
            if (captor == null || !Ok(captor.Look) || captor.Down || g.Player.Health <= 0) { bool done = held; Cuffing = false; captor = null; g.Player.Script(false); g.Player.Look.Hands = null; if (!done && g.Player.Health > 0) g.Arrested(); return; }
            cuffT += dt; var o = captor.Look; var me = g.Player; var back = me.GlobalPosition + me.GlobalBasis.Z * .62f; back.Y = U.GroundY(back); if (cuffT < 3.2f) { float left = Walk(o, back, 1.9f, dt, .08f); if (left < .12f || cuffT > 2.9f) cuffT = 3.2f; return; } o.GlobalPosition = o.GlobalPosition.Lerp(back, U.Exp(9, dt)); o.Speed = 0; o.Pose = Pose.Move; Face(o, U.P(-me.GlobalBasis.Z), dt); me.Look.Hands = Bound; o.Hands = cuffT < 5.4f ? new People.Hold { L = new Vector3(-.1f, .98f, -.4f), R = new Vector3(.1f, .98f, -.4f), Lean = .12f } : null; if (cuffT > 5.1f && !held) { held = true; Sfx.Clack(me.GlobalPosition); g.Arrested(); me.Script(true); me.Look.Hands = Bound; }
        }

        // ---- Renforts : barrages, herses, hélicoptère --------------------------------------------------
        /// <summary>À partir de quatre étoiles, deux voitures barrent la route loin devant ; à cinq, une herse les précède.</summary>
        void Barrier(float dt)
        {
            if (g.Law.State != LawState.Pursuit || g.Law.Heat < 4 || !SeesPlayer) { wall = Mathf.Max(wall, 6); return; } if ((wall -= dt) > 0) return; var car = g.Player.Car; if (car == null || car.IsAir || car.IsBoat || car.Speed < 11) return; foreach (var c in Cars) if (c.Block) return;
            wall = 2; var r = Map.Nearest(car.Pos, out float s, out float off, false, car.GlobalPosition.Y); if (r == null || off > r.Half + 3 || r.Class == RoadClass.Track) return; var f = car.Dir; var e = r.Dir(s); int way = f.X * e.X + f.Z * e.Z > 0 ? 1 : -1; float at = s + way * (125 + car.Speed * 1.6f); if (at < 14 || at > r.Length - 14) return; Block(r, at, way, g.Law.Heat >= 5); wall = 80;
        }
        public void Block(Road r, float at, int way, bool herse)
        {
            float yaw = U.Yaw(r.Dir(at) * way), y = r.Y == null ? float.NaN : r.Level(at); const int n = 2; for (int i = 0; i < n; i++) { float side = (i - (n - 1) * .5f) * 5.6f; var v = g.Population.Spawn("warden", 0, r.At(at + (i % 2) * 1.5f * way, side), yaw + 90 + (i % 2 == 0 ? 12 : -14), y); v.Crew(v.Id); var u = new Unit { V = v, Block = true }; Cars.Add(u); Get(u); foreach (var o in u.Team) { var p = r.At(at + 3.2f * way, side + o.Side * 1.3f); o.Look.GlobalPosition = U.V(p, U.GroundY(p, y)); o.Look.ResetPhysicsInterpolation(); } } Radio("roadblock going up ahead of them.");
            if (!herse) return; float sp = at - 16 * way; var k = new MeshKit(); float half = r.Half - .4f; var ink = new Ink(0x2A2D30, Surf.Steel, .5f, .7f); k.Box(new Vector3(0, .03f, 0), new Vector3(half * 2, .04f, .5f), new Ink(0x17191B)); for (float x = -half + .1f; x < half; x += .22f) foreach (float z in new[] { -.14f, .14f }) k.Tube(new Vector3(x, .04f, z), new Vector3(x, .13f, z), .018f, .002f, ink, 4); var node = new MeshInstance3D { Mesh = k.Build(), VisibilityRangeEnd = 140 }; AddChild(node); var c = r.At(sp); node.GlobalTransform = new Transform3D(U.Lay(c, yaw, 1, half, y), U.V(c, U.GroundY(c, y) + .02f)); spikes.Add((node, c, r.Dir(sp), r.Half, 70));
        }
        void Spike(float dt)
        {
            for (int i = spikes.Count - 1; i >= 0; i--)
            {
                var (n, at, dir, half, t) = spikes[i]; if ((t -= dt) <= 0 || !Chase && P2.Distance(at, g.Player.Pos) > 70) { n.QueueFree(); spikes.RemoveAt(i); continue; } spikes[i] = (n, at, dir, half, t); var v = g.Player.Car; if (v == null || v.IsAir || v.Punctured) continue; var d = v.Pos - at; if (Mathf.Abs(d.X * dir.X + d.Z * dir.Z) > 1.2f + v.Speed * dt || Mathf.Abs(d.X * dir.Z - d.Z * dir.X) > half) continue; v.Punctured = true; Sfx.Clack(v.GlobalPosition); g.Hud.Toast("Spike strip! Your tyres are gone.");
            }
        }
        /// <summary>L'hélicoptère tourne au-dessus du suspect et l'éclaire la nuit. Il ne voit pas à travers les toits.</summary>
        void Sky(float dt, bool look)
        {
            bool want = Chase && g.Law.Heat >= 5; if (Air == null) { if (!want || (sky -= dt) > 0) return; float a = rng.Range(0, Mathf.Tau); var p = g.Law.LastSeen + new P2(Mathf.Cos(a), Mathf.Sin(a)) * 260; Air = g.Population.Spawn("heron", 3, p, 0); Air.Hush(); Air.GlobalPosition = U.V(p, U.GroundY(p) + 75); Air.ResetPhysicsInterpolation(); Air.Crew(Air.Id); orbit = a; Radio("air support is on the way."); return; }
            if (!IsInstanceValid(Air)) { Air = null; sky = 45; Beam(false, default); return; } if (Air.Health <= 0) { Air.Plunge(12); Air.Crew(-1); g.Population.Loose.Add(Air); Air = null; sky = 90; Beam(false, default); return; } if (!want) { Leave(dt, false); return; }
            // Au-dessus des toits qu'il va survoler, jamais au travers.
            if (look) { float roof = 0; foreach (var o in new[] { Air.Pos, Air.Pos + Air.Dir * 25, Air.Pos + Air.Dir * 50, g.Law.LastSeen }) { float gy = U.GroundY(o); var from = U.V(o, gy + 190); roof = Mathf.Max(roof, U.Ray(this, from, U.V(o, gy + 2), U.World, out var h) ? h.Y : gy); } high = Mathf.Max(U.GroundY(g.Law.LastSeen) + 48, roof + 16); }
            var aim = g.Law.LastSeen; orbit += dt * .22f; var q = aim + new P2(Mathf.Cos(orbit), Mathf.Sin(orbit)) * 34; Fly(U.V(q, high), aim, 46, dt); var mp = g.Player.GlobalPosition + Vector3.Up; float d = Air.GlobalPosition.DistanceTo(mp); if (look && d < 120 && !U.Ray(this, Air.GlobalPosition + Vector3.Down * 1.5f, mp, U.World, out _)) SeesPlayer = true; Beam(d < 140 && Vehicle.Dark, SeesPlayer ? mp : U.V(aim, U.GroundY(aim)));
        }
        void Fly(Vector3 to, P2 aim, float top, float dt) { var p = Air.GlobalPosition; var d = to - p; float l = d.Length(), s = Mathf.Min(top, l * .8f); if (l > .01f) p += d / l * Mathf.Min(l, s * dt); float yaw = U.Yaw(l > 60 ? U.P(d) : aim - U.P(p)), now = U.Yaw(Air.GlobalBasis), turn = Mathf.Clamp(U.Delta(now, yaw), -60 * dt, 60 * dt); Air.Glide(p, now + turn, Mathf.Clamp(turn / Mathf.Max(dt, .001f) * .25f, -14, 14)); }
        void Leave(float dt, bool now) { Beam(false, default); if (!IsInstanceValid(Air)) { Air = null; return; } var away = Unit1(Air.Pos - g.Player.Pos); if (now || P2.Distance(Air.Pos, g.Player.Pos) > 330) { Air.QueueFree(); Air = null; sky = 25; return; } var q = Air.Pos + away * 200; Fly(U.V(q, U.GroundY(Air.Pos) + 95), q, 46, dt); }
        void Beam(bool on, Vector3 at)
        {
            if (!on) { if (beam != null) beam.Visible = cone.Visible = false; return; } if (beam == null) { AddChild(beam = new SpotLight3D { SpotRange = 130, SpotAngle = 5, LightEnergy = 8, LightColor = new Color(.93f, .96f, 1), SpotAttenuation = .4f }); AddChild(cone = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = .25f, BottomRadius = 5, Height = 1, RadialSegments = 20, Rings = 1, CapTop = false, CapBottom = false }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, CullMode = BaseMaterial3D.CullModeEnum.Disabled, AlbedoColor = new Color(.85f, .92f, 1, .035f), NoDepthTest = false } }); }
            beam.Visible = cone.Visible = true; var from = Air.GlobalPosition + Vector3.Down * 1.2f; var d = at - from; float l = d.Length(); var up = Mathf.Abs(d.Normalized().Y) > .98f ? Vector3.Right : Vector3.Up; beam.GlobalTransform = new Transform3D(Basis.LookingAt(d, up), from); var y = -d / l; var x = up.Cross(y).Normalized(); cone.GlobalTransform = new Transform3D(new Basis(x, y * l, x.Cross(y)), from + d * .5f);
        }

        // ---- Radio ---------------------------------------------------------------------------------------
        void Radio(string text) { if (radio > 0) return; radio = 8; g.Hud.Toast("Radio: " + text); }
        static string Side(P2 d) => Mathf.Abs(d.X) > Mathf.Abs(d.Z) ? d.X > 0 ? "east" : "west" : d.Z > 0 ? "north" : "south";
        /// <summary>Le central répète ce que les agents voient : le joueur sait ainsi ce qu'ils savent.</summary>
        void Dispatch()
        {
            if (radio > 0) return; bool lost = g.Law.State == LawState.Searching; if (lost != unseen) { unseen = lost; if (lost) { Radio("lost visual near " + City.PlaceName(g.Law.LastSeen) + ". Spread out."); return; } } var v = g.Player.Car; radio = 16; if (lost || line++ % 2 == 1) return; radio = 0; string where = City.PlaceName(g.Player.Pos); Radio(v != null ? $"suspect in a {v.Spec.Name}, {where}, heading {Side(v.Dir)}." : $"suspect on foot, {where}."); radio = 18;
        }

        // ---- Pour les autres systèmes ------------------------------------------------------------------------
        public void Marks(List<Guns.Mark> l) { foreach (var c in Cars) foreach (var o in c.Team) if (!o.Down && Ok(o.Look)) l.Add(new Guns.Mark(o.Look.GlobalPosition, 1.78f, true, o)); }
        public void Redress() { foreach (var c in Cars) foreach (var o in c.Team) if (Ok(o.Look)) { o.Look.WearRandom(c.V.Id + (o.Side > 0 ? 13 : 0), true); o.Look.Rearm(); } }
        public void Fell(Cop o) { if (o.Down) return; o.Down = true; o.U.Crew--; if (!Ok(o.Look)) return; o.Look.Say("Argh!"); o.Look.Arm(null); o.Look.Aiming = false; o.Look.Speed = 0; o.Look.Pose = Pose.Down; if (o.U.Lead is { } mate) mate.Look.Say("Officer down!"); radio = 0; Radio("officer down, all units respond!"); }
        /// <summary>Une voiture de patrouille vient d'être prise : elle ne fait plus partie des patrouilles.</summary>
        public void Lose(Vehicle v) { for (int i = Cars.Count - 1; i >= 0; i--) if (Cars[i].V == v) Drop(i, false); }
        public void StandDown() { if (Cuffing) { g.Player.Script(false); g.Player.Look.Hands = null; } Cuffing = Yielded = false; captor = null; stopper = null; if (Air != null) Leave(0, true); foreach (var s in spikes) s.n.QueueFree(); spikes.Clear(); wall = 12; sky = 0; for (int i = Cars.Count - 1; i >= 0; i--) Drop(i, true); }
    }
}
