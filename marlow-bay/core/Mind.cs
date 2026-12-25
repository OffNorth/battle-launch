using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Ce qu'un habitant peut rendre vrai par ses actes. Le planificateur cherche un chemin entre ces faits.</summary>
    [Flags]
    public enum Fact { None = 0, Cash = 1, Food = 2, Gift = 4, Fed = 8, Rested = 16, Social = 32, Fun = 64, Fit = 128, Worked = 256, Healthy = 512, Reported = 1024, Avenged = 2048, Wheels = 4096, Loved = 8192, Skilled = 16384, Savings = 32768, Stocked = 65536, Explored = 131072, Handled = 262144 }

    public enum Place { Home, Work, Restaurant, Grocer, Boutique, Club, Green, Clinic, Station, Dealer, Friend, Partner, Rival, School, Gym, Cinema, Beach, Faraway, Crowd, LowStock, Doorstep, Beat, Incident, Docks, Window }

    public enum Want { Rest, Eat, Duty, Money, Company, Fun, Fitness, Skill, Discover, Heal, Report, Revenge, Love, Car, Pantry, Respond }

    /// <summary>Un acte possible : où, à quelles conditions, avec quels effets, et combien il « coûte » à cette personne.</summary>
    public sealed class Act
    {
        public string Id, Doing, Plan; public Place Place; public Fact Pre, Add, Del; public float Hours, Price; public Activity Kind; public bool Outside;
        /// <summary>Coût propre à la personne ; l'infini rend l'acte impossible pour elle.</summary>
        public Func<Citizen, Society, float> Effort;
        public const float Never = float.PositiveInfinity;

        static Act A(string id, Place at, Fact pre, Fact add, float hours, float price, Activity kind, bool outside, string doing, string plan, Func<Citizen, Society, float> effort = null, Fact del = Fact.None) =>
            new Act { Id = id, Place = at, Pre = pre, Add = add, Del = del, Hours = hours, Price = price, Kind = kind, Outside = outside, Doing = doing, Plan = plan, Effort = effort ?? ((p, s) => 0) };
        static float If(bool ok, float cost = 0) => ok ? cost : Never;
        static float Rain(Society s) => s.Raining ? 2.5f : 0;

        public static readonly Act[] All =
        {
            // Travail : le poste habituel, ou une tournée propre au métier.
            A("work", Place.Work, 0, Fact.Worked | Fact.Cash, 3, 0, Activity.Work, false, "working at {0}", "get to work at {0}", (p, s) => If(p.WorksAt(s.Hour) && p.Job != Job.Officer && p.Job != Job.Courier, p.Hauls ? 2 : 0)),
            A("haul", Place.LowStock, 0, Fact.Worked | Fact.Cash, .5f, 0, Activity.Work, true, "unloading crates at {0}", "restock {0}", (p, s) => If(p.WorksAt(s.Hour) && p.Hauls)),
            A("parcel", Place.Doorstep, 0, Fact.Worked | Fact.Cash, .25f, 0, Activity.Work, true, "dropping a parcel at {0}", "deliver a parcel to {0}", (p, s) => If(p.WorksAt(s.Hour) && p.Job == Job.Courier)),
            A("patrol", Place.Beat, 0, Fact.Worked | Fact.Cash, .5f, 0, Activity.Work, true, "keeping an eye on {0}", "walk the beat near {0}", (p, s) => If(p.WorksAt(s.Hour) && p.Job == Job.Officer)),
            A("respond", Place.Incident, 0, Fact.Handled | Fact.Worked, .3f, 0, Activity.Work, true, "questioning witnesses at {0}", "answer the call at {0}", (p, s) => If(p.WorksAt(s.Hour) && p.Job == Job.Officer)),
            // Argent, honnêtement ou non.
            A("oddjob", Place.Docks, 0, Fact.Cash, 2.5f, -45, Activity.Work, true, "stacking crates for day pay at {0}", "earn day pay at {0}", (p, s) => If(p.Age < 70 && s.Hour > 6 && s.Hour < 21, 4 + p.Fatigue * 3)),
            A("borrow", Place.Friend, 0, Fact.Cash, .3f, 0, Activity.Socialize, true, "asking a friend for a loan at {0}", "borrow money from a friend", (p, s) => If(p.Debt < 60, 8 + p.Traits.Thrift * 3)),
            A("steal", Place.Crowd, 0, Fact.Cash, .3f, 0, Activity.Crime, true, "watching people's pockets near {0}", "lift a wallet near {0}", (p, s) => If(p.Traits.Lawful < .3f && p.Age < 60, 1.5f + p.Traits.Lawful * 14 + s.HeatNear(p.Position) * 3 + p.Arrests * 1.5f)),
            // Manger.
            A("cook", Place.Home, Fact.Food, Fact.Fed, .6f, 0, Activity.Eat, false, "cooking at home", "cook at home", null, Fact.Food),
            A("eatout", Place.Restaurant, Fact.Cash, Fact.Fed, .7f, 14, Activity.Eat, true, "eating at {0}", "grab a bite at {0}", (p, s) => p.Traits.Thrift * 2),
            A("groceries", Place.Grocer, Fact.Cash, Fact.Food | Fact.Stocked, .4f, 18, Activity.Shop, false, "buying groceries at {0}", "buy groceries at {0}"),
            // Dormir, se soigner.
            A("sleep", Place.Home, 0, Fact.Rested, 6, 0, Activity.Sleep, false, "sleeping", "go home to bed"),
            A("bench", Place.Green, 0, Fact.Rested, 1.2f, 0, Activity.Relax, true, "dozing on a bench at {0}", "rest on a bench at {0}", (p, s) => (s.Hour > 11 && s.Hour < 17 && p.Age > 60 ? 0 : 9) + Rain(s)),
            A("clinic", Place.Clinic, Fact.Cash, Fact.Healthy, 1, 40, Activity.Heal, false, "seeing a nurse at {0}", "get treated at {0}"),
            A("recover", Place.Home, 0, Fact.Healthy, 5, 0, Activity.Relax, false, "resting an injury at home", "rest up at home", (p, s) => 2),
            // Les autres.
            A("chat", Place.Friend, 0, Fact.Social, .5f, 0, Activity.Socialize, true, "catching up with a friend at {0}", "see a friend at {0}"),
            A("mingle", Place.Green, 0, Fact.Social, .7f, 0, Activity.Socialize, true, "talking to strangers at {0}", "meet people at {0}", (p, s) => 1.5f - p.Traits.Outgoing * 2 + 1 + Rain(s)),
            A("gift", Place.Boutique, Fact.Cash, Fact.Gift, .4f, 30, Activity.Shop, false, "choosing a gift at {0}", "pick a gift at {0}", (p, s) => p.Traits.Thrift),
            A("date", Place.Partner, Fact.Gift, Fact.Loved | Fact.Social, 1, 0, Activity.Socialize, true, "on a date at {0}", "surprise their partner", (p, s) => If(p.Partner >= 0), Fact.Gift),
            A("visit", Place.Partner, 0, Fact.Social | Fact.Loved, .6f, 0, Activity.Socialize, true, "spending time with their partner at {0}", "find their partner", (p, s) => If(p.Partner >= 0 && p.Longing < .65f, 2)),
            // S'amuser, se dépenser, apprendre, découvrir.
            A("party", Place.Club, Fact.Cash, Fact.Fun | Fact.Social, 1.5f, 25, Activity.Party, true, "dancing at {0}", "go dancing at {0}", (p, s) => If((s.Hour > 18 || s.Hour < 3) && p.Age < 60, s.Owl(p) ? -2 : .5f - p.Traits.Outgoing * 3)),
            A("movie", Place.Cinema, Fact.Cash, Fact.Fun, 1.5f, 12, Activity.Relax, false, "watching a film at {0}", "catch a film at {0}", (p, s) => s.Raining ? -1 : 0),
            A("telly", Place.Home, 0, Fact.Fun, 1, 0, Activity.Relax, false, "unwinding at home", "unwind at home", (p, s) => s.Owl(p) ? 9 : s.Hour > 20 || s.Hour < 6 ? 0 : 2.5f),
            A("shopping", Place.Boutique, Fact.Cash, Fact.Fun, .7f, 45, Activity.Shop, false, "trying on clothes at {0}", "buy new clothes at {0}", (p, s) => p.Traits.Thrift * 6 - 2),
            A("stroll", Place.Green, 0, Fact.Fun, .8f, 0, Activity.Stroll, true, "enjoying the air at {0}", "take a walk to {0}", (p, s) => If(s.Hour > 6 && s.Hour < 22, .5f + Rain(s))),
            A("window", Place.Window, 0, Fact.Fun, .45f, 0, Activity.Stroll, true, "looking around outside {0}", "wander over to {0}", (p, s) => If(s.Hour > 7 || s.Hour < 1.5f, (s.Hour > 19 || s.Hour < 1.5f ? -.2f - p.Traits.Outgoing * 2.4f : .8f) + Rain(s))),
            A("porch", Place.Home, 0, Fact.Fun, .5f, 0, Activity.Relax, true, "getting some air outside home", "get some air outside", (p, s) => If(s.Hour > 6.5f && s.Hour < 22, 1.4f + p.Traits.Outgoing - p.Age * .012f + Rain(s))),
            A("break", Place.Work, 0, 0, .18f, 0, Activity.Relax, true, "taking a break outside {0}", "step out for a break"),
            A("beach", Place.Beach, 0, Fact.Fun, 1.5f, 0, Activity.Stroll, true, "lying on the sand at {0}", "spend time on {0}", (p, s) => If(s.Hour > 8 && s.Hour < 20 && !s.Raining, -1.5f)),
            A("jog", Place.Green, 0, Fact.Fit, .8f, 0, Activity.Exercise, true, "working out at {0}", "jog to {0}", (p, s) => 1 + Rain(s)),
            A("gym", Place.Gym, Fact.Cash, Fact.Fit, 1, 10, Activity.Exercise, false, "lifting weights at {0}", "train at {0}"),
            A("study", Place.School, 0, Fact.Skilled, 2, 0, Activity.Study, false, "studying at {0}", "study at {0}", (p, s) => If(s.Hour > 7 && s.Hour < 21)),
            A("explore", Place.Faraway, 0, Fact.Explored | Fact.Fun, .5f, 0, Activity.Stroll, true, "seeing {0} for the first time", "discover {0}", (p, s) => 1 + Rain(s)),
            A("buycar", Place.Dealer, Fact.Savings, Fact.Wheels, .5f, 700, Activity.Shop, false, "signing for a car at {0}", "buy a car at {0}", null, Fact.Savings),
            // Justice et rancune.
            A("report", Place.Station, 0, Fact.Reported, .4f, 0, Activity.Errand, false, "giving a statement at {0}", "tell the constables at {0}"),
            A("confront", Place.Rival, 0, Fact.Avenged, .3f, 0, Activity.Socialize, true, "having it out with someone at {0}", "settle a score", (p, s) => 2 - p.Traits.Courage * 2)
        };

        public static Act Of(string id) { foreach (var a in All) if (a.Id == id) return a; return null; }
    }

    /// <summary>
    /// Planificateur : recherche du plan le moins coûteux (Dijkstra sur les faits et les lieux) entre la situation présente et un but.
    /// Exemple : but « Loved » sans argent ni cadeau : travailler, acheter un cadeau, rejoindre son partenaire.
    /// </summary>
    public sealed class Planner
    {
        struct Node { public Fact Has; public Lot At; public float Cost; public int Parent; public Act Act; public bool Closed; public int Depth; }
        readonly List<Node> nodes = new List<Node>(); readonly Dictionary<Place, Lot> spots = new Dictionary<Place, Lot>(); readonly float[] effort = new float[Act.All.Length];
        public const int MaxDepth = 4, MaxNodes = 260; public int LastExpanded { get; private set; }

        public bool Find(Citizen p, Society s, Fact have, Fact goal, List<(Act act, Lot at)> plan)
        {
            plan.Clear(); nodes.Clear(); spots.Clear(); LastExpanded = 0;
            for (int i = 0; i < effort.Length; i++) { float e = Act.All[i].Effort(p, s); effort[i] = float.IsPositiveInfinity(e) ? e : Math.Max(0, 1 + e + s.Noise() * .8f); }
            nodes.Add(new Node { Has = have, At = p.At, Parent = -1 });
            while (true)
            {
                int cur = -1; for (int i = 0; i < nodes.Count; i++) if (!nodes[i].Closed && (cur < 0 || nodes[i].Cost < nodes[cur].Cost)) cur = i; if (cur < 0) return false;
                var n = nodes[cur]; n.Closed = true; nodes[cur] = n; LastExpanded++;
                if ((n.Has & goal) == goal) { for (int i = cur; nodes[i].Parent >= 0; i = nodes[i].Parent) plan.Insert(0, (nodes[i].Act, nodes[i].At)); return true; }
                if (n.Depth >= MaxDepth || nodes.Count >= MaxNodes) continue;
                for (int i = 0; i < effort.Length; i++)
                {
                    var a = Act.All[i]; if (float.IsPositiveInfinity(effort[i]) || (n.Has & a.Pre) != a.Pre || (a.Add & ~n.Has) == 0) continue;
                    // N'explore que les actes utiles : le but, ou une condition d'un autre acte.
                    if ((a.Add & (goal | Fact.Cash | Fact.Food | Fact.Gift)) == 0) continue;
                    if (!spots.TryGetValue(a.Place, out var at)) spots[a.Place] = at = s.Resolve(p, a.Place); if (at == null) continue;
                    float cost = n.Cost + effort[i] + a.Hours * .5f + Math.Max(0, a.Price) * (.02f + p.Traits.Thrift * .06f) + s.TravelHours(p, n.At, at) * 1.6f - p.Liking(at) * 1.2f; cost = Math.Max(n.Cost + .05f, cost);
                    var has = (n.Has | a.Add) & ~a.Del; int same = -1; for (int k = 0; k < nodes.Count; k++) if (nodes[k].Has == has && nodes[k].At == at) { same = k; break; }
                    if (same >= 0) { if (!nodes[same].Closed && cost < nodes[same].Cost) nodes[same] = new Node { Has = has, At = at, Cost = cost, Parent = cur, Act = a, Depth = n.Depth + 1 }; continue; }
                    nodes.Add(new Node { Has = has, At = at, Cost = cost, Parent = cur, Act = a, Depth = n.Depth + 1 });
                }
            }
        }
    }
}
