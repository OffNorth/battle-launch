using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Garages privés (partie G) : acheter à la porte, garer, visiter, déplacer, ressortir, refuser quand c'est plein, garder dans la sauvegarde.</summary>
        IEnumerator<double> PartGarage()
        {
            yield return .5; Calm(); g.Weather.Force(Weather.Clear); g.Clock.Hour = 13; g.Quality.MaxPeople = 0; var s = g.Save; s.Vehicles.Clear(); s.Garages.Clear(); s.Money = 2000000; string bad = "";
            foreach (var x in Garages.All) { var l = g.City.GarageLot(x.Id); if (l == null) { bad += " " + x.Id; continue; } foreach (var p in Catalog.Properties) if (g.Home(p.Id) == l) bad += $" {x.Id}={p.Id}"; } Check("six garages, chacun son bâtiment, aucun n'est une propriété", bad == "", bad); if (bad != "") yield break;
            foreach (var x in Garages.All) { var l = g.City.GarageLot(x.Id); Go(l.Door, U.Yaw(l.Front * -1)); yield return .4; if (g.Prompt() != "GARAGE FOR SALE") bad += $" {x.Id}:{g.Prompt()}"; var c = Take2("minnow", l.Curb, 0); g.Player.Enter(c); yield return .4; if (g.GarageHere() != x) bad += $" {x.Id} au volant"; g.Player.Exit(); c.QueueFree(); var eye = l.Curb + l.Front * 9; g.World.LoadAround(eye, 170); g.Hud.Cover(true); g.Cam.Held = true; g.Cam.LookAtFromPosition(U.V(eye, U.GroundY(eye) + 2.6f), U.V(l.Door, U.GroundY(l.Door) + 1.8f), Vector3.Up); yield return .6; Shot("190_" + x.Id); g.Cam.Held = false; g.Hud.Cover(false); } Check("chaque garage se présente à sa porte, à pied et au volant", bad == "", bad);
            var one = Garages.Of("orchard"); var lot = g.City.GarageLot("orchard"); Go(lot.Door); yield return .4; g.Input.Use(); yield return .4; bool menu = g.Hud.MenuOpen; Shot("191_vente"); g.Hud.Close(); int cash = s.Money; Check("achat payé une seule fois", menu && Garages.Buy(g.Economy, "orchard") && !Garages.Buy(g.Economy, "orchard") && s.Money == cash - one.Price); s.Money = 10; Check("sans argent, pas de garage", !Garages.Buy(g.Economy, "cay") && s.Money == 10); s.Money = 2000000;
            // Une voiture à soi.
            g.Economy.BuyVehicle("kestrel", 3); var own = s.Vehicles[0]; g.Retrieve(own, lot); yield return .6; var v = g.Population.Loose.Find(q => q.Owned == own); g.Player.Enter(v); yield return .5; string say = g.Prompt(); g.Input.Use(); yield return 1; Check("se garer : la voiture entre, on est dedans à pied", say == "PARK" && g.Inn.Active && g.Inn.Now.Kind == lot.Kind && own.Garage == "orchard" && g.Player.Car == null && !g.Population.Loose.Any(q => q.Owned == own), say); Check("elle est rangée à sa place", g.Inn.Now.Spots.Any(q => q.Label == Catalog.Vehicle("kestrel").Name.ToUpperInvariant())); g.Inn.Leave(); yield return .4;
            // Une voiture trouvée dans la rue : il faut des papiers.
            var stray = Take2("sable", lot.Curb, 0); g.Player.Enter(stray); yield return .4; cash = s.Money; g.Input.Use(); yield return .4; bool asks = g.Hud.MenuOpen; Shot("192_papiers"); g.Hud.Close(); g.Player.Exit(); stray.QueueFree(); var spec = Catalog.Vehicle("sable"); var reg = Garages.Register(g.Economy, spec, 1, "orchard"); Check("voiture de la rue : papiers payants", asks && reg != null && s.Money == cash - Garages.Papers(spec) && reg.Garage == "orchard");
            g.Economy.BuyVehicle("minnow", 2); var third = s.Vehicles[^1]; Check("plein : refusé", !Garages.Store(s, third, "orchard") && third.Garage == null && Garages.Room(s, "orchard") == 0); Check("un bus, un camion, un avion ne rentrent pas", Catalog.Vehicles.Where(q => q.Flies || q.Class is VehicleClass.Bus or VehicleClass.Truck or VehicleClass.Boat).All(q => !Garages.Takes(q)));
            foreach (var x in Garages.All) Garages.Buy(g.Economy, x.Id); Check("déplacer d'un garage à l'autre", Garages.Store(s, reg, "cay") && Garages.Room(s, "orchard") == 1 && Garages.Inside(s, "cay").Count == 1);
            var many = Catalog.Vehicles.Where(q => Garages.Takes(q) && q.Price > 0).Take(8).ToList(); foreach (var x in Garages.All) foreach (var q in many) if (Garages.Room(s, x.Id) > 0) s.Vehicles.Add(new OwnedVehicle { Id = q.Id, Paint = many.IndexOf(q), Garage = x.Id });
            bad = ""; foreach (var x in Garages.All) { var l = g.City.GarageLot(x.Id); Go(l.Door); yield return .3; g.Input.Use(); yield return .8; if (!g.Inn.Active || g.Inn.Now.Spots.Count(q => q.Label is not ("LEAVE" or "LOCKER")) != x.Slots) { bad += $" {x.Id}"; g.Inn.Clear(); continue; } g.Cam.Yaw = g.Player.Heading; g.Cam.Pitch = 14; yield return .5; Shot("193_" + x.Id); g.Inn.Leave(); yield return .3; } Check("les six garages se visitent, pleins de voitures", bad == "", bad);
            g.Inn.Enter(lot, 4); yield return .5; g.TakeOut(own); yield return .8; Check("ressortir : devant le garage, au volant", !g.Inn.Active && g.Player.Car?.Owned == own && own.Garage == null && P2.Distance(g.Player.Pos, lot.Door) < 40, $"{P2.Distance(g.Player.Pos, lot.Door):0} m"); Shot("194_sortie"); g.Player.Exit();
            var kept = JsonSerializer.Deserialize(JsonSerializer.Serialize(s, SaveJson.Default.SaveData), SaveJson.Default.SaveData); Check("la sauvegarde garde les garages et leur contenu", kept.Garages.Count == 6 && Garages.Inside(kept, "cay").Count == 8); kept.Garages.Remove("cay"); kept.Garages.Add("nope"); kept.Garages.Add("rust"); Garages.Clean(kept); Check("sauvegarde abîmée remise d'aplomb", kept.Garages.Count == 5 && Garages.Inside(kept, "cay").Count == 0 && kept.Vehicles.Count == s.Vehicles.Count);
        }
    }
}
