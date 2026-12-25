using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Saut en parachute du joueur, depuis un appareil en vol.</summary>
    public sealed partial class Player
    {
        /// <summary>En l'air après un saut ; la voile s'ouvre au bout d'une seconde.</summary>
        public bool Falling { get; private set; } public bool Canopy => canopy != null; float drop; Node3D canopy;
        public void Bail(Vector3 speed) { flat = new Vector3(speed.X, 0, speed.Z).LimitLength(22); fall = Mathf.Min(0, speed.Y); Falling = true; drop = 0; airPeak = GlobalPosition.Y; }
        void Fold() { Falling = false; if (canopy != null) { canopy.QueueFree(); canopy = null; Look.Hands = null; } }
        /// <summary>Chute puis descente sous voile. Vrai tant que le joueur est en l'air.</summary>
        bool Drift(Vector3 dir, float dt)
        {
            if (!Falling) return false; drop += dt; airPeak = GlobalPosition.Y; if (canopy == null) { fall -= 9.8f * dt; if (drop > .9f) { canopy = Sail(); AddChild(canopy); Sfx.Thud(GlobalPosition, .6f); } } if (canopy == null) return true;
            float k = Mathf.Clamp((drop - .9f) / .8f, 0, 1); canopy.Scale = new Vector3(.2f + .8f * k, .5f + .5f * k, .2f + .8f * k); fall = Mathf.Lerp(fall, -4.4f, U.Exp(3, dt)); flat = flat.Lerp(dir * 8.5f, U.Exp(1.3f, dt)); Look.Hands = new People.Hold { L = new Vector3(-.27f, 1.95f, -.12f), R = new Vector3(.27f, 1.95f, -.12f) }; canopy.Rotation = new Vector3(Mathf.Sin(drop * 1.3f) * .05f, 0, Mathf.Sin(drop * 1.7f) * .06f); return true;
        }
        internal static Node3D Sail()
        {
            const int N = 16; var n = new Node3D { Name = "Parachute" }; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); (float r, float y)[] p = { (2.9f, 5.2f), (2.75f, 5.9f), (2.1f, 6.7f), (1.1f, 7.15f), (.15f, 7.25f) }; Vector3 At(int i, int j) { float a = i * Mathf.Tau / N; return new Vector3(Mathf.Cos(a) * p[j].r, p[j].y, Mathf.Sin(a) * p[j].r); }
            for (int i = 0; i < N; i++) for (int j = 0; j + 1 < p.Length; j++) { st.SetColor(i % 4 < 2 ? Art.Rgb(0xE8842E) : Art.Rgb(0xF1ECE0)); foreach (var q in new[] { At(i, j), At(i, j + 1), At(i + 1, j + 1), At(i, j), At(i + 1, j + 1), At(i + 1, j) }) { st.SetNormal((q - new Vector3(0, 4.6f, 0)).Normalized()); st.AddVertex(q); } }
            n.AddChild(new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = .9f } }); var k = new MeshKit(); for (int i = 0; i < 8; i++) { var a = At(i * 2, 0); a.Z = -a.Z; k.Tube(new Vector3(a.X < 0 ? -.2f : .2f, 1.5f, 0), a, .012f, .012f, 0x2A2D30, 3, false); } k.Spawn("Lines", n, false); return n;
        }
    }
    public sealed partial class Game
    {
        void BailOut() { var v = Player.Car; var speed = v.LinearVelocity; Cam.Interior = false; Player.Exit(false); var o = v.GlobalPosition - v.GlobalBasis.X * (v.Spec.Width * .5f + 1.6f) + v.GlobalBasis.Z * v.Spec.Length * .3f; Player.Teleport(o); Player.GlobalBasis = new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(v.GlobalBasis))); Player.Bail(speed * .7f); Hud.Toast("Steer the parachute with the stick."); }
        /// <summary>Emplacement libre de l'aérodrome pour un appareil acheté ; à défaut, on dégage celui d'un autre.</summary>
        (P2, float) Hangar(VehicleSpec s)
        {
            Vehicle block = null; (P2, float) spot = default; foreach (var (f, at, yaw, id) in City.Stands) { if (f.Restricted || Catalog.Vehicle(id).Heli != s.Heli) continue; Vehicle here = null; foreach (var v in Population.All) if (P2.Distance(v.Pos, at) < 9) here = v; if (here == null) return (at, yaw); if (block == null || block == Player.Car || !block.Usable) { block = here; spot = (at, yaw); } }
            if (block != null && block != Player.Car && block.Owned == null && block.Usable) { Population.Adopt(block); Population.Loose.Remove(block); block.QueueFree(); return spot; } return s.Heli ? (new P2(832, -324), 180) : (new P2(752, -328), 270);
        }
    }
}
