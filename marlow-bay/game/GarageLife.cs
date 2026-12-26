using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class Game
    {
        /// <summary>Garage privé devant lequel on se tient, à pied ou au volant.</summary>
        public GarageSpec GarageHere()
        {
            if (Engaged && Duty == null || Duty != null || Inn.Active || Player.Aboard is { IsAir: true }) return null; foreach (var x in Garages.All) { var l = City.GarageLot(x.Id); if (l == null) continue; if (Player.Car == null ? P2.Distance(l.Door, Player.Pos) < 2.4f : Player.Speed < 3 && (P2.Distance(l.Curb, Player.Pos) < 8 || P2.Distance(l.Door, Player.Pos) < 7)) return x; } return null;
        }
        public string GaragePrompt() => GarageHere() is not { } x ? null : Player.Car == null && Hosts(x).Count > 0 ? "VISIT" : !Save.Garages.Contains(x.Id) ? "GARAGE FOR SALE" : Player.Car != null ? "PARK" : "GARAGE";
        public void UseGarage(GarageSpec x) { if (Player.Car == null && Hosts(x) is { Count: > 0 } hosts) Hud.GarageDoor(x, hosts); else if (!Save.Garages.Contains(x.Id)) Hud.GarageSale(x); else if (Player.Car != null) Park(x); else Inn.Enter(City.GarageLot(x.Id), 4); }
        static string Left(int n) => n == 0 ? "The garage is full." : n == 1 ? "1 place left." : n + " places left.";
        void Park(GarageSpec x)
        {
            var v = Player.Car; var spec = v.Stock; if (Law.State == LawState.Pursuit) { Hud.Toast("Lose the constables first."); return; } if (!Garages.Takes(spec)) { Hud.Toast("That will not fit through the door."); return; } if (v.Owned?.Garage != x.Id && Garages.Room(Save, x.Id) < 1) { Hud.Toast($"{x.Name} is full. Take a vehicle out first."); return; }
            if (v.Owned == null) { int fee = Garages.Papers(spec); if (fee == 0) { Hud.Toast("Nobody will register that one."); return; } Hud.Papers(x, spec, fee, () => { if (Player.Car != v) return; var o = Garages.Register(Economy, spec, v.Paint, x.Id); if (o == null) { Hud.Toast("You can't afford the papers."); return; } v.Owned = o; Stow(v, x); }); return; }
            if (Garages.Store(Save, v.Owned, x.Id)) Stow(v, x);
        }
        /// <summary>La voiture passe la porte, on se retrouve à l'intérieur à côté d'elle.</summary>
        void Stow(Vehicle v, GarageSpec x) { v.Owned.Paint = v.Paint; Boarding.Clear(); Cam.Interior = false; Player.Exit(); Population.Loose.Remove(v); Population.Traffic.Remove(v); v.QueueFree(); Inn.Enter(City.GarageLot(x.Id), 4); Hud.Toast($"{v.Stock.Name} parked. {Left(Garages.Room(Save, x.Id))}"); SaveNow(false); }
        /// <summary>Sort une voiture du garage : elle attend devant, on est au volant.</summary>
        public void TakeOut(OwnedVehicle o) { var x = Garages.Of(o.Garage); if (x == null) return; var l = City.GarageLot(x.Id); if (Inn.Active) Inn.Leave(); Retrieve(o, l); var v = Population.Loose.Find(q => q.Owned == o); if (v != null) Player.Enter(v); Cam.Snap(Player); SaveNow(false); }
    }

    public sealed partial class Hud
    {
        static string Places(GarageSpec x) => x.Slots + " places";
        public void GarageSale(GarageSpec x) { badge = "garage"; Open(x.Name, $"A private garage with {Places(x)}. Park your cars and bikes inside, walk around them, take them out whenever you like. You have ${g.Save.Money:N0}.", ($"Buy  ${x.Price:N0}", () => { if (!Garages.Buy(g.Economy, x.Id)) { Toast("You can't afford that."); return; } Close(); Banner(x.Name + " is yours"); g.SaveNow(false); }), ("Not now", Close)); }
        public void Papers(GarageSpec x, VehicleSpec v, int fee, Action yes) { badge = "garage"; Open("Put it in your name?", $"This {v.Name} is not yours. A friend of a friend can sort the papers out. Then it can stay in {x.Name}.", ($"Pay for the papers  ${fee:N0}", () => { Close(); yes(); }), ("Forget it", Close)); }
        /// <summary>Devant une de ses voitures, dans le garage.</summary>
        public void Parked(OwnedVehicle o, Vehicle shown)
        {
            badge = "car"; var l = new List<(string, Action)> { ("Take it out", () => { Close(); g.TakeOut(o); }) }; foreach (string id in g.Save.Garages) if (id != o.Garage && Garages.Room(g.Save, id) > 0) { var x = Garages.Of(id); l.Add(("Move it to " + x.Name, () => { Garages.Store(g.Save, o, x.Id); Close(); g.Inn.Again(); Toast($"{shown.Stock.Name} moved to {x.Name}."); g.SaveNow(false); })); }
            l.Add(("Leave", Close)); Open(shown.Stock.Name, $"Class {Tuning.Class(shown.Rating)}, rating {shown.Rating}, top speed {shown.Spec.TopSpeed * 3.6f:0} km/h.", l.ToArray());
        }
        static string Where(OwnedVehicle o) => Garages.Of(o.Garage) is { } x ? x.Name : "any garage";
        /// <summary>Téléphone : un véhicule, où il est, comment le retrouver.</summary>
        void CarPage(OwnedVehicle o) { var s = Catalog.Vehicle(o.Id); var x = Garages.Of(o.Garage); var l = new List<(string, Action)>(); if (x != null) l.Add(Way(x.Name, g.City.GarageLot(x.Id).Curb)); else if (g.City.Nearest(LotKind.Garage, g.Player.Pos) is { } y && Garages.Takes(s)) l.Add(Way(y.Name, y.Curb)); l.Add(("Back", Fleet)); badge = "car"; Open(s.Name, x != null ? $"Parked in {x.Name}." : s.Flies ? "It waits at Gannet Airfield." : s.Class == VehicleClass.Boat ? "It waits at the harbor dock." : "It waits at any garage. Buy a private garage to keep it in.", l.ToArray()); }
        void GaragePage() { var l = Garages.All.Select(x => Way(x.Name + (g.Save.Garages.Contains(x.Id) ? $"  {Garages.Inside(g.Save, x.Id).Count} of {x.Slots}" : $"  {Places(x)}, ${x.Price:N0}"), g.City.GarageLot(x.Id).Curb)).ToList(); l.Add(("Back", Fleet)); badge = "garage"; Open("Private garages", "Yours show how full they are. The others are for sale at the door.", l.ToArray()); }
    }

    public sealed partial class Interior { /// <summary>Refait la pièce sur place, quand son contenu a changé.</summary>
        public void Again() { if (Active) { var at = Me.GlobalPosition; Enter(Lot, Floor); Me.Teleport(at); g.Cam.Snap(Me); } } }

    public sealed partial class Room
    {
        /// <summary>Garage privé : les voitures du joueur, chacune à sa place, dans un box de tôle, un atelier ou une salle d'exposition.</summary>
        void Lockup(GarageSpec x)
        {
            var tour = Floor == Game.Theirs ? g.Visiting : null; var look = tour?.Look ?? Decor.Of(g.Save, x.Id); int rows = (x.Slots + 1) / 2, tier = x.Tier; float gap = 3.7f, d = rows * gap + 5.4f, h = tier == 2 ? 4.6f : 3.8f; var floor = tier == 2 ? Tiles(0x3A3E44) : new Ink(tier == 1 ? 0x8E8C85 : 0x77736B, Surf.Concrete, .9f); var wall = tier == 0 ? new Ink(0x8A7A68, Surf.Corrugated, 1.2f) : Paint(tier == 1 ? 0xC2BDB0 : 0x2E3338); Shell(17, d, h, DecorFloor(look.Floor, floor), DecorWall(look.Wall, wall), tier == 2 ? 0xC9A24A : 0x3A3D40, tier == 2 ? 0x24272B : 0x6A6F72, glass: tier > 0); gateX = 0; aisle = 0;
            Bright = tier == 2 ? .8f : tier == 1 ? .7f : .56f; int lights = Mathf.Max(1, rows / 2 + rows % 2); for (int i = 0; i < lights; i++) foreach (int a in new[] { -1, 1 }) Lamp(a * 4.4f, h - .7f, -d * .5f + 3.4f + (i + .5f) * (rows * gap) / lights, 10, tier == 0 ? 1.1f : 1.3f, tier == 0 ? 0xFFE2B4 : 0xF6F6F0); Panels(2, rows); var mine = tour?.Cars ?? Garages.Inside(g.Save, x.Id); Decorate(look, x, gap);
            for (int i = 0; i < x.Slots; i++)
            {
                int side = i % 2 == 0 ? -1 : 1; float cx = side * 5.5f, z = d * .5f - 2.9f - gap * (i / 2 + .5f); var line = new Ink(tier == 2 ? 0xC9A24A : 0xF2D23A, Surf.Plain, 1); foreach (int e in new[] { -1, 1 }) k.Box(new Vector3(cx, .008f, z + e * gap * .47f), new Vector3(5.2f, .012f, .08f), line); if (tier == 2) k.Box(new Vector3(side * 8.44f, 1.9f, z), new Vector3(.05f, .06f, gap * .8f), new Ink(0xFFF1D0, Surf.Plain, 1)); else k.Tube(new Vector3(side * 8.2f, .11f, z - 1), new Vector3(side * 8.2f, .11f, z + 1), .1f, .1f, new Ink(0x1B1C1E, Surf.Rubber, 1.3f), 8);
                if (i >= mine.Count) continue; var o = mine[i]; var v = Vehicle.Display(this, Catalog.Vehicle(o.Id), o.Paint, V(cx, z, .02f), side < 0 ? 90 : -90, o); Array.Resize(ref cars, cars.Length + 1); cars[^1] = v; Solid(V(cx, z, .8f), new Vector3(v.Stock.Length, 1.6f, v.Stock.Width)); Do(V(side * 2.3f, z), v.Stock.Name.ToUpperInvariant(), () => { if (tour != null) g.Hud.Admired(v); else g.Hud.Parked(o, v); }, 1.6f);
            }
            Put(0, -d * .5f + .5f, S, () => { k.Desk(3.2f, .8f, 0x6E4A30, -1, .9f); for (int i = 0; i < 7; i++) k.Box(new Vector3(-1.3f + i * .42f, .96f, i % 2 * .2f - .1f), new Vector3(.26f, .1f + i % 3 * .05f, .16f), new Ink(new[] { 0xC2342B, 0x3A3D40, 0xE0A030 }[i % 3], Surf.PaintMetal, 1)); k.Box(new Vector3(0, 1.9f, -.4f), new Vector3(3.2f, 1.1f, .04f), new Ink(0x5A6066, Surf.PaintMetal, 1)); for (int i = 0; i < 10; i++) k.Box(new Vector3(-1.4f + i * .31f, 1.9f, -.36f), new Vector3(.05f, .3f + i % 4 * .1f, .02f), new Ink(0xC9CED1, Surf.Steel, 1, .9f)); }, 3.2f, .95f, .8f);
            Put(-6.9f, -d * .5f + .45f, S, () => { foreach (int a in new[] { -1, 1 }) k.Box(new Vector3(a * .47f, 1, 0), new Vector3(.9f, 2, .5f), new Ink(0x4E7282, Surf.PaintMetal, 1)); }, 1.9f, 2, .5f); if (tour == null) Do(V(3.4f, -d * .5f + 1.5f), "DECORATE", () => g.Hud.DecorMenu(x), 1.2f); if (tour == null) Do(V(-6.9f, -d * .5f + 1.4f), "LOCKER", () => Dresser.Open(g, "Clothes"), 1.2f); if (tier > 0) Trophies(V(4.4f, -d * .5f + .3f)); if (tier == 2) { Put(7.2f, -d * .5f + .8f, S, () => k.Plant(1.8f, seed)); }
        }
    }

    public sealed partial class World3D
    {
        /// <summary>Panneau au bord du trottoir, devant chaque garage privé.</summary>
        void GarageSign(Draft d, Lot l, GarageSpec x)
        {
            var k = d.K; var p = l.At(Mathf.Min(l.W * .5f - 1, 4.5f), l.D * .5f + Mathf.Max(.7f, l.Setback - .6f)); float y = Sol(p); Base(d, p, y, l.Front); foreach (int e in new[] { -1, 1 }) k.Tube(new Vector3(e * 1.1f, -.4f, 0), new Vector3(e * 1.1f, 2.5f, 0), .05f, .05f, Posts, 6); k.Box(new Vector3(0, 1.95f, .03f), new Vector3(3.1f, 1.1f, .08f), 0x24404E); k.Box(new Vector3(0, 1.37f, .04f), new Vector3(3.1f, .07f, .09f), 0xE0A030); d.Signs.Add((x.Name, k.M * new Vector3(0, 2.12f, .1f) + k.O, k.M * Vector3.Back, 2.9f, true)); d.Signs.Add(($"GARAGE  {x.Slots} PLACES", k.M * new Vector3(0, 1.66f, .1f) + k.O, k.M * Vector3.Back, 2.3f, true)); d.Solid(0, 1.2f, 0, 2.3f, 2.4f, .16f); k.Rest();
        }
    }
}
