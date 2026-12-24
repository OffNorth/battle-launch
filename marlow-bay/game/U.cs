using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Repères : le jeu raisonne en (x est, z nord), Godot en (x, y, -z).</summary>
    public static class U
    {
        public const uint World = 1, Vehicles = 2, PlayerBit = 4;
        public static Vector3 V(P2 p, float y = 0) => new(p.X, y, -p.Z);
        public static P2 P(Vector3 v) => new(v.X, -v.Z);
        /// <summary>Cap en degrés, sens horaire depuis le nord.</summary>
        public static float Yaw(P2 d) => Mathf.RadToDeg(Mathf.Atan2(d.X, d.Z));
        public static float Yaw(Basis b) => Yaw(P(-b.Z));
        public static Basis Eul(float x, float y = 0, float z = 0) => Basis.FromEuler(new Vector3(-Mathf.DegToRad(x), -Mathf.DegToRad(y), Mathf.DegToRad(z)));
        public static float Exp(float k, float dt) => 1 - Mathf.Exp(-k * dt);
        public static float Delta(float a, float b) => Mathf.PosMod(b - a + 180, 360) - 180;
        public static float LerpAngle(float a, float b, float t) => a + Delta(a, b) * Mathf.Clamp(t, 0, 1);
        public static bool OnDock(P2 p) { if (p.X < City.EastEdge + 65 || p.X > City.EastEdge + 105) return false; foreach (float z in Docks) if (Mathf.Abs(p.Z - z) < 2) return true; return false; }
        static readonly float[] Docks = { 55, 80, 815 };
        public static float GroundY(P2 p) => p.X > -5 && p.X < City.EastEdge + 5 && p.Z > -5 && p.Z < City.BlocksZ * City.Pitch + 5 ? (City.IsRiver(p) ? City.GroundHeight(p) : OnPlate(p) ? World3D.Plate : 0) : OnDock(p) ? .225f : City.GroundHeight(p);
        /// <summary>Places assises d'un parc : quatre bancs de deux places autour du centre.</summary>
        public static P2 BenchSeat(Lot l, int k) { float a = k % 4 * Mathf.Pi / 2, s = k / 4 % 2 == 0 ? -.4f : .4f; var d = new P2(Mathf.Cos(a), Mathf.Sin(a)); return l.Center + d * 6.3f + new P2(-d.Z, d.X) * s; }
        public static P2 Towel(Lot l, int k) => l.Center + new P2((k % 3 - 1) * 7.5f, (k / 3 % 6 - 2.5f) * 8.5f);
        static bool OnPlate(P2 p) { float x = Mathf.PosMod(p.X, City.Pitch), z = Mathf.PosMod(p.Z, City.Pitch); return x > 5 && x < 95 && z > 5 && z < 95; }
        public static bool Ray(Node3D n, Vector3 a, Vector3 b, uint mask, out Vector3 hit) { var r = n.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(a, b, mask)); if (r.Count == 0) { hit = b; return false; } hit = (Vector3)r["position"]; return true; }
    }
}
