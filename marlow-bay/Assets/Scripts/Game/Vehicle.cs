using System.Collections.Generic;
using MarlowBay.Core;
using UnityEngine;
#if UNITY_6000_0_OR_NEWER
using PhysicsMaterial_ = UnityEngine.PhysicsMaterial;
#else
using PhysicsMaterial_ = UnityEngine.PhysicMaterial;
#endif

namespace MarlowBay
{
    /// <summary>
    /// Tous les véhicules. Terre : quatre rayons de suspension, adhérence latérale limitée par la charge, moteur, freins, frein à main.
    /// Mer : flottabilité en quatre points. Le trafic est « sur rail » (cinématique) tant que rien ne le heurte.
    /// </summary>
    public sealed class Vehicle : MonoBehaviour
    {
        static int nextId; static readonly Dictionary<string, (Mesh body, Mesh cabin, Mesh wheel)> meshes = new Dictionary<string, (Mesh, Mesh, Mesh)>();
        public VehicleSpec Spec; public Rigidbody Rb; public Transform Seat, Eye; public OwnedVehicle Owned; public Citizen Driver; public RouteFollower Rail;
        public int Id, Paint; public float Throttle, Steer, BrakeInput, Health = 100; public bool Handbrake, PlayerDriven, Wrecked;
        public System.Action<Vehicle, Collision, float> Crashed;
        Transform visual; readonly Transform[] wheels = new Transform[4]; GameObject cabin, dash; Transform rim; Light lampL; Light beaconR, beaconB; AudioSource engine, siren; ParticleSystem smoke; MeshFilter bodyFilter; Mesh ownMesh;
        float idle, steerNow, spin, railSpeed, lean; readonly float[] compress = new float[4]; int groundedWheels;
        public float Speed => Rail != null ? railSpeed : U.Vel(Rb).magnitude; public float Forward => Rail != null ? railSpeed : Vector3.Dot(U.Vel(Rb), transform.forward);
        public bool IsBoat => Spec.Class == VehicleClass.Boat; bool Bike => Spec.Class == VehicleClass.Motorcycle; float Boost => 1 + (Owned?.Engine ?? 0) * .1f;
        public P2 Pos => U.P(transform.position);

        public static Vehicle Create(VehicleSpec s, int paint, Vector3 at, float yaw)
        {
            var g = new GameObject(s.Name) { layer = U.Vehicles }; g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); var v = g.AddComponent<Vehicle>(); v.Spec = s; v.Id = ++nextId; v.Paint = paint; v.Setup(); return v;
        }
        void Setup()
        {
            Rb = gameObject.AddComponent<Rigidbody>(); Rb.mass = Spec.Mass; Rb.interpolation = RigidbodyInterpolation.Interpolate; Rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; Rb.maxAngularVelocity = 6;
            var c = gameObject.AddComponent<BoxCollider>(); float clear = IsBoat ? -.5f : Spec.WheelRadius * .75f; c.size = new Vector3(Spec.Width, Spec.Height - clear, Spec.Length * .97f); c.center = new Vector3(0, clear + c.size.y * .5f, 0);
            c.sharedMaterial = Slick(); Rb.centerOfMass = new Vector3(0, IsBoat ? -.1f : Spec.WheelRadius * (Bike ? 1f : .9f), 0); Rb.inertiaTensor = new Vector3(Spec.Length * Spec.Length, Spec.Length * Spec.Length * 1.05f, Spec.Width * Spec.Width + 1) * Spec.Mass / 11f; Rb.inertiaTensorRotation = Quaternion.identity;
            visual = new GameObject("Visual").transform; visual.SetParent(transform, false); Seat = new GameObject("Seat").transform; Seat.SetParent(visual, false); Eye = new GameObject("Eye").transform; Eye.SetParent(visual, false);
            BuildVisual();
        }
        static PhysicsMaterial_ slick; static PhysicsMaterial_ Slick() { if (slick == null) slick = new PhysicsMaterial_ { dynamicFriction = .2f, staticFriction = .2f, bounciness = .1f }; return slick; }

        // ---- Apparence -------------------------------------------------------
        void BuildVisual()
        {
            string key = Spec.Id + Paint; if (!meshes.TryGetValue(key, out var m)) meshes[key] = m = Shapes(Spec, Catalog.Paints[Paint % Catalog.Paints.Length]);
            bodyFilter = Part("Body", m.body, visual); if (m.cabin != null) cabin = Part("Cabin", m.cabin, visual).gameObject;
            if (!IsBoat) for (int i = 0; i < (Bike ? 2 : 4); i++) { wheels[i] = Part("Wheel", m.wheel, visual).transform; wheels[i].localPosition = WheelPos(i); }
            float L = Spec.Length, W = Spec.Width, H = Spec.Height;
            switch (Spec.Class)
            {
                case VehicleClass.Motorcycle: Seat.localPosition = new Vector3(0, -.13f, -.2f); Eye.localPosition = new Vector3(0, 1.5f, .05f); break;
                case VehicleClass.Boat: Seat.localPosition = new Vector3(0, -.05f, -.5f); Eye.localPosition = new Vector3(0, 1.55f, -.2f); break;
                case VehicleClass.Truck: Seat.localPosition = new Vector3(-.5f, .55f, L * .36f); Eye.localPosition = new Vector3(-.5f, 2.2f, L * .39f); break;
                default: Seat.localPosition = new Vector3(-W * .21f, H * .5f - 1.05f, -.15f); Eye.localPosition = new Vector3(-W * .21f, H * .84f, .05f); break;
            }
        }
        static MeshFilter Part(string n, Mesh m, Transform p) { var g = new GameObject(n) { layer = U.Vehicles }; g.transform.SetParent(p, false); var f = g.AddComponent<MeshFilter>(); f.sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = Art.Palette; return f; }
        Vector3 WheelPos(int i) => Bike ? new Vector3(0, Spec.WheelRadius, (i == 0 ? .36f : -.36f) * Spec.Length) : new Vector3((i % 2 == 0 ? -1 : 1) * (Spec.Width * .5f - .12f), Spec.WheelRadius, (i < 2 ? .31f : -.31f) * Spec.Length);

        static (Mesh, Mesh, Mesh) Shapes(VehicleSpec s, int paint)
        {
            const int Glass = 0x1B2A33, Dark = 0x1A1D20, Head = 0xFFF1CF, Tail = 0xE02A1E; float L = s.Length, W = s.Width, H = s.Height, R = s.WheelRadius; var k = new MeshKit(); var c = new MeshKit(); bool hasCabin = true;
            void Lights(float y, float z0, float z1, float w) { foreach (int q in new[] { -1, 1 }) { k.Box(new Vector3(q * w, y, z0), new Vector3(W * .2f, .12f, .06f), Head, true); k.Box(new Vector3(q * w, y + .04f, -z1), new Vector3(W * .24f, .1f, .06f), Tail, true); } }
            void Arches() { foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) k.Tube(new Vector3(a * (W * .5f - .2f), R, b * L * .31f), new Vector3(a * (W * .5f + .012f), R, b * L * .31f), R * 1.16f, R * 1.16f, Dark, 14); }
            switch (s.Class)
            {
                case VehicleClass.Motorcycle:
                    hasCabin = false; k.Loft(new Vector3(0, .62f, .12f), new Vector2(.24f, .7f), new Vector2(.2f, .45f), .3f, new Vector2(0, -.05f), paint); k.Loft(new Vector3(0, .74f, -.5f), new Vector2(.22f, .75f), new Vector2(.16f, .5f), .13f, new Vector2(0, -.08f), Dark); k.Box(new Vector3(0, .45f, 0), new Vector3(.3f, .34f, .5f), 0x6A7178);
                    foreach (int q in new[] { -1, 1 }) { k.Tube(new Vector3(q * .1f, .95f, .5f), new Vector3(q * .1f, R, L * .36f), .03f, .03f, 0xAEB4B8, 6); k.Tube(new Vector3(q * .1f, .5f, -.2f), new Vector3(q * .1f, R, -L * .36f), .03f, .03f, 0xAEB4B8, 6); k.Tube(new Vector3(0, 1.0f, .45f), new Vector3(q * .36f, 1.06f, .3f), .025f, .025f, Dark, 6); }
                    k.Tube(new Vector3(.2f, .35f, 0), new Vector3(.22f, .5f, -.8f), .05f, .07f, 0xAEB4B8, 8); k.Loft(new Vector3(0, .84f, .56f), new Vector2(.3f, .2f), new Vector2(.2f, .06f), .3f, new Vector2(0, -.1f), paint); k.Box(new Vector3(0, .92f, .67f), new Vector3(.18f, .1f, .04f), Head, true); k.Box(new Vector3(0, .84f, -.92f), new Vector3(.14f, .06f, .04f), Tail, true); break;
                case VehicleClass.Boat:
                    hasCabin = false; k.Loft(new Vector3(0, -.55f, -.3f), new Vector2(W * .55f, L * .7f), new Vector2(W, L * .82f), 1.05f, new Vector2(0, -.1f), 0xF1ECE0); k.Loft(new Vector3(0, .05f, L * .3f), new Vector2(W * .8f, L * .3f), new Vector2(W * .55f, L * .4f), .5f, new Vector2(0, .2f), paint);
                    k.Box(new Vector3(0, .52f, -.4f), new Vector3(W + .06f, .1f, L * .82f), paint); k.Box(new Vector3(0, .8f, .55f), new Vector3(W * .7f, .6f, .5f), 0xF1ECE0); k.Loft(new Vector3(0, 1.1f, .65f), new Vector2(W * .7f, .08f), new Vector2(W * .55f, .05f), .45f, new Vector2(0, -.25f), Glass); k.Box(new Vector3(0, .72f, -.65f), new Vector3(1.3f, .35f, .6f), 0x9A7B55); k.Box(new Vector3(0, .6f, -L * .46f), new Vector3(.5f, .9f, .4f), Dark); break;
                case VehicleClass.Truck:
                    k.Box(new Vector3(0, R + .15f, 0), new Vector3(W * .8f, .3f, L * .96f), Dark); k.Loft(new Vector3(0, R, L * .37f), new Vector2(W, L * .25f), new Vector2(W * .96f, L * .22f), 1.2f, Vector2.zero, paint); k.Box(new Vector3(0, R + .3f + (H - R) * .45f, -L * .14f), new Vector3(W, (H - R) * .85f, L * .68f), 0xE8E6DF); k.Box(new Vector3(0, H * .55f, -L * .14f), new Vector3(W + .02f, .35f, L * .68f), paint);
                    c.Loft(new Vector3(0, R + 1.2f, L * .37f), new Vector2(W * .96f, L * .22f), new Vector2(W * .84f, L * .15f), .85f, new Vector2(0, -.12f), Glass); c.Box(new Vector3(0, R + 2.07f, L * .355f), new Vector3(W * .86f, .08f, L * .16f), paint); Lights(R + .3f, L * .497f, L * .48f, W * .36f); Arches(); break;
                default:
                    bool low = s.Class == VehicleClass.Super || s.Class == VehicleClass.Sports, suv = s.Class == VehicleClass.Suv; float belt = H * (low ? .6f : .57f), floor = R * .62f; int col = s.Class == VehicleClass.Police ? 0xF1F1EC : paint;
                    k.Loft(new Vector3(0, floor, 0), new Vector2(W * .95f, L * .96f), new Vector2(W, L), (belt - floor) * .55f, Vector2.zero, col); k.Loft(new Vector3(0, floor + (belt - floor) * .55f, 0), new Vector2(W, L), new Vector2(W * .88f, L * (low ? .8f : .92f)), (belt - floor) * .45f, new Vector2(0, low ? -L * .05f : 0), col);
                    k.Box(new Vector3(0, floor + .06f, 0), new Vector3(W * 1.01f, .12f, L * .55f), Dark); k.Box(new Vector3(0, floor + .14f, L * .49f), new Vector3(W * .6f, .16f, .06f), Dark); foreach (int q in new[] { -1, 1 }) k.Box(new Vector3(q * (W * .5f + .06f), belt + .06f, L * .13f), new Vector3(.16f, .11f, .1f), col);
                    if (s.Class == VehicleClass.Super) { k.Box(new Vector3(0, belt + .2f, -L * .45f), new Vector3(W * .92f, .035f, .3f), Dark); foreach (int q in new[] { -1, 1 }) k.Box(new Vector3(q * W * .32f, belt + .08f, -L * .45f), new Vector3(.04f, .24f, .18f), Dark); }
                    if (s.Class == VehicleClass.Police) k.Box(new Vector3(0, (floor + belt) * .52f, 0), new Vector3(W * 1.015f, .22f, L * .8f), 0x24476B);
                    float ch = H - belt - .05f, cl = L * (suv ? .66f : low ? .46f : .52f), cz = suv ? -L * .1f : -L * .06f; c.Loft(new Vector3(0, belt - .01f, cz), new Vector2(W * .87f, cl), new Vector2(W * .7f, cl * (suv ? .8f : .52f)), ch, new Vector2(0, suv ? -.08f : -.1f), Glass); c.Box(new Vector3(0, H - .035f, cz + (suv ? -.08f : -.1f)), new Vector3(W * .72f, .06f, cl * (suv ? .82f : .55f)), col);
                    if (s.Class == VehicleClass.Police) { c.Box(new Vector3(-.3f, H + .05f, cz - .1f), new Vector3(.5f, .11f, .24f), 0xFF3524, true); c.Box(new Vector3(.3f, H + .05f, cz - .1f), new Vector3(.5f, .11f, .24f), 0x2F6BFF, true); } Lights(floor + (belt - floor) * .55f, L * .488f, L * .49f, W * .34f); Arches(); break;
            }
            var w = new MeshKit(); float t = s.Class == VehicleClass.Motorcycle ? .08f : .12f + R * .1f; w.Tube(new Vector3(-t, 0, 0), new Vector3(t, 0, 0), R, R, 0x17181A, 14); w.Tube(new Vector3(-t - .006f, 0, 0), new Vector3(t + .006f, 0, 0), R * .62f, R * .62f, 0xAEB4B8, 10); for (int i = 0; i < 3; i++) { w.M = Matrix4x4.Rotate(Quaternion.Euler(i * 60, 0, 0)); w.Box(Vector3.zero, new Vector3(t * 2 + .03f, R * 1.15f, R * .16f), 0x6A7178); }
            return (k.Build(s.Id, out _, true), hasCabin ? c.Build(s.Id + "Cabin", out _) : null, w.Build(s.Id + "Wheel", out _));
        }
        public void Repaint(int paint) { Paint = paint; if (Owned != null) Owned.Paint = paint; bodyFilter.sharedMesh = null; if (ownMesh != null) Destroy(ownMesh); ownMesh = null; foreach (Transform t in visual) if (t != Seat && t != Eye) Destroy(t.gameObject); dash = null; Array(); BuildVisual(); SetInterior(false); }
        void Array() { for (int i = 0; i < 4; i++) wheels[i] = null; cabin = null; }
        public void Repair() { Health = 100; Wrecked = false; Repaint(Paint); if (smoke != null) { var e = smoke.emission; e.rateOverTime = 0; } }

        public void SetInterior(bool on)
        {
            if (cabin != null) cabin.SetActive(!on); if (!on) { if (dash != null) dash.SetActive(false); return; }
            if (dash == null && Spec.Class != VehicleClass.Motorcycle)
            {
                var k = new MeshKit(); var e = Eye.localPosition; float w = Spec.Width * .43f, roof = IsBoat ? 0 : Mathf.Max(Spec.Height - .06f, e.y + .22f); k.Box(new Vector3(0, e.y - .4f, e.z + .72f), new Vector3(w * 2, .24f, .42f), 0x2A2E32); k.Box(new Vector3(e.x, e.y - .25f, e.z + .6f), new Vector3(.34f, .1f, .08f), 0x121417); k.Box(new Vector3(e.x, e.y - .25f, e.z + .555f), new Vector3(.26f, .06f, .02f), 0x7FE0D0, true);
                if (!IsBoat) { foreach (int q in new[] { -1, 1 }) k.Tube(new Vector3(q * w, e.y - .3f, e.z + .95f), new Vector3(q * w * .85f, roof, e.z + .3f), .035f, .035f, 0x1A1D20, 6); k.Box(new Vector3(0, roof, e.z - .2f), new Vector3(w * 1.8f, .05f, 1), 0x3A3F44); }
                dash = k.Spawn("Dash", visual, false); var h = new MeshKit(); for (int i = 0; i < 14; i++) { float a = i * Mathf.PI / 7, b = (i + 1) * Mathf.PI / 7; h.Tube(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * .18f, new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * .18f, .016f, .016f, 0x15171A, 5, false); }
                h.Box(Vector3.zero, new Vector3(.34f, .035f, .02f), 0x15171A); rim = h.Spawn("Rim", dash.transform, false).transform; rim.localPosition = new Vector3(e.x, e.y - .3f, e.z + .45f);
            }
            if (dash != null) dash.SetActive(true);
        }

        // ---- Conduite --------------------------------------------------------
        public void SetRail(RouteFollower r) { Rail = r; Loose(r == null); }
        /// <summary>Libre : la physique décide. Sinon le véhicule est cinématique (trafic, stationnement).</summary>
        void Loose(bool free) { Rb.interpolation = free ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None; Rb.isKinematic = !free; idle = 0; }
        public void TakeWheel() { bool moving = Rail != null; float s = railSpeed; Rail = null; Loose(true); if (moving) U.SetVel(Rb, transform.forward * s); PlayerDriven = true; Throttle = Steer = BrakeInput = 0; if (engine == null) engine = Sfx.Loop(gameObject, Sfx.Engine); }
        public void Release() { PlayerDriven = false; Throttle = Steer = 0; BrakeInput = 1; if (engine != null) engine.volume = 0; SetInterior(false); }
        public void Knock() { if (Rail == null) return; Rail = null; Loose(true); U.SetVel(Rb, transform.forward * railSpeed); Throttle = 0; BrakeInput = .6f; }

        /// <summary>Avance le véhicule de trafic sur sa route.</summary>
        public void MoveRail(float target, float dt)
        {
            railSpeed = Mathf.MoveTowards(railSpeed, target, dt * (target < railSpeed ? 9 : 3)); Rail.Advance(railSpeed * dt); var p = U.V(Rail.Pos, U.GroundY(Rail.Pos)); var look = Quaternion.LookRotation(U.V(Rail.Dir));
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, p, 1 - Mathf.Exp(-9 * dt)), Quaternion.Slerp(transform.rotation, look, 1 - Mathf.Exp(-(1 + railSpeed * .5f) * dt)));
        }

        void FixedUpdate()
        {
            if (Rb.isKinematic) return; if (IsBoat) { Float(); return; }
            // Garé et immobile : on coupe la physique jusqu'au prochain choc ou conducteur.
            if (!PlayerDriven && Spec.Class != VehicleClass.Police && Throttle == 0 && Speed < .15f) { if ((idle += Time.fixedDeltaTime) > 1.5f) { Loose(false); return; } } else idle = 0;
            float dt = Time.fixedDeltaTime, fwd = Vector3.Dot(U.Vel(Rb), transform.forward), speed = Mathf.Abs(fwd), max = Spec.TopSpeed * Boost; bool alive = Health > 0;
            float lock_ = Mathf.Lerp(Spec.Steer, 5, Mathf.Clamp01(speed / 42)); steerNow = Mathf.MoveTowards(steerNow, Steer * lock_, dt * 130); groundedWheels = 0; float rest = .3f, k = Rb.mass * 9.81f / 4 / .11f, damp = 2 * .42f * Mathf.Sqrt(k * Rb.mass / 4);
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2; Vector3 local = Bike ? new Vector3((i % 2 == 0 ? -1 : 1) * .16f, 0, (front ? .36f : -.36f) * Spec.Length) : WheelPos(i); local.y = Spec.WheelRadius + rest * .65f; Vector3 top = transform.TransformPoint(local);
                if (!Physics.Raycast(top, -transform.up, out var hit, rest + Spec.WheelRadius, U.WorldMask, QueryTriggerInteraction.Ignore)) { compress[i] = 0; continue; }
                groundedWheels++; compress[i] = rest + Spec.WheelRadius - hit.distance; Vector3 v = Rb.GetPointVelocity(top); float load = Mathf.Clamp(k * compress[i] - damp * Vector3.Dot(v, transform.up), 0, Rb.mass * 9.81f);
                Vector3 n = hit.normal, dir = Vector3.ProjectOnPlane(front ? Quaternion.AngleAxis(steerNow, transform.up) * transform.forward : transform.forward, n).normalized, side = Vector3.Cross(n, dir);
                float wet = Game.I != null ? 1 - .28f * Game.I.Weather.Wetness : 1, grip = Spec.Grip * wet * (hit.point.x > City.EastEdge + 6 ? .7f : 1) * (Handbrake && !front ? .38f : 1), lat = -Vector3.Dot(v, side) * Rb.mass / 4 / dt * .55f, lon = 0, along = Vector3.Dot(v, dir);
                if (alive && Throttle > 0) lon += Throttle * Spec.Accel * Boost * Rb.mass / 4 * Mathf.Clamp01(1 - Mathf.Pow(Mathf.Max(0, fwd) / max, 3)); else if (alive && Throttle < 0 && fwd > -9) lon += Throttle * Spec.Accel * .6f * Rb.mass / 4;
                float brake = Mathf.Max(BrakeInput, Handbrake && !front ? .8f : 0) * Spec.Brake + (Mathf.Abs(Throttle) < .05f ? .7f : 0); lon -= Mathf.Clamp(along * Rb.mass / 4 / dt * .6f, -brake * Rb.mass / 4, brake * Rb.mass / 4);
                // Cercle d'adhérence : freiner fort en virage fait glisser.
                var f = Vector2.ClampMagnitude(new Vector2(lat, lon), load * grip * 1.25f); Rb.AddForceAtPosition(n * load + side * f.x + dir * f.y, Vector3.Lerp(hit.point, top, .45f));
            }
            Rb.AddForce(-U.Vel(Rb) * (U.Vel(Rb).magnitude * .35f)); if (groundedWheels > 2) Rb.AddForce(-transform.up * speed * speed * .25f * (Rb.mass / 1300)); 
            if (Bike || groundedWheels == 0) { var fix = Vector3.Cross(transform.up, Vector3.up); Rb.AddTorque(fix * (Bike ? 38 : 2) - (Bike ? Vector3.Project(Rb.angularVelocity, transform.forward) * 9 : Vector3.zero), ForceMode.Acceleration); }
            if (Vector3.Dot(transform.up, Vector3.up) < .3f && Speed < 2 && PlayerDriven) { var e = transform.eulerAngles; Rb.MoveRotation(Quaternion.Euler(0, e.y, 0)); Rb.MovePosition(transform.position + Vector3.up * .8f); }
            if (transform.position.y < City.SeaLevel - .8f) { Damage(dt * 25); Rb.AddForce(-U.Vel(Rb) * 1.5f, ForceMode.Acceleration); }
        }
        void Float()
        {
            int wet = 0; for (int i = 0; i < 4; i++)
            {
                Vector3 p = transform.TransformPoint(new Vector3((i % 2 == 0 ? -1 : 1) * Spec.Width * .4f, -.5f, (i < 2 ? 1 : -1) * Spec.Length * .38f)); float wave = City.SeaLevel + Mathf.Sin(Time.time * 1.3f + p.x * .22f + p.z * .17f) * .13f, d = wave - p.y; if (d <= 0) continue; wet++;
                Rb.AddForceAtPosition(Vector3.up * (Mathf.Min(d, 1.4f) * Rb.mass * 9.81f / 4 / .42f - Rb.GetPointVelocity(p).y * Rb.mass * .7f), p);
            }
            if (wet == 0) return; var v = U.Vel(Rb); float f = Vector3.Dot(v, transform.forward), s = Vector3.Dot(v, transform.right); var flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (Health > 0) Rb.AddForce(flat * (Throttle * Spec.Accel * Boost * (Throttle < 0 ? .4f : 1) * Mathf.Clamp01(1 - Mathf.Max(0, f) / (Spec.TopSpeed * Boost))), ForceMode.Acceleration);
            Rb.AddForce(-transform.right * s * 1.6f - flat * f * (.1f + BrakeInput * .8f), ForceMode.Acceleration); Rb.AddTorque(Vector3.up * (Steer * Mathf.Clamp(f * .22f, -1.5f, 2.2f)) - Rb.angularVelocity * 1.4f, ForceMode.Acceleration);
        }

        public void Damage(float d)
        {
            Health = Mathf.Max(0, Health - d); if (Health <= 0) Wrecked = true; if (Health > 45) return;
            if (smoke == null)
            {
                var g = new GameObject("Smoke"); g.transform.SetParent(visual, false); g.transform.localPosition = new Vector3(0, Spec.Height * .6f, Spec.Length * .38f); smoke = g.AddComponent<ParticleSystem>(); var m = smoke.main; m.startLifetime = 1.6f; m.startSpeed = 1.3f; m.startSize = .7f; m.startColor = new Color(.25f, .25f, .25f, .5f); m.maxParticles = 40; m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = -.08f;
                var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Resources.Load<Material>("Mat/Rain"); g.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            }
            var e = smoke.emission; e.rateOverTime = Mathf.Lerp(18, 4, Health / 45);
        }
        void OnCollisionEnter(Collision c)
        {
            float hit = c.relativeVelocity.magnitude; if (hit < 2.5f) return; var ct = c.GetContact(0); float head = Mathf.Abs(Vector3.Dot(c.relativeVelocity.normalized, ct.normal)) * hit;
            if (Rail != null) Knock(); else if (Rb.isKinematic) Loose(true); if (head < 3) return; Damage((head - 3) * 2.1f * (Spec.Class == VehicleClass.Truck ? .5f : 1)); Dent(ct.point, ct.normal, Mathf.Min(.32f, head * .016f)); Sfx.Crash(ct.point, head / 18); Crashed?.Invoke(this, c, head);
        }
        /// <summary>Enfonce la tôle autour du choc, sur une copie du maillage propre à ce véhicule.</summary>
        void Dent(Vector3 at, Vector3 normal, float depth)
        {
            if (ownMesh == null) { ownMesh = Instantiate(bodyFilter.sharedMesh); bodyFilter.sharedMesh = ownMesh; }
            var v = ownMesh.vertices; Vector3 p = visual.InverseTransformPoint(at), n = visual.InverseTransformDirection(normal); float rad = 1.25f;
            for (int i = 0; i < v.Length; i++) { float d = (v[i] - p).magnitude; if (d < rad) v[i] += n * (depth * (1 - d / rad)) + new Vector3(Mathf.Sin(v[i].z * 9), Mathf.Sin(v[i].x * 11), 0) * depth * .12f; }
            ownMesh.vertices = v; ownMesh.RecalculateNormals(); ownMesh.RecalculateBounds();
        }

        public void SetSiren(bool on)
        {
            if (on && siren == null) { siren = Sfx.Loop(gameObject, Sfx.Siren); siren.spatialBlend = 1; siren.maxDistance = 140; siren.rolloffMode = AudioRolloffMode.Linear; beaconR = Lamp(new Vector3(-.4f, Spec.Height + .5f, 0), Color.red); beaconB = Lamp(new Vector3(.4f, Spec.Height + .5f, 0), new Color(.2f, .4f, 1)); }
            if (siren == null) return; siren.volume = on ? .55f : 0; bool f = Mathf.Repeat(Time.time * 3, 1) < .5f; beaconR.enabled = on && f; beaconB.enabled = on && !f;
        }
        Light Lamp(Vector3 p, Color c) { var l = new GameObject("Beacon").AddComponent<Light>(); l.transform.SetParent(visual, false); l.transform.localPosition = p; l.color = c; l.range = 11; l.intensity = 4; return l; }

        void Update()
        {
            float f = Forward, dt = Time.deltaTime; spin += f / Mathf.Max(.1f, Spec.WheelRadius) * Mathf.Rad2Deg * dt; if (Rail == null && !IsBoat && Bike) { lean = Mathf.Lerp(lean, -steerNow * Mathf.Clamp01(Mathf.Abs(f) / 14) * 1.5f, dt * 6); visual.localRotation = Quaternion.Euler(0, 0, lean); }
            for (int i = 0; i < 4; i++) if (wheels[i] != null)
            { int w = Bike ? i * 2 : i; var p = WheelPos(i); if (Rail == null) p.y = Spec.WheelRadius + Mathf.Clamp(compress[w] - .105f - .0f, -.12f, .1f); wheels[i].localPosition = p; wheels[i].localRotation = Quaternion.Euler(0, (Bike ? i == 0 : i < 2) ? steerNow : 0, 0) * Quaternion.Euler(spin, 0, 0); }
            if (rim != null) rim.localRotation = Quaternion.Euler(20, 0, 0) * Quaternion.Euler(0, 0, -steerNow * 4);
            if (PlayerDriven && engine != null) { float gear = Mathf.Repeat(Mathf.Abs(f) / Spec.TopSpeed * 4.6f, 1); engine.pitch = Mathf.Lerp(engine.pitch, Health <= 0 ? .1f : .8f + gear * 1.1f + Mathf.Abs(Throttle) * .3f, dt * 8); engine.volume = Health <= 0 ? 0 : .22f + Mathf.Abs(Throttle) * .16f; }
            bool night = PlayerDriven && Game.I != null && Game.I.Clock.IsNight; if (night && lampL == null) { lampL = new GameObject("Headlight").AddComponent<Light>(); lampL.type = LightType.Spot; lampL.transform.SetParent(visual, false); lampL.transform.localPosition = new Vector3(0, Spec.Height * .5f, Spec.Length * .5f); lampL.transform.localRotation = Quaternion.Euler(6, 0, 0); lampL.range = 48; lampL.spotAngle = 62; lampL.intensity = 6; lampL.color = new Color(1, .95f, .82f); } if (lampL != null) lampL.enabled = night;
        }
        void OnDestroy() { if (ownMesh != null) Destroy(ownMesh); }
    }
}
