using System;
using System.Collections.Generic;
using System.Linq;
using MarlowBay.Core;

/// <summary>Contrats et arbitre : chaque genre se construit, se gagne honnêtement, et ne se triche pas.</summary>
static class JobTests
{
    static void Is(bool ok, string why) { if (!ok) throw new Exception(why); }
    static int Cat(string id) => Array.FindIndex(Catalog.Vehicles, v => v.Id == id) + 1;
    static Snap At(P2 p, float y, float v, int car, Mark3 marks = Mark3.None, float carHealth = 100, float health = 100) => new Snap { X = p.X, Z = -p.Z, Y = y, Speed = v, Car = car, Marks = marks, CarHealth = carHealth, Health = health, Qw = 1 };
    /// <summary>Joue la partie proprement : chacun roule en ligne droite à 30 m/s vers ce que son rôle demande.</summary>
    public static Match Play(Contract k, int n, Func<int, float> pace = null, Action<Match, double> twist = null, uint run = 7)
    {
        var l = new List<Member>(); for (int i = 0; i < n; i++) l.Add(new Member { Id = i + 1, Role = i % 5, Team = i % 2, Nick = i }); var m = new Match(k, l, run, 3); var pos = l.Select((x, i) => k.Meet + new P2(3 * i, 5)).ToArray(); double t = 0;
        for (int step = 0; step < 60 * 60 * 10 && !m.Over; step++)
        {
            t += .1; twist?.Invoke(m, t); if (m.Over) break; for (int i = 0; i < n; i++)
            {
                var me = l[i]; if (me.Gone) continue; var s = m.Now; Goal g = null; if (s.Versus) g = s.Goals[0]; else { for (int q = 0; q < s.Goals.Count; q++) { var x = s.Goals[q]; bool done = m.Got[q] >= (x.Kind is Do.Reach or Do.Bring ? .999f : x.Need); bool mine = x.Role < 0 || x.Role == me.Role || !l.Any(o => !o.Gone && o.Role == x.Role); if (!done && mine && (g == null || x.Role == me.Role)) g = x; } g ??= s.Goals.FirstOrDefault(x => x.Each) ?? s.Goals[0]; }
                float v = (pace?.Invoke(i) ?? 30); var to = g.At; if (g.Kind == Do.Race) to = g.Gates[Match.Gate(g, me.Passed)]; if (g.Kind == Do.Evade) to = g.At + new P2(600 + 10 * i, 0); if (g.Kind == Do.Drift) to = g.At + new P2((float)Math.Sin(t * .4 + i) * 60, (float)Math.Cos(t * .4 + i) * 60); if (g.Kind == Do.Work && g.Role < 0 && !g.Inside) { int c = s.Goals.Count; for (int q = 0; q < c; q++) { int e = (q + i) % c; if (m.Got[e] < s.Goals[e].Need) { to = s.Goals[e].At; break; } } }
                if (s.Grid && m.State == Run.Count && g.Gates != null) pos[i] = g.Gates[0] + new P2(3 * i, 0); /* le jeu replace chacun sur la grille */ var d = to - pos[i]; float far = d.Length; bool there = far < 1 && m.State == Run.Go; if (m.State == Run.Go || !s.Grid) pos[i] = far < v * .1f ? to : pos[i] + d * (v * .1f / far); bool inside = g.Inside; bool foot = g.Kind is Do.Work or Do.Take; var mark = Mark3.None; if (inside) mark |= Mark3.Indoors; if (foot && there) mark |= Mark3.Working; m.Move(i + 1, At(pos[i], inside ? g.Y : 5, there && g.Kind != Do.Drift ? 0 : v, foot ? 0 : Cat(g.Car ?? "kestrel"), mark), t); if (g.Kind == Do.Drift) m.Score(i + 1, (float)(me.Points + 200 * (i + 1) * .1));
            }
            if (step % 2 == 0) m.Tick(t);
        }
        return m;
    }
    public static void All(City city, Action<string, Action> test)
    {
        test("contrats : chaque genre, difficulté et approche se construit et se gagne", () =>
        {
            foreach (var info in Contract.All) for (int level = 0; level < 4; level++)
            {
                int way = level % 3; var k = Contract.Make(city, info.Id, 11 + level * 7, level, way); var same = Contract.Make(city, info.Id, 11 + level * 7, level, way); Is(k.Stages.Count == same.Stages.Count && k.Meet.X == same.Meet.X && k.Stages[^1].Goals[0].At.X == same.Stages[^1].Goals[0].At.X, info.Name + " change d'un appareil à l'autre"); foreach (var s in k.Stages) foreach (var g in s.Goals) Is(g.Text != "" && float.IsFinite(g.At.X + g.At.Z) && (g.Gates == null || g.Gates.Length > 2), info.Name + " objectif vide");
                int n = Math.Max(2, info.Best); var m = Play(k, n); Is(m.State == Run.Won, $"{info.Name} {level} : {m.State} étape {m.Stage}/{k.Stages.Count} {m.Why} [{string.Join(" ", m.Got)}]"); var pay = m.People.Select(p => m.For(p, 9)).ToList(); Is(pay.All(p => p.Money >= 0 && p.Xp > 0) && pay.Sum(p => p.Money) > 500, info.Name + " paye mal"); Is(pay.Select(p => p.Id).Distinct().Count() == n, "récompenses au même numéro");
            }
        });
        test("contrats : chaque rôle a quelque chose à faire dans un braquage", () => { foreach (var g in new[] { Gig.Bank, Gig.Casino }) for (int way = 0; way < 3; way++) { var k = Contract.Make(city, g, 3, 1, way); foreach (int role in new[] { 0, 1, 2 }) Is(k.Stages.Any(s => s.Goals.Any(o => o.Role == role)), $"{g} {way} : rôle {role} inutile"); Is(k.Stages.Any(s => s.Goals.Any(o => o.Kind == Do.Take)), "rien à prendre"); } });
        test("arbitre : téléportation, points inventés, travail à distance refusés", () =>
        {
            var k = Contract.Make(city, Gig.Sprint, 5, 1, 0); var l = new List<Member> { new Member { Id = 1 }, new Member { Id = 2 } }; var m = new Match(k, l); double t = 0; for (; t < 6; t += .1) { m.Move(1, At(k.Meet, 5, 0, 1), t); m.Move(2, At(k.Meet, 5, 0, 1), t); m.Tick(t); } Is(m.State == Run.Go, "départ"); foreach (var g in k.Stages[0].Goals[0].Gates) { t += .1; m.Move(1, At(g, 5, 60, 1), t); m.Tick(t); } Is(l[0].Passed < 2 && l[0].Done < 0, "course gagnée en se téléportant : " + l[0].Passed);
            k = Contract.Make(city, Gig.DriftJam, 5, 1, 0); l = new List<Member> { new Member { Id = 1 }, new Member { Id = 2 } }; m = new Match(k, l); for (t = 0; t < 14; t += .1) { m.Move(1, At(k.Meet, 5, 0, 1), t); m.Move(2, At(k.Meet + new P2(500, 0), 5, 30, 1), t); m.Score(1, 1e9f); m.Score(2, 1e9f); m.Score(1, float.NaN); m.Tick(t); } Is(l[0].Points == 0 && l[1].Points == 0, $"points inventés {l[0].Points} {l[1].Points}");
            k = Contract.Make(city, Gig.Bank, 5, 1, 0); l = new List<Member> { new Member { Id = 1, Role = 2 } }; m = new Match(k, l); for (t = 0; t < 30; t += .1) { m.Move(1, At(k.Meet, 5, 0, 1), t); m.Tick(t); } Is(m.Stage == 1, "rendez-vous " + m.Stage); for (; t < 60; t += .1) { m.Move(1, At(k.Stages[1].Goals[0].At, 5, 0, 0, Mark3.Working), t); m.Tick(t); } Is(m.Got[0] == 0, "alarme coupée depuis la rue");
        });
        test("touge : montée, descente, belle seulement à égalité, le plus rapide gagne", () =>
        {
            var k = Contract.Make(city, Gig.Touge, 5, 1, 0); Is(k.Night && k.Stages.Count == 3 && k.Stages[2].Decider && k.Title.Contains("Raven Pass"), k.Title); foreach (var s in k.Stages) { var g = s.Goals[0]; Is(g.Road != null && g.Gates.Length > 25, "portes " + g.Gates.Length); for (int i = 1; i < g.Gates.Length; i++) Is(g.Road.Project(g.Gates[i], out _, out _) < 1 && P2.Distance(g.Gates[i - 1], g.Gates[i]) < 50, "porte " + i); } Is(P2.Distance(k.Stages[0].Goals[0].Gates[^1], k.Stages[1].Goals[0].Gates[0]) < 130, "la descente repart du sommet");
            var m = Play(k, 2, i => i == 1 ? 33 : 26); Is(m.State == Run.Won && m.Stage == 1 && m.For(m.People[1], 3).Rank == 1 && m.For(m.People[0], 3).Rank == 2, $"deux manches gagnées : étape {m.Stage}, {m.Why}");
            Match now = null; m = Play(k, 2, i => now == null || now.Stage == 0 ? (i == 0 ? 33 : 26) : i == 1 ? 34 : 26, (x, t) => now = x); Is(m.State == Run.Won && m.Stage == 2 && m.For(m.People[1], 3).Rank == 1, $"une partout : étape {m.Stage}, " + string.Join(" ", m.People.Select(p => $"[{p.Id} coupe {p.Cup} rang {p.Rank} temps {p.Done:0.0} somme {p.Sum:0.0} prix {m.For(p, 3).Rank}]")));
        });
        test("arbitre : cargaison perdue, équipe à terre, départ d'un joueur", () =>
        {
            var k = Contract.Make(city, Gig.Convoy, 4, 1, 0); var m = Play(k, 3, null, (x, t) => { if (x.Stage == 1 && x.Clock > 8) { x.Move(2, At(k.Meet, 5, 5, Cat("mule"), Mark3.None, 5), t); x.Tick(t); } }); Is(m.State == Run.Lost && m.Why.Contains("truck"), m.State + " " + m.Why);
            k = Contract.Make(city, Gig.Escape, 4, 3, 0); m = Play(k, 2, null, (x, t) => { if (x.State == Run.Go && (int)(t * 10) % 20 < 10) x.Move(1, At(k.Meet, 5, 0, 0, Mark3.None, 100, 0), t); else if (x.State == Run.Go) x.Move(1, At(k.Meet, 5, 0, 0), t); }); Is(m.State == Run.Lost && m.Falls > k.Lives, m.State + " " + m.Falls);
            k = Contract.Make(city, Gig.Bank, 4, 0, 0); m = Play(k, 4, null, (x, t) => { if (x.Stage == 2) { x.People[2].Gone = true; } }); Is(m.State == Run.Won && m.For(m.People[0], 1).Money > 0, "le départ d'un joueur bloque l'équipe : " + m.State + " " + m.Stage);
        });
        test("arbitre : parts choisies, état relu à l'identique", () =>
        {
            var k = Contract.Make(city, Gig.Bank, 8, 1, 1); var m = Play(k, 4, null, (x, t) => { x.People[0].Share = 200; x.People[1].Share = 0; }); int a = m.For(m.People[0], 1).Money, b = m.For(m.People[1], 1).Money, c = m.For(m.People[2], 1).Money; Is(b == 0 && a > c * 1.5f, $"{a} {b} {c}"); var o = new Match(k, new List<Member>()); var d = m.Pack(); Is(d.Length < 390, d.Length + " octets"); var u = new Unpacker(d); Is(o.Read(ref u) && o.State == m.State && o.Stage == m.Stage && o.People.Count == 4 && o.People[2].Role == 2, "relecture"); for (int n = 0; n < d.Length; n += 3) { u = new Unpacker(d.AsSpan(0, n)); Is(!o.Read(ref u), "tronqué à " + n); }
            var pz = m.For(m.People[0], 77); var up = new Unpacker(pz.Pack()); Is(Prize.Read(ref up, out var q) && q.Money == pz.Money && q.Id == pz.Id && q.Day == 77 && q.Won && q.Crew, "récompense");
        });
    }
}
