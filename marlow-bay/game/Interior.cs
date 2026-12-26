using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Intérieurs que l'on parcourt à pied. La pièce est montée très haut au-dessus de son immeuble, avec ses propres murs et sa lumière ;
    /// pendant la visite la ville continue de vivre mais n'est plus dessinée. Les clients et le personnel sont les habitants qui s'y trouvent vraiment.
    /// </summary>
    public sealed partial class Interior
    {
        public const float Up = 300; readonly Game g; public Room Now { get; private set; } public Lot Lot { get; private set; } public int Floor { get; private set; } public bool Active => Now != null; IEnumerator<bool> run; float dt, nudge; P2 door;
        /// <summary>Siège occupé par le joueur, ce qu'il a dans les mains ou devant lui.</summary>
        public Room.Chair Seated { get; private set; } public Dish Held { get; private set; } public float Left { get; private set; } MeshInstance3D dish; bool served; public bool Busy => run != null; Vector3 lap; int shown = -1;
        public Interior(Game game) { g = game; } Player Me => g.Player; Human Look => Me.Look;
        /// <summary>Où l'on se trouve pour la ville : devant la porte.</summary>
        public P2 Street => Active ? door : Me.Pos;

        public bool Enter(Lot l, int floor = 0)
        {
            if (g.Law.State == LawState.Pursuit && g.Duty?.Lot != l && l.Kind != LotKind.Police) { g.Hud.Toast("Not with the constables behind you."); return false; } if (!l.Hall && !g.Society.IsOpen(l) && g.Duty?.Lot != l) { g.Hud.Toast($"{l.Name} is closed. Opens at {(int)g.Society.Venues[l.Id].Opens}:00."); return false; }
            Drop(); if (!Active) door = l.Door; Now?.QueueFree(); Lot = l; Floor = floor; g.Guns.PutAway(); Now = Room.Create(g, this, l, floor); Me.Teleport(Now.GlobalTransform * Now.Gate); Face(Now.GlobalBasis * Now.Ahead); g.Cam.Snap(Me); g.Cam.Pitch = 10; Hide(true); g.Hud.Blink(); Now.Fill(); return true;
        }
        /// <summary>La rame entre dans la station suivante : autre lieu, même place à bord.</summary>
        public void Ride(Lot l)
        {
            var old = Now; var at = old.ToLocal(Me.GlobalPosition); var with = old.Company(); int seat = Seated == null ? -1 : IndexOf(old.TrainSeats, Seated); Lot = l; Floor = 0; door = l.Door; Now = Room.Create(g, this, l, 0); Me.Teleport(Now.GlobalTransform * at); g.Cam.Snap(Me); Hide(true); Now.Fill(); Now.Aboard(with); if (seat >= 0) { Seated = Now.TrainSeats[seat]; Seated.Taken = Patron.Player; } old.QueueFree();
        }
        static int IndexOf(IReadOnlyList<Room.Chair> l, Room.Chair c) { for (int i = 0; i < l.Count; i++) if (l[i] == c) return i; return -1; }
        public void Leave()
        {
            if (!Active) return; var l = Lot; Clear(); Me.Teleport(U.V(l.Door, U.GroundY(l.Door) + .05f)); Face(U.V(l.Front)); g.World.LoadAround(l.Door, 60); g.Cam.Snap(Me); g.Hud.Blink();
        }
        /// <summary>L'ascenseur mène au toit ; sur l'aire, un hélicoptère attend.</summary>
        public void Roof()
        {
            if (!Active) return; var l = Lot; Clear(); g.World.LoadAround(l.Center, 60); Me.Teleport(U.V(l.Exit, l.Y + l.Top + .06f)); Face(U.V(l.Front)); g.Cam.Snap(Me); g.Hud.Blink(); g.Mates.Lift(Me.GlobalPosition); if (l.Pad) g.Population.Perch(l); g.Hud.Toast(l.Pad ? "The helicopter on the pad is free to use." : "Roof terrace. No room for a helicopter here.");
        }
        /// <summary>Toit d'immeuble où se tient le joueur, devant la porte de l'ascenseur.</summary>
        public Lot Hatch() { if (Active || Me.Car != null) return null; var p = Me.GlobalPosition; foreach (var l in g.City.Halls(Me.Pos)) if (Mathf.Abs(p.Y - l.Y - l.Top) < 1.5f && P2.Distance(l.Exit, Me.Pos) < 1.6f) return l; return null; }
        /// <summary>Redescend par l'ascenseur : au hall, ou droit dans la rue si la police est à nos trousses.</summary>
        public void Down(Lot l) { if (g.Law.State == LawState.Pursuit) { Me.Teleport(U.V(l.Door, U.GroundY(l.Door) + .05f)); Face(U.V(l.Front)); g.Cam.Snap(Me); g.Hud.Blink(); } else Enter(l); g.Mates.Lift(U.V(l.Door, U.GroundY(l.Door))); }
        /// <summary>Rend la ville, sans déplacer le joueur.</summary>
        public void Clear() { if (!Active) return; run = null; eating = false; Drop(); if (Seated != null) { Seated = null; Me.Script(false); } Look.Hands = null; Look.Force = Look.Act = null; Now.QueueFree(); Now = null; Hide(false); }
        void Hide(bool on) { g.World.Visible = g.Population.Visible = g.Birds.Visible = !on; g.Env.Inside(on ? Now : null); }
        void Face(Vector3 dir) { dir.Y = 0; if (dir.LengthSquared() > 1e-4f) Me.GlobalBasis = Basis.LookingAt(dir.Normalized(), Vector3.Up); }
        void Drop() { eating = false; dish?.QueueFree(); dish = null; Held = null; served = false; Look.Hands = null; }

        public void Tick(float d)
        {
            if (!Active) return; dt = d; if (Me.GlobalPosition.DistanceTo(Now.GlobalPosition) > 60 || Me.Car != null || g.Ending != Game.Fate.None) { Clear(); return; } Now.Tick(d); if (run != null) { if (!run.MoveNext()) run = null; } else if (Held != null && Seated == null) Carry();
            if (Seated != null && run == null) { nudge = g.Input.Move.Length() > .6f ? nudge + d : 0; if (nudge > .25f) Rise(); }
        }
        static readonly People.Hold Tray = new() { L = new Vector3(-.13f, 1.08f, -.3f), R = new Vector3(.13f, 1.08f, -.3f) };
        void Carry() { Look.Hands = Tray; Show(Me.GlobalTransform * new Vector3(0, 1.09f, -.36f)); }
        void Show(Vector3 at) { int part = Mathf.CeilToInt(Left * 4); if (dish == null || shown != part) { dish?.QueueFree(); var k = new MeshKit { Bevel = 0 }; k.Meal(Held, Left); dish = k.Spawn("Dish", Now, false); shown = part; } dish.GlobalPosition = at; }

        // ---- Action proposée ---------------------------------------------------------------------------
        Room.Spot spot; Room.Chair seat; Patron near;
        public string Prompt()
        {
            if (run != null) return ""; if (Seated != null) return Held != null ? Held.Drink ? "DRINK" : "EAT" : Now.Waits && Seated.Table != null && !served ? "ORDER" : "STAND";
            spot = null; seat = null; near = null; var p = Now.ToLocal(Me.GlobalPosition); float best = 1; string say = ""; foreach (var s in Now.Spots) { if (s.If != null && !s.If()) continue; float d = Flat(s.At, p) / s.R; if (d < best) { best = d; spot = s; say = s.Label; } }
            foreach (var c in Now.Chairs) { if (c.Taken != null) continue; float d = Flat(c.At, p) / .95f; if (d < best) { best = d; spot = null; seat = c; say = "SIT"; } } foreach (var a in Now.People) { if (a.Who == null || a.Leaving) continue; float d = Flat(a.Position, p) / 1.5f + .15f; if (d < best) { best = d; spot = null; seat = null; near = a; say = "TALK"; } } return say;
        }
        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
        public void Use()
        {
            string p = Prompt(); switch (p) { case "": return; case "STAND": Rise(); return; case "EAT": case "DRINK": run = Eat(); return; case "ORDER" when Seated != null: run = Order(); return; case "SIT": run = Sit(seat); return; case "TALK": near.Greet(Me.GlobalPosition); g.Hud.Talk(near.Who); return; default: spot.Go(); return; }
        }
        IEnumerator<bool> Sit(Room.Chair c)
        {
            c.Taken = Patron.Player; Seated = c; var a = Me.GlobalPosition; var b = Now.GlobalTransform * c.At; Me.Script(true); Look.Speed = 0; Look.Pose = Pose.Bench; var q = Me.GlobalBasis.GetRotationQuaternion(); var to = Basis.LookingAt(Now.GlobalBasis * c.Face, Vector3.Up).GetRotationQuaternion(); for (float t = 0; t < 1; t += dt * 2.4f) { float k = Mathf.SmoothStep(0, 1, t); Me.GlobalPosition = a.Lerp(b, k); Me.GlobalBasis = new Basis(q.Slerp(to, k)); if (Held != null) Show(Me.GlobalTransform * new Vector3(0, 1.0f, -.36f)); yield return true; }
            Me.GlobalPosition = b; Me.GlobalBasis = new Basis(to); Look.Hands = null; if (Held != null) { lap = c.Table ?? c.At + c.Face * .3f + Vector3.Up * .62f; Show(Now.GlobalTransform * lap); }
        }
        public void Rise()
        {
            if (Seated == null || run != null) return; var c = Seated; Seated = null; c.Taken = null; served = false; Me.Script(false); Me.Teleport(Now.GlobalTransform * Room.Free(c)); Look.Pose = Pose.Move; g.Cam.Snap(Me); g.Cam.Yaw = Me.Heading;
        }
        /// <summary>Quatre bouchées ou gorgées : la main va jusqu'à la bouche, la part diminue, la faim aussi.</summary>
        IEnumerator<bool> Eat()
        {
            eating = true; var d = Held; bool sit = Seated != null; var home = sit ? Me.GlobalTransform.AffineInverse() * (Now.GlobalTransform * lap) : new Vector3(.05f, 1.09f, -.36f); var mouth = new Vector3(.03f, sit ? 1.17f : 1.6f, -.17f); while (Left > .01f)
            {
                bool bit = false; for (float t = 0; t < 1; t += dt / 1.5f)
                {
                    float k = Mathf.SmoothStep(0, 1, Mathf.Clamp(t < .45f ? t / .35f : (1 - t) / .4f, 0, 1)); var hand = home.Lerp(mouth, k); Look.Hands = new People.Hold { R = hand + new Vector3(.05f, .03f, .02f), Lean = sit ? .1f : 0 }; if (d.Drink) Show(Me.GlobalTransform * (hand - new Vector3(0, .07f * k, 0))); else Show(Me.GlobalTransform * home); if (!bit && t > .45f) { bit = true; Left -= .25f; Needs.Take(g.Save, d, .25f); Me.Health = Mathf.Min(100, Me.Health + d.Health * .25f); if (d.Drink) Sfx.Gulp(); else Sfx.Munch(); } yield return true;
                }
            }
            eating = false; Drop(); served = true; if (!sit) Look.Hands = null; g.Hud.Toast($"{d.Name}: food {Percent(g.Save.Food)}, energy {Percent(g.Save.Rest)}");
        }
        public static string Percent(float v) => Mathf.RoundToInt(v) + "%";
        /// <summary>À table : quelqu'un vient prendre la commande, repart en cuisine et revient avec l'assiette.</summary>
        IEnumerator<bool> Order()
        {
            var w = Now.Waiter; var c = Seated; Dish want = null; bool asked = false, closed = false; if (w != null) { w.Go(Now.Path(w.Position, c)); for (float t = 0; !w.Idle && t < 14; t += dt) yield return true; w.Face(Now.ToGlobal(c.At)); w.Say("What can I get you?"); }
            g.Hud.DishMenu(Lot, d => { want = d; }); asked = true; while (asked && g.Hud.MenuOpen) yield return true; closed = want == null; if (closed) { if (w != null) w.Go(Now.Home(w)); served = false; yield break; } if (w != null) { w.Say(want.Name + ", coming right up."); w.Go(Now.Home(w)); for (float t = 0; !w.Idle && t < 14; t += dt) yield return true; } for (float t = 0; t < 2.5f; t += dt) yield return true;
            if (w != null) { w.Carry(want); w.Go(Now.Path(w.Position, c)); for (float t = 0; !w.Idle && t < 14; t += dt) yield return true; w.Face(Now.ToGlobal(c.At)); w.Carry(null); w.Say("Enjoy your meal."); } Give(want); lap = c.Table ?? c.At + c.Face * .4f + Vector3.Up * .76f; Show(Now.GlobalTransform * lap); if (w != null) w.Go(Now.Home(w));
        }
        /// <summary>Remet un plat au joueur : dans les mains, ou devant lui s'il est assis.</summary>
        public void Give(Dish d) { Drop(); Held = d; Left = 1; shown = -1; }
        /// <summary>Commande au comptoir.</summary>
        public void Counter(Patron by) => g.Hud.DishMenu(Lot, d => { by?.Say(d.Name + ", there you go."); by?.Act("use", 1.5f); Give(d); if (Menus.ToGo(Lot.Kind)) run = Eat(); else g.Hud.Toast("Have it standing, or find a seat."); });
        public bool Rented(Lot l) => g.Save.RoomAt == l.Id && g.Clock.Day <= g.Save.RoomDay;
        /// <summary>Joue une scène dans la pièce (exercice, danse, braquage).</summary>
        public void Play(IEnumerator<bool> scene) => run = scene;
    }

    /// <summary>Une personne à l'intérieur : client attablé ou debout, employé à son poste, serveur.</summary>
    public sealed partial class Patron : Node3D
    {
        /// <summary>Qui occupe une place : le joueur, ou quelqu'un d'autre.</summary>
        public static readonly object Player = new(), Me = new();
        public Human Look; public Citizen Who; public Room Room; public Room.Chair Chair; public Room.Post Job; public bool Leaving, Dead, Crew; public int Seed => seed; readonly Queue<Vector3> path = new(); Vector3? face; float age, say, act, bite; string rest; Label3D bubble; MeshInstance3D dish; int seed; public bool Idle => path.Count == 0; public float Fear;
        public static Patron Create(Room r, Citizen who, int seed, Job? job)
        {
            var p = new Patron { Room = r, Who = who, seed = seed, Name = "Patron" }; r.AddChild(p); p.Look = Human.Create(p); if (job is { } j) p.Look.WearJob(seed, j); else if (who != null) p.Look.Wear(who); else if (r.Party) p.Look.WearEvening(seed); else p.Look.WearRandom(seed); p.age = seed % 17; return p;
        }
        public void Go(params Vector3[] to) { path.Clear(); foreach (var v in to) path.Enqueue(v); if (Chair != null) { Chair.Taken = null; Position = Room.Free(Chair); Chair = null; } Look.Act = null; }
        public void Sit(Room.Chair c) { path.Clear(); Chair = c; c.Taken = Me; Position = c.At; Basis = Basis.LookingAt(c.Face, Vector3.Up); Look.Pose = Pose.Bench; ResetPhysicsInterpolation(); }
        public void Stand(Vector3 at, Vector3 dir, string pose) { Position = at; Basis = Basis.LookingAt(dir, Vector3.Up); rest = pose; ResetPhysicsInterpolation(); }
        public void Face(Vector3 world) => face = Room.ToLocal(world); public void Act(string clip, float t) { Look.Act = clip; act = t; }
        public void Greet(Vector3 at) { if (Chair == null && Job == null) Face(at); Look.Watch = at + Vector3.Up * 1.6f; }
        public void Say(string s)
        {
            if (bubble == null) AddChild(bubble = new Label3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 44, PixelSize = .0052f, OutlineSize = 8, OutlineModulate = new Color(.03f, .08f, .1f, .9f), Width = 700, AutowrapMode = TextServer.AutowrapMode.WordSmart, VerticalAlignment = VerticalAlignment.Bottom, Font = Ui.Bold, NoDepthTest = true, Position = Vector3.Up * 2 }); bubble.Position = Vector3.Up * (Chair != null ? 1.55f : 1.98f); bubble.Text = s; bubble.Visible = true; say = 2.4f + s.Length * .05f; Look.Speaking = true;
        }
        public void Carry(Dish d) { dish?.QueueFree(); dish = null; if (d == null) { Look.Hands = null; return; } var k = new MeshKit { Bevel = 0 }; k.Meal(d, 1); dish = k.Spawn("Tray", this, false); dish.Position = new Vector3(0, 1.09f, -.36f); Look.Hands = new People.Hold { L = new Vector3(-.13f, 1.08f, -.3f), R = new Vector3(.13f, 1.08f, -.3f) }; }
        static readonly People.Hold Raised = new() { L = new Vector3(-.36f, 1.76f, -.14f), R = new Vector3(.36f, 1.76f, -.14f) };
        public void Tick(float dt, Vector3 me)
        {
            age += dt; if (say > 0 && (say -= dt) <= 0) { bubble.Visible = false; Look.Speaking = false; } float d = me.DistanceTo(Position); Look.Watch = d < 2.6f && (age + seed) % 9 < 6 ? Room.ToGlobal(me + Vector3.Up * 1.6f) : null; if (act > 0 && (act -= dt) <= 0) Look.Act = null;
            if (Fear > 0 && !Crew) { Fear -= dt; if (Chair == null) { path.Clear(); Look.Speed = 0; Look.Pose = Job != null ? Pose.Move : Pose.Cower; Look.Hands = Job != null ? Raised : null; if (Fear <= 0) Look.Hands = null; return; } }
            if (path.Count > 0)
            {
                var to = path.Peek() - Position; to.Y = 0; float l = to.Length(); if (l < .12f) { path.Dequeue(); if (path.Count == 0) { Look.Speed = 0; if (Leaving) Dead = true; if (Chair != null) Sit(Chair); } return; }
                var dir = to / l; float v = 1.35f; Position += dir * Mathf.Min(l, v * dt); Basis = Basis.Orthonormalized().Slerp(Basis.LookingAt(dir, Vector3.Up), U.Exp(9, dt)).Orthonormalized(); Look.Speed = v; Look.Pose = Pose.Move; face = null; return;
            }
            Look.Speed = 0; if (Chair != null)
            {
                Look.Pose = Pose.Bench; if (Chair.Table is { } t && Chair.Served) { bite += dt; float c = (bite + seed % 5) % 7; if (c < 1.6f) { float k = Mathf.SmoothStep(0, 1, Mathf.Clamp(c < .7f ? c / .6f : (1.6f - c) / .7f, 0, 1)); Look.Hands = new People.Hold { R = (Transform.AffineInverse() * t + new Vector3(.05f, .05f, .02f)).Lerp(new Vector3(.08f, 1.2f, -.17f), k) }; } else Look.Hands = null; } return;
            }
            if (face is { } f) { var o = f - Position; o.Y = 0; if (o.LengthSquared() > .01f) Basis = Basis.Orthonormalized().Slerp(Basis.LookingAt(o.Normalized(), Vector3.Up), U.Exp(7, dt)).Orthonormalized(); }
            if (Job != null && !Job.Waits && Job.A.DistanceTo(Job.B) > .3f && age > 7) { age = -seed % 4; bool b = Position.DistanceTo(Job.A) < Position.DistanceTo(Job.B); path.Enqueue(b ? Job.B : Job.A); return; }
            if (Job != null) { face = d < 3 && Job.Meets ? me : Position + Job.Face; if (act <= 0) Look.Act = Job.Act is "talk" or "dance" ? null : (age % 6 < 3 ? Job.Act : null); Look.Pose = Job.Act == "dance" ? Pose.Dance : Job.Act == "talk" ? Pose.Talk : Job.Act == "dance" ? Pose.Dance : Pose.Move; return; }
            if (Crew) { Look.Pose = Pose.Move; return; }
            Look.Pose = rest switch { "dance" => Pose.Dance, "talk" => Pose.Talk, "phone" => Pose.Phone, "lift" => Pose.Lift, "stretch" => Pose.Stretch, "run" => Pose.Move, _ => Pose.Move }; if (rest == "run") Look.Speed = 2.6f; if (rest == "look" && act <= 0) { Look.Act = age % 10 < 4 ? "pick" : null; }
        }
    }
}
