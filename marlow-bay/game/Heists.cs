using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Braquages hors ligne : repérage, matériel et voiture à préparer, équipe à engager, coup, puis suites (police, lieu fermé, partage).
    /// Tout est imaginaire et réduit à de petites épreuves d'adresse.
    /// </summary>
    public sealed class Heists
    {
        readonly Game g; int look, stop = -1; float hands; Room till; Patron clerk; readonly HashSet<int> cased = new(); Mission errand; public Heists(Game g) => this.g = g; public Mission Errand => errand;
        SaveData S => g.Save; public List<int> Plan => S.Plan; public Lot Target => Plan == null ? null : Contract.Make(g.City, (Gig)Plan[0], Plan[5], Plan[2], Plan[1]).Lot; Lot target; int key = -1;
        /// <summary>Lieu visé, gardé en mémoire : le contrat n'est reconstruit que si le plan change.</summary>
        public Lot Mark { get { if (Plan == null) return null; int k = Plan[0] * 70000 + Plan[5]; if (k != key) { key = k; target = Target; cased.Clear(); } return target; } }
        public bool Has(Heist.Prep p) => Plan != null && (Plan[3] & (int)p) != 0; bool Free => g.Duty == null && !g.Online.On && g.Runner.Active == null && !g.Race.Active && !g.Drift.Active;

        // ---- Caisse d'une boutique -----------------------------------------------------------------------
        public bool CanRob(Room r) => Free && r.Floor == 0 && hands <= 0 && !Heist.Rests(S, r.Lot.Id) && g.Law.State != LawState.Pursuit;
        public void Till(Room r)
        {
            clerk = r.People.Find(p => p.Job is { Meets: true }); if (clerk == null) { g.Hud.Toast("Nobody is at the till."); return; } till = r; hands = 3.6f; r.Scare(14); clerk.Say("Okay, okay! Take it!"); g.Player.Look.Act = "pick"; Heist.Rest(S, r.Lot.Id, Heist.TillRest);
        }
        void Emptied()
        {
            var r = till; till = null; g.Player.Look.Act = null; if (r != g.Inn.Now) return; int cash = 80 + new Rng((int)(Time.GetTicksUsec() & 0xFFFFF)).Range(0, 33) * 10; g.Economy.Earn(cash, "Till"); if (clerk?.Who != null) clerk.Who.Remember(MemoryKind.Hurt, Citizen.PlayerId, g.Clock.Total); g.Report(Crime.Robbery, "The clerk called the constables", true);
        }

        // ---- Préparation ---------------------------------------------------------------------------------
        /// <summary>Ouvre le tableau de préparation ; crée un plan pour ce lieu s'il n'y en a pas.</summary>
        public void Vault(Room r) { if (Plan == null || Mark != r.Lot) { var kind = r.Kind == LotKind.Casino ? Gig.Casino : Gig.Bank; for (int seed = 1; seed < 400; seed++) if (Contract.Make(g.City, kind, seed, 1, 0).Lot == r.Lot) { S.Plan = Heist.Fresh(kind, seed); break; } } Board(); }
        public void Board()
        {
            if (Plan == null) { g.Hud.Menu("Heists", "Pick a place. You will need a crew and a little preparation.", ("The Bank Job", () => New(Gig.Bank)), ("House Money, at the casino", () => New(Gig.Casino)), ("Back", g.Hud.PauseMenuBack)); return; }
            var l = Mark; var crew = Heist.Hired(Plan); int level = Plan[2]; var k = Contract.Make(g.City, (Gig)Plan[0], Plan[5], level, Plan[1]); int cuts = crew.Sum(h => h.Cut); float mine = 100f / (100 + cuts); int take = (int)(k.Pay * (.8f + .2f * crew.Count) * mine); bool rest = Heist.Rests(S, l.Id); string Who(Role r) { var h = crew.Find(x => x.Role == r); return h == null ? "nobody" : $"{h.Name}, {h.Cut}"; } string Tick(Heist.Prep p) => Has(p) ? "done" : "to do";
            var it = new List<(string, Action)> { ("Approach  " + Contract.Ways[Plan[1]], () => { Plan[1] = (Plan[1] + 1) % 3; Board(); }), ("Difficulty  " + Contract.Levels[level], () => { Plan[2] = (level + 1) % 4; Board(); }) };
            foreach (var r in new[] { Role.Driver, Role.Tech, Role.Support, Role.Escape }) { var x = r; it.Add((Contract.RoleNames[(int)r] + "  " + Who(r), () => { Heist.Swap(Plan, x); Board(); })); }
            it.Add(("Scout the place  " + Tick(Heist.Prep.Scout), () => { g.Hud.Close(); g.Hud.Toast(Has(Heist.Prep.Scout) ? "You know the place by heart." : $"Go inside {l.Name} and look around in three spots."); })); it.Add(("Fetch the tools  " + Tick(Heist.Prep.Gear), () => Fetch(Heist.Prep.Gear))); it.Add(("Hide a fast car  " + Tick(Heist.Prep.Car), () => Fetch(Heist.Prep.Car)));
            it.Add((rest ? "Closed after a robbery" : "Start the job", Start)); it.Add(("Drop this plan", () => { S.Plan = null; Board(); })); it.Add(("Back", g.Hud.PauseMenuBack));
            string need = Missing(); g.Hud.Menu(k.Title, $"{Contract.WayNotes[Plan[1]]} You keep about ${take:N0} of the take; the crew shares the rest. " + (need != "" ? need : "Tools make the technician faster. A hidden car means fewer patrols."), it.ToArray());
        }
        void New(Gig k) { S.Plan = Heist.Fresh(k, new Rng((int)(Time.GetTicksUsec() & 0xFFFFF)).Range(1, 9999)); Board(); }
        string Missing() => !Has(Heist.Prep.Scout) ? "Scout the place first." : Heist.Hired(Plan).Count == 0 ? "Hire at least one person." : "";
        public void Start()
        {
            string need = Missing(); if (need != "" || Heist.Rests(S, Mark.Id) || !Free || g.Law.State != LawState.Clear) { g.Hud.Toast(need != "" ? need : Heist.Rests(S, Mark.Id) ? "They changed every lock. Give it a few days." : !Free ? "Finish what you are doing first." : "Lose the constables first."); return; }
            g.Hud.Close(); if (g.Inn.Active) g.Inn.Leave(); Begin();
        }
        void Begin()
        {
            var k = Contract.Make(g.City, (Gig)Plan[0], Plan[5], Plan[2], Plan[1]); var hired = Heist.Hired(Plan); var l = new List<Member> { new Member { Id = 1, Role = (int)Role.Leader, Share = 100 } }; var bots = new List<Duty.Bot>(); for (int i = 0; i < hired.Count; i++) { var b = new Duty.Bot(hired[i], i + 2, hired[i].Role == Role.Tech && Has(Heist.Prep.Gear) ? 1 : 0); bots.Add(b); l.Add(b.M); }
            var seed = (uint)Time.GetTicksUsec(); g.Duty = new Duty(g, new Match(k, l, seed, 1), 1, true) { Ease = Has(Heist.Prep.Scout) ? 1 : 0, Fast = Has(Heist.Prep.Car), Paid = Paid }; g.Duty.Crew.AddRange(bots); int lot = k.Lot.Id; g.Duty.Hit = () => Heist.Rest(S, lot, Heist.BankRest);
        }
        /// <summary>Suites : la part, le lieu fermé quelques jours, l'équipe qui repart.</summary>
        void Paid(Prize p)
        {
            if (!p.Won) { if (g.Ending == Game.Fate.None) g.SaveNow(false); return; } S.HeistsDone++; S.Plan = null; g.Economy.Earn(p.Money, "Your share"); g.Society.PlayerDeed("Somebody emptied a vault, and everyone thinks they know who.", -.2f, g.Player.Pos, 60); g.SaveNow(false); string extra = string.Join("\n", Enumerable.Range(0, 2).Select(i => (p.Extras >> i & 1) != 0 ? Match.Extras[g.LastWish[i]] + ": bonus paid" : Match.Extras[g.LastWish[i]] + ": missed")); g.Hud.Menu("Clean getaway", $"Your share: ${p.Money:N0}.\n{extra}", ("Good work", g.Hud.Close));
        }

        // ---- Travaux ---------------------------------------------------------------------------------------
        public void Gather(Heist.Prep p) => Fetch(p);
        void Fetch(Heist.Prep p)
        {
            if (Has(p)) { g.Hud.Toast("That's already taken care of."); return; } if (!Free || g.Law.State != LawState.Clear) { g.Hud.Toast("Not right now."); return; } g.Hud.Close(); if (g.Inn.Active) g.Inn.Leave(); var me = g.Player.Pos; var a = g.City.Nearest(p == Heist.Prep.Gear ? LotKind.Warehouse : LotKind.Garage, me); var b = g.City.Nearest(p == Heist.Prep.Gear ? LotKind.Garage : LotKind.Warehouse, Mark.Curb); var m = new Mission { Id = p == Heist.Prep.Gear ? "prep_gear" : "prep_car", Title = p == Heist.Prep.Gear ? "Tools of the Trade" : "Fast Exit", Kind = MissionKind.Event, Reward = 0, Start = me };
            if (p == Heist.Prep.Gear) { m.Steps.Add(new Step { Kind = StepKind.GoIn, At = a.Curb, Text = "Pick up the crate at " + a.Name, Line = "Don't shake it. Don't ask." }); m.Steps.Add(new Step { Kind = StepKind.Drive, At = b.Stop, Radius = b.Reach, KeepIntact = true, Text = $"Bring the crate to {b.Name} without crashing" }); }
            else { m.Steps.Add(new Step { Kind = StepKind.Drive, At = a.Stop, Radius = a.Reach, Needs = VehicleClass.Sports, Text = "Bring a sports car to " + a.Name, Line = "New plates, new paint. Nobody will know it." }); m.Steps.Add(new Step { Kind = StepKind.Drive, At = b.Stop, Radius = b.Reach, Needs = VehicleClass.Sports, Text = "Hide it at " + b.Name }); }
            errand = m; g.Take(m);
        }
        public void Finished(Mission m) { if (m != errand) return; errand = null; if (Plan == null) return; Did(m.Id == "prep_gear" ? Heist.Prep.Gear : Heist.Prep.Car); }
        void Did(Heist.Prep p) { Plan[3] |= (int)p; g.Hud.Say(p == Heist.Prep.Scout ? "Cameras, cage, vault. You have seen enough." : p == Heist.Prep.Gear ? "Tools are in place." : "The car is waiting. Nobody will look twice at it."); g.SaveNow(false); }

        /// <summary>Repérage : trois points à observer sans rien toucher.</summary>
        static readonly Vector3[] BankSpots = { new(0, 0, 1.4f), new(5.1f, 0, 2), new(4.6f, 0, -3.4f) }, HouseSpots = { new(0, 0, 7), new(-.9f, 0, -12.6f), new(4.6f, 0, -11.6f) };
        int Near() { if (!Free || Has(Heist.Prep.Scout) || !g.Inn.Active || g.Inn.Floor != 0 || g.Inn.Lot != Mark) return -1; var p = g.Inn.Now.ToLocal(g.Player.GlobalPosition); var l = Spots; for (int i = 0; i < 3; i++) if (!cased.Contains(i) && new Vector2(l[i].X - p.X, l[i].Z - p.Z).Length() < 1.7f) return i; return -1; }
        Vector3[] Spots => Plan != null && Plan[0] == (int)Gig.Casino ? HouseSpots : BankSpots; public int Cased => cased.Count;
        /// <summary>Prochain point à observer, pour le repère à l'écran.</summary>
        public Vector3? Next { get { if (Plan == null || Has(Heist.Prep.Scout) || !Free || !g.Inn.Active || g.Inn.Floor != 0 || g.Inn.Lot != Mark) return null; for (int i = 0; i < 3; i++) if (!cased.Contains(i)) return g.Inn.Now.GlobalTransform * Spots[i]; return null; } }
        public string Prompt() => hands > 0 || look > 0 ? "" : Near() >= 0 ? "LOOK" : null;
        public void Use() { int i = Near(); if (i < 0) return; stop = i; look = 70; g.Player.Look.Act = "look"; }

        public void Tick(float dt)
        {
            if (hands > 0) { if (g.Inn.Now != till || g.Input.Move.Length() > .5f && hands < 3) { hands = 0; till = null; g.Player.Look.Act = null; if (g.Inn.Active) g.Report(Crime.Robbery, "You left empty-handed", true); } else if ((hands -= dt) <= 0) Emptied(); }
            if (look > 0 && --look == 0) { g.Player.Look.Act = null; if (g.Inn.Active) { cased.Add(stop); g.Hud.Toast($"Noted. {cased.Count} of 3."); if (cased.Count >= 3) { cased.Clear(); Did(Heist.Prep.Scout); } } } if (g.Duty is { } d) { d.Tick(dt); if (g.Inn.Active && g.Inn.Lot == d.Lot) g.Inn.Now.OpenCage(d.M.Stage > 2 || d.M.State == Run.Won); }
        }
    }
}
