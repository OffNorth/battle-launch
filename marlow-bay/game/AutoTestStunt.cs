using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Voltige (partie F) : loopings, tonneaux, vol sur le dos, décrochage et reprise, pour chaque avion ; les hélicoptères restent stables.</summary>
        IEnumerator<double> PartAerobatics()
        {
            Fresh(); var inp = g.Input; g.Garrison.Tick(0); var over = new P2(800, -312);
            foreach (var id in new[] { "skylark", "vandal" })
            {
                Fresh(); Vehicle.Stunts = false; var v = Board(id, over, 270); bool jet = id == "vandal"; float cruise = v.Spec.TopSpeed * .92f; yield return .5; void High(float alt) { inp.Clear(); Go2(v, over, alt, 270, cruise); inp.Gas = true; } string Pose() => $"assiette {Mathf.RadToDeg(Mathf.Asin(-v.GlobalBasis.Z.Y)):0}°, dos {v.GlobalBasis.Y.Y:0.00}, {v.Speed * 3.6f:0} km/h, alt {v.Alt:0}";
                // Looping en pilotage aidé : il suffit de tenir le manche en arrière.
                High(150); yield return 3; int n = v.FigureCount; float low = 1e9f, high = 0, slow = 1e9f, back = 1, camLow = 1; inp.Move = new Vector2(0, -1); float t = 0; for (; t < 22 && v.FigureCount == n; t += .05f) { low = Mathf.Min(low, v.Alt); high = Mathf.Max(high, v.Alt); slow = Mathf.Min(slow, v.Speed); back = Mathf.Min(back, v.GlobalBasis.Y.Y); camLow = Mathf.Min(camLow, g.Cam.GlobalBasis.Y.Y); if (back < -.9f && camLow < -.5f && t > 0) { Shot("190_looping_" + id); t += .001f; } yield return .05; } inp.Move = Vector2.Zero; Check($"{id} : looping, manche tenu en arrière", v.FigureCount > n && v.LastFigure == "Loop!" && back < -.9f && v.Health > 99, $"en {t:0.0} s, de {low:0} à {high:0} m, au plus lent {slow * 3.6f:0} km/h, dos {back:0.00}"); Check($"{id} : la caméra bascule avec l'avion", camLow < -.4f, $"{camLow:0.00}"); foreach (var x in Until(() => v.GlobalBasis.Y.Y > .97f && Mathf.Abs(v.GlobalBasis.Z.Y) < .15f, 8)) yield return x; yield return 1.5; Check($"{id} : se remet à plat tout seul", v.GlobalBasis.Y.Y > .95f && g.Cam.GlobalBasis.Y.Y > .85f, Pose());
                // Manche lâché sur le dos : il se redresse sans piquer au sol.
                High(220); yield return 2; inp.Move = new Vector2(0, -1); foreach (var x in Until(() => v.GlobalBasis.Y.Y < -.8f, 14)) yield return x; bool upside = v.GlobalBasis.Y.Y < -.7f; inp.Move = Vector2.Zero; float a0 = v.Alt; foreach (var x in Until(() => v.GlobalBasis.Y.Y > .95f, 8)) yield return x; Check($"{id} : lâché sur le dos, il se redresse", upside && v.GlobalBasis.Y.Y > .9f && v.Alt > a0 - 70, $"de {a0:0} m, " + Pose());
                // Montée modérée : pas de looping surprise.
                High(100); yield return 1; n = v.FigureCount; inp.Move = new Vector2(0, -.4f); back = 1; for (t = 0; t < 6; t += .1f) { back = Mathf.Min(back, v.GlobalBasis.Y.Y); yield return .1; } Check($"{id} : une montée reste une montée", back > .3f && v.FigureCount == n, Pose());
                // Mode voltige : tonneaux, dos, looping inversé.
                High(300); yield return 1; g.Hud.Stunt(); yield return .4; n = v.FigureCount; inp.Steer = 1; for (t = 0; t < 8 && v.FigureCount == n; t += .05f) yield return .05; inp.Steer = 0; Check($"{id} : tonneau", Vehicle.Stunts && v.FigureCount > n && v.LastFigure.Contains("roll"), $"{v.LastFigure} en {t:0.0} s, " + Pose());
                High(300); yield return .6; n = v.FigureCount; inp.Steer = -1; foreach (var x in Until(() => v.GlobalBasis.Y.Y < -.96f, 6)) yield return x; inp.Steer = 0; yield return 1; float d0 = v.Alt; bool inverted = v.GlobalBasis.Y.Y < -.75f; yield return 3.5; Shot("191_dos_" + id); Check($"{id} : vol sur le dos tenu", inverted && v.GlobalBasis.Y.Y < -.7f && v.LastFigure == "Inverted flight!" && Mathf.Abs(v.Alt - d0) < 90, $"{v.LastFigure}, {v.Alt - d0:0} m, " + Pose());
                High(330); yield return .6; n = v.FigureCount; inp.Move = new Vector2(0, 1); low = 1e9f; for (t = 0; t < 14 && v.FigureCount == n; t += .05f) { low = Mathf.Min(low, v.Alt); yield return .05; } inp.Move = Vector2.Zero; Check($"{id} : looping inversé", v.LastFigure == "Outside loop!" && v.Health > 99, $"{v.LastFigure} en {t:0.0} s, au plus bas {low:0} m");
                // Virage serré par l'aile : incliner, tirer.
                High(250); yield return .6; float h0 = U.Yaw(v.Dir), turned = 0; inp.Steer = 1; foreach (var x in Until(() => v.GlobalBasis.X.Y < -.85f, 4)) yield return x; inp.Steer = 0; inp.Move = new Vector2(0, -1); for (t = 0; t < 2; t += .05f) { float h = U.Yaw(v.Dir); turned += U.Delta(h0, h); h0 = h; yield return .05; } inp.Move = Vector2.Zero; Check($"{id} : sur la tranche, tirer fait virer", turned > 60, $"{turned:0}° en 2 s");
                // Montée à la verticale : il finit par décrocher, puis se rattrape.
                High(180); yield return .5; inp.Move = new Vector2(0, -1); foreach (var x in Until(() => -v.GlobalBasis.Z.Y > .97f, 8)) yield return x; inp.Move = Vector2.Zero; inp.Gas = false; inp.Brake = true; slow = 1e9f; bool fell = false; for (t = 0; t < 22 && !fell; t += .05f) { slow = Mathf.Min(slow, v.Speed); fell = -v.GlobalBasis.Z.Y < -.2f; yield return .05; } inp.Brake = false; inp.Gas = true; g.Hud.Stunt(); a0 = v.Alt; foreach (var x in Until(() => v.Speed > v.Spec.Stall * 1.3f && Mathf.Abs(v.GlobalBasis.Z.Y) < .2f && v.GlobalBasis.Y.Y > .9f, 16)) yield return x; Check($"{id} : chandelle, décrochage, reprise", fell && slow < v.Spec.Stall && v.Health > 99 && v.Alt > 15 && v.GlobalBasis.Y.Y > .9f, $"au plus lent {slow * 3.6f:0} km/h, reprise {a0:0} → {v.Alt:0} m, " + Pose());
                inp.Clear(); Vehicle.Stunts = false; Go2(v, over, 0); yield return .3; g.Player.Exit(); v.QueueFree(); yield return .3;
            }
            { Fresh(); var h = Board("heron", over, 270); inp.Gas = true; foreach (var x in Until(() => h.Alt > 40, 14)) yield return x; inp.Gas = false; g.Hud.Stunt(); float tilt = 1; foreach (var m in new[] { new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) }) { inp.Move = m; inp.Steer = m.X; for (int i = 0; i < 30; i++) { tilt = Mathf.Min(tilt, h.GlobalBasis.Y.Y); yield return .1; } } Check("hélicoptère : toujours stable, pas de voltige", tilt > .75f && !Vehicle.Stunts && h.FigureCount == 0, $"{tilt:0.00}"); inp.Clear(); g.Player.Exit(); h.QueueFree(); yield return .3; }
        }

        /// <summary>Feux (partie H) : sur chaque véhicule, halos et faisceau partent des optiques dessinées.</summary>
        IEnumerator<double> PartLamps()
        {
            Fresh(); yield return .3; var at = new P2(800, -312); g.World.LoadAround(at, 120); int bad = 0, seen = 0; foreach (var s in Catalog.Vehicles)
            {
                var v = g.Population.Spawn(s.Id, 2, at, 0); yield return .1; var (h, t) = Vehicle.Lamps(s); float L = s.Length * .5f, W = s.Width * .5f; bool boat = s.Class == VehicleClass.Boat; string why = "";
                if (!boat && h is null) why += " pas de phare"; if (!boat && !s.Flies && t is null) why += " pas de feu arrière"; if (h is { } a && (a.Z > -L * .5f || a.Z < -L - .4f || a.X > W + .05f || a.Y < .25f || a.Y > s.Height)) why += $" phare hors caisse {a}"; if (!s.Flies && t is { } b && (b.Z < L * .5f || b.Z > L + .6f || b.X > W + .05f || b.Y < .25f || b.Y > s.Height)) why += $" feu hors caisse {b}"; seen++; if (why != "") bad++;
                // L'optique est bien sur la tôle : un rayon tiré de l'avant à cette hauteur touche la caisse dessinée tout près.
                float gap = 0; if (h is { } p && v.Shell is { } mesh) { var tri = mesh.GenerateTriangleMesh(); var hit = tri?.IntersectRay(new Vector3(p.X, p.Y, -L - 3), Vector3.Back); gap = hit is { Count: > 0 } ? Mathf.Abs(((Vector3)hit["position"]).Z - p.Z) : 9; if (gap > .3f) { why += $" phare à {gap:0.00} m de la tôle"; bad++; } } float back = 0; if (t is { } r && v.Shell is { } m2) { var hit = m2.GenerateTriangleMesh()?.IntersectRay(new Vector3(r.X, r.Y, L + 3), Vector3.Forward); back = hit is { Count: > 0 } ? Mathf.Abs(((Vector3)hit["position"]).Z - r.Z) : 9; if (back > .3f) { why += $" feu à {back:0.00} m de la tôle"; bad++; } }
                GD.Print($"      {s.Id,-11} phare {(h is { } q ? $"{q.X:0.00} {q.Y:0.00} {q.Z:0.00}" : "-"),-18} ({gap:0.00})  feu {(t is { } u ? $"{u.X:0.00} {u.Y:0.00} {u.Z:0.00}" : "-"),-18} ({back:0.00}) {why}"); v.QueueFree(); yield return .05;
            }
            Check("feux de chaque véhicule sur ses optiques", bad == 0, $"{seen} véhicules, {bad} écart(s)");
        }
    }
}
