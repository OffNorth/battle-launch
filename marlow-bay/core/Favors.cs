using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    public enum FavorKind { Ride, Stock, Thief, Gift }
    /// <summary>Un service demandé par un habitant parce qu'il en a réellement besoin à cet instant.</summary>
    public sealed class Favor { public FavorKind Kind; public Citizen Who, Other; public Lot To; public Incident Case; public Mission Job; }

    public sealed partial class Society
    {
        int favors; public bool Clash(Citizen p) => p.OpinionOf(Citizen.PlayerId) < -.2f;
        /// <summary>Cherche autour du joueur quelqu'un dont le plan en cours bute sur un vrai problème. `ridesOnly` : le joueur conduit un taxi.</summary>
        public Favor FindFavor(P2 near, bool ridesOnly)
        {
            var l = new List<Favor>();
            foreach (var p in People)
            {
                if (p.Hold != 0 || p.Driving || p.Now == Activity.Jailed || p.Now == Activity.Sleep || p.Fear > .3f || Clash(p)) continue; float d = P2.Distance(p.Position, near); if (d < 15 || d > 160) continue;
                if (p.Travelling && P2.Distance(p.Position, p.Heading.Curb) > 220) l.Add(new Favor { Kind = FavorKind.Ride, Who = p, To = p.Heading }); if (ridesOnly) continue;
                var c = Incidents.Find(x => !x.Closed && x.Victim == p.Id && x.Loot > 0); if (c != null && People[c.Suspect].Now != Activity.Jailed && (p.Outside || p.Travelling)) l.Add(new Favor { Kind = FavorKind.Thief, Who = p, Other = People[c.Suspect], Case = c });
                var o = Person(p.Partner); if (o != null && !o.Travelling && o.Now != Activity.Jailed && p.Longing > .25f && (p.Outside || p.Travelling) && P2.Distance(o.Position, p.Position) > 200) l.Add(new Favor { Kind = FavorKind.Gift, Who = p, Other = o, To = o.At });
                if (!p.Travelling && p.Now == Activity.Work && p.At == p.Work && Venues[p.At.Id].Sells && Venues[p.At.Id].Stock < 22) l.Add(new Favor { Kind = FavorKind.Stock, Who = p, To = p.At });
            }
            if (l.Count == 0) return null;
            // Varie les services : on tire d'abord le genre, puis la personne.
            var kinds = new List<FavorKind>(); foreach (var x in l) if (!kinds.Contains(x.Kind)) kinds.Add(x.Kind); var k = rng.Pick(kinds); var f = rng.Pick(l.FindAll(x => x.Kind == k)); var w = f.Who; var start = f.Kind == FavorKind.Stock || !w.Travelling ? w.At.Curb : w.Position;
            var m = new Mission { Id = "e" + favors++, Kind = MissionKind.Event, Start = start }; P2 Road(Lot x) => new P2(x.Center.X, x.Street * City.Pitch); void Go(Lot x, string t, float extra) { float far = P2.Distance(m.Steps.Count > 0 ? m.Steps[m.Steps.Count - 1].At : start, x.Curb); m.Steps.Add(new Step { Kind = StepKind.Drive, At = Road(x), Radius = 11, Text = t, TimeLimit = extra + far / 6f }); m.Reward += 60 + (int)(far * .45f); }
            switch (f.Kind)
            {
                case FavorKind.Ride: m.Title = "A Ride for " + w.First; m.Brief = $"{w.Name}: \"{w.Reason()}, and I still have to get to {f.To.Name}. Could you drive me?\""; Go(f.To, "Drive " + w.First + " to " + f.To.Name, 45); break;
                case FavorKind.Stock: var from = Closest(LotKind.Warehouse, f.To) ?? f.To; m.Title = "Empty Shelves"; m.Brief = $"{w.Name}: \"We have almost nothing left to sell at {f.To.Name}. {from.Name} has our crates.\""; Go(from, "Pick up the crates at " + from.Name, 50); Go(f.To, "Bring them to " + f.To.Name, 30); break;
                case FavorKind.Thief: m.Title = "Stop, Thief"; m.Brief = $"{w.Name}: \"{f.Other.Name} took ${f.Case.Loot} from me near {f.Case.Where.Name}! Please, get it back.\""; m.Reward = 150 + f.Case.Loot; m.Steps.Add(new Step { Kind = StepKind.Go, At = f.Other.Position, Radius = 6, Text = "Find " + f.Other.Name + " and get the money back", TimeLimit = 240 }); break;
                default: m.Title = "Sweet Delivery"; m.Brief = $"{w.Name}: \"{f.Other.First} is at {f.To.Name} and I can't get away. Would you bring this gift?\""; Go(f.To, "Bring the gift to " + f.Other.First + " at " + f.To.Name, 45); break;
            }
            w.Hold = 1; f.Job = m; return f;
        }
        /// <summary>Conséquences réelles du service, réussi ou non.</summary>
        public void Settle(Favor f, bool win)
        {
            var w = f.Who; w.Hold = 0; if (!win) { if (f.Kind == FavorKind.Ride) w.Remember(MemoryKind.Insulted, Citizen.PlayerId, Now, .5f); return; } w.Remember(MemoryKind.Helped, Citizen.PlayerId, Now); w.Note(Now, "The courier helped me out"); w.Money = Math.Max(0, w.Money - f.Job.Reward * .3f);
            switch (f.Kind)
            {
                case FavorKind.Ride: if (w.Heading != null) Arrive(w); break;
                case FavorKind.Stock: Venues[f.To.Id].Stock = Math.Min(60, Venues[f.To.Id].Stock + 30); Deliveries++; break;
                case FavorKind.Gift: w.Longing = f.Other.Longing = 0; w.Remember(MemoryKind.Dated, f.Other.Id, Now); f.Other.Remember(MemoryKind.Dated, w.Id, Now); f.Other.Remember(MemoryKind.Greeted, Citizen.PlayerId, Now); break;
                case FavorKind.Thief: f.Case.Closed = true; float back = Math.Min(f.Other.Money, f.Case.Loot); f.Other.Money -= back; w.Money += back; w.Rival = -1; f.Other.Remember(MemoryKind.Insulted, Citizen.PlayerId, Now); f.Other.Note(Now, "The courier made me give the money back"); f.Other.Fear = 1; break;
            }
            PlayerDeed($"They helped {w.Name}.", .35f, w.Position, 60);
        }
    }
}
