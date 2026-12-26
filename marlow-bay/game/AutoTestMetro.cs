using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Métro (partie J) : à pied de la rue au quai, billet, rame, trajet jusqu'à un autre quartier, sortie.</summary>
        IEnumerator<double> PartMetro()
        {
            Fresh(); Calm(); g.Save.Money = 200; var stops = g.City.Stops; Check("neuf stations dans neuf quartiers", stops.Count == 9 && stops.Select(s => s.District).Distinct().Count() == 9 && stops.All(s => s.Kind == LotKind.Metro && g.City.GarageAt(s) == null && !Catalog.Properties.Any(p => g.Home(p.Id) == s)), string.Join(", ", stops.Select(s => $"{s.Name} n° {s.Id}")));
            var inn = g.Inn; var from = stops[3]; Go(from.Door, U.Yaw(from.Center - from.Door)); yield return .4; Shot("220_metro_rue"); inn.Enter(from); yield return .5; var r = inn.Now; Vector3 L() => r.ToLocal(g.Player.GlobalPosition); Check("on entre par la porte de la rue", inn.Active && L().Y > 9.7f && L().X > 11, $"{L()}"); Shot("221_metro_escalier");
            bool there = false; IEnumerable<double> Walk(float x, float z, double most = 14) { there = false; for (double t = 0; t < most; t += .05) { var d = new Vector3(x, 0, z) - L(); d.Y = 0; if (d.Length() < .45f) { there = true; break; } g.Cam.Yaw = Mathf.RadToDeg(Mathf.Atan2(d.X, -d.Z)); g.Input.Move = new Vector2(0, Mathf.Clamp(d.Length(), .45f, 1)); yield return .05; } g.Input.Clear(); }
            foreach (var w in Walk(-.6f, 31)) yield return w; bool stairs = there && Mathf.Abs(L().Y - 4.19f) < .2f; Shot("222_metro_hall"); foreach (var w in Walk(-.6f, 20)) yield return w; bool halt = there; foreach (var w in Walk(-.6f, 14, 3)) yield return w; Check("l'escalier se descend, les portillons arrêtent sans billet", stairs && halt && !there && L().Z > 18.6f && inn.Prompt() == "TICKET $3", $"{L()} « {inn.Prompt()} »");
            int cash = g.Save.Money; inn.Use(); yield return .8; foreach (var w in Walk(-.6f, 5)) yield return w; Check("le billet ouvre le passage jusqu'au quai", there && g.Save.Money == cash - Room.Fare && Mathf.Abs(L().Y) < .2f, $"{L()}, {g.Save.Money} $"); Shot("223_metro_quai");
            // Bord du quai : fermé tant que la rame n'est pas là.
            for (double t = 0; t < 40 && r.Line != Room.Run.Away; t += .1) yield return .1; g.Player.Teleport(r.ToGlobal(new Vector3(-4.4f, .1f, -13.9f))); yield return .1; foreach (var w in Walk(-8, -13.9f, 2)) yield return w; Check("on ne tombe pas sur la voie", !there && L().X > -5.3f && L().Y > -.2f, $"{L()}");
            for (double t = 0; t < 40 && r.Line != Room.Run.Coming; t += .1) yield return .1; yield return 3.6; Shot("224_metro_arrivee"); for (double t = 0; t < 12 && r.Line != Room.Run.Open; t += .1) yield return .1; yield return 1.2; int aboard = r.Riders.Count; Shot("225_metro_portes"); foreach (var w in Walk(-7.3f, -13.9f, 5)) yield return w; bool inside = there && Mathf.Abs(L().Y) < .15f; yield return .2; string ask = inn.Prompt(); inn.Use(); yield return .3; bool menu = g.Hud.MenuOpen; Shot("226_metro_plan"); PressMenu("Lantern Strip"); yield return .3; Check("on monte et on choisit son arrêt", inside && menu && r.Goal == stops[6], $"{L()}, « {ask} », {aboard} voyageurs, vers {r.Goal?.Name}");
            // Une place assise, puis le trajet.
            Room.Chair seat = r.TrainSeats.FirstOrDefault(c => c.Taken == null && Mathf.Abs(c.At.Z + 10) < 5); g.Player.Teleport(r.ToGlobal(seat.At + seat.Face * .6f + Vector3.Up * .05f)); yield return .3; bool sit = inn.Prompt() == "SIT"; inn.Use(); for (double t = 0; t < 40 && r.Line != Room.Run.Tunnel; t += .1) yield return .1; yield return 1; Shot("227_metro_trajet"); bool sat = inn.Seated != null; double ride = 0; float worst = 0; Vector3 was = L(); for (; ride < 40 && inn.Lot == from; ride += .1) { worst = Mathf.Max(worst, (L() - was).Length()); yield return .1; } r = inn.Now; yield return 5; Shot("228_metro_entree"); for (double t = 0; t < 15 && r.Line != Room.Run.Open; t += .1) yield return .1; yield return 1;
            Check("la rame va jusqu'à l'arrêt choisi, le joueur garde sa place", sit && sat && inn.Lot == stops[6] && inn.Seated != null && worst < .05f && r.Line == Room.Run.Open, $"{inn.Lot?.Name}, {ride:0.0} s de tunnel, écart {worst:0.00} m, assis {inn.Seated != null}"); inn.Rise(); yield return .3; foreach (var w in Walk(-7.3f, -13.9f, 8)) yield return w; foreach (var w in Walk(-1, -13.9f, 5)) yield return w; bool off = there; foreach (var w in Walk(-.6f, 8)) yield return w; foreach (var w in Walk(-.6f, 24)) yield return w; foreach (var w in Walk(-.4f, 31)) yield return w; foreach (var w in Walk(12, 31.1f, 16)) yield return w; Check("on descend de la rame et on remonte vers la rue", off && L().Y > 9.7f && inn.Prompt() == "LEAVE", $"{L()} « {inn.Prompt()} »"); inn.Use(); yield return .6; Check("on ressort dans l'autre quartier", !inn.Active && City.DistrictAt(g.Player.Pos) == stops[6].District && P2.Distance(g.Player.Pos, stops[6].Door) < 3 && g.World.Visible, City.PlaceName(g.Player.Pos)); Shot("229_metro_sortie");
        }
    }
}
