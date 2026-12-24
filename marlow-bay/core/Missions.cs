using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    public enum MissionKind { Main, Side, Vehicle, Event }
    public enum StepKind { Go, Drive, GoIn, LoseHeat, Race, Talk }

    public sealed class Step
    {
        public StepKind Kind; public string Text = "", Line = "";
        public P2 At; public float Radius = 7;
        public VehicleClass? Needs;
        public float TimeLimit;
        public bool KeepIntact;
        public P2[] Gates;
        public bool RaisesHeat;
    }

    public sealed class Mission
    {
        public string Id = "", Title = "", Brief = "", Requires;
        public MissionKind Kind; public int Reward; public P2 Start;
        public readonly List<Step> Steps = new List<Step>();
    }

    public struct PlayerState { public P2 Pos; public bool InVehicle; public VehicleClass Class; public float VehicleHealth; public int Heat; public bool Down; }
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
                case StepKind.Drive: done = p.InVehicle && vehicleOk && P2.Distance(p.Pos, s.At) < s.Radius; break;
                case StepKind.GoIn: done = !p.InVehicle && P2.Distance(p.Pos, s.At) < s.Radius; break;
                case StepKind.Talk: done = !p.InVehicle && TalkRequested && P2.Distance(p.Pos, s.At) < s.Radius; TalkRequested = false; break;
                case StepKind.LoseHeat: done = p.Heat == 0; break;
                case StepKind.Race:
                    if (p.InVehicle && vehicleOk && P2.Distance(p.Pos, s.Gates[GateIndex]) < 11f)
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
            var home = new P2(356, 306.7f);
            Lot port = c.Nearest(LotKind.Garage, new P2(850, 50)), police = c.Nearest(LotKind.Police, home), clinic = c.Nearest(LotKind.Hospital, home), dealer = c.Nearest(LotKind.Dealership, home);
            Lot diner = c.Nearest(LotKind.Restaurant, new P2(850, 300)), club = c.Nearest(LotKind.Nightclub, new P2(950, 350)), farm = c.Nearest(LotKind.Farm, new P2(100, 700)), villa = c.Nearest(LotKind.Villa, new P2(1000, 900));
            Lot ware = c.Nearest(LotKind.Warehouse, new P2(1000, 100)), tower = c.Nearest(LotKind.Tower, new P2(600, 500)), mall = c.Nearest(LotKind.Mall, new P2(950, 650)), gas = c.Nearest(LotKind.Gas, new P2(100, 500));
            var l = new List<Mission>();

            Mission M(string id, string title, MissionKind k, int reward, P2 start, string req, string brief, params Step[] steps)
            { var m = new Mission { Id = id, Title = title, Kind = k, Reward = reward, Start = start, Requires = req, Brief = brief }; m.Steps.AddRange(steps); l.Add(m); return m; }
            Step Walk(Lot at, string t, string line = "") => new Step { Kind = StepKind.GoIn, At = at.Curb, Text = t, Line = line };
            Step Talk(Lot at, string t, string line) => new Step { Kind = StepKind.Talk, At = at.Curb, Radius = 9, Text = t, Line = line };
            Step Drive(Lot at, string t, float time = 0, bool intact = false, VehicleClass? need = null, string line = "") => new Step { Kind = StepKind.Drive, At = new P2(at.Center.X, at.Street * City.Pitch), Radius = 10, Text = t, TimeLimit = time, KeepIntact = intact, Needs = need, Line = line };
            Step Lose(string t, string line = "") => new Step { Kind = StepKind.LoseHeat, Text = t, Line = line };
            Step Hot(Step s) { s.RaisesHeat = true; return s; }
            Step Race(string t, float time, VehicleClass? need, params P2[] gates) => new Step { Kind = StepKind.Race, Text = t, TimeLimit = time, Needs = need, Gates = gates, At = gates[0] };
            P2 X(int i, int j) => new P2(i * City.Pitch, j * City.Pitch);

            M("m1", "First Shift", MissionKind.Main, 400, new P2(380, 306.7f), null, "Odile at the Rusty Gull needs a courier who doesn't ask questions. You can at least pretend.",
                Drive(port, "Find a vehicle and drive to the Rusty Gull Garage", line: "Remy, right? You're late. Good. Means you're real."),
                Talk(port, "Talk to Odile", "Take this envelope to the diner. Don't open it."), Drive(diner, "Deliver the envelope"));
            M("m2", "Cold Plates", MissionKind.Main, 900, diner.Curb, "m1", "The kitchen is paying for fish that never lands. Follow the crates.",
                Drive(ware, "Drive to the freight warehouse", line: "Half these crates are empty, and someone signed for all of them."), Walk(ware, "Look at the manifest on foot"), Drive(diner, "Bring the manifest back in one piece", 60, true));
            M("m3", "Paper Trail", MissionKind.Main, 1500, tower.Curb, "m2", "The signature belongs to an accountant on Ledger Hill. Accountants keep copies.",
                Talk(tower, "Question the accountant", "You didn't get this ledger from me."), Hot(Drive(gas, "Get the ledger out of town", line: "They reported it stolen already!")), Lose("Shake off the constables", "Quiet now. Let me read this."));
            M("m4", "Salt Water", MissionKind.Main, 2600, c.Nearest(LotKind.Warehouse, c.BoatDocks[0]).Curb, "m3", "The missing cargo goes out by boat at dusk. Boats leave wakes.",
                new Step { Kind = StepKind.Drive, At = c.BoatDocks[0], Radius = 25, Needs = VehicleClass.Boat, Text = "Take a boat at the harbor dock" },
                Race("Follow the smugglers' buoys", 85, VehicleClass.Boat, new P2(1290, 150), new P2(1330, 330), new P2(1290, 480), new P2(1240, 610)));
            M("m5", "The Host", MissionKind.Main, 4000, club.Curb, "m4", "Every buoy points at the same club. Its owner throws a very good party.",
                Talk(club, "Meet the club's owner, Lucan Pryce", "The harbor was dying. I only sold the pieces."), Drive(villa, "Beat Lucan's driver to Heron Point", 70), Walk(villa, "Find the original contracts"));
            M("m6", "High Tide", MissionKind.Main, 12000, villa.Curb, "m5", "You have the contracts. Lucan has friends with sirens. Finish it.",
                Hot(Drive(police, "Bring the contracts to the Constabulary", 0, false, null, "Pryce told them you're the smuggler.")), Lose("Lose the crooked patrol first"), Walk(police, "Hand over the contracts", "Harbor's open again, Remy. Your name is on the door."));

            M("s1", "Farm to Table", MissionKind.Side, 500, farm.Curb, null, "Peppers bruise. Drive like it.", Drive(diner, "Deliver the peppers without a scratch", 125, true));
            M("s2", "House Call", MissionKind.Side, 650, clinic.Curb, null, "A villa patient needs insulin, now.", Drive(villa, "Rush the medicine to Heron Point", 95), Walk(villa, "Leave it at the door"));
            M("s3", "Lost Suit", MissionKind.Side, 450, mall.Curb, null, "Someone left a wedding suit at the Galleria.", Drive(tower, "Take the suit to Ledger Hill", 55), Walk(tower, "Hand over the suit"));
            M("v1", "Orchard Loop", MissionKind.Vehicle, 800, new P2(306.7f, 393), null, "Four corners, any wheels.", Race("Finish the loop", 75, null, X(3, 4), X(3, 7), X(5, 7), X(5, 4), X(3, 4)));
            M("v2", "Highway Sprint", MissionKind.Vehicle, 1800, new P2(206.7f, 93), "v1", "Flat out, south to north, on two wheels.", Race("Ride the highway north", 48, VehicleClass.Motorcycle, X(2, 1), X(2, 4), X(2, 7), X(2, 10)));
            M("v3", "Heavy Load", MissionKind.Vehicle, 1500, port.Curb, null, "Big truck, small streets.", Drive(ware, "Bring a truck to the warehouse", need: VehicleClass.Truck), Drive(mall, "Deliver the load intact", 100, true, VehicleClass.Truck));
            M("v4", "Test Drive", MissionKind.Vehicle, 1200, dealer.Curb, null, "Tidewater wants a demo in a sports car.", Race("Show off along Market Mile", 90, VehicleClass.Sports, X(8, 7), X(10, 7), X(10, 5), X(8, 5)));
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
            var goal = new P2(b.Center.X, b.Street * City.Pitch);
            string[] titles = { "Stranded Driver", "Hot Parcel", "Late for Work" };
            string[] briefs = { "My car died. Could you drive this part over?", "This parcel should already be there.", "I'll pay you to drop my badge at work!" };
            int t = r.Range(0, 3);
            var m = new Mission { Id = "e" + n, Title = titles[t], Brief = briefs[t], Kind = MissionKind.Event, Start = a.Curb, Reward = 150 + (int)(dist * 0.5f) };
            m.Steps.Add(new Step { Kind = StepKind.Drive, At = goal, Radius = 10, Text = "Drive to " + b.Name, TimeLimit = 35 + dist / 7f });
            return m;
        }
    }
}
