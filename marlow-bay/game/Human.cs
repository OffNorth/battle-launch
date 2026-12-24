using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public enum Pose { Move, Swim, Sit, Talk, Down }

    /// <summary>Personnage articulé : un maillage déformé par 11 os, animé par calcul.</summary>
    public sealed partial class Human : Node3D
    {
        static readonly Dictionary<long, ArrayMesh> cache = new();
        static readonly Vector3[] Pivot = { new(0, .95f, 0), new(0, 1.05f, 0), new(0, 1.52f, 0), new(-.21f, 1.44f, 0), new(-.23f, 1.16f, 0), new(.21f, 1.44f, 0), new(.23f, 1.16f, 0), new(-.1f, .93f, 0), new(-.1f, .5f, 0), new(.1f, .93f, 0), new(.1f, .5f, 0) };
        static readonly int[] Up = { -1, 0, 1, 1, 3, 1, 5, 0, 7, 0, 9 };
        readonly Skeleton3D sk = new(); readonly MeshInstance3D mesh = new(); readonly Quaternion[] q = new Quaternion[11]; float phase, bobNow, delta, time, skip; public Pose Pose; public float Speed;

        public static Human Create(Node parent)
        {
            var h = new Human { Name = "Human" }; parent.AddChild(h); h.AddChild(h.sk); for (int i = 0; i < 11; i++) { h.sk.AddBone("b" + i); if (Up[i] >= 0) h.sk.SetBoneParent(i, Up[i]); h.sk.SetBoneRest(i, new Transform3D(Basis.Identity, Pivot[i] - (Up[i] < 0 ? Vector3.Zero : Pivot[Up[i]]))); h.q[i] = Quaternion.Identity; }
            h.sk.ResetBonePoses(); h.sk.AddChild(h.mesh); h.mesh.Skin = h.sk.CreateSkinFromRestTransforms(); h.mesh.Skeleton = h.mesh.GetPathTo(h.sk); h.mesh.VisibilityRangeEnd = 130; return h;
        }
        public void Wear(int skin, int hair, int top, int legs, int shoes, int hat, int style)
        {
            long key = ((skin * 31L + hair) * 31 + top) * 31 + legs; key = ((key * 31 + shoes) * 31 + hat) * 31 + style; if (!cache.TryGetValue(key, out var m)) cache[key] = m = Make(skin, hair, top, legs, shoes, hat, style); mesh.Mesh = m;
        }
        static readonly int[] Skins = { 0xF0C8A4, 0xC98F65, 0x8D5A3B, 0x5E3B28, 0xE0AC80 }, Hairs = { 0x2A1C14, 0x5B3A22, 0xB98A4A, 0x8A8A88, 0x17171A }, Tops = { 0xE8E1D0, 0x2F6F73, 0xD9552B, 0x33475B, 0xE0A030, 0x7FA05A, 0xA9B8C4 }, Trousers = { 0x2B3A4A, 0x3E4246, 0x8A7657, 0x1F4D5C };
        /// <summary>36 silhouettes au plus : assez de variété, peu de mémoire.</summary>
        public void WearRandom(int look, bool police = false)
        {
            var g = new Rng(look % 36 + 1); int skin = g.Pick(Skins), hair = g.Pick(Hairs), style = g.Range(0, 3); if (police) Wear(skin, hair, 0x24476B, 0x1C2833, 0x111111, 0x1C2833, 0); else Wear(skin, hair, g.Pick(Tops), g.Pick(Trousers), 0x2A2522, g.Chance(.2f) ? g.Pick(Tops) : -1, style);
        }
        public void WearOutfit(OutfitSpec o) => Wear(0xC98F65, 0x2A1C14, o.Top, o.Legs, o.Shoes, o.Hat, 1);

        void Rot(int i, float x, float y = 0, float z = 0) { q[i] = q[i].Slerp(U.Eul(x, y, z).GetRotationQuaternion(), U.Exp(14, delta)); sk.SetBonePoseRotation(i, q[i]); }
        public override void _Process(double d)
        {
            // Au loin, une image sur trois suffit.
            skip += (float)d; var cam = GetViewport().GetCamera3D(); if (!IsVisibleInTree() || cam != null && skip < .1f && cam.GlobalPosition.DistanceSquaredTo(GlobalPosition) > 1600) return; delta = skip; skip = 0; time += delta;
            float run = Mathf.Clamp((Speed - 2) / 4, 0, 1), amp = Mathf.Clamp(Speed / 1.4f, 0, 1) * Mathf.Lerp(26, 46, run); phase += delta * (Pose == Pose.Swim ? 3.5f : Mathf.Lerp(5.5f, 10.5f, run) * Mathf.Clamp(Speed / 1.6f, .4f, 1.4f)); float s = Mathf.Sin(phase), c = Mathf.Cos(phase), bob = 0, breathe = Mathf.Sin(time * 1.7f);
            switch (Pose)
            {
                case Pose.Swim: Rot(0, 72, s * 8); Rot(1, 0); Rot(2, -55); Rot(3, -170 + s * 60, 0, -12); Rot(4, -20); Rot(5, -170 - s * 60, 0, 12); Rot(6, -20); Rot(7, c * 22); Rot(8, 14); Rot(9, -c * 22); Rot(10, 14); break;
                case Pose.Sit: Rot(0, 0); Rot(1, -8); Rot(2, 6); Rot(3, -52); Rot(4, -28); Rot(5, -52); Rot(6, -28); Rot(7, -82); Rot(8, 72); Rot(9, -82); Rot(10, 72); break;
                case Pose.Talk: Rot(0, 0); Rot(1, breathe); Rot(2, Mathf.Sin(time * 2.3f) * 4, Mathf.Sin(time * 1.1f) * 6); Rot(3, -28 + 14 * Mathf.Sin(time * 3), 0, -8); Rot(4, -65); Rot(5, 0, 0, 6); Rot(6, -12); Rot(7, 0); Rot(8, 0); Rot(9, 0); Rot(10, 0); break;
                case Pose.Down: Rot(0, -86); Rot(1, 0); Rot(2, 10); Rot(3, 0, 0, -60); Rot(4, -20); Rot(5, 0, 0, 60); Rot(6, -20); Rot(7, 0, 0, -8); Rot(8, 15); Rot(9, 0, 0, 8); Rot(10, 4); bob = -.75f; break;
                default:
                    Rot(0, 0, s * 4 * amp / 40); Rot(1, run * 13 + breathe, -s * 7 * amp / 40); Rot(2, -run * 8); Rot(3, s * amp, 0, -5); Rot(4, -12 - run * 65); Rot(5, -s * amp, 0, 5); Rot(6, -12 - run * 65); Rot(7, -s * amp); Rot(8, Mathf.Max(0, c) * amp * 1.5f + 3); Rot(9, s * amp); Rot(10, Mathf.Max(0, -c) * amp * 1.5f + 3); bob = -Mathf.Abs(s) * amp * .0011f; break;
            }
            bobNow = Mathf.Lerp(bobNow, bob, .4f); sk.SetBonePosePosition(0, Pivot[0] + Vector3.Up * bobNow);
        }
    }

    public sealed partial class Player : CharacterBody3D
    {
        public Human Look; public Vehicle Car; CollisionShape3D shape; float fall, airPeak; Vector3 flat; public float Health = 100, Stamina = 1; public bool Swimming { get; private set; }
        public P2 Pos => U.P(GlobalPosition); public float Speed => Car != null ? Car.Speed : flat.Length(); public float Heading => U.Yaw(Car != null ? Car.GlobalBasis : GlobalBasis);
        public static Player Create(Node parent)
        {
            var p = new Player { Name = "Player", CollisionLayer = U.PlayerBit, CollisionMask = U.World | U.Vehicles, FloorSnapLength = .4f, FloorMaxAngle = Mathf.DegToRad(50) }; p.shape = new CollisionShape3D { Shape = new CapsuleShape3D { Radius = .3f, Height = 1.78f }, Position = new Vector3(0, .9f, 0) }; p.AddChild(p.shape); parent.AddChild(p); p.Look = Human.Create(p); return p;
        }
        public void Teleport(Vector3 at) { GlobalPosition = at; flat = Velocity = Vector3.Zero; fall = 0; airPeak = at.Y; shape.Disabled = Car != null; ResetPhysicsInterpolation(); }
        public void Hurt(float d) => Health = Mathf.Max(0, Health - d);
        public void Tick(TouchState input, float camYaw, float dt)
        {
            if (Car != null) { GlobalTransform = Car.Seat.GlobalTransform.Orthonormalized(); Look.Speed = 0; Look.Pose = Pose.Sit; flat = Vector3.Zero; return; }
            bool run = input.Run && Stamina > .02f && input.Move.Length() > .3f; Stamina = Mathf.Clamp(Stamina + dt * (run ? -.07f : .16f), 0, 1); var dir = new Basis(Vector3.Up, -Mathf.DegToRad(camYaw)) * new Vector3(input.Move.X, 0, -input.Move.Y); float want = Mathf.Min(1, dir.Length()) * (Swimming ? (run ? 3 : 1.9f) : run ? 6.4f : 2.6f);
            float y = GlobalPosition.Y; Swimming = City.GroundHeight(Pos) < City.SeaLevel - 1.15f && y < City.SeaLevel - .9f; bool floor = IsOnFloor(); flat = flat.MoveToward(dir.Normalized() * want, dt * (floor || Swimming ? 22 : 6));
            if (Swimming) { fall = Mathf.Lerp(fall, (City.SeaLevel - 1.12f - y) * 4, dt * 6); airPeak = y; if (input.TakeJump()) fall = 2; }
            else if (floor) { float drop = airPeak - y; if (drop > 4.5f) { Hurt((drop - 4.5f) * 14); Sfx.Crash(GlobalPosition, .5f); } airPeak = y; fall = 0; if (input.TakeJump()) fall = 5.4f; else Climb(dt); }
            else { fall -= 14 * dt; airPeak = Mathf.Max(airPeak, y); }
            Velocity = flat + Vector3.Up * fall; MoveAndSlide(); if (flat.LengthSquared() > .1f) GlobalBasis = GlobalBasis.Orthonormalized().Slerp(new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(U.P(flat)))), U.Exp(11, dt)).Orthonormalized();
            Look.Speed = flat.Length(); Look.Pose = Swimming ? Pose.Swim : Pose.Move; Health = Mathf.Min(100, Health + dt * .4f); if (GlobalPosition.Y < -20) Teleport(new Vector3(GlobalPosition.X, 2, GlobalPosition.Z));
        }
        /// <summary>Monte les trottoirs : le sol est connu par calcul, on se cale dessus.</summary>
        void Climb(float dt) { if (flat.LengthSquared() < .01f) return; var ahead = GlobalPosition + flat.Normalized() * .45f; float g = U.GroundY(U.P(ahead)), dy = g - GlobalPosition.Y; if (dy > .02f && dy < .35f) GlobalPosition += Vector3.Up * dy; }
        public void Enter(Vehicle v) { Car = v; shape.Disabled = true; v.TakeWheel(); }
        public void Exit()
        {
            var v = Car; Car = null; v.Release(); var o = v.GlobalPosition; var b = v.GlobalBasis; var at = o + Vector3.Up * v.Spec.Height; float side = v.Spec.Width * .5f + .7f, along = v.Spec.Length * .5f + .7f; var cap = new CapsuleShape3D { Radius = .28f, Height = 1.6f };
            foreach (var d in new[] { -b.X * side, b.X * side, b.Z * along, -b.Z * along }) { var c = o + d + Vector3.Up * .4f; var qy = new PhysicsShapeQueryParameters3D { Shape = cap, Transform = new Transform3D(Basis.Identity, c + Vector3.Up * .9f), CollisionMask = U.World | U.Vehicles }; if (GetWorld3D().DirectSpaceState.IntersectShape(qy, 1).Count == 0) { at = c; break; } }
            GlobalBasis = new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(b))); Teleport(at);
        }
    }
}
