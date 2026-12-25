using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Repères : le jeu raisonne en (x est, z nord), Godot en (x, y, -z).</summary>
    public static class U
    {
        public const uint World = 1, Vehicles = 2, PlayerBit = 4, /* meubles : le joueur bute dessus, la caméra passe au travers */ Props = 8;
        public static Vector3 V(P2 p, float y = 0) => new(p.X, y, -p.Z);
        public static P2 P(Vector3 v) => new(v.X, -v.Z);
        /// <summary>Cap en degrés, sens horaire depuis le nord.</summary>
        public static float Yaw(P2 d) => Mathf.RadToDeg(Mathf.Atan2(d.X, d.Z));
        public static float Yaw(Basis b) => Yaw(P(-b.Z));
        public static Basis Eul(float x, float y = 0, float z = 0) => Basis.FromEuler(new Vector3(-Mathf.DegToRad(x), -Mathf.DegToRad(y), Mathf.DegToRad(z)));
        public static float Exp(float k, float dt) => 1 - Mathf.Exp(-k * dt);
        public static float Delta(float a, float b) => Mathf.PosMod(b - a + 180, 360) - 180;
        public static float LerpAngle(float a, float b, float t) => a + Delta(a, b) * Mathf.Clamp(t, 0, 1);
        /// <summary>Ville affichée ; donne la hauteur du sol, terrasses et pontons compris.</summary>
        public static City City;
        /// <summary>Hauteur du sol sous un point. `y` : hauteur connue, pour choisir entre un pont et ce qui passe dessous.</summary>
        public static float GroundY(P2 p, float y = float.NaN) => City.Height(p, y);
        public static float GroundY(Vector3 v) => City.Height(P(v), v.Y);
        /// <summary>Orientation d'un véhicule posé sur le sol : cap, montée et dévers, mesurés sous ses roues.</summary>
        public static Basis Lay(P2 p, float yaw, float l, float w, float y = float.NaN) => Lean(yaw, Slope(p, yaw, l, w, y));
        /// <summary>Montée (x) et dévers (y) sous un véhicule.</summary>
        public static Vector2 Slope(P2 p, float yaw, float l, float w, float y = float.NaN)
        {
            float a = Mathf.DegToRad(yaw); var f = new P2(Mathf.Sin(a), Mathf.Cos(a)); var r = new P2(f.Z, -f.X); return new Vector2(Mathf.Clamp((GroundY(p + f * l, y) - GroundY(p - f * l, y)) / (2 * l), -.5f, .5f), Mathf.Clamp((GroundY(p + r * w, y) - GroundY(p - r * w, y)) / (2 * w), -.12f, .12f));
        }
        public static Basis Lean(float yaw, Vector2 slope)
        {
            float a = Mathf.DegToRad(yaw); var f = new P2(Mathf.Sin(a), Mathf.Cos(a)); var z = -V(f, slope.X).Normalized(); var x = V(new P2(f.Z, -f.X), slope.Y); x = (x - z * x.Dot(z)).Normalized(); return new Basis(x, z.Cross(x), z);
        }
        /// <summary>Places assises d'un parc : quatre bancs de deux places autour du centre.</summary>
        public static P2 BenchSeat(Lot l, int k) { float a = k % 4 * Mathf.Pi / 2, s = k / 4 % 2 == 0 ? -.4f : .4f; var d = new P2(Mathf.Cos(a), Mathf.Sin(a)); var q = d * 6.3f + new P2(-d.Z, d.X) * s; return l.At(q.X, q.Z); }
        /// <summary>Serviettes de plage : place k dans le repère du terrain, puis dans le monde.</summary>
        public static P2 Towel(int k) => new((k % 3 - 1) * 7.5f, (k / 3 % 6 - 2.5f) * 8.5f);
        public static P2 Towel(Lot l, int k) { var q = Towel(k); return l.At(q.X, q.Z); }
        public static bool Ray(Node3D n, Vector3 a, Vector3 b, uint mask, out Vector3 hit) { var r = n.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(a, b, mask)); if (r.Count == 0) { hit = b; return false; } hit = (Vector3)r["position"]; return true; }
    }
}
