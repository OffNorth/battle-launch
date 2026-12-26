using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Football (partie R) : on entre par le tunnel, on conduit le ballon, on marque des deux côtés, le score suit.</summary>
        IEnumerator<double> PartKickabout()
        {
            yield return .5; Calm(); NoTraffic(); g.Weather.Force(Weather.Clear); g.Clock.Hour = 15; g.Quality.MaxPeople = 0; g.Police.Enabled = false; var inp = g.Input; var f = g.Kickabout;
            foreach (var l in g.City.Lots.Where(x => x.Kind == LotKind.Stadium))
            {
                string n = l.Name + " : "; float into = U.Yaw(l.Front * -1); P2 Me() => l.Local(g.Player.Pos); P2 At() => l.Local(U.P(f.Ball.GlobalPosition)); float Up() => f.Ball.GlobalPosition.Y - l.Y; float Toward(int e) => U.Yaw(l.Right * e);
                Go(l.Door + l.Front * 5, into); yield return 1; Shot("180_entree_" + l.Id); inp.Move = new Vector2(0, 1); inp.Run = true; double w = 0; while (w < 9 && Me().Z > 6) { w += .05; if (Me().Z < l.D * .3f && !f.Playing && w % 1 < .05) Shot("181_tunnel_" + l.Id); yield return .05; } inp.Run = false; inp.Move = Vector2.Zero; Check(n + "on entre à pied par le tunnel", Me().Z <= 6 && f.Playing, $"{Me()} en {w:0.0} s"); if (f.Pitch == null) continue; var p = f.Pitch;
                yield return .5; Shot("182_pelouse_" + l.Id); Check(n + "ballon au centre, posé sur la pelouse, 0 - 0", At().Length < .5f && Mathf.Abs(Up() - Pitch.Ball) < .04f && f.Score.Total == 0, $"{At()} h={Up():0.00}"); Check(n + "le joueur est sur la pelouse", g.Player.IsOnFloor() && Mathf.Abs(g.Player.GlobalPosition.Y - l.Y) < .05f, $"{g.Player.GlobalPosition.Y - l.Y:0.00}");
                foreach (int e in new[] { 1, -1 })
                {
                    int team = e > 0 ? 0 : 1; f.Place(new P2(0, 0), .02f); Go(l.At(-e * 2, 0), Toward(e)); yield return .3; inp.Move = new Vector2(0, 1); w = 0; while (w < 9 && Mathf.Abs(At().X) < p.Long * .45f) { w += .05; yield return .05; } float gap = P2.Distance(g.Player.Pos, U.P(f.Ball.GlobalPosition)); Check(n + $"ballon conduit au pied ({e})", At().X * e >= p.Long * .45f && gap < 1.2f && Mathf.Abs(At().Z) < 1, $"{At()} à {gap:0.0} m du joueur");
                    Check(n + "frappe proposée", g.Prompt() == "KICK", g.Prompt()); int was = f.Score[team], total = f.Score.Total; if (e < 0) { g.Cam.Held = true; var me = l.At(Me().X, Me().Z); var from = U.V(me + l.Front * 2.6f + l.Right * (e * .6f), l.Y + 1); g.Cam.GlobalTransform = new Transform3D(Basis.LookingAt(U.V(me + l.Right * (e * .6f), l.Y + .7f) - from, Vector3.Up), from); Shot("186_conduite_" + l.Id); } inp.Use(); yield return .15; Shot((e > 0 ? "183_frappe_" : "187_geste_") + l.Id); yield return .05; if (e < 0) Shot("188_geste_" + l.Id); g.Cam.Held = false; inp.Move = Vector2.Zero; w = 0; while (w < 4 && f.Score.Total == total) { w += .05; yield return .05; } yield return .3; Shot($"184_but_{l.Id}_{team}"); Check(n + $"but pour {FootballScore.Names[team]}, compté une fois", f.Score[team] == was + 1 && f.Score.Total == total + 1, f.Score + $" en {w:0.0} s"); yield return 1; Check(n + "le filet retient le ballon", Mathf.Abs(At().X) < p.Long + Pitch.Deep + .1f && Mathf.Abs(At().Z) < Pitch.Goal + .1f, At().ToString()); yield return 2.2; Check(n + "remise en jeu au centre", At().Length < 1 && f.Score.Total == total + 1, $"{At()} {f.Score}");
                }
                // À côté : rien n'est compté, le muret renvoie. Au-dessus : le ballon revient des gradins.
                Go(l.At(0, 0), into); f.Place(new P2(p.Long - 4, 6), .1f); yield return .1; int before = f.Score.Total; f.Ball.LinearVelocity = U.V(l.Right * 16, 1); yield return 2; Check(n + "à côté : pas de but, le ballon reste sur le terrain", f.Score.Total == before && p.Holds(At().X, At().Z), At().ToString());
                f.Place(new P2(p.Long - 6, 0), .1f); yield return .1; f.Ball.LinearVelocity = U.V(l.Right * 15, 11); yield return .8; float high = Up(); yield return 6; Check(n + "au-dessus : remis en jeu, sans but", f.Score.Total == before && high > 2.4f && p.Holds(At().X, At().Z) && Up() < 1, $"{At()} haut {high:0.0} m");
                bool held = true; foreach (float deg in new[] { 0f, 35, 80, 145, 200, 290 }) { f.Place(new P2(0, 0), .3f); yield return .05; float a = Mathf.DegToRad(deg); f.Ball.LinearVelocity = new Vector3(Mathf.Sin(a) * 30, 2, Mathf.Cos(a) * 30); yield return 1.2; held &= Up() > -.1f && Up() < l.H + 6 && l.Contains(U.P(f.Ball.GlobalPosition), 2); } Check(n + "tirs violents : le ballon ne traverse rien", held, $"{At()} h={Up():0.0}");
                // Les murs tiennent aussi le joueur.
                foreach (int e in new[] { -1, 1 }) { Go(l.At(e * (p.Long - 2), 8 < p.EdgeZ ? 6 : 5), Toward(e)); inp.Move = new Vector2(0, 1); inp.Run = true; yield return 1.6; inp.Jump(); yield return 1.2; Check(n + "le muret arrête le joueur", p.Holds(Me().X, Me().Z, .1f), Me().ToString()); inp.Move = Vector2.Zero; inp.Run = false; }
                f.Restart(); Check(n + "nouvelle partie : 0 - 0", f.Score.Total == 0); if (l.Name == "Marlow Arena") { var v = Take("minnow", l.At(-6, 0), Toward(1)); f.Place(new P2(0, 0), .02f); inp.Gas = true; yield return 1.6; inp.Gas = false; inp.Brake = true; yield return .8; inp.Brake = false; Check("une voiture pousse le ballon sans dégât", At().X > 1 && v.Health == 100, $"{At()} {v.Health:0} %"); g.Player.Exit(); v.QueueFree(); yield return .2; }
                g.Clock.Hour = 15; g.Hud.Cover(true); g.Cam.Held = true; var eye = U.V(l.At(-p.Long, p.EdgeZ - 1), l.Y + 9); g.Cam.GlobalTransform = new Transform3D(Basis.LookingAt(U.V(l.At(4, -4), l.Y) - eye, Vector3.Up), eye); yield return 1; Shot("185_vue_" + l.Id); g.Cam.Held = false; g.Hud.Cover(false);
            }
            Go(City.Start); yield return 1.2; Check("loin du stade : ballon rangé", f.Pitch == null && f.Ball == null && g.Prompt() != "KICK");
        }
    }
}
