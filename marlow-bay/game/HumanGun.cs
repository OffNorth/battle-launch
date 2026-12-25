using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Arme tenue par un personnage. L'arme est placée dans le repère du corps (avant = -z), les deux mains vont ensuite se poser sur
    /// ses prises : elle vise donc exactement où il faut, quel que soit le geste en cours.
    /// </summary>
    public sealed partial class Human
    {
        /// <summary>Modèle d'arme : prise de la main droite à l'origine, prise de la main gauche et bout du canon (avant = -z).</summary>
        public sealed class GunModel { public ArrayMesh Mesh; public Vector3 Fore, Muzzle; public bool Long; }
        static readonly Dictionary<string, GunModel> guns = new(); public static void ForgetGuns() => guns.Clear();
        MeshInstance3D gun; GunModel model; string armed; float aim, gunW, kick, reloadT, reloadLen, twist, gunPitch;
        /// <summary>En joue ou arme basse ; hauteur visée en radians ; sens de marche par rapport au regard (radians).</summary>
        public bool Aiming; public float AimPitch, Stride; public bool Backward;
        public string Armed => armed; public float AimWeight => aim;
        public void Arm(string id) { if (id == "") id = null; if (armed == id) return; armed = id; aim = 0; reloadLen = 0; if (id == null) { if (gun != null) gun.Visible = false; model = null; return; } model = Model(id); if (gun == null) AddChild(gun = new MeshInstance3D { VisibilityRangeEnd = 90 }); gun.Mesh = model.Mesh; gun.Visible = true; }
        /// <summary>Après un changement de graphismes : le modèle d'arme n'a plus la bonne matière.</summary>
        public void Rearm() { string a = armed; armed = null; if (a != null) Arm(a); }
        public void Recoil(float k) { kick = Mathf.Min(1.4f, kick + k); joltV += Vector3.Right * k * 1.1f; }
        public void ReloadFor(float s) { reloadT = 0; reloadLen = s; }
        /// <summary>Bout du canon et axe de tir, dans le monde.</summary>
        public Vector3 Muzzle => gun != null && model != null ? gun.GlobalTransform * model.Muzzle : GlobalPosition + Vector3.Up * 1.4f;
        bool Holds => armed != null && Pose is Pose.Move or Pose.Talk;

        /// <summary>Place l'arme ; rend les points à saisir et l'orientation de l'arme, dans le repère du corps.</summary>
        Basis PlaceGun(float dt, out Vector3 right, out Vector3 left)
        {
            aim = Mathf.MoveToward(aim, Aiming ? 1 : 0, dt * 6.5f); gunW = Mathf.MoveToward(gunW, Holds && Force == null ? 1 : 0, dt * 5); kick = Mathf.MoveToward(kick, 0, dt * 7); gunPitch = Mathf.Lerp(gunPitch, AimPitch, U.Exp(18, dt)); if (gun != null) gun.Visible = armed != null && gunW > .35f;
            if (model == null) { right = left = Vector3.Zero; return Basis.Identity; } float a = Mathf.SmoothStep(0, 1, aim), sway = Mathf.Sin((moving ? ct * 2 : ct * 1.4f) * Mathf.Tau) * Mathf.Min(1, Speed * .25f), r = 0; if (reloadLen > 0) { reloadT += dt; if (reloadT >= reloadLen) reloadLen = 0; else r = Mathf.Sin(Mathf.Pi * Mathf.Clamp(reloadT / reloadLen, 0, 1)); }
            bool lng = model.Long; var low = lng ? new Vector3(.19f, 1.08f + sway * .015f, -.20f) : new Vector3(.24f, 1.02f + sway * .02f, -.27f); var high = lng ? new Vector3(.115f, 1.42f, -.27f) : new Vector3(.035f, 1.46f, -.50f);
            float down = Mathf.DegToRad(lng ? -22 : -38), side = Mathf.DegToRad(lng ? 46 : 12); var b0 = new Basis(Vector3.Up, side) * new Basis(Vector3.Right, down); var lift = new Basis(Vector3.Right, gunPitch); var neck = new Vector3(0, 1.42f, 0); high = neck + lift * (high - neck) + lift * new Vector3(0, kick * .015f, kick * .05f); var b1 = lift * new Basis(Vector3.Right, kick * .1f);
            var b = new Basis(b0.GetRotationQuaternion().Slerp(b1.GetRotationQuaternion(), a)); right = low.Lerp(high, a) + new Vector3(0, -.05f, .03f) * r; b *= new Basis(Vector3.Back, r * .45f) * new Basis(Vector3.Right, r * .3f); if (gun != null) gun.Transform = new Transform3D(b, right);
            left = right + b * model.Fore; if (!lng && a < .99f) left = left.Lerp(new Vector3(-.27f, .86f, -.06f), 1 - a); if (r > 0) left = left.Lerp(new Vector3(-.16f, .98f, -.14f), Mathf.Clamp(r * 1.5f, 0, 1)); return b;
        }
        /// <summary>Version réaliste : pieds dans le sens de la marche, mains sur l'arme.</summary>
        void HoldGun(float dt)
        {
            twist = Mathf.Lerp(twist, Holds && Aiming && Speed > .3f ? Mathf.Clamp(Stride, -.8f, .8f) : 0, U.Exp(9, dt)); if (Mathf.Abs(twist) > .01f) { var h = q[0]; q[0] = (new Quaternion(Vector3.Up, twist) * h).Normalized(); q[1] = (q[0].Inverse() * h * q[1]).Normalized(); }
            var b = PlaceGun(dt, out var r, out var l); if (gunW <= 0 || model == null) return; var f = woman ? People.Woman : People.Man; Array.Copy(q, tmp, 21); bool two = model.Long || aim > .05f; float inv = 1 / Mathf.Max(.5f, Scale.Y); r *= 1; var palmR = b * new Vector3(.026f, -.02f, .075f); var palmL = model.Long ? b * new Vector3(-.055f, -.045f, .045f) : b * new Vector3(-.045f, -.04f, .055f);
            var hold = new People.Hold { R = (r + palmR), L = two || reloadLen > 0 ? l + palmL : Vector3.Zero }; People.Grasp(tmp, f, hip, hold, false); People.Wrist(tmp, f, People.ArmR, b * new Vector3(-.12f, -.12f, -1), b * new Vector3(-1, 0, .1f)); if (two) People.Wrist(tmp, f, People.ArmL, b * (model.Long ? new Vector3(.8f, .1f, -.7f) : new Vector3(.3f, -.05f, -1)), b * (model.Long ? new Vector3(-.1f, 1, .1f) : new Vector3(1, .15f, .2f)));
            float w = gunW * gunW * (3 - 2 * gunW); for (int i = 1; i < 13; i++) q[i] = q[i].Slerp(tmp[i], w).Normalized();
        }
        /// <summary>Version légère : chaque bras se tend vers sa prise.</summary>
        void HoldGunLow(float dt)
        {
            PlaceGun(dt, out var r, out var l); if (gunW <= .4f || model == null) return; void Point(int arm, Vector3 at) { var d = at - Pivot[arm]; q[arm] = new Quaternion(Vector3.Down, d.Normalized()); q[arm + 1] = Quaternion.Identity; float len = d.Length(), full = .56f; if (len < full - .02f) { float bend = Mathf.Acos(Mathf.Clamp(len / full, -1, 1)); var x = d.Cross(Vector3.Down).Normalized(); if (x.LengthSquared() < .5f) x = Vector3.Right; q[arm] = (new Quaternion(x, bend) * q[arm]).Normalized(); q[arm + 1] = new Quaternion(q[arm].Inverse() * x, -2 * bend); } sk.SetBonePoseRotation(arm, q[arm]); sk.SetBonePoseRotation(arm + 1, q[arm + 1]); }
            Point(5, r); if (model.Long || aim > .05f || reloadLen > 0) Point(3, l);
        }

        // ---- Modèles ---------------------------------------------------------------------
        static GunModel Model(string id)
        {
            if (guns.TryGetValue(id, out var m)) return m; var k = new MeshKit { Bevel = .004f }; Ink steel = new(0x26292D, Surf.Plain, .55f, .7f), dark = new(0x17191B, Surf.Plain, .9f), wood = new(0x6B4426, Surf.WoodPainted, .8f), sand = new(0x5B5A48, Surf.Plain, .9f), brass = new(0xC59A3C, Surf.Plain, .5f, .8f); void B(float x, float y, float z, float w, float h, float l, Ink u) => k.Box(new Vector3(x, y, z), new Vector3(w, h, l), u); void T(float y0, float z0, float y1, float z1, float r, Ink u) => k.Tube(new Vector3(0, y0, z0), new Vector3(0, y1, z1), r, r, u, 8);
            // Repère du modèle : z vers l'avant, origine au creux de la main droite. Poignée inclinée, puis carcasse, canon, organes de visée.
            void Handle(float l, Ink u) => k.Loft(new Vector3(0, -l, -.028f), new Vector2(.03f, .05f), new Vector2(.032f, .052f), l, new Vector2(0, .026f), u); void Trigger() { B(0, -.012f, .068f, .008f, .006f, .06f, steel); B(0, .006f, .096f, .008f, .034f, .006f, steel); B(0, .008f, .06f, .006f, .026f, .008f, dark); }
            switch (id)
            {
                case "pistol": m = new GunModel { Fore = new Vector3(-.012f, -.02f, -.035f), Muzzle = new Vector3(0, .052f, -.165f) }; Handle(.105f, dark); B(0, .018f, .052f, .028f, .026f, .165f, dark); B(0, .05f, .052f, .031f, .038f, .2f, steel); T(.052f, .15f, .052f, .162f, .009f, dark); B(0, .073f, -.036f, .02f, .008f, .01f, dark); B(0, .073f, .142f, .005f, .009f, .012f, dark); for (int i = 0; i < 5; i++) foreach (int s in new[] { -1, 1 }) B(s * .0155f, .05f, -.034f + i * .009f, .002f, .026f, .004f, dark); Trigger(); break;
                case "smg": m = new GunModel { Long = true, Fore = new Vector3(0, .0f, -.23f), Muzzle = new Vector3(0, .058f, -.37f) }; Handle(.1f, dark); B(0, .056f, .07f, .042f, .062f, .3f, steel); B(0, .01f, .1f, .03f, .035f, .09f, dark); k.Loft(new Vector3(0, -.16f, .118f), new Vector2(.022f, .036f), new Vector2(.024f, .04f), .17f, new Vector2(0, -.012f), dark); B(0, .05f, .265f, .036f, .044f, .12f, dark); T(.058f, .32f, .058f, .37f, .011f, steel); B(0, .094f, .04f, .02f, .014f, .15f, dark); T(.115f, .0f, .115f, .06f, .014f, steel); foreach (int s in new[] { -1, 1 }) T2(k, s * .014f, .06f, -.08f, .05f, -.27f, .006f, steel); B(0, .035f, -.275f, .036f, .1f, .014f, dark); Trigger(); break;
                case "shotgun": m = new GunModel { Long = true, Fore = new Vector3(0, .015f, -.36f), Muzzle = new Vector3(0, .07f, -.72f) }; k.Loft(new Vector3(0, -.075f, -.33f), new Vector2(.036f, .02f), new Vector2(.036f, .02f), .12f, Vector2.Zero, dark); k.Hex(new Vector3(-.02f, -.075f, -.32f), new Vector3(.02f, -.075f, -.32f), new Vector3(.018f, -.03f, .0f), new Vector3(-.018f, -.03f, .0f), new Vector3(-.018f, .045f, -.32f), new Vector3(.018f, .045f, -.32f), new Vector3(.016f, .04f, .02f), new Vector3(-.016f, .04f, .02f), wood); B(0, .05f, .1f, .044f, .066f, .22f, steel); T(.07f, .2f, .07f, .72f, .0125f, steel); T(.04f, .2f, .04f, .6f, .0135f, steel); T(.04f, .28f, .04f, .44f, .024f, wood); B(.023f, .06f, .1f, .003f, .024f, .07f, brass); B(0, .085f, .705f, .005f, .01f, .01f, brass); Trigger(); break;
                default: m = new GunModel { Long = true, Fore = new Vector3(0, .02f, -.33f), Muzzle = new Vector3(0, .064f, -.62f) }; Handle(.105f, dark); B(0, .058f, .08f, .044f, .07f, .26f, dark); B(0, .015f, .1f, .032f, .03f, .1f, dark); k.Loft(new Vector3(0, -.15f, .135f), new Vector2(.024f, .058f), new Vector2(.026f, .062f), .17f, new Vector2(0, -.03f), steel); B(0, .058f, .31f, .046f, .056f, .21f, sand); T(.064f, .41f, .064f, .58f, .010f, steel); T(.064f, .57f, .064f, .62f, .015f, dark); B(0, .1f, .15f, .022f, .012f, .34f, dark); T(.128f, .04f, .128f, .15f, .018f, dark); B(0, .112f, .095f, .018f, .02f, .05f, dark); B(0, .112f, .385f, .008f, .058f, .014f, dark); T(.062f, -.05f, .062f, -.2f, .014f, dark); k.Loft(new Vector3(0, -.03f, -.24f), new Vector2(.034f, .1f), new Vector2(.036f, .15f), .115f, Vector2.Zero, sand); Trigger(); break;
            }
            m.Mesh = k.Build(); return guns[id] = m;
        }
        static void T2(MeshKit k, float x, float y0, float z0, float y1, float z1, float r, Ink u) => k.Tube(new Vector3(x, y0, z0), new Vector3(x, y1, z1), r, r, u, 6);
    }
}
