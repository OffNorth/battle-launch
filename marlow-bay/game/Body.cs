using System;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Corps visible d'un habitant. Le cerveau reste dans Society : ici on montre ce qu'il a décidé (gestes, place, paroles)
    /// et ses réflexes immédiats (fuir, appeler, aider quelqu'un à terre).
    /// </summary>
    public sealed partial class Body : Node3D
    {
        static ArrayMesh[] dogs; public Citizen Who; Human look; public Human Shape => look; Label3D bubble; MeshInstance3D dog; Body helping; float flee, down, talk, call, probe, sayT, hop, murmur, patience; int heard; bool wall, wall2, greeted, reply; Vector3 danger;
        public bool Busy => flee > 0 || down > 0; public bool IsDown => down > 0; public P2 Pos => U.P(GlobalPosition); public string Bubble => bubble.Visible ? bubble.Text : "";
        /// <summary>Position relevée une fois par pas.</summary>
        public P2 Spot; public float High; public void Note() { var p = GlobalPosition; Spot = U.P(p); High = p.Y; }
        public static Body Create(Node p)
        {
            var b = new Body(); p.AddChild(b); b.look = Human.Create(b);
            b.bubble = new Label3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 44, PixelSize = .0064f, OutlineSize = 8, OutlineModulate = new Color(.03f, .08f, .1f, .9f), Width = 760, AutowrapMode = TextServer.AutowrapMode.WordSmart, VerticalAlignment = VerticalAlignment.Bottom, VisibilityRangeEnd = 16, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; b.AddChild(b.bubble); return b;
        }
        public void Bind(Citizen c, Game g)
        {
            Who = c; c.Embodied = true; flee = down = talk = call = sayT = 0; helping = null; greeted = false; patience = 0; murmur = 1 + c.Id % 7; reply = c.MetBy >= 0; heard = c.SayId; bubble.Visible = false; Reset2(); sunning = Human.Sunning(c); look.Wear(c); look.Pose = Pose.Move; var p = Stand(c, g, out _, out _); GlobalPosition = U.V(p, U.GroundY(p)); Note(); bubble.Position = Vector3.Up * (1.98f * look.Scale.Y + c.Id % 4 * .2f); ResetPhysicsInterpolation(); Visible = true;
            bool pet = c.Id % 8 == 3 && c.Now != Activity.Work; if (pet && dog == null) { dog = new MeshInstance3D { TopLevel = true, VisibilityRangeEnd = 90 }; AddChild(dog); } if (dog != null) { dog.Visible = pet; if (pet) { dogs ??= new[] { Dog(0x8A5A34), Dog(0x2A2522), Dog(0xD8C7A0) }; dog.Mesh = dogs[c.Id / 8 % 3]; dog.GlobalPosition = GlobalPosition; dog.ResetPhysicsInterpolation(); } }
        }
        public static void Forget() => dogs = brollies = null;
        public void Redress() { if (Who == null) return; look.Wear(Who); if (shade) { shade = false; Shelter(true); } if (dog != null && dog.Visible) { dogs ??= new[] { Dog(0x8A5A34), Dog(0x2A2522), Dog(0xD8C7A0) }; dog.Mesh = dogs[Who.Id / 8 % 3]; } }
        public void Unbind() { look.Firm(); if (Who != null) Who.Embodied = false; Who = null; Visible = false; if (dog != null) dog.Visible = false; }
        static ArrayMesh Dog(int c)
        {
            var k = new MeshKit(); k.Loft(new Vector3(0, .26f, -.02f), new Vector2(.17f, .56f), new Vector2(.15f, .5f), .2f, Vector2.Zero, c); k.Box(new Vector3(0, .54f, .33f), new Vector3(.16f, .17f, .2f), c); k.Box(new Vector3(0, .5f, .47f), new Vector3(.09f, .09f, .13f), c); k.Box(new Vector3(0, .53f, .54f), new Vector3(.05f, .04f, .02f), 0x111111);
            foreach (int s in new[] { -1, 1 }) { k.Box(new Vector3(s * .07f, .65f, .3f), new Vector3(.04f, .1f, .06f), 0x3A2A1C); foreach (float z in new[] { -.22f, .2f }) k.Tube(new Vector3(s * .06f, 0, z), new Vector3(s * .06f, .3f, z), .025f, .03f, c, 5); } k.Tube(new Vector3(0, .43f, -.28f), new Vector3(0, .62f, -.42f), .025f, .015f, c, 5); return k.Build();
        }

        // ---- Où et comment se tenir ------------------------------------------------
        static P2 Slot(Lot l, int id)
        {
            if (l.Kind == LotKind.Beach) return U.Towel(l, id); if (l.Open) { float a = id * 2.4f, r = 4 + id % 4 * .45f; return l.Center + new P2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
            return l.At(Mathf.Clamp((id * 5 % 9 - 5) * 1.1f, -l.W * .42f, l.W * .12f), l.D * .5f + .8f + id % 3 * .75f);
        }
        static P2 Stand(Citizen c, Game g, out Pose pose, out P2? face)
        {
            pose = Pose.Move; face = null; if (c.Hold == 1) pose = Pose.Wave; if (c.Travelling) { var d = c.Route.Dir; return c.Position + new P2(d.Z, -d.X) * ((c.Id % 5 - 2) * .22f); }
            var l = c.At; var people = g.Society.People; string id = c.Doing?.Id ?? ""; var step = new P2(.8f, .6f);
            if (c.MetBy >= 0) { var o = people[c.MetBy]; if (o.At == l && !o.Travelling) { pose = Pose.Talk; var s = Slot(l, c.Id); face = s + step; return s; } }
            if (c.With >= 0 && id is "chat" or "date" or "visit" or "confront" or "borrow") { var o = people[c.With]; if (o.At == l && !o.Travelling) { pose = Pose.Talk; var s = Slot(l, o.Id); face = s; return s + step; } }
            if (l.Kind == LotKind.Park && (id == "bench" || id == "stroll" && c.Id % 2 == 0)) { pose = Pose.Bench; var s = U.BenchSeat(l, c.Id); face = l.Center; return s; }
            face = l.Open ? l.Center : l.At(0, l.D * .5f + l.Setback + 9); if (pose != Pose.Wave) pose = id switch { "party" => Pose.Dance, "beach" => Pose.Lie, "jog" or "gym" => Pose.Stretch, "haul" or "oddjob" => Pose.Lift, "mingle" or "respond" or "eatout" => Pose.Talk, "steal" or "stroll" or "explore" => Pose.Phone, _ => Pose.Move }; if (pose == Pose.Lie) face = null; return Slot(l, c.Id);
        }

        /// <summary>Regard, lèvres, objet en main et geste de métier (version réaliste).</summary>
        void Alive(Pose pose, P2? face, float speed, float gy, Vector3 me, Game g)
        {
            float near = me.DistanceTo(GlobalPosition); look.Speaking = sayT > .4f; look.Holding = Who.Id % 7 == 2 && Who.Now is not (Activity.Work or Activity.Exercise) ? Human.Item.Phone : Human.Item.None; look.Act = speed > .1f || flee > 0 ? null : Gesture(Who, pose);
            if (pose == Pose.Talk && face != null) look.Watch = U.V(face.Value, gy + 1.62f); else if (near < (sayT > 0 ? 10 : 4.5f) && (sayT > 0 || Who.Traits.Outgoing > .35f)) look.Watch = me + Vector3.Up * (g.Player.Car == null ? 1.62f : .7f); else look.Watch = null;
        }
        static string Gesture(Citizen c, Pose pose)
        {
            int k = c.Id % 6; return (c.Doing?.Id ?? "") switch
            {
                "haul" or "oddjob" => k < 4 ? "pick" : "fix", "parcel" => "use", "patrol" => k < 2 ? "direct" : k < 4 ? "arms" : null, "eatout" => k < 3 ? "drink" : null, "borrow" => "yes", "confront" => k < 3 ? "no" : null,
                "stroll" or "explore" => pose == Pose.Bench ? null : k < 2 ? null : k < 4 ? "look" : "drink", "steal" => k < 3 ? "look" : null, _ => null
            };
        }

        // ---- Réflexes ----------------------------------------------------------------
        public void Scare(Vector3 from, float t)
        {
            if (down > 0) return; danger = from; talk = 0; helping = null; float far = from.DistanceTo(GlobalPosition); if (Who.Traits.Lawful > .55f && far > 7 && call <= 0) { call = 3.5f; Say("Constables? Come quickly!"); } else if (flee <= 0) Say(Who.Traits.Courage > .7f ? "Hey! Cut it out!" : "Help! Somebody!"); flee = Mathf.Max(flee, t * (1.3f - Who.Traits.Courage * .7f));
        }
        void Face(Vector3 d, float k) { d.Y = 0; if (d.LengthSquared() > .001f) GlobalBasis = GlobalBasis.Orthonormalized().Slerp(new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(U.P(d)))), k).Orthonormalized(); }
        public void Chat(Vector3 to) { talk = 4; Face(to - GlobalPosition, 1); }
        public void KnockDown(string why = "Got hit by a car", float time = 7) { if (down <= 0) { Reset2(); Game.I.Society.Hurt(Who, .45f, why); Say("Argh!"); } down = Mathf.Max(down, time); flee = call = 0; helping = null; }
        /// <summary>Accourt auprès d'une personne à terre.</summary>
        public bool Help(Body b) { if (Busy || helping != null || b == this || Who.Hold != 0) return false; helping = b; Say("Hold on, I'm coming!"); return true; }
        public void Say(string t) { bubble.Text = t; bubble.Visible = true; sayT = 2.2f + t.Length * .045f; }

        float stand;
        /// <summary>Au bord d'un passage piéton : attend son feu, et que la voie soit libre.</summary>
        bool Kerb(Game g)
        {
            var r = Who.Route; if (r.Next is not { Foot: true } m || r.Gap(m) is < 0 or > 1.1f || m.Index + 1 >= r.Points.Count) return false; if (m.Node.Kind == NodeKind.Lights) return Routes.Light(m.Node, m.Arm, g.LightTime) != 0; return g.Population.Coming((r.Points[m.Index] + r.Points[m.Index + 1]) * .5f);
        }
        bool sunning;
        public void Tick(float dt, Game g)
        {
            if (Who != null && sunning != Human.Sunning(Who) && (GlobalPosition.DistanceTo(g.Player.GlobalPosition) > 9 || !g.Cam.IsPositionInFrustum(GlobalPosition + Vector3.Up))) { sunning = !sunning; look.Wear(Who); } /* il se change en s'installant sur le sable, ou en repartant */
            if (sayT > 0 && (sayT -= dt) <= 0) bubble.Visible = false; if (heard != Who.SayId) { heard = Who.SayId; if (sayT <= 0 && down <= 0) Say(Who.Say); }
            if ((murmur -= dt) <= 0) { bool pair = look.Pose == Pose.Talk; murmur = pair ? 5.5f + Who.Id % 4 : 16 + Who.Id % 13; reply = !reply; if (!Busy && sayT <= 0 && Who.Hold == 0 && GlobalPosition.DistanceTo(g.Player.GlobalPosition) < 14) Say(g.Society.Line(Who, pair && reply)); }
            Vector3 pos = GlobalPosition, dir = Vector3.Zero, me = g.Player.GlobalPosition; float speed = 0; if (look.Limp) { look.Tumble(this, dt); down = Mathf.Max(down, 3); return; } if (down > 0) { down -= dt; look.Pose = Pose.Down; look.Speed = 0; if (down <= 0) { Say("I need a doctor..."); Who.Doing = null; if (!Who.Travelling) g.Society.Think(Who); } return; }
            if (React(dt, g, pos, me)) return;
            if (call > 0) { call -= dt; look.Pose = Pose.Phone; look.Speed = 0; Face(danger - pos, Mathf.Min(1, dt * 6)); return; }
            var pose = Pose.Move; P2? face = null;
            if (flee > 0)
            {
                flee -= dt; dir = pos - danger; dir.Y = 0; dir = dir.Normalized(); var turn = dir.Rotated(Vector3.Up, Who.Id % 2 == 0 ? 1.4f : -1.4f); if ((probe -= dt) <= 0) { probe = .2f; var e = pos + Vector3.Up; wall = U.Ray(this, e, e + dir * 2, U.World | U.Vehicles, out _); wall2 = wall && U.Ray(this, e, e + turn * 1.4f, U.World | U.Vehicles, out _); } if (wall) dir = turn; speed = wall2 ? 0 : 4.8f; if (wall2) pose = Pose.Cower;
            }
            else if (talk > 0) { talk -= dt; look.Pose = Pose.Talk; look.Speed = 0; return; }
            else if (helping != null)
            {
                if (!IsInstanceValid(helping) || !helping.IsDown || helping.Who == null) helping = null; else { dir = helping.GlobalPosition - pos; dir.Y = 0; float d = dir.Length(); if (d > 25) helping = null; else if (d > 1.3f) { dir /= d; speed = Mathf.Min(4.2f, d / dt); } else { Face(dir, Mathf.Min(1, dt * 8)); pose = Pose.Cower; dir = Vector3.Zero; if (helping.down > 2) { helping.down = 2; helping.Who.Remember(MemoryKind.Helped, Who.Id, g.Clock.Total); Who.Remember(MemoryKind.Greeted, helping.Who.Id, g.Clock.Total); Say("Easy. Can you stand?"); } } }
            }
            else
            {
                long m0 = Meter.Go(); var at = Stand(Who, g, out pose, out face); Meter.End(Meter.Of.Place, m0); var to = U.V(at, pos.Y) - pos; to.Y = 0; float d = to.Length(), pace = Who.Hold == 1 ? 0 : Who.Doing?.Id == "jog" || Who.Hurry ? 3.3f : 1.25f + Who.Id % 5 * .1f; bool blocked = g.Population.VehicleAhead(U.P(pos), U.P(-GlobalBasis.Z), 1.6f); patience = blocked ? patience + dt : Mathf.Max(0, patience - dt * .5f); if (patience > 2.5f) blocked = false; /* contourne une voiture arrêtée au lieu d'attendre sans fin */ if (Who.Travelling && Kerb(g)) { if ((stand += dt) < 25) blocked = true; } else stand = 0; if (Who.Travelling && d < 1.2f && !blocked) Who.Route.Advance(pace * dt);
                if (d > .15f && !blocked) { dir = to / d; speed = Mathf.Min(d > 3 ? pace * 1.8f : pace * 1.12f, d / dt); pose = Pose.Move; } else if (Who.Hold == 1) face = g.Player.Pos;
                if (!greeted && pos.DistanceTo(me) < 4 && g.Player.Car == null) { greeted = true; float o = Who.OpinionOf(Citizen.PlayerId); if (o < -.45f) { Say("Stay away from me!"); if (Who.Traits.Courage < .5f) Scare(me, 4); } else if (o > .3f) { Say("Good to see you!"); hail = 2.4f; } else if (sayT <= 0 && Who.Traits.Outgoing > .6f) Say(g.Weather.Current == Weather.Rain ? "Some weather, huh?" : g.Clock.Hour < 12 ? "Morning!" : g.Clock.Hour < 18 ? "Afternoon." : "Evening!"); }
            }
            long m1 = Meter.Go(); pos += dir * speed * dt; float gy = U.GroundY(pos); pos.Y = Mathf.Lerp(pos.Y, gy, Mathf.Min(1, dt * 12)); GlobalPosition = pos; if (speed > .1f) Face(dir, Mathf.Min(1, dt * 8)); else if (face != null) Face(U.V(face.Value) - pos, Mathf.Min(1, dt * 6)); look.Pose = pose; look.Speed = speed; if (Art.Rich) Alive(pose, face, speed, gy, me, g); Notice(dt, g, pos, speed); Meter.End(Meter.Of.Reflex, m1);
            if (dog != null && dog.Visible) { var t = pos + GlobalBasis.X * .75f + GlobalBasis.Z * .35f; var q = dog.GlobalPosition.Lerp(t, U.Exp(5, dt)); hop += dt * (4 + speed * 5); q.Y = gy + (speed > .2f ? Mathf.Abs(Mathf.Sin(hop)) * .05f : 0); dog.GlobalPosition = q; dog.GlobalBasis = GlobalBasis; }
        }
    }
}
