using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Chocs : ce qui est heurté part selon son poids, les motos se couchent, les corps tombent et se relèvent.</summary>
        IEnumerator<double> PartCrash(bool riders)
        {
            Calm(); NoTraffic(); g.Weather.Force(Weather.Clear); g.Clock.Advance((14 - g.Clock.Hour + 24) % 24); g.Police.Enabled = false; var st = Straight(RoadClass.Avenue, 150); float lane = st.r.Lane(0), cap = Cap(st, 60), side = Mathf.Sign(lane); P2 At(float a, float off = 0) => st.r.At(st.s + a, lane + off);
            void Clear() { if (g.Player.Car != null) g.Player.Exit(); g.Boarding.Clear(); g.Player.Teleport(U.V(At(-3, side * 4), U.GroundY(At(-3, side * 4)) + .2f)); foreach (var o in g.Population.All.ToList()) if (P2.Distance(o.Pos, At(60)) < 130) o.QueueFree(); foreach (var a in g.Population.Actors) a.Finished = true; g.Player.Health = 100; g.Law.ClearAll(); }
            Vehicle Mine(string id, float at, float speed, float off = 0) { var v = Take(id, At(at, off), cap); v.LinearVelocity = -v.GlobalBasis.Z * speed; g.Input.Clear(); return v; }
            Go(At(20), cap); yield return .5;

            float hit = 0, v0 = 0; Vehicle me; if (!riders)
            {
            // 1. Voiture de la circulation, qui roule devant plus lentement.
            Clear(); yield return .1; var slow = g.Population.Spawn("minnow", 3, At(45), cap); slow.SetRail(Routes.Drive(At(45), At(150), slow.Dir, slow.GlobalPosition.Y)); slow.Crew(3); g.Population.Traffic.Add(slow); yield return .6; me = Mine("kestrel", 14, 24); hit = 0; float most = 0; me.Crashed += (a, o, h) => hit = Mathf.Max(hit, h); foreach (var _ in Until(() => hit > 0, 6)) { v0 = me.Speed; yield return 0; } var from = slow.Pos; for (int i = 0; i < 20; i++) { most = Mathf.Max(most, slow.Speed); if (i == 5) Shot("100_choc"); yield return .02; }
            Check("la voiture heurtée part en avant", hit > 0 && slow.Rail == null && most > 9, $"choc {hit:0} à {v0:0} m/s, elle passe à {most:0.0} m/s"); Check("le joueur n'est pas arrêté net", me.Speed > v0 * .4f, $"{v0:0.0} puis {me.Speed:0.0} m/s"); Check("son conducteur reste à bord", slow.Manned && !slow.Fallen); yield return 2; Check("elle a été poussée", P2.Distance(from, slow.Pos) > 7, $"{P2.Distance(from, slow.Pos):0.0} m"); foreach (var _ in Until(() => slow.Rail != null, 16)) yield return .2; Check("le conducteur repart ensuite", slow.Rail != null || slow.Wrecked, $"santé {slow.Health:0}");

            // 2. Voiture garée, touchée de travers : elle pivote.
            Clear(); yield return .1; var parked = g.Population.Spawn("minnow", 5, At(45), cap); g.Population.Adopt(parked); foreach (var _ in Until(() => parked.Freeze, 4)) yield return .1; Check("garée, elle dort", parked.Freeze); bool help = Vehicle.Helped; Vehicle.Helped = false; /* sans l'aide, qui recentre la voiture avant le choc */ me = Mine("kestrel", 20, 21, 1.3f); hit = 0; me.Crashed += (a, o, h) => hit = Mathf.Max(hit, h); float yaw = U.Yaw(parked.Dir); from = parked.Pos; foreach (var _ in Until(() => hit > 0, 5)) { v0 = me.Speed; yield return 0; } float spun = 0; for (int i = 0; i < 50; i++) { spun = Mathf.Max(spun, Mathf.Abs(U.Delta(yaw, U.Yaw(parked.Dir)))); if (i == 25) Shot("101_pivote"); yield return .03; }
            Vehicle.Helped = help; Check("un choc de travers la fait pivoter", spun > 12, $"{spun:0}°"); Check("elle recule de plusieurs mètres", P2.Distance(from, parked.Pos) > 3, $"{P2.Distance(from, parked.Pos):0.0} m"); Check("elle ne se retourne pas pour rien", parked.GlobalBasis.Y.Y > .8f);

            // 3. Le poids compte.
            float Kept(Vehicle v, float s) => v.Speed / s; float[] kept = new float[2]; for (int k = 0; k < 2; k++) { Clear(); yield return .1; var wall = g.Population.Spawn(k == 0 ? "minnow" : "mule", 1, At(45), cap + 90); g.Population.Adopt(wall); yield return 1.8; me = Mine("kestrel", 22, 20); hit = 0; me.Crashed += (a, o, h) => hit = Mathf.Max(hit, h); foreach (var _ in Until(() => hit > 0, 5)) { v0 = me.Speed; yield return 0; } yield return .12; kept[k] = Kept(me, v0); if (k == 0) Shot("102_travers"); }
            Check("un camion retient plus qu'une petite voiture", kept[0] > kept[1] + .08f && kept[0] > .35f, $"on garde {kept[0]:P0} contre la petite, {kept[1]:P0} contre le camion");

                yield break;
            }
            // 4. Moto de la circulation percutée : elle se couche, son pilote vole puis se relève.
            Clear(); yield return .1; var bike = g.Population.Spawn("wasp", 2, At(45), cap); bike.SetRail(Routes.Drive(At(45), At(150), bike.Dir, bike.GlobalPosition.Y)); bike.Crew(8); g.Population.Traffic.Add(bike); yield return .4; me = Mine("kestrel", 18, 20); g.Cam.Yaw = cap + 55; g.Cam.Pitch = 14; foreach (var _ in Until(() => bike.Fallen, 6)) yield return 0; var rider = g.Population.Actors.FirstOrDefault(a => a.Look.Limp); Check("la moto percutée se couche", bike.Fallen); Check("son pilote est éjecté, corps mou", rider != null && !bike.Manned); me.BrakeInput = 0; g.Input.Brake = true; if (rider != null)
            {
                var o = rider.Pos; float high = 0, low = 9, fastest = 0; int t = 0; for (; t < 400 && rider.Look.Limp; t++) { var d = rider.Look.Doll; fastest = Mathf.Max(fastest, d.Pace); for (int i = 0; i < 16; i++) { float h = d.Point(i).Y - U.GroundY(d.Point(i)); high = Mathf.Max(high, h); low = Mathf.Min(low, h); } if (t is 3 or 9 or 18 or 30 or 60) { g.Cam.Snap(g.Player); Shot($"103_pilote_{t:00}"); } yield return .02; }
                Check("il retombe et s'immobilise", !rider.Look.Limp, $"{t * .02f:0.0} s, {P2.Distance(o, rider.Pos):0.0} m, haut {high:0.0} m, pointe {fastest:0} m/s"); Check("rien ne traverse le sol ni ne s'envole", low > -.25f && high < 6 && fastest < 55, $"{low:0.00} à {high:0.0} m"); yield return .4; Shot("104_a_terre"); foreach (var _ in Until(() => rider.Finished || rider.Upright, 8)) yield return .1; Check("il se relève", rider.Finished || rider.Upright);
            }
            g.Input.Brake = false; yield return 1; Check("la moto reste au sol", bike.Fallen && Mathf.Abs(bike.GlobalBasis.Y.Y) < .6f && bike.GlobalPosition.Y > U.GroundY(bike.GlobalPosition) - .3f, $"inclinaison {Mathf.RadToDeg(Mathf.Acos(Mathf.Clamp(bike.GlobalBasis.Y.Y, -1, 1))):0}°"); Shot("105_moto");

            // 5. Le joueur à moto percute une voiture garée : il tombe, se relève, relève sa moto et repart.
            Clear(); yield return .1; var block = g.Population.Spawn("ridgeback", 1, At(48), cap + 90); g.Population.Adopt(block); yield return 1.8; me = Mine("wasp", 22, 19); yield return .1; foreach (var _ in Until(() => g.Player.Flung, 5)) yield return 0; Check("le joueur est éjecté de sa moto", g.Player.Flung && g.Player.Car == null && me.Fallen); Check("aucune action pendant la chute", g.Prompt() == ""); float life = g.Player.Health; for (int i = 0; i < 40; i++) { if (i is 4 or 12 or 24 or 38) Shot($"106_joueur_{i:00}"); yield return .03; } foreach (var _ in Until(() => !g.Player.Flung, 14)) yield return .1; Check("il se remet debout tout seul", !g.Player.Flung && !g.Player.Scripted && g.Player.Look.Pose == Pose.Move, $"vie {life:0}"); Check("blessé, pas tué", life is > 20 and < 100); var p0 = g.Player.Pos; g.Input.Move = new Vector2(0, -1); yield return 1; g.Input.Move = Vector2.Zero; Check("il remarche", P2.Distance(p0, g.Player.Pos) > 1); Shot("107_debout");
            block.QueueFree(); g.Player.Teleport(me.GlobalPosition + new Vector3(1.6f, .3f, 0)); yield return .3; Check("on peut reprendre la moto", g.Prompt() != "", g.Prompt()); g.Input.Use(); foreach (var _ in Until(() => g.Player.Car == me && !g.Boarding.Active, 8)) yield return .1; yield return 1; Check("elle est redressée", g.Player.Car == me && !me.Fallen && me.GlobalBasis.Y.Y > .9f, $"{me.GlobalBasis.Y.Y:0.00}"); g.Input.Gas = true; yield return 1.5; g.Input.Gas = false; Check("elle roule de nouveau", me.Speed > 5 && me.GlobalBasis.Y.Y > .8f, $"{me.Speed:0} m/s"); Shot("108_repart");

            // 6. Piéton renversé.
            Clear(); To(13); Go(Walk(Straight(RoadClass.Street, 50, District.OldTown))); yield return 1.5; for (int t = 0; t < 20 && g.Population.Bodies.Count(b => !b.Busy) < 2; t++) yield return .5; var man = g.Population.Bodies.FirstOrDefault(b => !b.Busy && b.Shape.Pose is Pose.Move or Pose.Talk); if (man == null) Check("un passant", false); else
            {
                man.KnockDown(); man.Toss(new Vector3(8, 2.5f, 3), new Vector3(1, 0, -3)); Check("le piéton heurté part en corps mou", man.Shape.Limp); foreach (var _ in Until(() => !man.Shape.Limp, 9)) yield return .05; Check("il retombe au sol", !man.Shape.Limp && man.IsDown && Mathf.Abs(man.GlobalPosition.Y - U.GroundY(man.GlobalPosition)) < .3f); foreach (var _ in Until(() => !man.IsDown, 12)) yield return .2; Check("il se relève", !man.IsDown);
            }
        }
    }
}
