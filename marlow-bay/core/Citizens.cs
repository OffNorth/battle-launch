using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    public enum Job { Clerk, Cook, Bartender, Docker, Farmer, Nurse, Mechanic, Seller, Attendant, Retired, Officer, Courier, Teacher, Worker, Trainer, Artist }
    public enum Activity { Sleep, Relax, Work, Eat, Shop, Socialize, Party, Stroll, Exercise, Study, Heal, Crime, Errand, Jailed }
    public enum Objective { SaveMoney, MakeFriends, StayFit, SeeTheCity, FindLove, GetPromoted, OwnACar }
    public enum MemoryKind { Greeted, Helped, Insulted, Hurt, SawCrime, ChattedWith, Robbed, Dated, Heard, Loan }

    [Serializable] public sealed class Memory { public MemoryKind Kind; public int Who; public float At; public float Weight; }
    [Serializable] public struct Personality { public float Warmth, Courage, Thrift, Lawful, Outgoing; }

    /// <summary>Une nouvelle qui circule de bouche à oreille. About = -1 pour le joueur.</summary>
    public sealed class News { public int Id, About; public float At, Weight; public string Text = ""; public P2 Where; }
    /// <summary>Un délit entre habitants, à traiter par les agents en service.</summary>
    public sealed class Incident { public Lot Where; public int Suspect, Victim, Witnesses, Officer = -1; public float At; public int Loot; public bool Closed; }
    /// <summary>L'état d'un commerce : ses rayons se vident et doivent être remplis par de vrais livreurs.</summary>
    public sealed class Venue { public float Stock = 40; public int Visitors, Served; public float Opens, Closes = 24; public bool Sells; }
    [Serializable] public sealed class CitizenSave { public int Id, Partner = -1, Home, Work, Money, Outfit; public bool Car; public float Skill, Opinion; public int Arrests; }

    public sealed class Citizen
    {
        public const int PlayerId = -1, MaxMemories = 14, MaxDiary = 8, MaxHeard = 8;
        public int Id, Age, Look; public string Name = ""; public string First => Name.Split(' ')[0];
        public Personality Traits; public Job Job; public Lot Home, Work; public float WorkStart, WorkHours; public bool HasCar; public Objective Goal; public float GoalProgress;
        // Besoins, de 0 (comblé) à 1 (urgent).
        public float Hunger, Loneliness, Boredom, Fatigue, Injury, Fear, Longing; public float Money, Debt, Skill; public int Pantry, Partner = -1, Rival = -1, Arrests; public float Witnessed = -99;
        public readonly Dictionary<int, float> Relations = new Dictionary<int, float>(); public readonly List<Memory> Memories = new List<Memory>(); public readonly List<News> Heard = new List<News>(); public readonly List<string> Diary = new List<string>();
        /// <summary>Ce que l'expérience lui a appris de chaque lieu, de -1 à 1.</summary>
        public readonly Dictionary<int, float> Likes = new Dictionary<int, float>();

        public Want Want; public readonly List<(Act act, Lot at)> Plan = new List<(Act, Lot)>(); public int StepIndex; public Act Doing; public float Until, JailUntil; public int With = -1; public bool Hurry;
        public Activity Now = Activity.Sleep; public Lot At, Heading; public RouteFollower Route; public bool Driving;
        /// <summary>Vrai quand un corps visible s'occupe du déplacement.</summary>
        public bool Embodied;
        /// <summary>1 : attend le joueur ; 2 : est à bord de son véhicule.</summary>
        public int Hold;
        /// <summary>Quelqu'un est venu le voir : il sort lui parler jusqu'à cette heure.</summary>
        public float MetUntil = -1; public int MetBy = -1; public string Say = ""; public int SayId;
        public bool Travelling => Route != null; public P2 Position => Route != null ? Route.Pos : At.Door; public bool Outside => Route == null && Now != Activity.Jailed && (Doing != null && Doing.Outside || MetBy >= 0);
        public bool Hauls => Job == Job.Docker || Job == Job.Farmer;

        public void Remember(MemoryKind kind, int who, float now, float scale = 1)
        {
            float w = scale * kind switch { MemoryKind.Greeted => .12f, MemoryKind.ChattedWith => .1f, MemoryKind.Helped => .6f, MemoryKind.Insulted => -.35f, MemoryKind.Hurt => -.9f, MemoryKind.Robbed => -.95f, MemoryKind.Dated => .3f, MemoryKind.Heard => 1f, MemoryKind.Loan => .25f, _ => -.3f * (.5f + Traits.Lawful) };
            Memories.Add(new Memory { Kind = kind, Who = who, At = now, Weight = w });
            if (Memories.Count > MaxMemories) { int weak = 0; for (int i = 1; i < Memories.Count - 1; i++) if (Strength(Memories[i], now) < Strength(Memories[weak], now)) weak = i; Memories.RemoveAt(weak); }
            Relations.TryGetValue(who, out float r); Relations[who] = Math.Max(-1f, Math.Min(1f, r + w * (w > 0 ? .5f + Traits.Warmth : 1f)));
        }
        /// <summary>Un souvenir s'efface de moitié tous les deux jours ; les plus forts restent plus longtemps.</summary>
        static float Strength(Memory m, float now) => Math.Abs(m.Weight) * (float)Math.Pow(.5, (now - m.At) / 48f);
        public float OpinionOf(int who) => Relations.TryGetValue(who, out float r) ? r : 0f;
        public Memory Strongest(int who, float now) { Memory best = null; foreach (var m in Memories) if (m.Who == who && (best == null || Strength(m, now) > Strength(best, now))) best = m; return best; }
        public float Liking(Lot l) => l != null && Likes.TryGetValue(l.Id, out float v) ? v : 0;
        /// <summary>Apprentissage par l'expérience : l'avis se rapproche de ce qui vient d'être vécu.</summary>
        public void Learn(Lot l, float reward) { if (l == null) return; float v = Liking(l); Likes[l.Id] = v + .35f * (Math.Max(-1, Math.Min(1, reward)) - v); }
        public bool WorksAt(float hour) { if (Job == Job.Retired) return false; float d = hour - WorkStart; if (d < 0) d += 24; return d < WorkHours; }
        public float ShiftLeft(float hour) { float d = hour - WorkStart; if (d < 0) d += 24; return Math.Max(0, WorkHours - d); }
        public void Note(float now, string text) { float h = now % 24; Diary.Add($"{(int)h:00}:{(int)(h % 1 * 60):00}  {text}"); if (Diary.Count > MaxDiary) Diary.RemoveAt(0); }

        // ---- Ce qu'il peut en dire : toujours tiré de son état réel ----------------
        public string Reason() => Why;
        string Why => Want switch
        {
            Want.Rest => "I can barely keep my eyes open", Want.Eat => "I'm hungry", Want.Duty => "I'm on shift", Want.Money => "I'm short on cash", Want.Company => "I could use some company", Want.Fun => "I need a break", Want.Fitness => "I want to stay in shape",
            Want.Skill => "I want a better position", Want.Discover => "I want to see more of the bay", Want.Heal => "I'm not feeling well", Want.Report => "I saw something I can't ignore", Want.Revenge => "Someone owes me an apology", Want.Love => "I miss my partner", Want.Car => "I finally saved enough", Want.Pantry => "My cupboards are empty", _ => "I got a call"
        };
        public string Thought()
        {
            if (Now == Activity.Jailed) return "They got me. I'll be out soon."; if (Fear > .5f) return "I have to get away from here!"; if (Doing == null) return "What should I do next?";
            var t = Why + ". "; int i = StepIndex; if (i < Plan.Count) { t += Travelling ? "First, " + Text(Plan[i].act.Plan, Plan[i].at) : "Right now: " + Text(Doing.Doing, At); for (i++; i < Plan.Count; i++) t += ", then " + Text(Plan[i].act.Plan, Plan[i].at); } return t + ".";
        }
        public static string Text(string s, Lot l) => s.Replace("{0}", l != null ? l.Name : "town");
        public string ReplyToPlayer(float now)
        {
            var m = Strongest(PlayerId, now); float o = OpinionOf(PlayerId);
            if (m != null && m.Kind == MemoryKind.Hurt) return Traits.Courage > .6f ? "You hurt me. I haven't forgotten." : "Please, stay away from me!";
            if (m != null && m.Kind == MemoryKind.SawCrime && o < 0) return "I saw what you did. Not a chance.";
            if (m != null && m.Kind == MemoryKind.Heard && m.Weight < 0 && o < 0) return "People talk. I've heard about you.";
            if (m != null && m.Kind == MemoryKind.Helped) return "Hey, it's you! Thanks again for the help.";
            if (o < -.2f) return "We have nothing to talk about."; if (m != null && m.Kind == MemoryKind.Heard) return "I've heard good things about you.";
            if (o > .5f) return $"Good to see you, friend! {GoalLine()}"; if (WorksAt(now % 24) && Now == Activity.Work) return "I'm on the clock. Make it quick."; return Traits.Warmth > .5f ? $"Hi! I'm {First}. {GoalLine()}" : "Do I know you?";
        }
        public string GoalLine() => Goal switch
        {
            Objective.SaveMoney => $"I've put ${(int)Money} aside so far.", Objective.MakeFriends => "I'm trying to meet more people around here.", Objective.StayFit => "Just getting my steps in.", Objective.FindLove => Partner >= 0 ? "I've met someone wonderful." : "I'd love to meet someone.",
            Objective.GetPromoted => "I'm working toward a better job.", Objective.OwnACar => HasCar ? "Have you seen my car?" : "I'm saving up for a car.", _ => "I want to see every corner of the bay."
        };
    }

    /// <summary>
    /// La société : chaque habitant a des besoins, choisit un but, fabrique un plan, l'exécute, apprend et se souvient, que le joueur soit là ou non.
    /// Quelques habitants par image suffisent.
    /// </summary>
    public sealed partial class Society
    {
        /// <summary>Nombre d'habitants simulés dans la partie.</summary>
        public const int Size = 3200;
        public readonly List<Citizen> People = new List<Citizen>(); public readonly List<Incident> Incidents = new List<Incident>(); public readonly List<News> Wire = new List<News>(); public readonly Dictionary<int, Venue> Venues = new Dictionary<int, Venue>();
        public bool Raining; public float Now { get; private set; } public float Hour => Now % 24f; public event Action<News> Published; public int Plans, Failures, Deliveries, Thefts, Arrests, Couples;
        readonly City city; readonly Rng rng; readonly Dictionary<LotKind, List<Lot>> byKind = new Dictionary<LotKind, List<Lot>>(); readonly List<Lot> shops = new List<Lot>(); readonly Planner planner = new Planner(); readonly List<(Act, Lot)> found = new List<(Act, Lot)>(); int cursor, newsId, rentDay; float[] lastTick;
        static readonly string[] First = { "Ada", "Bruno", "Cleo", "Dario", "Edith", "Femi", "Greta", "Hugo", "Imani", "Jonas", "Kaya", "Luis", "Mina", "Noor", "Otis", "Priya", "Quinn", "Rosa", "Sami", "Tess", "Uma", "Viktor", "Wren", "Yusuf", "Zora", "Amir", "Bea", "Chidi", "Dina", "Emil", "Freya", "Goran", "Hana", "Ines", "Joao", "Kofi", "Lena", "Marek", "Nia", "Omar" };
        static readonly string[] Last = { "Abbott", "Baptiste", "Calder", "Duarte", "Ellery", "Farrow", "Grant", "Hollis", "Ibarra", "Joyner", "Keane", "Lindqvist", "Marsh", "Nakata", "Okafor", "Pell", "Reyes", "Sorel", "Tran", "Varga", "Winslow", "Yilmaz", "Zeller", "Achebe", "Bianchi", "Castellan", "Dubois", "Eriksen", "Flores", "Haddad", "Ito", "Jansen", "Kowal", "Laurent", "Mbeki", "Novak", "Osei", "Petrov", "Quist", "Rossi", "Santos", "Thorne", "Umar", "Vance", "Weiss", "Xu", "Yoon", "Zamora", "Amsel", "Brandt" };

        public Society(City c, int count, int seed)
        {
            city = c; rng = new Rng(seed); foreach (var l in c.Lots) { if (!byKind.TryGetValue(l.Kind, out var li)) byKind[l.Kind] = li = new List<Lot>(); li.Add(l); Venues[l.Id] = VenueFor(l, rng); }
            foreach (var l in c.Lots) if (l.Kind is LotKind.Shop or LotKind.Clothes or LotKind.Mall or LotKind.Restaurant or LotKind.Cafe or LotKind.Nightclub or LotKind.Cinema or LotKind.Market) shops.Add(l);
            var homes = new List<Lot>(); foreach (var k in new[] { LotKind.House, LotKind.House, LotKind.Apartment, LotKind.Apartment, LotKind.Apartment, LotKind.Tower, LotKind.Villa, LotKind.Farm }) if (byKind.TryGetValue(k, out var l)) homes.AddRange(l);
            var jobs = new List<Lot>(); foreach (var l in c.Lots) if (l.Kind != LotKind.House && l.Kind != LotKind.Villa && l.Kind != LotKind.Apartment && !l.Open) jobs.Add(l);
            var police = byKind[LotKind.Police]; var clinics = byKind[LotKind.Hospital];
            for (int i = 0; i < count; i++)
            {
                var p = new Citizen { Id = i, Name = First[i % First.Length] + " " + Last[(i / First.Length + i * 7) % Last.Length], Age = rng.Range(19, 82), Look = rng.Range(0, 100000), Home = rng.Pick(homes) };
                p.Traits = new Personality { Warmth = rng.Value(), Courage = rng.Value(), Thrift = rng.Value(), Lawful = rng.Value(), Outgoing = rng.Value() };
                // On travaille plutôt près de chez soi.
                p.Work = rng.Pick(jobs); for (int k = 0; k < 6; k++) { var o = rng.Pick(jobs); if (P2.Distance(o.Door, p.Home.Door) < P2.Distance(p.Work.Door, p.Home.Door)) p.Work = o; }
                p.Job = p.Age > 66 ? Job.Retired : JobFor(p.Work.Kind); int role = i % 100; if (role is 2 or 3 or 4) role = 99; if (p.Job != Job.Retired) { if (role < 2) { p.Job = Job.Officer; p.Work = police[i % police.Count]; p.Traits.Lawful = .7f + .3f * p.Traits.Lawful; p.Traits.Courage = .5f + .5f * p.Traits.Courage; } else if (role < 11) p.Job = Job.Courier; else if (role < 13) { p.Job = Job.Nurse; p.Work = clinics[i % clinics.Count]; } else if (role < 21) { p.Job = Job.Docker; p.Work = Closest(LotKind.Warehouse, p.Home) ?? p.Work; } }
                bool night = p.Work.Kind == LotKind.Nightclub || (p.Job == Job.Officer || p.Job == Job.Nurse || p.Job == Job.Worker) && rng.Chance(.35f); p.WorkStart = night ? rng.Range(17f, 20f) : p.Work.Kind == LotKind.Restaurant || p.Work.Kind == LotKind.Cinema ? rng.Range(9f, 14f) : rng.Range(6.5f, 10f); p.WorkHours = rng.Range(6.5f, 8.5f);
                p.HasCar = rng.Chance(.42f) || p.Hauls || p.Job == Job.Courier; p.Goal = (Objective)rng.Range(0, 7); p.Hunger = rng.Value() * .6f; p.Loneliness = rng.Value() * .6f; p.Boredom = rng.Value() * .6f; p.Fatigue = rng.Value() * .4f; p.Money = rng.Range(20, 900); p.Pantry = rng.Range(0, 5); p.Skill = rng.Value() * .5f; p.At = p.Home; People.Add(p);
            }
            for (int i = 0; i < count; i++) for (int k = 0; k < 3; k++) { int o = rng.Range(0, count); if (o != i) { float v = rng.Range(-.25f, .8f); People[i].Relations[o] = v; People[o].Relations[i] = v; } }
            for (int i = 0; i + 1 < count; i += 5) Pair(People[i], People[i + 1], false); Couples = 0; lastTick = new float[count];
        }
        static Venue VenueFor(Lot l, Rng r)
        {
            var v = new Venue { Stock = r.Range(8f, 50f) }; (v.Opens, v.Closes) = l.Kind switch { LotKind.Nightclub => (18, 4), LotKind.Shop or LotKind.Mall or LotKind.Clothes or LotKind.Market => (7, 22), LotKind.Dealership => (8, 20), LotKind.School or LotKind.Library or LotKind.Museum => (7, 22), LotKind.Cinema => (11, 2), LotKind.Gym => (6, 23), LotKind.Metro => (0, 24), LotKind.Restaurant or LotKind.Cafe => (6, 1), LotKind.Bank => (8, 18), LotKind.Barber => (8, 21), _ => (0, 24) };
            v.Sells = l.Kind is LotKind.Shop or LotKind.Mall or LotKind.Market or LotKind.Restaurant or LotKind.Cafe or LotKind.Clothes; return v;
        }
        public bool IsOpen(Lot l) { var v = Venues[l.Id]; float h = Hour; return v.Opens < v.Closes ? h >= v.Opens && h < v.Closes : h >= v.Opens || h < v.Closes; }
        static Job JobFor(LotKind k) => k switch
        {
            LotKind.Restaurant or LotKind.Cafe => Job.Cook, LotKind.Nightclub => Job.Bartender, LotKind.Warehouse => Job.Docker, LotKind.Farm => Job.Farmer, LotKind.Hospital => Job.Nurse, LotKind.Garage => Job.Mechanic, LotKind.Gas => Job.Attendant, LotKind.Casino => Job.Bartender, LotKind.Tower or LotKind.Office or LotKind.Police or LotKind.Hotel or LotKind.Bank => Job.Clerk,
            LotKind.School or LotKind.Library => Job.Teacher, LotKind.Factory => Job.Worker, LotKind.Gym or LotKind.Stadium => Job.Trainer, LotKind.Museum or LotKind.Cinema => Job.Artist, _ => Job.Seller
        };
        public float Noise() => rng.Value();

        public void Start(float now)
        {
            Now = now; rentDay = (int)(now / 24); bool night = Hour < 6 || Hour > 22; for (int i = 0; i < People.Count; i++) { var p = People[i]; lastTick[i] = now; if (night) p.Fatigue = .6f + rng.Value() * .3f; Think(p); if (p.Route != null) { p.Route.Advance(rng.Value() * 500f); if (p.Route.Done) Arrive(p); } }
        }
        /// <summary>Met à jour au plus `budget` habitants. `now` = heures de jeu écoulées.</summary>
        public void Tick(float now, int budget)
        {
            Now = now; if ((int)(now / 24) > rentDay) { rentDay = (int)(now / 24); foreach (var p in People) { p.Money = Math.Max(0, p.Money - 36 + (p.Job == Job.Retired ? 80 : 0)); p.Arrests = p.Arrests > 0 && rng.Chance(.2f) ? p.Arrests - 1 : p.Arrests; } foreach (var v in Venues.Values) v.Served = 0; Incidents.RemoveAll(x => x.Closed || now - x.At > 30); }
            for (int n = 0; n < budget && n < People.Count; n++) { cursor = (cursor + 1) % People.Count; float dt = now - lastTick[cursor]; lastTick[cursor] = now; if (dt > 0) TickOne(People[cursor], dt); }
        }

        void TickOne(Citizen p, float dt)
        {
            bool asleep = p.Now == Activity.Sleep && !p.Travelling; p.Hunger = Up(p.Hunger, dt * (asleep ? .02f : .085f)); p.Loneliness = Up(p.Loneliness, dt * .045f * (.5f + p.Traits.Outgoing)); p.Boredom = Up(p.Boredom, dt * (p.Now == Activity.Work ? .07f : .045f)); p.Fatigue = Up(p.Fatigue, asleep ? 0 : dt * .05f);
            p.Injury = Math.Max(0, p.Injury - dt * .015f); p.Fear = Math.Max(0, p.Fear - dt * 2); if (p.Partner >= 0) p.Longing = Up(p.Longing, dt * .03f);
            if (p.MetBy >= 0 && Now > p.MetUntil) p.MetBy = -1; if (p.Hold != 0) return;
            if (p.Now == Activity.Jailed) { if (Now >= p.JailUntil) { p.Now = Activity.Relax; p.Note(Now, "Released from custody"); Think(p); } return; }
            if (p.Route != null) { if (!p.Embodied) p.Route.Advance(dt / GameClock.HoursPerSecond * Pace(p)); if (p.Route.Done) Arrive(p); return; }
            if (p.Doing == null) { Think(p); return; }
            Live(p, dt); if (Now >= p.Until) Finish(p); else if (p.Now != Activity.Work && p.Now != Activity.Sleep && p.Hunger > .97f && p.Want != Want.Eat) Think(p);
            // Un agent libre part dès qu'un délit est signalé.
            else if (p.Job == Job.Officer && p.Want != Want.Respond && p.WorksAt(Hour) && OpenIncident(p) != null) Think(p);
        }
        static float Up(float v, float d) => Math.Min(1, v + d);
        /// <summary>Hors de vue, on avance un peu plus vite que la marche : le temps du jeu est accéléré.</summary>
        static float Pace(Citizen p) => p.Driving ? 17f : p.Hurry ? 4.5f : 2.4f;
        public float TravelHours(Citizen p, Lot a, Lot b) { if (a == b) return 0; float d = Math.Abs(a.Curb.X - b.Curb.X) + Math.Abs(a.Curb.Z - b.Curb.Z); return d / (p.HasCar && d > 260 ? 15f : 2.4f) * GameClock.HoursPerSecond; }

        void Live(Citizen p, float dt)
        {
            switch (p.Now)
            {
                case Activity.Work: if (p.Doing.Id != "oddjob") { float pay = dt * (13f + p.Skill * 12f); p.Money += pay; if (p.Goal == Objective.SaveMoney) p.GoalProgress += pay; } p.Skill = Math.Min(1, p.Skill + dt * .0015f); break;
                case Activity.Sleep: p.Injury = Math.Max(0, p.Injury - dt * .03f); p.Fatigue = Math.Max(0, p.Fatigue - dt * .15f); if (p.Fatigue <= .02f && Hour > 5 && Hour < 21) p.Until = Now; break;
                case Activity.Party: case Activity.Stroll: case Activity.Relax: p.Boredom = Math.Max(0, p.Boredom - dt * .5f); break;
                case Activity.Exercise: p.Injury = Math.Max(0, p.Injury - dt * .05f); break;
            }
        }

        // ---- Décider ---------------------------------------------------------------
        /// <summary>Note chaque envie d'après les besoins, le caractère, l'heure et l'ambition de cette personne.</summary>
        /// <summary>Les noctambules : jeunes, sociables, et la soirée est jeune aussi.</summary>
        public bool Owl(Citizen p) => p.Age < 48 && p.Traits.Outgoing > .55f && (Hour > 19 || Hour < 2);
        public float Urge(Citizen p, Want w)
        {
            float h = Hour; bool night = h > 22 || h < 5.5f; var t = p.Traits; float amb(Objective o) => p.Goal == o ? .28f : 0;
            switch (w)
            {
                case Want.Rest: return p.Fatigue * p.Fatigue * 1.15f + (night && p.Fatigue > .2f && !(Owl(p) && p.Boredom > .2f) ? .62f : 0);
                case Want.Eat: return (float)Math.Pow(p.Hunger, 1.4) * 1.25f;
                case Want.Duty: return p.WorksAt(h) && p.Injury < .3f ? .74f + t.Lawful * .16f + (p.Money < 60 ? .08f : 0) : 0;
                case Want.Respond: return p.Job == Job.Officer && p.WorksAt(h) && OpenIncident(p) != null ? 1.3f : 0;
                case Want.Money: return p.Money < 45 ? .62f : p.Traits.Lawful < .12f && p.Money < 400 ? .4f : 0;
                case Want.Company: return night ? 0 : p.Loneliness * (.55f + .5f * t.Outgoing) + amb(Objective.MakeFriends) * .5f + (p.Partner < 0 ? amb(Objective.FindLove) : 0);
                case Want.Fun: return p.Boredom * (.6f + t.Outgoing * .35f) * (night && p.Age > 47 ? .4f : 1) + (Owl(p) && p.Boredom > .2f && p.Money > 60 ? .4f : 0) + (h > 17.5f && h < 23.5f && p.Age < 62 && p.Boredom > .25f ? .18f + t.Outgoing * .22f : 0);
                case Want.Fitness: return night ? 0 : .12f + amb(Objective.StayFit) + p.Boredom * .2f;
                case Want.Skill: return night || p.Skill >= 1 || p.Job == Job.Retired ? 0 : .08f + amb(Objective.GetPromoted) + (1 - p.Skill) * .1f;
                case Want.Discover: return night ? 0 : .06f + amb(Objective.SeeTheCity) + p.Boredom * .2f;
                case Want.Heal: return p.Injury > .15f ? .35f + p.Injury + (p.Injury > .3f ? .65f : 0) : 0;
                case Want.Report: return Now - p.Witnessed < 5 && t.Lawful > .35f ? .5f + t.Lawful * .5f : 0;
                case Want.Revenge: return p.Rival >= 0 && p.OpinionOf(p.Rival) < -.5f ? t.Courage * .75f * (1 - t.Warmth * .5f) : 0;
                case Want.Love: return p.Partner >= 0 && !night ? p.Longing * .75f : 0;
                case Want.Car: return !p.HasCar && p.Money > 750 && h > 8 && h < 19 ? .45f + amb(Objective.OwnACar) : 0;
                case Want.Pantry: return p.Pantry == 0 && p.Money > 25 && h > 7 && h < 21 ? .38f : 0;
            }
            return 0;
        }
        static Fact Aim(Want w) => w switch { Want.Rest => Fact.Rested, Want.Eat => Fact.Fed, Want.Duty => Fact.Worked, Want.Money => Fact.Cash, Want.Company => Fact.Social, Want.Fun => Fact.Fun, Want.Fitness => Fact.Fit, Want.Skill => Fact.Skilled, Want.Discover => Fact.Explored, Want.Heal => Fact.Healthy, Want.Report => Fact.Reported, Want.Revenge => Fact.Avenged, Want.Love => Fact.Loved, Want.Car => Fact.Wheels, Want.Pantry => Fact.Stocked, _ => Fact.Handled };
        const int Wants = 16; readonly float[] urge = new float[Wants];

        /// <summary>Choisit le but le plus pressant pour lequel un plan existe, et l'engage.</summary>
        public void Think(Citizen p)
        {
            var have = Fact.None; if (p.Money >= 45) have |= Fact.Cash; if (p.Pantry > 0) have |= Fact.Food; if (p.Money > 750) have |= Fact.Savings; for (int i = 0; i < Wants; i++) urge[i] = Urge(p, (Want)i) + rng.Value() * .06f;
            for (int tries = 0; tries < 4; tries++)
            {
                int b = 0; for (int i = 1; i < Wants; i++) if (urge[i] > urge[b]) b = i; if (urge[b] < .12f) break; Plans++; var start = (Want)b == Want.Money ? have & ~Fact.Cash : have;
                if (planner.Find(p, this, start, Aim((Want)b), found) && found.Count > 0) { p.Want = (Want)b; p.Plan.Clear(); p.Plan.AddRange(found); p.StepIndex = 0; Begin(p); return; } urge[b] = -1;
            }
            p.Want = Want.Rest; p.Plan.Clear(); p.Plan.Add((Act.Of(p.Fatigue > .3f ? "sleep" : "telly"), p.Home)); p.StepIndex = 0; Begin(p);
        }
        /// <summary>Blessure soudaine : la personne laisse ce qu'elle faisait, même en chemin, et décide à nouveau.</summary>
        public void Hurt(Citizen p, float amount, string why)
        {
            p.Injury = Math.Min(1, p.Injury + amount); p.Note(Now, why); if (p.Hold != 0 || p.Now == Activity.Jailed) return;
            if (p.Route == null) Leave(p); Think(p);
        }
        void Begin(Citizen p)
        {
            var (a, at) = p.Plan[p.StepIndex]; p.Doing = a; p.Now = a.Kind; p.Hurry = a.Id is "respond" or "jog" || p.Fear > .4f;
            // Les gens bougent : on cherche où ils sont maintenant.
            if (a.Place is Place.Friend or Place.Partner or Place.Rival) { at = Resolve(p, a.Place); if (at == null) { Fail(p, null, 0); return; } p.Plan[p.StepIndex] = (a, at); }
            if (at != p.At || p.Route != null) Send(p, at); else StartAct(p);
        }
        void Arrive(Citizen p) { p.At = p.Heading; p.Heading = null; p.Route = null; p.Driving = false; p.Hurry = false; if (p.Doing == null) { Think(p); return; } StartAct(p); }
        void StartAct(Citizen p)
        {
            var a = p.Doing; var v = Venues[p.At.Id]; bool shopLike = a.Place is Place.Restaurant or Place.Grocer or Place.Boutique or Place.Club or Place.School or Place.Gym or Place.Cinema or Place.Dealer;
            if (shopLike && !IsOpen(p.At)) { Fail(p, "Found " + p.At.Name + " closed", -.5f); return; } if (shopLike && v.Sells && v.Stock < 1) { Fail(p, p.At.Name + " had nothing left to sell", -.6f); return; } if (a.Price > 0 && p.Money < a.Price) { Fail(p, null, 0); return; }
            if (a.Place is Place.Friend or Place.Partner or Place.Rival) { var o = Person(p.With); if (o == null || o.Travelling || o.At != p.At || o.Now == Activity.Jailed) { Fail(p, o == null ? null : "Missed " + o.First + " at " + p.At.Name, 0); return; } }
            v.Visitors++; p.Until = Now + (a.Id == "work" ? Math.Min(3, Math.Max(.3f, p.ShiftLeft(Hour))) : a.Hours * rng.Range(.8f, 1.25f)); if (a.Place is Place.Friend or Place.Partner or Place.Rival) { var o = People[p.With]; o.MetBy = p.Id; o.MetUntil = p.Until; }
            Speak(p, Opening(p));
        }
        void Fail(Citizen p, string why, float feel) { Failures++; if (why != null) p.Note(Now, why); if (feel != 0) p.Learn(p.At, feel); p.Doing = null; p.Plan.Clear(); p.Now = Activity.Relax; }
        void Leave(Citizen p) { var v = Venues[p.At.Id]; if (v.Visitors > 0) v.Visitors--; }

        // ---- Effets réels des actes ------------------------------------------------
        void Finish(Citizen p)
        {
            var a = p.Doing; var at = p.At; var v = Venues[at.Id]; Leave(p); float joy = .3f; if (a.Price != 0 && a.Id != "buycar") p.Money = Math.Max(0, p.Money - a.Price); if (a.Price > 0 && v.Sells) { v.Stock = Math.Max(0, v.Stock - 1); v.Served++; }
            string done = null; if (a.Id is "work" or "eatout" or "gym" && rng.Chance(.45f)) { var mate = Someone(p); if (mate != null) Chat(p, mate); }
            switch (a.Id)
            {
                // Après quelques heures de poste, une pause devant la porte, souvent avec un collègue.
                case "work": if (p.WorksAt(Hour) && !Raining && rng.Chance(.6f)) p.Plan.Insert(p.StepIndex + 1, (Act.Of("break"), p.Work)); break;
                case "break": p.Boredom = Math.Max(0, p.Boredom - .25f); joy = .1f; var pal = Someone(p); if (pal != null && pal.Outside) Chat(p, pal); break;
                case "window": p.Boredom = Math.Max(0, p.Boredom - .45f); joy = .25f + Math.Min(.4f, v.Visitors * .04f); done = "Looked around near " + at.Name; break;
                case "porch": p.Boredom = Math.Max(0, p.Boredom - .5f); joy = 0; break;
                case "haul": v.Stock = Math.Min(60, v.Stock + 25); Deliveries++; done = "Restocked " + at.Name; break;
                case "parcel": Deliveries++; done = "Delivered a parcel to " + at.Name; break;
                case "respond": Solve(p); break;
                case "oddjob": done = "Earned day pay at " + at.Name; break;
                case "borrow": var lender = Person(p.With); if (lender != null && lender.Money > 120 && lender.OpinionOf(p.Id) > .15f) { lender.Money -= 60; p.Money += 60; p.Debt += 60; p.Remember(MemoryKind.Loan, lender.Id, Now); done = "Borrowed $60 from " + lender.First; } else { p.Learn(at, -.2f); Fail(p, lender != null ? lender.First + " wouldn't lend me money" : null, 0); return; } break;
                case "steal": Steal(p); break;
                case "cook": p.Hunger = 0; p.Pantry--; done = "Cooked at home"; break;
                case "eatout": p.Hunger = 0; p.Loneliness = Math.Max(0, p.Loneliness - .1f); joy = .5f - Math.Min(.8f, v.Visitors * .04f); done = "Ate at " + at.Name; break;
                case "groceries": p.Pantry += 4; done = "Bought groceries at " + at.Name; break;
                case "sleep": p.Fatigue = Math.Max(0, p.Fatigue - .1f); if (Hour < 5.5f || Hour > 21.5f) { p.Until = Now + 1; Venues[at.Id].Visitors++; return; } done = "Slept at home"; break;
                case "bench": p.Fatigue = Math.Max(0, p.Fatigue - .25f); p.Boredom = Math.Max(0, p.Boredom - .2f); break;
                case "clinic": p.Injury = 0; done = "Got treated at " + at.Name; break;
                case "recover": p.Injury = Math.Max(0, p.Injury - .4f); p.Boredom = Math.Max(0, p.Boredom - .1f); break;
                case "chat": var f = Person(p.With); if (f != null) { Chat(p, f); done = "Caught up with " + f.First; } break;
                case "mingle": var stranger = Someone(p); if (stranger != null) { Chat(p, stranger); done = "Met " + stranger.First + " at " + at.Name; } else { p.Loneliness = Math.Max(0, p.Loneliness - .15f); joy = -.2f; } break;
                case "gift": done = "Bought a gift"; break;
                case "date": case "visit": var love = Person(p.With); p.Longing = 0; p.Loneliness = 0; if (love != null) { love.Longing = 0; love.Loneliness = Math.Max(0, love.Loneliness - .6f); float k = a.Id == "date" ? 1.2f : .5f; p.Remember(MemoryKind.Dated, love.Id, Now, k); love.Remember(MemoryKind.Dated, p.Id, Now, k); done = (a.Id == "date" ? "Went on a date with " : "Spent time with ") + love.First; Speak(love, "I'm glad you came."); } break;
                case "party": p.Boredom = 0; var dancer = Someone(p); if (dancer != null) Chat(p, dancer); p.Loneliness = Math.Max(0, p.Loneliness - .3f); joy = .2f + Math.Min(.7f, v.Visitors * .08f); done = "Danced at " + at.Name; break;
                case "telly": p.Boredom = Math.Max(0, p.Boredom - .5f); joy = 0; break;
                case "movie": case "stroll": case "beach": p.Boredom = Math.Max(0, p.Boredom - .7f); joy = .3f + p.Traits.Warmth * .3f; done = "Went to " + at.Name; break;
                case "shopping": p.Boredom = Math.Max(0, p.Boredom - .6f); p.Look = p.Look / 1000 * 1000 + rng.Range(0, 1000); done = "Bought new clothes"; break;
                case "jog": case "gym": p.Boredom = Math.Max(0, p.Boredom - .3f); if (p.Goal == Objective.StayFit) p.GoalProgress++; done = "Worked out"; break;
                case "study": p.Skill = Math.Min(1, p.Skill + .06f); if (p.Goal == Objective.GetPromoted) p.GoalProgress++; done = "Studied at " + at.Name; Promote(p); break;
                case "explore": p.Boredom = Math.Max(0, p.Boredom - .5f); p.GoalProgress++; joy = rng.Range(-.2f, .9f); done = "Discovered " + at.Name; break;
                case "buycar": if (p.Money < 700) { Fail(p, null, 0); return; } p.Money -= 700; p.HasCar = true; done = "Bought a car!"; Publish(p.Id, .02f, p.Name + " just bought a first car.", at.Door); break;
                case "report": p.Witnessed = -99; done = "Gave a statement to the constables"; foreach (var i in Incidents) if (!i.Closed && i.Suspect != p.Id) i.Witnesses++; break;
                case "confront": Confront(p); break;
            }
            if (p.Debt > 0 && p.Money > 200) { p.Money -= p.Debt; p.Debt = 0; } if (a.Kind != Activity.Work && a.Kind != Activity.Sleep) p.Learn(at, joy); if (done != null) p.Note(Now, done);
            if (p.Doing == null || p.Now == Activity.Jailed) return; if (++p.StepIndex < p.Plan.Count) Begin(p); else { p.Doing = null; Think(p); }
        }
        void Promote(Citizen p)
        {
            if (p.Skill < .85f || p.Job == Job.Officer || p.Job == Job.Clerk || p.Job == Job.Retired || !rng.Chance(.4f)) return; var to = Closest(rng.Chance(.5f) ? LotKind.Office : LotKind.Tower, p.Home); if (to == null) return; p.Job = Job.Clerk; p.Work = to; p.WorkStart = 8.5f; p.Note(Now, "New job at " + to.Name); Publish(p.Id, .03f, p.Name + " landed a job at " + to.Name + ".", to.Door);
        }

        // ---- Relations et rumeurs --------------------------------------------------
        Citizen Person(int id) => id >= 0 && id < People.Count ? People[id] : null;
        Citizen Someone(Citizen p) { int s = rng.Range(0, People.Count); for (int i = 0; i < People.Count; i++) { var o = People[(s + i) % People.Count]; if (o != p && !o.Travelling && o.At == p.At && o.Now != Activity.Jailed && o.Now != Activity.Sleep) return o; } return null; }
        public void Chat(Citizen a, Citizen b)
        {
            // Des caractères proches s'entendent mieux ; les autres peuvent se froisser.
            float clash = Math.Abs(a.Traits.Warmth - b.Traits.Warmth) + Math.Abs(a.Traits.Lawful - b.Traits.Lawful) + Math.Abs(a.Traits.Outgoing - b.Traits.Outgoing); bool sour = clash > 1.5f && rng.Chance(.35f);
            var k = sour ? MemoryKind.Insulted : MemoryKind.ChattedWith; float s = sour ? .6f : 1.5f - clash * .5f; a.Remember(k, b.Id, Now, s); b.Remember(k, a.Id, Now, s); a.Loneliness = Math.Max(0, a.Loneliness - .55f); b.Loneliness = Math.Max(0, b.Loneliness - .55f); if (!sour && a.Goal == Objective.MakeFriends) a.GoalProgress++;
            if (sour && a.OpinionOf(b.Id) < -.5f) a.Rival = b.Id; Speak(a, sour ? "You always do this." : Topic(a)); Speak(b, sour ? "Excuse me?" : Answer(b, a)); if (!sour) { Gossip(a, b); Gossip(b, a); }
            if (!sour && a.Partner < 0 && b.Partner < 0 && Math.Abs(a.Age - b.Age) < 13 && a.OpinionOf(b.Id) > .7f && b.OpinionOf(a.Id) > .7f && rng.Chance(a.Goal == Objective.FindLove || b.Goal == Objective.FindLove ? .7f : .25f)) Pair(a, b, true);
            else if (a.Partner == b.Id && a.OpinionOf(b.Id) < 0) { a.Partner = b.Partner = -1; a.Note(Now, "Broke up with " + b.First); b.Note(Now, "Broke up with " + a.First); }
        }
        void Pair(Citizen a, Citizen b, bool tell) { if (a.Partner >= 0 || b.Partner >= 0) return; a.Partner = b.Id; b.Partner = a.Id; a.Relations[b.Id] = Math.Max(.75f, a.OpinionOf(b.Id)); b.Relations[a.Id] = Math.Max(.75f, b.OpinionOf(a.Id)); Couples++; if (!tell) { b.Home = a.Home; b.At = a.Home; return; } b.Home = a.Home; a.Note(Now, "Started seeing " + b.First); b.Note(Now, "Moved in with " + a.First); Publish(a.Id, .05f, a.Name + " and " + b.Name + " are together.", a.Position); }
        /// <summary>Transmet la nouvelle la plus forte que l'autre ignore. L'avis suit, à proportion de la confiance.</summary>
        void Gossip(Citizen from, Citizen to)
        {
            News best = null; foreach (var n in from.Heard) if (n.About != to.Id && Now - n.At < 72 && !to.Heard.Contains(n) && (best == null || Math.Abs(n.Weight) > Math.Abs(best.Weight))) best = n; if (best != null) Tell(to, best, .4f + .4f * Math.Max(0, to.OpinionOf(from.Id)));
        }
        void Tell(Citizen p, News n, float trust) { p.Heard.Add(n); if (p.Heard.Count > Citizen.MaxHeard) p.Heard.RemoveAt(0); if (n.About != p.Id && Math.Abs(n.Weight) > .04f) p.Remember(MemoryKind.Heard, n.About, Now, n.Weight * trust); }
        public News Publish(int about, float weight, string text, P2 where) { var n = new News { Id = ++newsId, About = about, At = Now, Weight = weight, Text = text, Where = where }; Wire.Add(n); if (Wire.Count > 30) Wire.RemoveAt(0); if (about >= 0) Tell(People[about], n, 1); Published?.Invoke(n); return n; }
        /// <summary>Ce que fait le joueur devant du monde devient une nouvelle qui voyage.</summary>
        public void PlayerDeed(string text, float weight, P2 where, float radius) { var n = Publish(Citizen.PlayerId, weight, text, where); foreach (var p in People) if ((p.Travelling || p.Outside || p.Embodied) && P2.Distance(p.Position, where) < radius) { p.Heard.Add(n); if (p.Heard.Count > Citizen.MaxHeard) p.Heard.RemoveAt(0); } }
        void Confront(Citizen p)
        {
            var o = Person(p.With); p.Rival = -1; if (o == null) return; bool fight = p.Traits.Warmth < .35f && o.Traits.Courage > .4f; Speak(p, "You know what you did!");
            if (fight) { var loser = p.Traits.Courage + rng.Value() > o.Traits.Courage + rng.Value() ? o : p; loser.Injury = Math.Min(1, loser.Injury + .4f); o.Remember(MemoryKind.Hurt, p.Id, Now, .5f); p.Note(Now, "Got into a fight with " + o.First); Open(p, o, 0, 1); Publish(p.Id, -.15f, p.Name + " and " + o.Name + " came to blows near " + p.At.Name + ".", p.At.Door); }
            else { p.Relations[o.Id] = -.1f; o.Relations[p.Id] = Math.Max(-.1f, o.OpinionOf(p.Id)); p.Note(Now, "Talked it out with " + o.First); Speak(o, "I'm sorry. Really."); }
        }

        // ---- Délits et police entre habitants -------------------------------------
        void Steal(Citizen p)
        {
            Citizen victim = null; int s = rng.Range(0, People.Count); for (int i = 0; i < People.Count && victim == null; i++) { var o = People[(s + i) % People.Count]; if (o != p && o.Id != p.Partner && o.Money > 25 && o.Now != Activity.Sleep && o.Now != Activity.Jailed && (o.Travelling && !o.Driving || o.Outside || o.At == p.At) && P2.Distance(o.Position, p.Position) < 30) victim = o; }
            if (victim == null) { p.Note(Now, "Nobody worth robbing near " + p.At.Name); p.Learn(p.At, -.3f); return; }
            int loot = (int)Math.Min(victim.Money, rng.Range(25f, 120f)); victim.Money -= loot; p.Money += loot; Thefts++; victim.Witnessed = Now; p.Note(Now, $"Took ${loot} from {victim.First}"); victim.Note(Now, $"Robbed of ${loot} near {p.At.Name}"); victim.Learn(p.At, -1); Speak(victim, "Hey! My wallet!");
            int seen = 0; foreach (var o in People) if (o != p && o != victim && (o.Outside || o.Travelling && !o.Driving) && P2.Distance(o.Position, p.Position) < 35) { seen++; o.Witnessed = Now; o.Remember(MemoryKind.SawCrime, p.Id, Now); } if (seen > 0 || rng.Chance(.5f)) { victim.Remember(MemoryKind.Robbed, p.Id, Now); victim.Rival = p.Id; }
            Open(p, victim, loot, seen + 1); Publish(p.Id, -.3f, $"{victim.Name} was robbed near {p.At.Name}.", p.At.Door); p.Fear = 1;
        }
        void Open(Citizen suspect, Citizen victim, int loot, int seen) { Incidents.Add(new Incident { Where = suspect.At, Suspect = suspect.Id, Victim = victim.Id, Loot = loot, Witnesses = seen, At = Now }); }
        Incident OpenIncident(Citizen officer) { Incident best = null; float bd = 1400; foreach (var i in Incidents) if (!i.Closed && (i.Officer < 0 || i.Officer == officer.Id) && i.Suspect != officer.Id) { float d = P2.Distance(i.Where.Door, officer.Position); if (d < bd) { bd = d; best = i; } } return best; }
        void Solve(Citizen officer)
        {
            var i = Incidents.Find(x => !x.Closed && x.Officer == officer.Id); if (i == null) return; i.Closed = true; var t = People[i.Suspect]; bool caught = !t.Embodied && t.Now != Activity.Jailed && rng.Chance(.3f + Math.Min(4, i.Witnesses) * .13f); officer.Note(Now, caught ? "Arrested " + t.Name : "No luck finding the suspect at " + i.Where.Name); if (!caught) return;
            Arrests++; t.Arrests++; float fine = Math.Min(t.Money, i.Loot); t.Money -= fine; People[i.Victim].Money += fine; if (!t.Travelling) Leave(t); t.Route = null; t.Driving = false; t.At = Closest(LotKind.Police, i.Where); t.Now = Activity.Jailed; t.Doing = null; t.Plan.Clear(); t.JailUntil = Now + 10; t.Traits.Lawful = Math.Min(1, t.Traits.Lawful + .06f); t.Note(Now, "Arrested by " + officer.Name); Publish(t.Id, -.1f, $"Constable {officer.Name} arrested {t.Name}.", t.At.Door);
        }
        /// <summary>Présence policière récente autour d'un point : les voleurs l'évitent.</summary>
        public float HeatNear(P2 at) { float h = 0; foreach (var p in People) if (p.Job == Job.Officer && !p.Driving && (p.Outside || p.Travelling) && P2.Distance(p.Position, at) < 60) h++; return h; }

        // ---- Lieux -------------------------------------------------------------------
        public Lot Resolve(Citizen p, Place k)
        {
            switch (k)
            {
                case Place.Home: return p.Home; case Place.Work: return p.Work;
                case Place.Restaurant: return Best(p, true, LotKind.Restaurant, LotKind.Cafe); case Place.Grocer: return Best(p, true, LotKind.Shop, LotKind.Market, LotKind.Mall); case Place.Boutique: return Best(p, true, LotKind.Clothes, LotKind.Mall); case Place.Club: return Best(p, true, LotKind.Nightclub);
                case Place.Green: return Best(p, false, LotKind.Park); case Place.Beach: return Best(p, false, LotKind.Beach); case Place.Clinic: return Best(p, false, LotKind.Hospital); case Place.Station: return Best(p, false, LotKind.Police); case Place.Dealer: return Best(p, true, LotKind.Dealership);
                case Place.School: return Best(p, true, LotKind.School, LotKind.Library); case Place.Gym: return Best(p, true, LotKind.Gym, LotKind.Stadium); case Place.Cinema: return Best(p, true, LotKind.Cinema, LotKind.Museum); case Place.Docks: return Best(p, false, LotKind.Warehouse, LotKind.Factory);
                case Place.Faraway: for (int i = 0; i < 12; i++) { var l = rng.Pick(city.Lots); if (!p.Likes.ContainsKey(l.Id) && P2.Distance(l.Door, p.Home.Door) > 250 && P2.Distance(l.Door, p.Home.Door) < 900 && l.Kind != LotKind.House) return l; } return null;
                case Place.Doorstep: { var l = rng.Pick(city.Lots); for (int i = 0; i < 5; i++) { var o = rng.Pick(city.Lots); if (!o.Open && P2.Distance(o.Door, p.Position) < P2.Distance(l.Door, p.Position)) l = o; } return l.Open ? p.Work : l; }
                case Place.Beat: { Lot b = null; float s = -1; for (int i = 0; i < 5; i++) { var l = rng.Pick(city.Lots); float v = Trouble(l) + 1 - P2.Distance(l.Door, p.Position) / 900f + rng.Value() * .5f; if (v > s) { s = v; b = l; } } return b; }
                case Place.Incident: { var i = OpenIncident(p); if (i == null) return null; i.Officer = p.Id; return i.Where; }
                case Place.LowStock: { Lot b = null; float s = 34; foreach (var l in city.Lots) { var v = Venues[l.Id]; if (!v.Sells) continue; float x = v.Stock + P2.Distance(l.Door, p.Position) / 70f + rng.Value() * 6; if (x < s) { s = x; b = l; } } return b; }
                case Place.Crowd: { Lot b = null; float s = 0; for (int i = 0; i < 14; i++) { var l = rng.Pick(city.Lots); float d = P2.Distance(l.Door, p.Position); if (d > 700) continue; float v = Venues[l.Id].Visitors + .2f - d / 900f + p.Liking(l); if (l.Kind == LotKind.Police) v = -9; if (v > s) { s = v; b = l; } } return b; }
                case Place.Window:
                {   // Les commerces le jour, les lumières de Nightlife le soir ; près de chez soi si possible.
                    Lot b = null; float s = -9, h = Hour; bool eve = h > 18.5f || h < 2; for (int i = 0; i < 16; i++) { var l = rng.Pick(shops); var q = City.DistrictAt(l.Curb); float v = (q == District.Nightlife ? eve ? 2.6f : .3f : q == District.Shopping ? eve ? .5f : .9f : q is District.Downtown or District.OldTown ? .35f : .2f) - P2.Distance(l.Door, p.Position) / (p.HasCar ? 2200f : eve ? 1100f : 800f) + p.Liking(l) * .6f + rng.Value() * .5f; if (v > s) { s = v; b = l; } } return b;
                }
                case Place.Partner: return Meetable(p, Person(p.Partner)); case Place.Rival: return Meetable(p, Person(p.Rival));
                case Place.Friend:
                    Citizen f = null; float bs = .1f; foreach (var kv in p.Relations) if (kv.Key >= 0 && kv.Key != p.Partner && kv.Value > .15f) { var o = People[kv.Key]; if (o.Travelling || o.Now == Activity.Jailed || o.Now == Activity.Sleep) continue; float s = kv.Value - P2.Distance(o.Position, p.Position) / 1500f; if (s > bs) { bs = s; f = o; } } return Meetable(p, f);
            }
            return null;
        }
        Lot Meetable(Citizen p, Citizen o) { if (o == null || o.Travelling || o.Now == Activity.Jailed) return null; p.With = o.Id; return o.At; }
        float Trouble(Lot l) { float t = 0; foreach (var i in Incidents) if (P2.Distance(i.Where.Door, l.Door) < 150) t += .4f; return t; }
        /// <summary>Le lieu préféré : proche, apprécié par expérience, ouvert, avec une part de hasard pour essayer autre chose.</summary>
        Lot Best(Citizen p, bool mustOpen, params LotKind[] kinds)
        {
            Lot a = null; float best = float.MaxValue; foreach (var k in kinds) if (byKind.TryGetValue(k, out var l)) foreach (var x in l) { if (mustOpen && !IsOpen(x)) continue; float d = P2.Distance(x.Door, p.Position) * rng.Range(.8f, 1.3f) - p.Liking(x) * 180; if (d < best) { best = d; a = x; } } return a;
        }
        Lot Closest(LotKind k, Lot from) { Lot a = null; float b = float.MaxValue; if (byKind.TryGetValue(k, out var l)) foreach (var x in l) { float d = P2.Distance(x.Door, from.Door); if (d < b) { b = d; a = x; } } return a; }

        public void Send(Citizen p, Lot to)
        {
            var from = p.Position; bool rolling = p.Driving && p.Route != null; p.Heading = to; p.Driving = rolling || p.Route == null && p.HasCar && p.Doing != null && p.Doing.Id is not ("jog" or "stroll" or "patrol") && P2.Distance(from, to.Door) > 260f;
            // Changement d'avis au volant : on repart de là où l'on roule, sans demi-tour sur place. À pied, la voiture n'est pas sous la main.
            p.Route = !p.Driving ? Routes.Walk(from, p.Route == null ? p.At : null, to) : rolling && !p.Route.Done ? Routes.Redirect(p.Route, to) : Routes.Drive(p.At, to);
        }

        /// <summary>Sa voiture vient de lui être prise : il continue à pied depuis l'endroit donné, et n'a plus de voiture.</summary>
        /// <summary>Repart à pied d'où il se trouve, vers là où il allait ou là où il était.</summary>
        public void Stroll(Citizen p, P2 where) { p.Driving = false; p.HasCar = false; if (p.Route == null) { if (p.Now == Activity.Jailed) return; Leave(p); p.Heading = p.At; } p.Route = Routes.Walk(where, p.Heading); }
        public void Stranded(Citizen p, P2 where)
        {
            bool his = p.Job != Job.Courier && !p.Hauls && !(p.Job == Job.Nurse && p.Now == Activity.Work); if (his) p.HasCar = false; p.Driving = false; p.Note(Now, "Somebody stole my car"); if (p.Heading != null && p.Route != null) p.Route = Routes.Walk(where, p.Heading);
        }

        // ---- Paroles ------------------------------------------------------------------
        void Speak(Citizen p, string t) { if (string.IsNullOrEmpty(t)) return; p.Say = t; p.SayId++; }
        string Opening(Citizen p) => p.Doing.Id switch { "haul" => "Where do you want these crates?", "parcel" => "Delivery!", "patrol" => Raining ? "Of course it rains on my shift." : "All quiet so far.", "respond" => "Tell me exactly what you saw.", "oddjob" => "Money is money.", "eatout" => "I'm starving.", "party" => "I love this song!", "beach" => "Now this is living.", "jog" => "One more set.", "explore" => "So this is " + p.At.Name + ".", "date" => "I brought you something.", "chat" => "There you are!", "confront" => "We need to talk.", "bench" => "My poor feet.", "break" => "Five minutes. I earned them.", "window" => Hour > 18 ? "Where is everyone going tonight?" : "Just looking.", "porch" => "Quiet street today.", _ => "" };
        string Topic(Citizen p)
        {
            News n = null; foreach (var x in p.Heard) if (Now - x.At < 48 && (n == null || Math.Abs(x.Weight) > Math.Abs(n.Weight))) n = x; if (n != null && rng.Chance(.65f)) return n.About == Citizen.PlayerId ? "That courier? " + n.Text : "Did you hear? " + n.Text;
            if (p.Money < 60) return "Rent is killing me."; if (p.Fatigue > .7f) return "I barely slept."; if (Raining) return "This rain won't stop."; if (p.Diary.Count > 0 && rng.Chance(.6f)) { var d = p.Diary[p.Diary.Count - 1]; return d.Length > 7 ? d.Substring(7) + "." : d; } return p.GoalLine();
        }
        /// <summary>Une phrase de circonstance, tirée de ce que la personne sait, vit ou ressent.</summary>
        public string Line(Citizen p, bool replying)
        {
            var o = p.MetBy >= 0 ? Person(p.MetBy) : p.Doing != null && p.Doing.Place is Place.Friend or Place.Partner or Place.Rival ? Person(p.With) : null; if (replying && o != null) return Answer(p, o); if (o != null || p.Now == Activity.Socialize) return Topic(p);
            string t = p.Doing != null && !p.Travelling ? Opening(p) : ""; if (t != "" && rng.Chance(.4f)) return t; if (p.Hunger > .7f) return "I need to eat something."; if (p.Fatigue > .75f) return "So tired..."; if (p.Travelling && p.Heading != null && rng.Chance(.6f)) return p.Want == Want.Duty ? "I'm going to be late." : "Now, where is " + p.Heading.Name + "?"; return Topic(p);
        }
        string Answer(Citizen p, Citizen o) => p.OpinionOf(o.Id) > .6f ? rng.Pick(new[] { "Ha! Tell me more.", "I'm happy for you.", "Same time tomorrow?" }) : p.Traits.Warmth > .5f ? rng.Pick(new[] { "Really? No way.", "That sounds nice.", "You should be careful." }) : rng.Pick(new[] { "Hm.", "If you say so.", "Anyway." });

        // ---- Le joueur --------------------------------------------------------------------
        /// <summary>Un danger proche : ceux qui le voient abandonnent leur plan.</summary>
        public void Alarm(P2 where, float radius) { foreach (var p in People) if ((p.Outside || p.Travelling && !p.Driving) && P2.Distance(p.Position, where) < radius) { p.Fear = 1.2f - p.Traits.Courage * .7f; p.Learn(p.At, -.5f); } }
        /// <summary>Les témoins se souviennent. Renvoie le nombre de témoins qui appelleraient la police.</summary>
        public int Witness(P2 where, float radius, MemoryKind kind, float now)
        {
            int callers = 0; foreach (var p in People) { if (!p.Travelling && !p.Embodied && !p.Outside || P2.Distance(p.Position, where) > radius) continue; p.Remember(kind, Citizen.PlayerId, now); if (p.Traits.Lawful + p.Traits.Courage * .5f > .55f) callers++; } return callers;
        }

        public List<CitizenSave> Export() { var l = new List<CitizenSave>(People.Count); foreach (var p in People) l.Add(new CitizenSave { Id = p.Id, Partner = p.Partner, Home = p.Home.Id, Work = p.Work.Id, Money = (int)p.Money, Outfit = p.Look, Car = p.HasCar, Skill = p.Skill, Opinion = p.OpinionOf(Citizen.PlayerId), Arrests = p.Arrests }); return l; }
        /// <summary>Reprend la vie des habitants. Toute ligne incohérente est ignorée.</summary>
        public void Import(List<CitizenSave> l)
        {
            if (l == null || l.Count != People.Count) return; for (int i = 0; i < l.Count; i++) { var s = l[i]; if (s == null || s.Id != i || s.Home < 0 || s.Home >= city.Lots.Count || s.Work < 0 || s.Work >= city.Lots.Count) return; }
            foreach (var s in l) { var p = People[s.Id]; p.Partner = s.Partner >= 0 && s.Partner < l.Count && l[s.Partner].Partner == s.Id ? s.Partner : -1; p.Home = p.At = city.Lots[s.Home]; if (p.Work.Id != s.Work && p.Job != Job.Retired && p.Job != Job.Officer) { p.Work = city.Lots[s.Work]; p.Job = p.Work.Open ? p.Job : JobFor(p.Work.Kind); } p.Money = Math.Max(0, s.Money); p.Look = Math.Max(0, s.Outfit); p.HasCar = s.Car; p.Skill = float.IsNaN(s.Skill) ? 0 : Math.Max(0, Math.Min(1, s.Skill)); p.Arrests = Math.Max(0, s.Arrests); if (Math.Abs(s.Opinion) > .001f) p.Relations[Citizen.PlayerId] = Math.Max(-1, Math.Min(1, s.Opinion)); }
        }
    }
}
