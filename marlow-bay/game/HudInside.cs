using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Menus des lieux visités : carte, banque, ascenseur, réception, voitures exposées.</summary>
    public sealed partial class Hud
    {
        string Shape => $"Food {Interior.Percent(g.Save.Food)}, energy {Interior.Percent(g.Save.Rest)}. You have ${g.Save.Money:N0}.";
        public void DishMenu(Lot l, Action<Dish> pick)
        {
            var it = new List<(string, Action)>(); foreach (var d in Menus.For(l.Kind, l.Style)) { var x = d; it.Add(($"{x.Name}  ${x.Price}", () => { if (!g.Economy.Spend(x.Price, x.Name)) { Toast("You can't afford that."); return; } Close(); pick(x); })); } it.Add(("Not now", Close)); badge = "cart"; Open(l.Name, Shape, it.ToArray());
        }
        public void BankMenu(Lot l)
        {
            var s = g.Save; var it = new List<(string, Action)>(); void Move(string label, int v, bool put) { if (v > 0) it.Add(($"{label}  ${v:N0}", () => { if (put ? g.Economy.Deposit(v) : g.Economy.Withdraw(v)) { Sfx.Chime(); g.SaveNow(false); } BankMenu(l); })); } int Part(int v) => v < 100 ? v : v / 2 / 10 * 10;
            Move("Deposit all", s.Money, true); Move("Withdraw all", s.Bank, false); Move("Deposit half", Part(s.Money), true); Move("Withdraw half", Part(s.Bank), false); if (s.Money >= 1000) Move("Deposit", 1000, true); if (s.Bank >= 1000) Move("Withdraw", 1000, false); it.Add(("Leave", Close)); badge = "cart"; Open(l.Name, $"Account ${s.Bank:N0}, on you ${s.Money:N0}. Savings are safe from fines and hospital bills, and earn 1% a day, up to $500.", it.ToArray());
        }
        /// <summary>Caisse du casino : accès au salon privé et limite de pertes que l'on se fixe.</summary>
        public void CageMenu()
        {
            var s = g.Save; var it = new List<(string, Action)>(); foreach (int v in new[] { 0, 500, 2000, 10000 }) { int x = v; it.Add(((v == 0 ? "No daily limit" : $"Stop after losing ${v:N0}") + (s.LossLimit == v ? "  (set)" : ""), () => { s.LossLimit = x; CageMenu(); })); } it.Add(("Leave", Close)); badge = "cart"; Open("Cashier", (Limits.Vip(s) ? "You are a VIP member. The lounge is upstairs." : $"Wager ${Limits.VipAt - s.Staked:N0} more to open the VIP lounge.") + " Bets use the money you carry in the game. Nothing here can be bought or cashed out for real money.", it.ToArray());
        }
        public void LiftMenu(Lot l)
        {
            badge = "bed"; Open("Elevator", "Which floor?", ("Club level", () => { Close(); g.Inn.Enter(l, 1); }), ("VIP lounge" + (Limits.Vip(g.Save) ? "" : "  (locked)"), () => { if (!Limits.Vip(g.Save)) { Toast($"Wager ${Limits.VipAt - g.Save.Staked:N0} more to be invited."); return; } Close(); g.Inn.Enter(l, 2); }), ("Hotel suite" + (g.Inn.Rented(l) ? "" : "  $180"), () => { if (!g.Inn.Rented(l) && !Rent(l, 180)) return; Close(); g.Inn.Enter(l, 3); }), ("Stay here", Close));
        }
        /// <summary>Plan de la ligne : à bord, choisit l'arrêt où descendre ; en station, trace la route vers une autre station.</summary>
        public void LineMap(MarlowBay.Room train)
        {
            badge = "map"; var it = new List<(string, Action)>(); var here = g.Inn.Lot; var next = g.City.NextStop(here); foreach (var s in g.City.Stops) { if (s == here) continue; var x = s; int n = g.City.StopsTo(here, s); it.Add(($"{MarlowBay.Room.Short(s)}   {n} stop{(n > 1 ? "s" : "")}" + (train != null && (train.Goal ?? next) == s ? "  (next)" : ""), () => { if (g.Inn.Now != null) g.Inn.Now.Goal = x; Close(); Toast(train != null ? "This train will stop at " + MarlowBay.Room.Short(x) + "." : "Your next train will take you to " + MarlowBay.Room.Short(x) + "."); })); }
            it.Add(("Close", Close)); Open("Loop Line", train != null ? $"You are at {MarlowBay.Room.Short(here)}. Where to?" : $"You are at {MarlowBay.Room.Short(here)}. A ride costs ${MarlowBay.Room.Fare}, however far you go.", it.ToArray());
        }
        bool Rent(Lot l, int price) { if (!g.Economy.Spend(price, "Hotel room")) { Toast("You can't afford that."); return false; } g.Save.RoomAt = l.Id; g.Save.RoomDay = g.Clock.Day + 1; return true; }
        public void HotelMenu(Lot l) { badge = "bed"; bool mine = g.Inn.Rented(l); Open(l.Name, mine ? "Your room is ready until tomorrow night." : "A room for the night, with a bed and a mirror.", (mine ? "Go up to your room" : "Rent a room  $80", () => { if (!mine && !Rent(l, 80)) return; Close(); g.Inn.Enter(l, 3); }), ("Leave", Close)); }
        /// <summary>Dormir jusqu'au matin : la forme revient, l'estomac se creuse.</summary>
        public void Sleep() { float h = (31 - g.Clock.Hour) % 24; if (h < 1) h += 24; int d = g.Clock.Advance(h); if (d > 0) g.Economy.CollectIncome(d); Needs.Sleep(g.Save, Mathf.Min(h, 10)); g.Player.Health = 100; Fade("Good morning."); g.SaveNow(true); }
        static readonly Dish[] Home2 = { new("eggs", "Eggs on toast", 4, 36, 4, 12, Plate.Sandwich, 0xE8C46A), new("stew", "Vegetable stew", 6, 52, 6, 20, Plate.Soup, 0xB8642A), new("brew", "Pot of coffee", 1, 2, 16, 0, Plate.Cup, 0x3A2216) };
        public void Kitchen() { var it = new List<(string, Action)>(); foreach (var d in Home2) { var x = d; it.Add(($"{x.Name}  ${x.Price}", () => { if (!g.Economy.Spend(x.Price, "Groceries")) { Toast("You can't afford that."); return; } Close(); g.Inn.Give(x); Toast("Sit down to enjoy it."); })); } it.Add(("Not now", Close)); badge = "cart"; Open("Kitchen", Shape, it.ToArray()); }
        public void CarOffer(VehicleSpec v, int paint) { badge = "car"; Open(v.Name, $"{v.Class}. Top speed {v.TopSpeed * 3.6f:0} km/h, rating {Tuning.Rating(v, Tuning.Sheet(null), 1)}. You have ${g.Save.Money:N0}.", ($"Buy {v.Name}  ${v.Price:N0}", () => { if (!g.Economy.BuyVehicle(v.Id, paint)) { Toast("You can't afford that."); return; } g.Retrieve(g.Save.Vehicles[^1]); Close(); Toast(v.Name + " is yours. It is waiting outside."); g.SaveNow(false); }), ("Leave", Close)); }
        public void MyCar(OwnedVehicle o, Vehicle shown) { badge = "car"; Open(shown.Stock.Name, $"Class {Tuning.Class(shown.Rating)}, rating {shown.Rating}.", ("Bring it out front", () => { Close(); g.Retrieve(o); }), ("Leave", Close)); }
    }
}
