using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    public enum Job { Clerk, Cook, Bartender, Docker, Farmer, Nurse, Mechanic, Seller, Attendant, Retired }
    public enum Activity { Sleep, Relax, Work, Eat, Shop, Socialize, Party, Stroll }
    public enum Objective { SaveMoney, MakeFriends, StayFit, SeeTheCity }
    public enum MemoryKind { Greeted, Helped, Insulted, Hurt, SawCrime, ChattedWith }

    [Serializable]
    public sealed class Memory { public MemoryKind Kind; public int Who; public float At; public float Weight; }

    [Serializable]
    public struct Personality { public float Warmth, Courage, Thrift, Lawful, Outgoing; }

    public sealed class Citizen
    {
        public const int PlayerId = -1, MaxMemories = 10;
        public int Id, Age, Look;
        public string Name = "";
        public Personality Traits;
        public Job Job;
        public Lot Home, Work;
        public float WorkStart, WorkHours;
        public bool HasCar;
        public Objective Goal;
        public float GoalProgress;
        public float Hunger, Loneliness, Boredom;
        public float Money;
        public readonly Dictionary<int, float> Relations = new Dictionary<int, float>();
        public readonly List<Memory> Memories = new List<Memory>();

        public Activity Now = Activity.Sleep;
        public Lot At;
        public Lot Heading;
        public RouteFollower Route;
        public bool Driving;
        /// <summary>Vrai quand un corps visible s'occupe du déplacement.</summary>
        public bool Embodied;
        public float NextDecision;

        public bool Travelling => Route != null;
        public P2 Position => Route != null ? Route.Pos : At.Door;

        public void Remember(MemoryKind kind, int who, float now)
        {
            float w = kind switch { MemoryKind.Greeted => 0.12f, MemoryKind.ChattedWith => 0.1f, MemoryKind.Helped => 0.6f, MemoryKind.Insulted => -0.35f, MemoryKind.Hurt => -0.9f, _ => -0.3f * (0.5f + Traits.Lawful) };
            Memories.Add(new Memory { Kind = kind, Who = who, At = now, Weight = w });
            if (Memories.Count > MaxMemories)
            {
                int weakest = 0;
                for (int i = 1; i < Memories.Count - 1; i++) if (Strength(Memories[i], now) < Strength(Memories[weakest], now)) weakest = i;
                Memories.RemoveAt(weakest);
            }
            Relations.TryGetValue(who, out float r);
            Relations[who] = Math.Max(-1f, Math.Min(1f, r + w * (w > 0 ? 0.5f + Traits.Warmth : 1f)));
        }
        /// <summary>Un souvenir s'efface de moitié tous les deux jours ; les plus forts restent plus longtemps.</summary>
        static float Strength(Memory m, float now) => Math.Abs(m.Weight) * (float)Math.Pow(0.5, (now - m.At) / 48f);
        public float OpinionOf(int who) => Relations.TryGetValue(who, out float r) ? r : 0f;
        public Memory Strongest(int who, float now)
        {
            Memory best = null;
            foreach (var m in Memories) if (m.Who == who && (best == null || Strength(m, now) > Strength(best, now))) best = m;
            return best;
        }

        public bool WorksAt(float hour) { if (Job == Job.Retired) return false; float d = hour - WorkStart; if (d < 0) d += 24; return d < WorkHours; }

        public string ReplyToPlayer(float now)
        {
            var m = Strongest(PlayerId, now);
            float o = OpinionOf(PlayerId);
            if (m != null && m.Kind == MemoryKind.Hurt) return Traits.Courage > 0.6f ? "You hurt me. I haven't forgotten." : "Please, stay away from me!";
            if (m != null && m.Kind == MemoryKind.SawCrime && o < 0) return "I saw what you did. Not a chance.";
            if (m != null && m.Kind == MemoryKind.Helped) return "Hey, it's you! Thanks again for the help.";
            if (o < -0.2f) return "We have nothing to talk about.";
            if (o > 0.5f) return $"Good to see you, friend! {GoalLine()}";
            if (Now == Activity.Work) return $"I'm on the clock at {Work.Name}. Make it quick.";
            return Traits.Warmth > 0.5f ? $"Hi! I'm {Name.Split(' ')[0]}. {GoalLine()}" : "Do I know you?";
        }
        string GoalLine() => Goal switch
        {
            Objective.SaveMoney => $"I've put ${(int)Money} aside so far.", Objective.MakeFriends => "I'm trying to meet more people around here.",
            Objective.StayFit => "Just getting my steps in.", _ => "I want to see every corner of the bay."
        };
    }

    /// <summary>Société complète, simulée à bas coût : quelques citoyens par image, y compris loin du joueur.</summary>
    public sealed class Society
    {
        public readonly List<Citizen> People = new List<Citizen>();
        readonly City city; readonly Rng rng;
        readonly Dictionary<LotKind, List<Lot>> byKind = new Dictionary<LotKind, List<Lot>>();
        int cursor; float[] lastTick;

        static readonly string[] First = { "Ada", "Bruno", "Cleo", "Dario", "Edith", "Femi", "Greta", "Hugo", "Imani", "Jonas", "Kaya", "Luis", "Mina", "Noor", "Otis", "Priya", "Quinn", "Rosa", "Sami", "Tess", "Uma", "Viktor", "Wren", "Yusuf", "Zora" };
        static readonly string[] Last = { "Abbott", "Baptiste", "Calder", "Duarte", "Ellery", "Farrow", "Grant", "Hollis", "Ibarra", "Joyner", "Keane", "Lindqvist", "Marsh", "Nakata", "Okafor", "Pell", "Reyes", "Sorel", "Tran", "Varga" };

        public Society(City c, int count, int seed)
        {
            city = c; rng = new Rng(seed);
            foreach (var l in c.Lots) { if (!byKind.TryGetValue(l.Kind, out var li)) byKind[l.Kind] = li = new List<Lot>(); li.Add(l); }
            var homes = new List<Lot>(); homes.AddRange(byKind[LotKind.House]); homes.AddRange(byKind[LotKind.Tower]); homes.AddRange(byKind[LotKind.Villa]);
            homes.AddRange(byKind[LotKind.Farm]);
            var jobs = new List<Lot>(); foreach (var l in c.Lots) if (l.Kind != LotKind.House && l.Kind != LotKind.Villa && l.Kind != LotKind.Park) jobs.Add(l);
            for (int i = 0; i < count; i++)
            {
                var p = new Citizen { Id = i, Name = rng.Pick(First) + " " + rng.Pick(Last), Age = rng.Range(19, 82), Look = rng.Range(0, 100000), Home = rng.Pick(homes), Work = rng.Pick(jobs) };
                p.Traits = new Personality { Warmth = rng.Value(), Courage = rng.Value(), Thrift = rng.Value(), Lawful = rng.Value(), Outgoing = rng.Value() };
                p.Job = p.Age > 66 ? Job.Retired : JobFor(p.Work.Kind);
                p.WorkStart = p.Work.Kind == LotKind.Nightclub ? 19f : p.Work.Kind == LotKind.Restaurant ? rng.Range(10f, 15f) : rng.Range(7f, 10f);
                p.WorkHours = rng.Range(6.5f, 8.5f);
                p.HasCar = rng.Chance(0.55f);
                p.Goal = (Objective)rng.Range(0, 4);
                p.Hunger = rng.Value() * 0.6f; p.Loneliness = rng.Value() * 0.6f; p.Boredom = rng.Value() * 0.6f; p.Money = rng.Range(50, 900);
                p.At = p.Home;
                People.Add(p);
            }
            for (int i = 0; i < count; i++)
                for (int k = 0; k < 3; k++) { int o = rng.Range(0, count); if (o != i) { float v = rng.Range(-0.2f, 0.8f); People[i].Relations[o] = v; People[o].Relations[i] = v; } }
            lastTick = new float[count];
        }

        static Job JobFor(LotKind k) => k switch
        {
            LotKind.Restaurant => Job.Cook, LotKind.Nightclub => Job.Bartender, LotKind.Warehouse => Job.Docker, LotKind.Farm => Job.Farmer, LotKind.Hospital => Job.Nurse,
            LotKind.Garage => Job.Mechanic, LotKind.Gas => Job.Attendant, LotKind.Tower => Job.Clerk, LotKind.Office => Job.Clerk, LotKind.Police => Job.Clerk, _ => Job.Seller
        };

        public void Start(float now)
        {
            for (int i = 0; i < People.Count; i++) { lastTick[i] = now; Decide(People[i], now); var p = People[i]; if (p.Route != null) p.Route.Advance(rng.Value() * 600f); }
        }

        /// <summary>Met à jour au plus `budget` citoyens. `now` = heures de jeu écoulées.</summary>
        public void Tick(float now, int budget)
        {
            for (int n = 0; n < budget && n < People.Count; n++)
            {
                cursor = (cursor + 1) % People.Count;
                float dt = now - lastTick[cursor]; lastTick[cursor] = now;
                if (dt > 0) TickOne(People[cursor], now, dt);
            }
        }

        void TickOne(Citizen p, float now, float dt)
        {
            p.Hunger = Math.Min(1, p.Hunger + dt * (p.Now == Activity.Sleep ? 0.03f : 0.11f)); p.Loneliness = Math.Min(1, p.Loneliness + dt * 0.05f * (0.5f + p.Traits.Outgoing)); p.Boredom = Math.Min(1, p.Boredom + dt * 0.06f);
            if (p.Route != null)
            {
                float metres = dt / GameClock.HoursPerSecond * (p.Driving ? 11f : 1.5f);
                if (!p.Embodied) p.Route.Advance(metres);
                if (p.Goal == Objective.StayFit && !p.Driving) p.GoalProgress += metres / 1000f;
                if (p.Route.Done) Arrive(p, now);
                return;
            }
            Live(p, now, dt);
            if (now >= p.NextDecision) Decide(p, now);
        }

        void Arrive(Citizen p, float now)
        {
            if (p.Goal == Objective.SeeTheCity && p.Heading != p.At) p.GoalProgress += 1;
            p.At = p.Heading; p.Heading = null; p.Route = null; p.Driving = false;
            p.NextDecision = now + (p.Now == Activity.Work ? 2f : p.Now == Activity.Sleep ? 3f : rng.Range(0.6f, 1.6f));
        }

        void Live(Citizen p, float now, float dt)
        {
            switch (p.Now)
            {
                case Activity.Work: p.Money += dt * 18f; if (p.Goal == Objective.SaveMoney) p.GoalProgress += dt * 18f; break;
                case Activity.Eat: p.Hunger = Math.Max(0, p.Hunger - dt * 1.4f); p.Money = Math.Max(0, p.Money - dt * 12f); break;
                case Activity.Relax: p.Boredom = Math.Max(0, p.Boredom - dt * 0.2f); p.Hunger = Math.Max(0, p.Hunger - dt * 0.3f); break;
                case Activity.Shop: p.Money = Math.Max(0, p.Money - dt * 25f); p.Boredom = Math.Max(0, p.Boredom - dt * 0.6f); break;
                case Activity.Party: p.Money = Math.Max(0, p.Money - dt * 20f); p.Boredom = Math.Max(0, p.Boredom - dt); Meet(p, now); break;
                case Activity.Socialize: Meet(p, now); break;
                case Activity.Stroll: p.Boredom = Math.Max(0, p.Boredom - dt * 0.7f); break;
            }
        }

        void Meet(Citizen p, float now)
        {
            for (int k = 0; k < 6; k++)
            {
                var o = People[rng.Range(0, People.Count)];
                if (o == p || o.Travelling || o.At != p.At) continue;
                bool hadFriend = p.OpinionOf(o.Id) > 0.5f;
                p.Remember(MemoryKind.ChattedWith, o.Id, now); o.Remember(MemoryKind.ChattedWith, p.Id, now);
                p.Loneliness = Math.Max(0, p.Loneliness - 0.5f); o.Loneliness = Math.Max(0, o.Loneliness - 0.5f);
                if (!hadFriend && p.OpinionOf(o.Id) > 0.5f && p.Goal == Objective.MakeFriends) p.GoalProgress += 1;
                return;
            }
        }

        /// <summary>IA d'utilité : chaque envie reçoit une note, la meilleure gagne.</summary>
        public static Activity Choose(Citizen p, float hour)
        {
            bool night = hour > 22.5f || hour < 6.3f, evening = hour > 18f || hour < 2f;
            if (p.WorksAt(hour) && p.Hunger < 0.95f) return Activity.Work;
            Activity best = Activity.Relax; float top = 0.35f;
            void Try(Activity a, float s) { if (s > top) { top = s; best = a; } }
            Try(Activity.Sleep, night ? 0.85f : 0f);
            Try(Activity.Eat, p.Money > 15 ? p.Hunger * (night ? 0.7f : 1.15f) : 0f);
            Try(Activity.Socialize, night ? 0 : p.Loneliness * (0.7f + 0.5f * p.Traits.Outgoing) + (p.Goal == Objective.MakeFriends ? 0.15f : 0));
            Try(Activity.Party, evening && p.Money > 60 && p.Age < 55 ? p.Boredom * (0.6f + p.Traits.Outgoing * 0.7f) : 0f);
            Try(Activity.Shop, hour > 9 && hour < 20 && p.Money > 120 ? p.Boredom * (1.1f - p.Traits.Thrift) : 0f);
            Try(Activity.Stroll, night ? 0 : p.Boredom * 0.7f + (p.Goal == Objective.StayFit || p.Goal == Objective.SeeTheCity ? 0.25f : 0));
            return best;
        }

        void Decide(Citizen p, float now)
        {
            p.Now = Choose(p, now % 24f);
            var here = p.At;
            Lot to = p.Now switch
            {
                Activity.Work => p.Work, Activity.Sleep => p.Home, Activity.Relax => p.Home,
                Activity.Eat => Near(LotKind.Restaurant, here), Activity.Shop => Near(rng.Chance(0.4f) ? LotKind.Mall : LotKind.Shop, here),
                Activity.Party => Near(LotKind.Nightclub, here), Activity.Socialize => BestFriendPlace(p), _ => Near(LotKind.Park, here)
            };
            p.NextDecision = now + 1f;
            if (to != here) Send(p, to);
        }

        public void Send(Citizen p, Lot to)
        {
            var from = p.Position; bool wasDriving = p.Driving;
            p.Heading = to;
            p.Driving = p.HasCar && P2.Distance(from, to.Door) > 260f || wasDriving && p.Route != null;
            p.Route = new RouteFollower(p.Driving ? Routes.Drive(from, to.Curb) : Routes.Walk(from, p.Route == null ? p.At.SidewalkZ : Routes.NearestSidewalkZ(from), to.Door, to.SidewalkZ));
        }

        Lot BestFriendPlace(Citizen p)
        {
            Citizen f = null; float b = 0.1f;
            foreach (var kv in p.Relations) if (kv.Key >= 0 && kv.Value > b && !People[kv.Key].Travelling) { b = kv.Value; f = People[kv.Key]; }
            return f != null ? f.At : Near(LotKind.Park, p.At);
        }

        /// <summary>Un des trois lieux les plus proches, pour varier.</summary>
        Lot Near(LotKind k, Lot from)
        {
            if (!byKind.TryGetValue(k, out var l) || l.Count == 0) return from;
            Lot a = null; float bd = float.MaxValue;
            foreach (var x in l) { float d = P2.Distance(x.Door, from.Door) * rng.Range(0.6f, 1.6f); if (d < bd) { bd = d; a = x; } }
            return a;
        }

        /// <summary>Les témoins se souviennent. Renvoie le nombre de témoins qui appelleraient la police.</summary>
        public int Witness(P2 where, float radius, MemoryKind kind, float now)
        {
            int callers = 0;
            foreach (var p in People)
            {
                if (!p.Travelling && !p.Embodied || P2.Distance(p.Position, where) > radius) continue;
                p.Remember(kind, Citizen.PlayerId, now);
                if (p.Traits.Lawful + p.Traits.Courage * 0.5f > 0.55f) callers++;
            }
            return callers;
        }
    }
}
