using System.Collections.Generic;
using MarlowBay.Core;
using UnityEngine;

namespace MarlowBay
{
    public enum Pose { Move, Swim, Sit, Talk, Down }

    /// <summary>Personnage articulé : un seul maillage déformé par 11 os, animé par calcul.</summary>
    public sealed class Human : MonoBehaviour
    {
        static readonly Dictionary<long, Mesh> cache = new Dictionary<long, Mesh>();
        static readonly Vector3[] Pivot = { new Vector3(0, .95f, 0), new Vector3(0, 1.05f, 0), new Vector3(0, 1.52f, 0), new Vector3(-.21f, 1.44f, 0), new Vector3(-.23f, 1.16f, 0), new Vector3(.21f, 1.44f, 0), new Vector3(.23f, 1.16f, 0), new Vector3(-.1f, .93f, 0), new Vector3(-.1f, .5f, 0), new Vector3(.1f, .93f, 0), new Vector3(.1f, .5f, 0) };
        static readonly int[] Parent = { -1, 0, 1, 1, 3, 1, 5, 0, 7, 0, 9 };
        readonly Transform[] b = new Transform[11]; SkinnedMeshRenderer r; float phase; public Pose Pose; public float Speed;

        public static Human Create(Transform parent)
        {
            var g = new GameObject("Human"); g.transform.SetParent(parent, false); var h = g.AddComponent<Human>();
            for (int i = 0; i < 11; i++) { h.b[i] = new GameObject("b" + i).transform; h.b[i].SetParent(Parent[i] < 0 ? g.transform : h.b[Parent[i]], false); h.b[i].localPosition = Pivot[i] - (Parent[i] < 0 ? Vector3.zero : Pivot[Parent[i]]); }
            h.r = g.AddComponent<SkinnedMeshRenderer>(); h.r.bones = h.b; h.r.rootBone = h.b[0]; h.r.localBounds = new Bounds(Vector3.zero, new Vector3(2, 2.4f, 2)); h.r.quality = SkinQuality.Bone1; return h;
        }
        public void Wear(int skin, int hair, int top, int legs, int shoes, int hat, int style)
        {
            long key = ((skin * 31L + hair) * 31 + top) * 31 + legs; key = ((key * 31 + shoes) * 31 + hat) * 31 + style;
            if (!cache.TryGetValue(key, out var m)) cache[key] = m = Make(skin, hair, top, legs, shoes, hat, style);
            r.sharedMesh = m; r.sharedMaterial = Art.Palette;
        }
        static readonly int[] Skins = { 0xF0C8A4, 0xC98F65, 0x8D5A3B, 0x5E3B28, 0xE0AC80 }, Hairs = { 0x2A1C14, 0x5B3A22, 0xB98A4A, 0x8A8A88, 0x17171A }, Tops = { 0xE8E1D0, 0x2F6F73, 0xD9552B, 0x33475B, 0xE0A030, 0x7FA05A, 0xA9B8C4 }, Legs = { 0x2B3A4A, 0x3E4246, 0x8A7657, 0x1F4D5C };
        /// <summary>36 silhouettes au plus : assez de variété, peu de mémoire.</summary>
        public void WearRandom(int look, bool police = false)
        {
            var g = new Rng(look % 36 + 1); int skin = g.Pick(Skins), hair = g.Pick(Hairs), style = g.Range(0, 3);
            if (police) Wear(skin, hair, 0x24476B, 0x1C2833, 0x111111, 0x1C2833, 0); else Wear(skin, hair, g.Pick(Tops), g.Pick(Legs), 0x2A2522, g.Chance(.2f) ? g.Pick(Tops) : -1, style);
        }
        public void WearOutfit(OutfitSpec o) => Wear(0xC98F65, 0x2A1C14, o.Top, o.Legs, o.Shoes, o.Hat, 1);

        static Mesh Make(int skin, int hair, int top, int legs, int shoes, int hat, int style)
        {
            var k = new MeshKit();
            k.Bone = 0; k.Loft(new Vector3(0, .86f, 0), new Vector2(.33f, .22f), new Vector2(.32f, .2f), .2f, Vector2.zero, legs);
            k.Bone = 1; k.Loft(new Vector3(0, 1.04f, 0), new Vector2(.32f, .2f), new Vector2(.43f, .25f), .36f, Vector2.zero, top); k.Loft(new Vector3(0, 1.4f, 0), new Vector2(.43f, .25f), new Vector2(.18f, .16f), .09f, Vector2.zero, top);
            k.Bone = 2; k.Tube(new Vector3(0, 1.46f, 0), new Vector3(0, 1.56f, 0), .06f, .055f, skin, 6, false); k.Ball(new Vector3(0, 1.66f, .01f), new Vector3(.105f, .135f, .12f), skin, 10);
            k.Box(new Vector3(0, 1.645f, .13f), new Vector3(.03f, .045f, .035f), skin); foreach (int s in new[] { -1, 1 }) { k.Box(new Vector3(s * .042f, 1.685f, .117f), new Vector3(.026f, .016f, .012f), 0x1A1A1C); k.Box(new Vector3(s * .042f, 1.712f, .115f), new Vector3(.04f, .009f, .015f), hair); }
            k.Ball(new Vector3(0, 1.71f, -.022f), new Vector3(.114f, .115f, .118f), hair, 8); if (style == 2) k.Ball(new Vector3(0, 1.56f, -.07f), new Vector3(.1f, .16f, .06f), hair, 8);
            if (hat >= 0) { k.Tube(new Vector3(0, 1.74f, 0), new Vector3(0, 1.83f, 0), .125f, .105f, hat, 10); k.Box(new Vector3(0, 1.745f, .14f), new Vector3(.17f, .015f, .11f), hat); }
            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? -1 : 1; k.Bone = 3 + side * 2; k.Ball(new Vector3(s * .215f, 1.43f, 0), Vector3.one * .078f, top, 6); k.Tube(new Vector3(s * .215f, 1.44f, 0), new Vector3(s * .23f, 1.16f, 0), .066f, .052f, style == 0 ? top : style == 1 ? top : skin, 7);
                k.Bone++; k.Tube(new Vector3(s * .23f, 1.17f, 0), new Vector3(s * .235f, .92f, .01f), .048f, .036f, style == 1 ? top : skin, 7); k.Ball(new Vector3(s * .235f, .875f, .015f), new Vector3(.032f, .06f, .045f), skin, 6);
                k.Bone = 7 + side * 2; k.Tube(new Vector3(s * .095f, .93f, 0), new Vector3(s * .1f, .5f, 0), .092f, .066f, legs, 8); k.Bone++; k.Tube(new Vector3(s * .1f, .51f, 0), new Vector3(s * .1f, .09f, -.01f), .064f, .048f, legs, 8); k.Box(new Vector3(s * .1f, .045f, .045f), new Vector3(.095f, .09f, .27f), shoes);
            }
            var m = k.Build("Human", out _); var bind = new Matrix4x4[11]; for (int i = 0; i < 11; i++) bind[i] = Matrix4x4.Translate(-Pivot[i]); m.bindposes = bind; return m;
        }

        void Rot(int i, float x, float y = 0, float z = 0) => b[i].localRotation = Quaternion.Slerp(b[i].localRotation, Quaternion.Euler(x, y, z), 1 - Mathf.Exp(-14 * Time.deltaTime));
        void LateUpdate()
        {
            if (!r.isVisible) return;
            float run = Mathf.InverseLerp(2, 6, Speed), amp = Mathf.Clamp01(Speed / 1.4f) * Mathf.Lerp(26, 46, run); phase += Time.deltaTime * (Pose == Pose.Swim ? 3.5f : Mathf.Lerp(5.5f, 10.5f, run) * Mathf.Clamp(Speed / 1.6f, .4f, 1.4f));
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase), bob = 0, breathe = Mathf.Sin(Time.time * 1.7f + phase * .01f);
            switch (Pose)
            {
                case Pose.Swim: Rot(0, 72, s * 8); Rot(1, 0); Rot(2, -55); Rot(3, -170 + s * 60, 0, -12); Rot(4, -20); Rot(5, -170 - s * 60, 0, 12); Rot(6, -20); Rot(7, c * 22); Rot(8, 14); Rot(9, -c * 22); Rot(10, 14); break;
                case Pose.Sit: Rot(0, 0); Rot(1, -8); Rot(2, 6); Rot(3, -52); Rot(4, -28); Rot(5, -52); Rot(6, -28); Rot(7, -82); Rot(8, 72); Rot(9, -82); Rot(10, 72); break;
                case Pose.Talk: Rot(0, 0); Rot(1, breathe); Rot(2, Mathf.Sin(Time.time * 2.3f) * 4, Mathf.Sin(Time.time * 1.1f) * 6); Rot(3, -28 + 14 * Mathf.Sin(Time.time * 3), 0, -8); Rot(4, -65); Rot(5, 0, 0, 6); Rot(6, -12); Rot(7, 0); Rot(8, 0); Rot(9, 0); Rot(10, 0); break;
                case Pose.Down: Rot(0, -86); Rot(1, 0); Rot(2, 10); Rot(3, 0, 0, -60); Rot(4, -20); Rot(5, 0, 0, 60); Rot(6, -20); Rot(7, 0, 0, -8); Rot(8, 15); Rot(9, 0, 0, 8); Rot(10, 4); bob = -.75f; break;
                default:
                    Rot(0, 0, s * 4 * amp / 40); Rot(1, run * 13 + breathe, -s * 7 * amp / 40); Rot(2, -run * 8); Rot(3, s * amp, 0, -5); Rot(4, -12 - run * 65); Rot(5, -s * amp, 0, 5); Rot(6, -12 - run * 65);
                    Rot(7, -s * amp); Rot(8, Mathf.Max(0, c) * amp * 1.5f + 3); Rot(9, s * amp); Rot(10, Mathf.Max(0, -c) * amp * 1.5f + 3); bob = -Mathf.Abs(s) * amp * .0011f; break;
            }
            b[0].localPosition = Vector3.Lerp(b[0].localPosition, Pivot[0] + Vector3.up * bob, .4f);
        }
    }

    public sealed class Player : MonoBehaviour
    {
        public CharacterController Body; public Human Look; public Vehicle Car; public bool Swimming { get; private set; }
        public float Health = 100, Stamina = 1; float fall; Vector3 vel; float airPeak;
        public P2 Pos => U.P(transform.position); public float Speed => Car != null ? Car.Speed : new Vector2(vel.x, vel.z).magnitude;
        public static Player Create()
        {
            var g = new GameObject("Player") { layer = U.PlayerLayer }; var p = g.AddComponent<Player>(); p.Body = g.AddComponent<CharacterController>(); p.Body.height = 1.78f; p.Body.radius = .3f; p.Body.center = new Vector3(0, .92f, 0); p.Body.stepOffset = .35f; p.Look = Human.Create(g.transform); return p;
        }
        public void Teleport(Vector3 at) { Body.enabled = false; transform.position = at; vel = Vector3.zero; fall = 0; airPeak = at.y; Physics.SyncTransforms(); Body.enabled = Car == null; }
        public void Hurt(float d) => Health = Mathf.Max(0, Health - d);

        public void Tick(TouchState input, float camYaw)
        {
            float dt = Time.deltaTime; if (Car != null) { transform.position = Car.Seat.position; transform.rotation = Car.Seat.rotation; Look.Speed = 0; Look.Pose = Pose.Sit; return; }
            bool run = input.Run && Stamina > .02f && input.Move.magnitude > .3f; Stamina = Mathf.Clamp01(Stamina + dt * (run ? -.07f : .16f));
            var dir = Quaternion.Euler(0, camYaw, 0) * new Vector3(input.Move.x, 0, input.Move.y); float want = Mathf.Clamp01(dir.magnitude) * (Swimming ? (run ? 3f : 1.9f) : run ? 6.4f : 2.6f);
            float ground = City.GroundHeight(Pos); Swimming = ground < City.SeaLevel - 1.15f && transform.position.y < City.SeaLevel - .9f;
            var flat = Vector3.MoveTowards(new Vector3(vel.x, 0, vel.z), dir.normalized * want, dt * (Body.isGrounded || Swimming ? 22 : 6));
            if (Swimming) { fall = Mathf.Lerp(fall, (City.SeaLevel - 1.35f - transform.position.y) * 4, dt * 6); airPeak = transform.position.y; if (input.TakeJump()) fall = 2; }
            else if (Body.isGrounded)
            {
                float drop = airPeak - transform.position.y; if (drop > 4.5f) { Hurt((drop - 4.5f) * 14); Sfx.Crash(transform.position, .5f); }
                airPeak = transform.position.y; fall = -3; if (input.TakeJump()) fall = 5.4f;
            }
            else { fall -= 14f * dt; airPeak = Mathf.Max(airPeak, transform.position.y); }
            vel = flat + Vector3.up * fall; Body.Move(vel * dt);
            if (flat.sqrMagnitude > .1f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 1 - Mathf.Exp(-11 * dt));
            Look.Speed = flat.magnitude; Look.Pose = Swimming ? Pose.Swim : Pose.Move; Health = Mathf.Min(100, Health + dt * .4f);
            if (transform.position.y < -20) Teleport(new Vector3(transform.position.x, 2, transform.position.z));
        }
        public void Enter(Vehicle v) { Car = v; Body.enabled = false; v.TakeWheel(); Look.gameObject.SetActive(true); }
        public void Exit()
        {
            var v = Car; Car = null; v.Release(); Vector3 at = v.transform.position + v.transform.up * .2f;
            foreach (var o in new[] { -v.transform.right, v.transform.right, -v.transform.forward * 1.8f, v.transform.forward * 1.8f })
            { var q = v.transform.position + o * (v.Spec.Width * .5f + .7f) + Vector3.up * .6f; if (!Physics.CheckCapsule(q + Vector3.up * .1f, q + Vector3.up * 1.2f, .28f, U.SolidMask)) { at = q - Vector3.up * .3f; break; } at = v.transform.position + Vector3.up * v.Spec.Height; }
            transform.rotation = Quaternion.Euler(0, v.transform.eulerAngles.y, 0); Teleport(at);
        }
    }
}
