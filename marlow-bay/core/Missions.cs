using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    public enum MissionKind { Main, Side, Vehicle, Event }
    public enum StepKind { Go, Drive, GoIn, LoseHeat, Race, Talk, Clear }

    public sealed class Step
    {
        public StepKind Kind; public string Text = "", Line = "";
        public P2 At; public float Radius = 7;
        public VehicleClass? Needs;
        public float TimeLimit;
        public bool KeepIntact;
        public P2[] Gates;
        public bool RaisesHeat; /// <summary>L'appareil doit être posé.</summary>
        public bool Land;
    }

    public sealed class Mission
    {
        public string Id = "", Title = "", Brief = "", Requires;
        public MissionKind Kind; public int Reward; public P2 Start;
        public readonly List<Step> Steps = new List<Step>();
    }

    public struct PlayerState { public P2 Pos; public bool InVehicle; public VehicleClass Class; public float VehicleHealth; public int Heat; public bool Down; /// <summary>Adversaires ou cibles restants ; appareil en vol.</summary>
        public int Foes; public bool Aloft; }
    public enum MissionEvent { None, StepDone, Gate, Completed, Failed }

    /// <summary>Déroulement d'une mission, sans aucun lien avec l'affichage.</summary>
    public sealed class MissionRunner
    {
        public Mission Active { get; private set; }
        public int StepIndex { get; private set; }
        public int GateIndex { get; private set; }
        public float TimeLeft { get; private set; }
        public string FailReason { get; private set; } = "";
        public Step Step => Active?.Steps[StepIndex];
        /// <summary>Drapeau posé par le jeu quand le joueur parle à quelqu'un au bon endroit.</summary>
        public bool TalkRequested;

        public P2? Target => Active == null || Step.Kind == StepKind.LoseHeat ? (P2?)null : Step.Kind == StepKind.Race ? Step.Gates[GateIndex] : Step.At;

        public void Begin(Mission m) { Active = m; Enter(0); }
        void Enter(int i) { StepIndex = i; GateIndex = 0; TimeLeft = Step.TimeLimit; TalkRequested = false; }
        public void Cancel() { Active = null; }

        public MissionEvent Tick(float dt, PlayerState p)
        {
            if (Active == null) return MissionEvent.None;
            var s = Step;
            if (p.Down) return Fail("You were taken out of action.");
            if (s.TimeLimit > 0 && (TimeLeft -= dt) <= 0) return Fail("Out of time.");
            if (s.KeepIntact && p.InVehicle && p.VehicleHealth < 35f) return Fail("The cargo was wrecked.");
            bool vehicleOk = s.Needs == null || p.InVehicle && p.Class == s.Needs;
            bool done = false;
            switch (s.Kind)
            {
                case StepKind.Go: done = vehicleOk && P2.Distance(p.Pos, s.At) < s.Radius; break;
                case StepKind.Clear: done = p.Foes == 0; break;
                case StepKind.Drive: done = p.InVehicle && vehicleOk && !(s.Land && p.Aloft) && P2.Distance(p.Pos, s.At) < s.Radius; break;
                case StepKind.GoIn: done = !p.InVehicle && P2.Distance(p.Pos, s.At) < s.Radius; break;
                case StepKind.Talk: done = !p.InVehicle && TalkRequested && P2.Distance(p.Pos, s.At) < s.Radius; TalkRequested = false; break;
                case StepKind.LoseHeat: done = p.Heat == 0; break;
                case StepKind.Race:
                    if (p.InVehicle && vehicleOk && P2.Distance(p.Pos, s.Gates[GateIndex]) < Math.Max(11, s.Radius))
                    {
                        if (GateIndex + 1 < s.Gates.Length) { GateIndex++; return MissionEvent.Gate; }
                        done = true;
                    }
                    break;
            }
            if (!done) return MissionEvent.None;
            if (StepIndex + 1 < Active.Steps.Count) { Enter(StepIndex + 1); return MissionEvent.StepDone; }
            return MissionEvent.Completed;
        }
        MissionEvent Fail(string why) { FailReason = why; return MissionEvent.Failed; }
    }

    /// <summary>Histoire originale : Remy Castellan, coursier, démêle qui vide les caisses du port de Marlow Bay.</summary>
    public static class Story
    {
        public static List<Mission> Build(City c)
        {
            var home = City.Start; P2 At(double u, double v) => Map.At(u, v);
            Lot port = c.Nearest(LotKind.Garage, At(14, 1)), police = c.Nearest(LotKind.Police, home), clinic = c.Nearest(LotKind.Hospital, home), dealer = c.Nearest(LotKind.Dealership, At(13, 8.5));
            Lot diner = c.Nearest(LotKind.Restaurant, At(8.5, 3)), club = c.Nearest(LotKind.Nightclub, At(13.5, 4)), farm = c.Nearest(LotKind.Farm, At(1, 7.5)), villa = c.Nearest(LotKind.Villa, At(13, 11.5));
            Lot ware = c.Nearest(LotKind.Warehouse, At(14.5, 1)), tower = c.Nearest(LotKind.Tower, At(6.5, 5)), mall = c.Nearest(LotKind.Mall, At(9.5, 6.5)), gas = c.Nearest(LotKind.Gas, At(1, 5));
            var l = new List<Mission>();

            // Une durée négative est une allure en m/s : la limite de temps vient de la longueur réelle du trajet.
            Mission M(string id, string title, MissionKind k, int reward, P2 start, string req, string brief, params Step[] steps)
            {
                var m = new Mission { Id = id, Title = title, Kind = k, Reward = reward, Start = start, Requires = req, Brief = brief }; m.Steps.AddRange(steps); l.Add(m); var at = start;
                foreach (var s in steps) { bool sea = s.Needs == VehicleClass.Boat; float far = 0; foreach (var g in s.Gates ?? new[] { s.At }) { far += sea ? P2.Distance(at, g) : Routes.Drive(at, g).Length; at = g; } if (s.TimeLimit < 0) s.TimeLimit = (float)Math.Ceiling((18 - far / s.TimeLimit) / 5) * 5; }
                return m;
            }
            Step Walk(Lot at, string t, string line = "") => new Step { Kind = StepKind.GoIn, At = at.Curb, Text = t, Line = line };
            Step Talk(Lot at, string t, string line) => new Step { Kind = StepKind.Talk, At = at.Curb, Radius = 9, Text = t, Line = line };
            Step Drive(Lot at, string t, float time = 0, bool intact = false, VehicleClass? need = null, string line = "") => new Step { Kind = StepKind.Drive, At = at.Stop, Radius = at.Reach, Text = t, TimeLimit = time, KeepIntact = intact, Needs = need, Line = line };
            Step Lose(string t, string line = "") => new Step { Kind = StepKind.LoseHeat, Text = t, Line = line };
            Step Hot(Step s) { s.RaisesHeat = true; return s; }
            Step Race(string t, float time, VehicleClass? need, params P2[] gates) => new Step { Kind = StepKind.Race, Text = t, TimeLimit = time, Needs = need, Gates = gates, At = gates[0] };
            // Point de passage : l'axe de la rue la plus proche, à l'écart des carrefours. `Pave` : son trottoir.
            P2 Road(P2 p, float off) { var r = Map.Nearest(p, out float s, out _); float gap = Math.Min(12, (r.Length - r.TrimA - r.TrimB) / 3); return r.At(Math.Max(r.TrimA + gap, Math.Min(r.Length - r.TrimB - gap, s)), off * (r.Half + r.Walk * .5f)); }
            P2 X(double u, double v) => Road(At(u, v), 0); P2 Pave(double u, double v) => Road(At(u, v), 1);
            // Au large du front de mer, à `far` mètres du boulevard.
            P2 Sea(double v, double far) => At(16 + far / 111, v);
            // Sur l'autoroute, côté droit, à une distance donnée d'un échangeur.
            P2 Ring(P2 near, float past) { Map.Motorway.Project(near, out float s, out _); return Map.Motorway.At(s + past, 4.65f); }
            var south = new P2(1007, -205); var west = new P2(-112, 1140); var summit = City.Summit; P2 trail = Road(new P2(-215, 1156), 0), bend = Road(new P2(-545, 1480), 0), pass = Road(new P2(-640, 1290), 0); var r0 = Map.Nearest(home, out float s0, out float d0); var first = r0.At(s0 + (s0 + 24 < r0.Length - r0.TrimB ? 24 : -24), d0);

            M("m1", "First Shift", MissionKind.Main, 400, first, null, "Odile at the Rusty Gull needs a courier who doesn't ask questions. You can at least pretend.",
                Drive(port, "Find a vehicle and drive to the Rusty Gull Garage", line: "Remy, right? You're late. Good. Means you're real."),
                Talk(port, "Talk to Odile", "Take this envelope to the diner. Don't open it."), Drive(diner, "Deliver the envelope"));
            M("m2", "Cold Plates", MissionKind.Main, 900, diner.Curb, "m1", "The kitchen is paying for fish that never lands. Follow the crates.",
                Drive(ware, "Drive to the freight warehouse", line: "Half these crates are empty, and someone signed for all of them."), Walk(ware, "Look at the manifest on foot"), Drive(diner, "Bring the manifest back in one piece", -9.5f, true));
            M("m3", "Paper Trail", MissionKind.Main, 1500, tower.Curb, "m2", "The signature belongs to an accountant on Ledger Hill. Accountants keep copies.",
                Talk(tower, "Question the accountant", "You didn't get this ledger from me."), Hot(Drive(gas, "Get the ledger out of town", line: "They reported it stolen already!")), Lose("Shake off the constables", "Quiet now. Let me read this."));
            M("m4", "Salt Water", MissionKind.Main, 2600, c.Nearest(LotKind.Warehouse, c.BoatDocks[0]).Curb, "m3", "The missing cargo goes out by boat at dusk. Boats leave wakes.",
                new Step { Kind = StepKind.Drive, At = c.BoatDocks[0], Radius = 25, Needs = VehicleClass.Boat, Text = "Take a boat at the harbor dock" },
                Race("Follow the smugglers' buoys", -8, VehicleClass.Boat, Sea(1.8, 200), Sea(3.4, 500), Sea(5, 690), Sea(6.6, 670)));
            M("m5", "The Host", MissionKind.Main, 4000, club.Curb, "m4", "Every buoy points at the same club. Its owner throws a very good party.",
                Talk(club, "Meet the club's owner, Lucan Pryce", "The harbor was dying. I only sold the pieces."), Drive(villa, "Beat Lucan's driver to Heron Point", -11.5f), Walk(villa, "Find the original contracts"));
            M("m6", "High Tide", MissionKind.Main, 12000, villa.Curb, "m5", "You have the contracts. Lucan has friends with sirens. Finish it.",
                Hot(Drive(police, "Bring the contracts to the Constabulary", 0, false, null, "Pryce told them you're the smuggler.")), Lose("Lose the crooked patrol first"), Walk(police, "Hand over the contracts", "Harbor's open again, Remy. Your name is on the door."));

            Lot works = c.Nearest(LotKind.Factory, At(10.5, 1.5)), hall = c.Nearest(LotKind.Market, At(8.5, 1.5)), school = c.Nearest(LotKind.School, At(4.5, 8.5)), museum = c.Nearest(LotKind.Museum, home), arena = c.Nearest(LotKind.Stadium, At(10.5, 10.5)), cinema = c.Nearest(LotKind.Cinema, club.Curb), hotel = c.Nearest(LotKind.Hotel, club.Curb), general = c.Nearest(LotKind.Hospital, At(10.2, 8.1));
            M("m7", "Smoke Signals", MissionKind.Main, 5000, port.Curb, "m6", "The harbor pays its people again. The Foundry doesn't. Same signature on both payrolls.",
                Drive(works, "Drive to the Foundry"), Talk(works, "Talk to the night foreman", "We were told the money moved up the hill. Literally."), Drive(hotel, "Follow the money to the hotel", -8), Walk(hotel, "Check the guest book"));
            M("m8", "Above the Bay", MissionKind.Main, 7500, hotel.Curb, "m7", "A radio mast on Beacon Ridge talks to boats that don't exist.",
                new Step { Kind = StepKind.Drive, At = trail, Radius = 16, Text = "Leave town by the ridge road" }, new Step { Kind = StepKind.Go, At = summit, Radius = 16, Text = "Climb to the mast on Beacon Ridge", Line = "Every ship, every date. This is the whole ledger." }, Hot(Drive(farm, "Get the logbook down the ridge")), Lose("Lose the constables in the hills"));
            M("m9", "Open Water", MissionKind.Main, 20000, farm.Curb, "m8", "One name left in the logbook. She likes speed, and she is leaving tonight.",
                Drive(museum, "Meet Odile at the museum", -9.5f), Talk(museum, "Talk to Odile", "Her boat leaves from the harbor. So does yours."), new Step { Kind = StepKind.Drive, At = c.BoatDocks[0], Radius = 25, Needs = VehicleClass.Boat, Text = "Take a boat at the harbor dock" },
                Race("Catch the last boat", -11, VehicleClass.Boat, Sea(2.6, 400), Sea(5, 680), Sea(8.2, 670), Sea(11.4, 420), Sea(13.2, 330)), Drive(police, "Bring her name to the Constabulary", line: "It's over, Remy. Go get some sleep."));
            M("s4", "Opening Night", MissionKind.Side, 900, cinema.Curb, null, "The film reels are still at the museum. The audience is not.", Drive(museum, "Fetch the reels", -10), Drive(cinema, "Get back before the lights go down", -10.5f));
            M("s5", "Exam Day", MissionKind.Side, 700, school.Curb, null, "The exam papers were printed at the Old Quay market. Don't ask.", Drive(hall, "Collect the papers at the market hall", -9.5f), Drive(school, "Bring them back unread", -10));
            M("s6", "Half-Time", MissionKind.Side, 1100, arena.Curb, null, "Forty thousand people and no first-aid supplies.", Drive(general, "Pick up supplies at Marlow General", -9), Drive(arena, "Return to the arena", -9.5f));
            M("v5", "Bus Replacement", MissionKind.Vehicle, 2200, general.Curb, null, "The driver called in sick. You have two hands. Find a bus.", Race("Serve every stop", -7.5f, VehicleClass.Bus, X(9.3, 9.05), X(6, 8.8), X(6, 5.2), X(11, 5.2), X(11, 8.2)));
            M("v6", "Ridge Run", MissionKind.Vehicle, 2600, Road(new P2(-215, 1156), 1), null, "One dirt road, no guard rails, one very steep hill.", Race("Reach the summit and come back", -10.5f, null, bend, pass, Road(summit, 0), pass, bend, trail));
            M("v7", "Grand Tour", MissionKind.Vehicle, 3500, dealer.Curb, "v4", "The whole city in one lap.", Race("Drive the grand tour", -11.5f, null, X(13, 7.6), X(16, 9), X(12, 10), X(5, 10), X(3, 7.5), X(5, 3), X(13, 3), X(13, 5.5)));

            M("s1", "Farm to Table", MissionKind.Side, 500, farm.Curb, null, "Peppers bruise. Drive like it.", Drive(diner, "Deliver the peppers without a scratch", -9.5f, true));
            M("s2", "House Call", MissionKind.Side, 650, clinic.Curb, null, "A villa patient needs insulin, now.", Drive(villa, "Rush the medicine to Heron Point", -10.5f), Walk(villa, "Leave it at the door"));
            M("s3", "Lost Suit", MissionKind.Side, 450, mall.Curb, null, "Someone left a wedding suit at the Galleria.", Drive(tower, "Take the suit to Ledger Hill", -9), Walk(tower, "Hand over the suit"));
            M("v1", "Orchard Loop", MissionKind.Vehicle, 800, Pave(3, 2.2), null, "Four corners, any wheels.", Race("Finish the loop", -10.5f, null, X(3, 3.9), X(1.45, 4.3), X(1.6, 2.4), X(1.8, 1.3), X(3, 2.2)));
            M("v2", "Highway Sprint", MissionKind.Vehicle, 1800, Pave(6, -.5), "v1", "Flat out around the Bay Ring, on two wheels.", Race("Ride the highway north", -21, VehicleClass.Motorcycle, Ring(south, 330), Ring(south, 900), Ring(south, 1450), Ring(west, -300)));
            M("v3", "Heavy Load", MissionKind.Vehicle, 1500, port.Curb, null, "Big truck, small streets.", Drive(ware, "Bring a truck to the warehouse", need: VehicleClass.Truck), Drive(mall, "Deliver the load intact", -9, true, VehicleClass.Truck));
            M("v4", "Test Drive", MissionKind.Vehicle, 1200, dealer.Curb, null, "Tidewater wants a demo in a sports car.", Race("Show off along Market Mile", -11.5f, VehicleClass.Sports, X(13, 8.6), X(16, 9.4), X(16, 7.5), X(13, 5.5), X(11, 5.4), X(11, 7.6)));
            return l;
        }

        /// <summary>Événement aléatoire près du joueur.</summary>
        public static Mission RandomEvent(City c, P2 near, Rng r, int n)
        {
            var close = new List<Lot>(); foreach (var l in c.Lots) { float d = P2.Distance(l.Curb, near); if (d > 40 && d < 180) close.Add(l); }
            if (close.Count == 0) return null;
            Lot a = r.Pick(close), b = r.Pick(c.Lots);
            for (int k = 0; k < 20 && P2.Distance(a.Curb, b.Curb) < 250; k++) b = r.Pick(c.Lots);
            float dist = P2.Distance(a.Curb, b.Curb);
            var goal = b.Stop;
            string[] titles = { "Stranded Driver", "Hot Parcel", "Late for Work" };
            string[] briefs = { "My car died. Could you drive this part over?", "This parcel should already be there.", "I'll pay you to drop my badge at work!" };
            int t = r.Range(0, 3);
            var m = new Mission { Id = "e" + n, Title = titles[t], Brief = briefs[t], Kind = MissionKind.Event, Start = a.Curb, Reward = 150 + (int)(dist * 0.5f) };
            m.Steps.Add(new Step { Kind = StepKind.Drive, At = goal, Radius = b.Reach, Text = "Drive to " + b.Name, TimeLimit = 30 + Routes.Drive(a.Curb, goal).Length / 9 });
            return m;
        }
    }
}
