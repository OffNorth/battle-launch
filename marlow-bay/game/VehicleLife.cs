using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Ce qui rend un véhicule vivant : conducteur et passagers, feux et faisceaux, volant, caisse qui prend du roulis.</summary>
    public sealed partial class Vehicle
    {
        // ---- Équipage ----------------------------------------------------------
        static readonly Dictionary<int, ArrayMesh> crews = new(); Node3D riders; int crew = -1; bool aboard = true;
        const int Faces = 14; const float Hips = .95f;
        /// <summary>Installe un conducteur (et parfois des passagers) ; -1 : véhicule vide. `seed` choisit leur allure.</summary>
        public void Crew(int seed) { crew = seed; Board(); }
        /// <summary>Quelqu'un est-il à bord, en dehors du joueur ? Numéro d'allure du conducteur, et nombre de passagers visibles à l'avant.</summary>
        public bool Manned => crew >= 0 && aboard; public int Aboard0 => crew; public int Guests => crew < 0 || !Art.Rich || Bike || IsBoat || IsAir || Spec.Class == VehicleClass.Bus ? 0 : crew / Faces % 7 is int e && (e < 3 || Spec.Class == VehicleClass.Police && e < 5) ? 1 : 0;
        /// <summary>L'équipage est descendu (contrôle de police) ou remonté.</summary>
        public void Aboard(bool on) { aboard = on; if (riders != null) riders.Visible = on; }
        void Board()
        {
            riders?.QueueFree(); riders = null; if (crew < 0) return; visual.AddChild(riders = new Node3D { Name = "Riders", Visible = aboard });
            if (Bike) { riders.Position = Seat.Position; var h = Human.Create(riders); h.WearRandom(crew); h.Pose = Pose.Sit; h.Grip = Hands; h.Name = "Rider"; return; }
            if (!Art.Rich || IsBoat || IsAir) return; bool law = Spec.Class == VehicleClass.Police;
            void Sit(ArrayMesh m, Vector3 at) => riders.AddChild(new MeshInstance3D { Mesh = m, Position = at, VisibilityRangeEnd = Close, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            Sit(Seated(crew % 5, true, law), Seat.Position); int extra = crew / Faces % 7; if (Spec.Class == VehicleClass.Bus) { Sit(Load(crew % 3), Vector3.Zero); return; }
            if (extra < 3 || law && extra < 5) Sit(Seated((crew * 5 + 3) % Faces, false, law), Seat.Position * new Vector3(-1, 1, 1));
        }
        /// <summary>Prépare pendant le chargement les modèles et les conducteurs que l'on croisera : fabriqués en pleine rue, ils coûtaient chacun un à-coup.</summary>
        public static IEnumerable<int> Warm(Node at, string[] traffic)
        {
            if (!Art.Rich) yield break; var clock = System.Diagnostics.Stopwatch.StartNew(); bool Late() { if (clock.ElapsedMilliseconds < 14) return false; clock.Restart(); return true; } bool first = true;
            foreach (var s in Catalog.Vehicles)
            {
                if (s.Class is VehicleClass.Plane or VehicleClass.Helicopter or VehicleClass.Boat) continue; var v = Create(at, s, 0, Vector3.Down * 400, 0); if (Late()) yield return 0; if (Array.IndexOf(traffic, s.Id) >= 0 && !v.Bike) { for (int i = 0; i < (first ? Faces : 5); i++) { v.Crew(i); if (Late()) yield return 0; } first = false; } v.QueueFree();
            }
        }
        ArrayMesh Seated(int look, bool wheel, bool law)
        {
            int car = Array.IndexOf(Catalog.Vehicles, Spec), key = look + (wheel ? 2000 + car * 20 : 100) + (law ? 200 : 0); if (crews.TryGetValue(key, out var m)) return m;
            return crews[key] = People.Statue(Human.Stranger(wheel ? look * 7 + car : look, law), wheel ? "drive" : look % 3 == 0 ? "sittalk" : "sit", .4f + look * .37f, 2, Vector3.Zero, Hips, wheel ? Hands : new People.Hold { Stretch = LowSeat ? .55f : 0, Deck = Legroom.y, Front = Legroom.z });
        }
        /// <summary>Hauteur du plancher et distance de la cloison avant, depuis le siège avant.</summary>
        (float y, float z) Legroom { get { var s = Seat.Position; var (y, z) = Spec.Class switch { VehicleClass.Helicopter => Spec.Armed ? (1.03f, 4.4f) : (.75f, 1.8f), VehicleClass.Plane => Spec.Armed ? (1.45f, 4.1f) : (.93f, 1.7f), VehicleClass.Bus => (.92f, Spec.Length * .5f - .3f), _ => decks.TryGetValue(Spec.Id, out var d) ? d : (-9f, 9f) }; return y < -8 ? (-9, 9) : (y - s.Y, z + s.Z); } }
        readonly People.Hold[] rests = new People.Hold[8]; internal Mesh Skin3 => body?.Mesh;
        /// <summary>Tenue d'un passager : assis à l'arrière (`back`), les pieds restent derrière le siège avant.</summary>
        public People.Hold Legs(int k) { if (IsBike) return Mates.Waist; var rest = rests[k & 7] ??= new(); var (y, z) = Legroom; bool back = k > 0 || Spec.Class == VehicleClass.Bus; rest.Deck = y; rest.Front = back ? .62f : z; rest.Stretch = LowSeat && !back ? .55f : 0; return y > -9 || LowSeat ? rest : null; }
        readonly People.Hold hands = new(); bool LowSeat => Spec.Class is VehicleClass.Buggy or VehicleClass.Boat or VehicleClass.Classic or VehicleClass.Super;
        /// <summary>Où sont les mains du conducteur, dans le repère du siège ; suit le volant ou le guidon.</summary>
        public People.Hold Hands
        {
            get
            {
                var s = Seat.Position; if (!Bike) (hands.Deck, hands.Front) = Legroom; if (IsAir) { bool yoke = Spec.Class == VehicleClass.Plane && !Spec.Armed; hands.R = yoke ? new Vector3(.13f, 1.38f, -.56f) : new Vector3(.05f, 1.22f, -.36f); hands.L = yoke ? new Vector3(-.13f, 1.38f, -.56f) : new Vector3(-.26f, 1.08f, -.26f); return hands; } if (!Art.Rich) return null; if (Bike) { float q = Spec.Length / 2.1f, e = Spec.Id == "wasp" ? .985f : .983f; hands.Lean = Spec.Id == "wasp" ? .42f : .12f; foreach (int i in Kit.Both) { var g = new Vector3(i * .31f, e + .035f, -.305f * q + .07f).Rotated(Vector3.Up, -Mathf.DegToRad(steerNow * .5f)) - s; if (i < 0) hands.L = g; else hands.R = g; } return hands; }
                if (!helms.TryGetValue(Spec.Id, out var h)) return null; hands.Stretch = LowSeat ? .55f : 0; var b = new Basis(Vector3.Right, -h.Tilt) * new Basis(Vector3.Back, -Mathf.DegToRad(Mathf.Clamp(steerNow * 4, -50, 50))); float r = h.Mesh.GetAabb().Size.X * .5f; foreach (int i in Kit.Both) { var g = h.At + b * new Vector3(i * r * .97f, r * .22f, .01f) + new Vector3(-i * .01f, -.02f, .075f) - s; if (i < 0) hands.L = g; else hands.R = g; } return hands;
            }
        }
        /// <summary>Passagers d'un autobus, réunis en un seul maillage.</summary>
        static ArrayMesh Load(int variant)
        {
            if (crews.TryGetValue(1000 + variant, out var m)) return m; var r = new Rng(variant * 17 + 5); var all = new List<ArrayMesh>(); float l = Catalog.Vehicle("liner").Length * .5f;
            for (int i = 0; i < 9; i++) foreach (int q in Kit.Both) { float z = -l + .85f + i * .86f; if (q > 0 && Mathf.Abs(z + l * .16f) < .8f || !r.Chance(.42f)) continue; all.Add(People.Statue(Human.Stranger(i * 5 + q + 7 + variant * 9), r.Chance(.3f) ? "sittalk" : "sit", r.Range(0f, 4f), 3, new Vector3(q * (r.Chance(.6f) ? .97f : .60f), 1.42f - Hips, -z + .06f), Hips)); }
            return crews[1000 + variant] = People.Group(all);
        }

        // ---- Feux --------------------------------------------------------------
        MeshInstance3D glow; bool slowing;
        /// <summary>Faut-il rouler phares allumés ? Nuit, pluie, brouillard.</summary>
        public static bool Dark => Game.I != null && (Art.Night > .45f || Game.I.Weather.Rain > .25f || Game.I.Weather.Current == Weather.Fog);
        void Lights()
        {
            if (coat == null) return; bool manned = (PlayerDriven || Remote != null || Rail != null || crew >= 0 && aboard) && !IsBoat, on = manned && Dark; float brake = 0, turn = 0;
            if (Rail != null) { brake = slowing ? 1 : 0; turn = -Rail.Signal(32); } else if (PlayerDriven) { brake = BrakeInput > .05f || Handbrake ? 1 : 0; turn = Mathf.Abs(Steer) > .55f && Speed is > 1 and < 14 ? Mathf.Sign(Steer) : 0; } else if (Remote != null) { brake = slowing ? 1 : 0; turn = Mathf.Abs(steerNow) > 14 && Speed is > 1 and < 14 ? Mathf.Sign(steerNow) : 0; } else if (Lost != null) turn = 2;
            if (Health <= 0) { brake = turn = 0; on = false; } Signal(brake, turn, on ? 1 : 0, siren != null && siren.Playing ? 1 : 0);
            if (on && glow == null) { glow = new MeshInstance3D { Mesh = Beam(Spec), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 240 }; visual.AddChild(glow); } if (glow != null) glow.Visible = on;
        }
        static readonly Dictionary<string, ArrayMesh> beams = new(); static ShaderMaterial beam;
        /// <summary>Nappe de lumière devant les phares et halos, en un seul maillage additif. Couleur des sommets : nature du morceau.</summary>
        static ArrayMesh Beam(VehicleSpec s)
        {
            if (beams.TryGetValue(s.Id, out var m)) return m; beam ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://game/shaders/beam.gdshader") }; var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var ix = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, float kind) { int o = v.Count; v.AddRange(new[] { a, b, d, e }); uv.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }); for (int i = 0; i < 4; i++) c.Add(new Color(kind, 0, 0)); ix.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); }
            float L = s.Length * .5f, w = s.Width * .5f + 2.6f; Quad(new Vector3(-w, .05f, -L + .2f), new Vector3(w, .05f, -L + .2f), new Vector3(w, .05f, -L - 15), new Vector3(-w, .05f, -L - 15), 0);
            var (h, t) = Lamps(s); foreach (int q in s.Class == VehicleClass.Motorcycle ? new[] { 1 } : Kit.Both) { var a = h * new Vector3(q, 1, 1); Quad(a, a, a, a, .5f); a = t * new Vector3(q, 1, 1); Quad(a, a, a, a, 1); }
            var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arr[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); arr[(int)Mesh.ArrayType.Color] = c.ToArray(); arr[(int)Mesh.ArrayType.Index] = ix.ToArray(); m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); m.SurfaceSetMaterial(0, beam); return beams[s.Id] = m;
        }
        /// <summary>Place d'un phare et d'un feu arrière droits (repère du moteur).</summary>
        static (Vector3 head, Vector3 tail) Lamps(VehicleSpec s)
        {
            float L = s.Length * .5f, W = s.Width * .5f; return s.Class switch
            {
                VehicleClass.Motorcycle => (new Vector3(0, .92f, -.72f), new Vector3(0, .62f, L * .86f)), VehicleClass.Truck => (new Vector3(W * .8f, .76f, -L), new Vector3(W * .8f, .60f, L * .97f)), VehicleClass.Bus => (new Vector3(W * .8f, .70f, -L), new Vector3(W * .86f, .95f, L)), VehicleClass.Buggy => (new Vector3(.30f, .74f, -L * .76f), new Vector3(.6f, .62f, L * .74f)),
                _ => (new Vector3(W * .72f, s.Height * (s.Class == VehicleClass.Van ? .38f : .46f), -L * .95f), new Vector3(W * .78f, s.Height * (s.Class == VehicleClass.Van ? .40f : .50f), L * .97f))
            };
        }

        // ---- Caisse et volant --------------------------------------------------
        float dive, before2; Vector3 helmAt; float helmTilt;
        /// <summary>Sur rail, pas de ressorts : la caisse plonge au freinage et penche en virage par calcul.</summary>
        void Sway(float dt)
        {
            if (dt <= 0) return; float acc = Mathf.Clamp((railSpeed - before2) / dt, -8, 5); before2 = railSpeed; bool free = Rail == null && Remote == null && !Freeze && !IsBoat && !IsAir; dive = Mathf.Lerp(dive, Rail != null ? acc : free ? alongG * .8f : 0, U.Exp(5, dt)); roll3 = Mathf.Lerp(roll3, free ? acrossG : 0, U.Exp(6, dt)); float roll = Rail != null ? steerNow * Mathf.Clamp(railSpeed / 12, 0, 1) : 0;
            if (Bike) { lean = Mathf.Lerp(lean, Fallen ? 0 : free ? -Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan(acrossG / 9.81f)), -50, 50) : -steerNow * Mathf.Clamp(Mathf.Abs(Forward) / 14, 0, 1) * 1.5f, dt * 6); visual.Rotation = new Vector3(Mathf.DegToRad(dive * .3f), 0, Mathf.DegToRad(lean)); return; }
            if (painted.Count > 0) visual.Rotation = new Vector3(Mathf.DegToRad(dive * .22f), 0, Mathf.DegToRad(Rail != null ? roll * .09f : roll3 * .26f));
        }
    }
}
