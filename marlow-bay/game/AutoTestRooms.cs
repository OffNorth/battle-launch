using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Appuie sur le bouton de menu dont le texte commence ainsi.</summary>
        void PressMenu(string start) => g.Hud.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text.StartsWith(start) && !b.IsQueuedForDeletion())?.EmitSignal(BaseButton.SignalName.Pressed);
        /// <summary>Lieux visitables (partie i) : on entre partout, on s'assoit, on mange, on joue, on dort, on ressort.</summary>
        IEnumerator<double> PartRooms()
        {
            yield return .5; Calm(); g.Weather.Force(Weather.Clear); g.Clock.Hour = 12; g.Save.Money = 20000; var inn = g.Inn; void Hour(float h) { g.Clock.Advance((h - g.Clock.Hour + 24) % 24); g.Society.Tick(g.Clock.Total, g.Society.People.Count); }
            void At(Vector3 local) { g.Player.Teleport(inn.Now.ToGlobal(local + Vector3.Up * .1f)); } Room.Spot Spot(string label) => inn.Now.Spots.FirstOrDefault(s => s.Label == label); bool Used(string label) { var s = Spot(label); if (s == null) return false; At(s.At); if (inn.Prompt() != label) return false; inn.Use(); return true; }
            // Chaque genre de lieu : on entre par la rue, on tient debout, rien ne bloque le passage, on ressort au même endroit.
            var kinds = Enum.GetValues<LotKind>().Where(Doors.Opens).ToArray(); int seen = 0; string bad = ""; foreach (var kind in kinds)
            {
                foreach (var l in g.City.Lots.Where(x => x.Kind == kind).Take(2))
                {
                    Hour(kind == LotKind.Nightclub ? 22 : 13); Go(l.Door); if (!inn.Enter(l)) { bad += $" {l.Name} refusé"; continue; } yield return .5; seen++; var gate = inn.Now.ToLocal(g.Player.GlobalPosition); if (Mathf.Abs(gate.Y) > .3f || !g.Player.IsOnFloor()) bad += $" {l.Name} sol {gate.Y:0.0}";
                    foreach (var s in inn.Now.Spots) if (Mathf.Abs(s.At.X) > 15 || Mathf.Abs(s.At.Z) > 16) bad += $" {l.Name} {s.Label} hors les murs"; var space = g.GetWorld3D().DirectSpaceState; foreach (var s in inn.Now.Spots.Where(x => x.If == null)) { bool free = false; for (int a = 0; a < 12 && !free; a++) { float r = s.R * (a % 2 == 0 ? .35f : .8f); var p = inn.Now.ToGlobal(s.At + new Vector3(Mathf.Cos(a * .55f), 0, Mathf.Sin(a * .55f)) * r + Vector3.Up * 1); free = space.IntersectShape(new PhysicsShapeQueryParameters3D { Shape = new CapsuleShape3D { Radius = .3f, Height = 1.5f }, Transform = new Transform3D(Basis.Identity, p), CollisionMask = U.World | U.Props }, 1).Count == 0; } if (!free) bad += $" {l.Name} {s.Label} bloqué"; }
                    At(Spot("LEAVE").At); if (inn.Prompt() != "LEAVE") bad += $" {l.Name} sortie ({inn.Prompt()})"; inn.Leave(); yield return .3; if (inn.Active || P2.Distance(g.Player.Pos, l.Door) > 3 || !g.World.Visible) bad += $" {l.Name} rue";
                }
            }
            Check("on entre dans chaque genre de lieu et on en ressort", bad == "" && seen >= kinds.Length, $"{seen} lieux, {kinds.Length} genres{bad}");
            // Restaurant : s'asseoir, commander, être servi, manger.
            Hour(20); var diner = g.City.Lots.First(l => l.Kind == LotKind.Restaurant); Go(diner.Door); inn.Enter(diner); yield return .4; g.Save.Food = 20; int cash = g.Save.Money; var seat = inn.Now.Chairs.Where(c => c.Taken == null && c.Table != null).OrderBy(c => -c.At.Z).First(); At(Room.Free(seat)); Check("une chaise libre propose de s'asseoir", inn.Prompt() == "SIT", inn.Prompt()); inn.Use(); yield return 1; Check("assis, on peut commander", inn.Seated == seat && inn.Prompt() == "ORDER" && g.Player.Look.Pose == Pose.Bench, inn.Prompt()); inn.Use();
            for (int i = 0; i < 400 && !g.Hud.MenuOpen; i++) yield return .05; bool menu = g.Hud.MenuOpen; var dish = Menus.For(diner.Kind, diner.Style)[0]; PressMenu(dish.Name); for (int i = 0; i < 700 && inn.Prompt() is not ("EAT" or "DRINK"); i++) yield return .05; Check("le serveur prend la commande et apporte l'assiette", menu && inn.Held?.Id == dish.Id && g.Save.Money == cash - dish.Price, $"{menu} {inn.Held?.Name} {inn.Prompt()}"); for (int b = 0; b < 8 && inn.Held != null; b++) { inn.Use(); for (int i = 0; i < 200 && inn.Busy; i++) yield return .05; } Check("manger remplit l'estomac", inn.Held == null && g.Save.Food > 20 + dish.Food * .8f, $"{g.Save.Food:0}"); if (inn.Seated != null) inn.Use(); yield return 1.2; Check("on se relève", inn.Seated == null && g.Player.Look.Pose == Pose.Move); inn.Leave(); yield return .3;
            // Faim : elle avance avec l'horloge et bride le souffle.
            { float f0 = g.Save.Food; Needs.Tick(g.Save, 6, 0); g.Save.Food = 5; g.Save.Rest = 5; Check("la faim avance et coupe le souffle", f0 > g.Save.Food && Needs.Breath(g.Save) < 1 && Needs.Heal(g.Save) < 1); g.Save.Food = g.Save.Rest = 80; }
            // Banque.
            Hour(11); var bank = g.City.Lots.First(l => l.Kind == LotKind.Bank); Go(bank.Door); inn.Enter(bank); yield return .4; g.Save.Money = 9000; g.Save.Bank = 0; g.Save.BankDay = g.Clock.Day; bool teller = Used("TELLER"); yield return .1; PressMenu("Deposit all"); yield return .1; bool put = g.Save.Bank == 9000 && g.Save.Money == 0; PressMenu("Withdraw half"); yield return .1; Check("la banque garde et rend l'argent", teller && put && g.Save.Bank == 4500 && g.Save.Money == 4500, $"{g.Save.Bank} {g.Save.Money}"); g.Hud.Close(); g.Clock.Advance(24); g.Save.Day = g.Clock.Day; g.Economy.Interest(); Check("les économies rapportent 1 % par jour", g.Save.Bank == 4545, $"{g.Save.Bank}"); inn.Clear(); 
            // Casino : chaque jeu, l'argent suit la règle, la limite est respectée.
            Hour(21); var casino = g.City.Lots.First(l => l.Kind == LotKind.Casino); Go(casino.Door); inn.Enter(casino); yield return .4; string games = ""; foreach (var (label, id) in new[] { ("PLAY SLOTS", "slots"), ("BLACKJACK", "blackjack"), ("BACCARAT", "baccarat"), ("POKER", "holdem"), ("ROULETTE", "roulette") })
            {
                g.Save.Money = 50000; g.Save.LossLimit = 0; if (!Used(label)) { games += " " + label; continue; } var t = Tables.Now; for (int r = 0; r < (id is "slots" or "roulette" ? 5 : 12); r++) { int before = g.Save.Money; t.Deal(); for (int i = 0; i < 100 && t.Spinning; i++) yield return .05; if (id == "blackjack") { t.Act("stand"); t.Act("stand"); } if (id == "holdem") t.Act("call"); yield return .02; int most = t.Stake * (id == "holdem" ? 3 : 1); if (g.Save.Money < before - most || g.Save.Money != before && t.Note == "" && t.Won == 0) games += $" {id} {before}->{g.Save.Money}"; if (g.Save.Money != before - most + t.Won && id != "slots") games += $" {id} compte {before} {g.Save.Money} {t.Won} {t.Note}"; } t.Leave(); yield return .1;
            }
            Check("cinq jeux se jouent et paient juste", games == "", games); { g.Save.Money = 5000; g.Save.LossLimit = 500; g.Save.LostDay = g.Save.Day; g.Save.LostToday = 480; var t = Tables.Open(g, "slots"); int m = g.Save.Money; t.Deal(); bool kept = g.Save.Money == m; t.Leave(); g.Save.LossLimit = 0; Check("la limite de pertes arrête le jeu", kept); }
            { g.Save.WheelDay = 0; bool on = Used("DAILY WHEEL"); int m = g.Save.Money; if (on) { Tables.Now.Act("wheel"); for (int i = 0; i < 120 && Tables.Now.Spinning; i++) yield return .05; int got = g.Save.Money - m; bool once = !DailyWheel.Ready(g.Save); m = g.Save.Money; Tables.Now.Act("wheel"); yield return .2; Check("la roue du jour tourne une seule fois", once && got >= 0 && g.Save.Money == m, $"+{got}"); Tables.Now.Leave(); } else Check("la roue du jour tourne une seule fois", false); }
            { g.Save.Staked = 0; g.Hud.LiftMenu(casino); PressMenu("VIP lounge"); yield return .1; bool shut = inn.Floor == 0; g.Save.Staked = Limits.VipAt; g.Hud.LiftMenu(casino); PressMenu("VIP lounge"); yield return .4; bool up = inn.Floor == 2; g.Hud.LiftMenu(casino); PressMenu("Club level"); yield return .4; Check("l'ascenseur mène au salon privé et au club", shut && up && inn.Floor == 1, $"{shut} {up} {inn.Floor}"); inn.Clear(); }
            // Hôtel : louer, monter, dormir.
            Hour(22); var hotel = g.City.Lots.First(l => l.Kind == LotKind.Hotel); Go(hotel.Door); inn.Enter(hotel); yield return .4; g.Save.Money = 500; g.Save.Rest = 10; g.Hud.HotelMenu(hotel); PressMenu("Rent a room"); yield return .4; bool room = inn.Floor == 3 && g.Save.Money == 420; int day = g.Clock.Day; bool slept = Used("SLEEP"); yield return .2; Check("on loue une chambre et on y dort", room && slept && g.Clock.Day == day + 1 && Mathf.Abs(g.Clock.Hour - 7) < .5f && g.Save.Rest > 60, $"{room} {slept} jour {g.Clock.Day - day} {g.Clock.Hour:0.0} h forme {g.Save.Rest:0}"); inn.Clear();
            // Sport, garage, sauvegarde depuis l'intérieur, mort.
            Hour(17); var gym = g.City.Lots.First(l => l.Kind == LotKind.Gym); Go(gym.Door); inn.Enter(gym); yield return .3; g.Save.Rest = 80; bool run = Used("RUN"); yield return 1; bool on2 = inn.Busy && g.Player.Look.Speed > 3; for (int i = 0; i < 300 && inn.Busy; i++) yield return .05; Check("séance de sport", run && on2 && !inn.Busy && g.Save.Rest < 80); g.SaveNow(false); var file = SaveFile.Load(); Check("sauvegardé à l'intérieur, on revient devant la porte", P2.Distance(new P2(file.X, file.Z), gym.Door) < 1); inn.Leave(); yield return .2;
            { var l = g.City.Lots.First(x => x.Kind == LotKind.Cafe); Hour(12); Go(l.Door); inn.Enter(l); yield return .5; int n = inn.Now.People.Count, real = inn.Now.People.Count(p => p.Who != null); Check("le café a du monde", n >= 4, $"{n} personnes dont {real} habitants"); g.Player.Hurt(1000); yield return .5; Check("mourir dedans ramène en ville", !inn.Active && g.World.Visible); for (int i = 0; i < 200 && !g.Leave(0); i++) yield return .05; yield return .5; }
            { long nodes = Performance.GetMonitor(Performance.Monitor.ObjectNodeCount) is var a ? (long)a : 0; var l = g.City.Lots.First(x => x.Kind == LotKind.Casino); for (int i = 0; i < 6; i++) { inn.Enter(l); yield return .1; inn.Leave(); yield return .1; } yield return .5; long after = (long)Performance.GetMonitor(Performance.Monitor.ObjectNodeCount); Check("six visites ne laissent rien en mémoire", after < nodes + 400, $"{nodes} -> {after} nœuds"); }
        }
    }
}
