using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Un contrat en cours, vu de ce téléphone : montre les objectifs, fait travailler le personnage, déclenche l'alarme. L'arbitre (core/Match.cs)
    /// décide seul de l'avancement ; hors ligne il tourne ici, avec une équipe de personnages, en ligne il est sur le serveur.
    /// </summary>
    public sealed class Duty
    {
        readonly Game g; public readonly Match M; public readonly int Me; public readonly bool Local; public readonly List<Bot> Crew = new(); double t; int turn = -1; Run state = (Run)9; public bool Working { get; private set; } int job = -1; bool wasIn, alarm, over; float claim, bell, aimT; P2? aim; readonly HashSet<int> given = new(); int solved = -1; AudioStreamPlayer siren; public Action<Prize> Paid; /// <summary>Appelé quand l'argent est pris ; indulgence due au repérage ; voiture cachée.</summary>
        public Action Hit; public int Ease; public bool Fast;
        public Contract Job => M.Job; public Lot Lot => Job.Lot; public Member Mine => M.Find(Me) ?? new Member { Id = Me }; public bool Over => over;
        /// <summary>En grille : la voiture attend le départ.</summary>
        public bool Hold => M.State == Run.Count && M.Now.Grid; public bool Racing => M.Now.Versus && !M.Over; public P2? Aim => aim;
        /// <summary>Messages vers l'arbitre lointain.</summary>
        public Action<int> SendKnack; public Action<float> SendScore;
        public Duty(Game g, Match m, int me, bool local) { this.g = g; M = m; Me = me; Local = local; }

        // ---- À chaque pas -------------------------------------------------------------------------------
        public void Tick(float dt)
        {
            if (over) return; t += dt; if (Local) { M.Move(Me, g.Online.Shown(), t); foreach (var b in Crew) b.Tick(this, dt, t); M.Tick(t); } else M.Drift(dt); if (M.State != state || M.Turn != turn) Turned(); if (over) return;
            bool inside = g.Inn.Active; if (wasIn && !inside && M.State == Run.Go && alarm && g.Ending == Game.Fate.None) Hue(); wasIn = inside; if (Local && g.Ending != Game.Fate.None) { M.Abort(g.Ending == Game.Fate.Busted ? "You were arrested." : "You were taken out of action."); return; }
            if (M.State == Run.Count) { int left = Mathf.CeilToInt(M.Left); if (left != (int)bell) { bell = left; if (left is > 0 and < 4 && M.Now.Grid) { g.Hud.Banner(left.ToString()); Sfx.Chime(); } } return; }
            if (Working) { var goal = job < M.Now.Goals.Count ? M.Now.Goals[job] : null; if (goal == null || M.Got[job] >= goal.Need || !At(goal) || g.Input.Move.Length() > .35f) Stop(); }
            if (M.Now.Goals[0].Kind == Do.Drift) { if (M.Left < .6f) g.Drift.Score.Bank(); float now = g.Drift.Score.Banked; if (((claim += dt) > .5f || M.Left < .4f) && now > 0) { claim = 0; if (Local) M.Score(Me, now); else SendScore?.Invoke(now); } } if ((aimT -= dt) <= 0) { aimT = .3f; aim = Where(); Close(M.Now.Goals[0].Road, 70); }
        }
        void Turned()
        {
            var was = state; bool first = state > Run.Lost, next = M.Turn != turn; int before = turn; state = M.State; turn = M.Turn; if (first && state == Run.Count) { g.Hud.Banner(Job.Title); if (Job.Night && (Local || g.Online.HostId == g.Online.Me)) Dusk(); if (M.Now.Grid) Line(); return; }
            // Entre deux manches : on annonce qui a gagné la précédente et l'on se replace sur la grille.
            if (state == Run.Count) { var won = M.People.Find(m => m.Rank == 1); var old = Job.Stages[M.Stage - 1]; g.Hud.Say((old.Line + (won != null && old.Goals[0].Kind == M.Now.Goals[0].Kind ? $" {NameOf(won)} {(won.Id == Me ? "take" : "takes")} round {M.Stage}." : "")).Trim()); Sfx.Chime(); Stop(); bell = 0; aim = null; Line(); return; }
            if (state >= Run.Won) { Finish(); return; } if (state != Run.Go) return; if (!first && before >= 0 && next && M.Stage > 0) { string say = Job.Stages[M.Stage - 1].Line; if (say != "") g.Hud.Say(say); Sfx.Chime(); } Stop(); solved = -1; Puzzle.Now?.Leave(false); if (M.Now.Grid) { if (M.Stage > 0 && before >= 0 && was != Run.Count) Line(); g.Drift.Score.Reset(); g.Hud.Banner("GO!"); Sfx.Chime(); } else if (M.Stage == 0) g.Hud.Toast(Tell(0)); if (M.Stage > 0 && Job.Stages[M.Stage - 1].Goals[0].Kind == Do.Take) { Hit?.Invoke(); alarm = false; } if (M.Now.Alarm && !alarm) { alarm = true; Hue(); } if (!M.Now.Alarm) Quiet(); Gear(); aimT = 0;
        }
        /// <summary>Une course de nuit : l'horloge du monde avance jusqu'au soir (l'hôte la partage avec tous).</summary>
        void Dusk() { float h = g.Clock.Hour; if (h > 21 || h < 4) return; float ahead = (22 - h + 24) % 24; g.Clock.Advance(ahead); g.Society.Tick(g.Clock.Total, g.Society.People.Count); g.Online.Share(); }
        /// <summary>L'alerte est donnée : la police arrive, les clients se couchent.</summary>
        void Hue()
        {
            if (!Job.Info.Crew) return; for (int i = 0; i <= Job.Level / 2 - (Fast ? 1 : 0) || i == 0; i++) g.Law.Report(Job.Gig is Gig.Bank or Gig.Casino ? Crime.Robbery : Crime.EscapedArrest, g.Player.Pos, true, 0, g.Player.Car?.Id ?? -1); if (Lot != null && g.Inn.Active && g.Inn.Lot == Lot) { g.Inn.Now.Scare(600); if (siren == null) { siren = Sfx.Loop(g, Sfx.Bell); Sfx.Volume(siren, .3f); } g.Hud.Toast("The alarm is ringing."); }
        }
        void Quiet() { alarm = false; if (siren != null) { siren.QueueFree(); siren = null; } }
        /// <summary>Véhicules prêtés pour l'étape : chacun crée le sien.</summary>
        void Gear()
        {
            for (int i = 0; i < M.Now.Goals.Count; i++) { var goal = M.Now.Goals[i]; int key = M.Stage * 8 + i; if (goal.Car == null || goal.From == null || !M.Suits(goal, Mine) || !given.Add(key)) continue; var at = goal.From[Place % goal.From.Length]; var r = Map.Nearest(at, out float s, out float d); var v = g.Population.Spawn(goal.Car, Place, at, U.Yaw(r.Dir(s) * (d >= 0 ? 1 : -1))); v.BrakeInput = 1; v.Job = true; g.Population.Adopt(v); }
        }
        int Place => Math.Max(0, M.People.OrderBy(m => m.Id).ToList().FindIndex(m => m.Id == Me));
        /// <summary>Met la voiture sur la grille ; prête une voiture à qui n'en a pas.</summary>
        void Line()
        {
            var goal = M.Now.Goals[0]; if (goal.Kind == Do.Drift && P2.Distance(g.Player.Pos, goal.At) < goal.Radius && g.Player.Car is { CanSlide: true }) return; P2 a = goal.At, dir; if (goal.Gates != null) dir = goal.Gates[1] - a; else { Map.Minami.Project(a, out float s, out _); dir = Map.Minami.Dir(s); } dir *= 1 / Mathf.Max(.1f, dir.Length); int n = Place; var side = new P2(dir.Z, -dir.X); var at = a - dir * (6 + n / 2 * 7.5f) + side * (n % 2 == 0 ? -2.1f : 2.1f); if (goal.Road is { } hill) { float back = Map.RavenGrid - 6 - n / 2 * 7.5f; at = hill.At(back, n % 2 == 0 ? -1.9f : 1.9f); dir = hill.Dir(back); Close(hill, 0); } float yaw = U.Yaw(dir); g.Boarding.Clear(); if (g.Inn.Active) g.Inn.Leave(); g.World.LoadAround(at, 170); var v = g.Player.Car;
            if (v == null || !v.CanSlide) { if (v != null) g.Player.Exit(); v = g.Population.Spawn("kestrel", n, at, yaw); v.Job = true; g.Population.Adopt(v); g.Player.Enter(v); g.Hud.Toast("You were lent a car for this one."); } v.GlobalBasis = U.Lay(at, yaw, v.Spec.Length * .31f, v.Spec.Width * .4f); v.GlobalPosition = U.V(at, U.GroundY(at) + .08f); v.LinearVelocity = v.AngularVelocity = Vector3.Zero; v.ResetPhysicsInterpolation(); g.Cam.Interior = false; g.Cam.Snap(g.Player); g.Cam.Yaw = yaw;
        }

        /// <summary>Route fermée à la circulation, au-delà d'une distance (rien ne disparaît sous les yeux).</summary>
        void Close(Road r, float near) { if (r != null) g.Population.Sweep(r, g.Player.Pos, near, Array.Empty<Vehicle>()); }

        // ---- Objectifs --------------------------------------------------------------------------------
        public bool Done(int i) { var o = M.Now.Goals[i]; return M.Got[i] >= (o.Kind is Do.Reach or Do.Bring or Do.Race ? .999f : o.Need); } bool At(Goal o) => P2.Distance(g.Player.Pos, o.At) < o.Radius && g.Player.Car == null && o.Inside == g.Inn.Active && (!o.Inside || Mathf.Abs(g.Player.GlobalPosition.Y - o.Y) < 2.5f);
        int Here() { if (M.State != Run.Go || Working) return -1; int far = -1; for (int i = 0; i < M.Now.Goals.Count; i++) { var o = M.Now.Goals[i]; if (o.Kind is not (Do.Work or Do.Take) || Done(i) || !At(o)) continue; if (M.Suits(o, Mine)) return i; far = -2 - i; } return far; }
        /// <summary>Ce que propose le bouton d'action, null s'il n'y a rien à faire ici.</summary>
        public string Prompt() { int i = Here(); return i == -1 ? null : i < 0 ? null : M.Now.Goals[i].Kind == Do.Take ? "GRAB" : "WORK"; }
        public void Use()
        {
            int i = Here(); if (i < 0) return; var o = M.Now.Goals[i]; if (o.Puzzle != null && solved != i) { Puzzle.Open(g, o.Puzzle, Math.Max(0, Job.Level - Ease), o.Text, q => { solved = i; if (Local) M.Knack(Me, q); else SendKnack?.Invoke(q); if (M.State == Run.Go && i < M.Now.Goals.Count && M.Now.Goals[i] == o && At(o)) Begin(i); }); return; } Begin(i);
        }
        void Begin(int i) { job = i; Working = true; g.Player.Look.Act = M.Now.Goals[i].Kind == Do.Take ? "pick" : "use"; if (g.Inn.Active) g.Player.Look.Speed = 0; } void Stop() { if (!Working) return; Working = false; g.Player.Look.Act = null; }
        /// <summary>Lignes d'objectifs, avec leur avancement ; ce qui revient à un autre est grisé.</summary>
        public IEnumerable<(string text, float part, bool mine)> Lines() { for (int i = 0; i < M.Now.Goals.Count; i++) { var o = M.Now.Goals[i]; if (o.Kind is Do.Race or Do.Drift) continue; yield return (Tell(i), Done(i) ? 1 : M.Got[i] / (o.Kind is Do.Reach or Do.Bring ? 1 : o.Need), M.Suits(o, Mine)); } }
        string Tell(int i) { var o = M.Now.Goals[i]; string who = ""; if (o.Role >= 0 && !M.Suits(o, Mine)) { var m = M.People.Find(p => p.Role == o.Role && !p.Gone); if (m != null) who = NameOf(m) + ": "; } return who + o.Text; }
        public string NameOf(Member m) => m.Id == Me ? "You" : Crew.Find(b => b.M.Id == m.Id)?.Hand.Name ?? g.Online.Find(m.Id)?.Title ?? Nick.Of(m.Nick);
        /// <summary>Point de travail le plus proche, en position du monde, quand on est dans la pièce.</summary>
        public Vector3? Spot { get { if (!g.Inn.Active || M.State != Run.Go) return null; if (g.Inn.Lot != Lot) return null; Vector3? any = null; float best = 1e9f; for (int pass = 0; pass < 2 && any == null; pass++) for (int i = 0; i < M.Now.Goals.Count; i++) { var o = M.Now.Goals[i]; if (!o.Inside || Done(i) || pass == 0 && !M.Suits(o, Mine)) continue; float f = P2.Distance(o.At, g.Player.Pos); if (f < best) { best = f; any = U.V(o.At, o.Y); } } return any ?? (M.Now.Goals.Exists(o => o.Inside) ? null : g.Inn.Now.GlobalTransform * g.Inn.Now.Gate); } }
        P2? Where()
        {
            if (M.Over || M.State == Run.Count) return null; if (M.Now.Goals[0].Kind == Do.Race) return Mine.Done >= 0 ? null : M.Now.Goals[0].Gates[Match.Gate(M.Now.Goals[0], Mine.Passed)]; if (M.Now.Goals[0].Kind == Do.Drift) return P2.Distance(g.Player.Pos, M.Now.Goals[0].At) > 200 ? M.Now.Goals[0].At : null; P2? any = null; float best = 1e9f; for (int pass = 0; pass < 2 && any == null; pass++) for (int i = 0; i < M.Now.Goals.Count; i++) { var o = M.Now.Goals[i]; if (Done(i) || o.Kind == Do.Evade || pass == 0 && !M.Suits(o, Mine)) continue; float d = P2.Distance(g.Player.Pos, o.At); if (o.Kind == Do.Reach && d < o.Radius) continue; if (d < best) { best = d; any = o.Inside && !g.Inn.Active ? Lot.Door : o.At; } } return any;
        }

        // ---- Fin ------------------------------------------------------------------------------------------
        public void Leave(string why) { if (over) return; if (Local) M.Abort(why); Clear(); g.Hud.Banner(why); }
        void Finish() { bool won = M.State == Run.Won; if (won && Job.Stages[^1].Line != "") g.Hud.Say(Job.Stages[^1].Line); if (!won) g.Hud.Banner("Job failed. " + M.Why); for (int i = 0; i < 2; i++) g.LastWish[i] = M.Wish(i); if (Local) { var p = M.For(Mine, g.Clock.Day); Clear(); Paid?.Invoke(p); } else Clear(); }
        public void Clear() { over = true; Stop(); Quiet(); Puzzle.Now?.Leave(false); foreach (var b in Crew) b.Drop(); if (g.Duty == this) g.Duty = null; }

        /// <summary>Coéquipier joué par le jeu : il suit le joueur, prend son poste et travaille à son rythme.</summary>
        public sealed class Bot
        {
            public Member M; public Hire Hand; public Patron Body; Room room; int goal = -2; float wait; Vehicle car; readonly int skill; public Bot(Hire h, int id, int bonus = 0) { Hand = h; skill = Math.Min(3, h.Skill + bonus); M = new Member { Id = id, Role = (int)h.Role, Share = h.Cut, Bot = true }; }
            public void Tick(Duty d, float dt, double t)
            {
                var g = d.g; var me = g.Online.Shown(); me.RideOf = me.Car > 0 ? d.Me : 0; me.Car = 0; me.Health = 100; me.Marks &= Mark3.Indoors; var s = me; var now = d.M.Now; bool inside = g.Inn.Active && g.Inn.Lot == d.Lot;
                if (inside) { if (room != g.Inn.Now) { room = g.Inn.Now; Body = Patron.Create(room, null, Hand.Look, null); Body.Crew = true; Body.Position = room.Gate + new Vector3((M.Id % 2 == 0 ? .8f : -.8f), 0, -.4f * M.Id); Body.ResetPhysicsInterpolation(); room.People.Add(Body); goal = -2; } Work(d, dt); s.X = Body.GlobalPosition.X; s.Y = Body.GlobalPosition.Y; s.Z = Body.GlobalPosition.Z; s.Speed = 0; s.RideOf = 0; s.Marks = Mark3.Indoors | (busy ? Mark3.Working : 0); } else { room = null; Body = null; busy = false; }
                // Le chauffeur gare la voiture devant la porte dès le rendez-vous.
                if (Hand.Role == Core.Role.Driver && d.M.Stage == 0 && d.M.State == Run.Go) { var b = now.Goals.Find(o => o.Kind == Do.Bring); if (b != null) { if (car == null) { var l = d.Lot; car = g.Population.Spawn(d.Fast || Hand.Skill > 2 ? "vesper" : Hand.Skill > 1 ? "kestrel" : "regent", 1, l.Stop, U.Yaw(l.Road.Dir(l.S) * l.Side)); car.Job = true; car.BrakeInput = 1; g.Population.Adopt(car); g.Hud.Toast(Hand.Name + ": \"Car's outside. Don't be long.\""); } s.X = car.GlobalPosition.X; s.Z = car.GlobalPosition.Z; s.Y = car.GlobalPosition.Y; s.Car = Array.IndexOf(Catalog.Vehicles, car.Stock) + 1; s.CarHealth = 100; s.Speed = 0; s.RideOf = 0; } } d.M.Move(M.Id, s, t);
            }
            bool busy; void Work(Duty d, float dt)
            {
                var m = d.M; int pick = -1; if (m.State == Run.Go) for (int i = 0; i < m.Now.Goals.Count; i++) { var o = m.Now.Goals[i]; if (o.Inside && !d.Done(i) && (o.Role == M.Role || o.Role < 0)) pick = i; } int key = pick < 0 ? -1 : m.Stage * 8 + pick; if (key != goal) { goal = key; busy = false; Body.Look.Act = null; if (pick >= 0) { var o = m.Now.Goals[pick]; var p = room.ToLocal(U.V(o.At, o.Y)); p.X += o.Kind == Do.Take ? (M.Id % 3 - 1) * .8f : 0; p.Y = 0; float lane = d.Job.Gig == Gig.Bank && (p.Z < -3 || Body.Position.Z < -3) ? 4.2f : 0; Body.Go(new Vector3(lane, 0, Body.Position.Z), new Vector3(lane, 0, p.Z), p); wait = 3.2f - skill * .8f; m.Knack(M.Id, skill); } }
                if (pick >= 0 && Body.Idle && !busy && (wait -= dt) <= 0) { busy = true; Body.Look.Act = m.Now.Goals[pick].Kind == Do.Take ? "pick" : "use"; }
            }
            public void Drop() { if (Body != null && GodotObject.IsInstanceValid(Body)) Body.Leaving = true; Body = null; if (car != null && GodotObject.IsInstanceValid(car) && !car.PlayerDriven) { var c = car; g2?.Later(40, () => { if (!c.PlayerDriven) { g2.Population.Loose.Remove(c); c.QueueFree(); } }, c); } } Game g2 => Game.I;
        }
    }

    /// <summary>Petite épreuve d'adresse, purement imaginaire : aiguille à arrêter dans le vert, fils à relier par couleur, suite de touches à répéter.</summary>
    public sealed partial class Puzzle : Control
    {
        Game g; string kind; int level, miss, step, goal; Action<int> done; float a, spin = 1, arc, wide, flash, showT; readonly Rng rng = new((int)(Time.GetTicksUsec() & 0xFFFFF)); int[] right, link; int held = -1, lit = -1; readonly List<int> seq = new(); string title; bool ended; public static Puzzle Now { get; private set; } static readonly Color[] Tones = { new(.95f, .3f, .25f), new(.3f, .65f, 1), new(1, .8f, .25f), new(.35f, .9f, .5f), new(.85f, .45f, 1) };
        public static Puzzle Open(Game g, string kind, int level, string title, Action<int> done)
        {
            Now?.Leave(false); var p = new Puzzle { g = g, kind = kind, level = level, title = title, done = done, Name = "Puzzle", MouseFilter = MouseFilterEnum.Stop }; g.Hud.AddChild(p); p.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); Now = p; g.Hud.Cover(true); p.goal = kind == "dial" ? 3 : kind == "wires" ? 3 + Mathf.Min(2, level) : 4 + level / 2; p.right = new int[5]; p.link = new[] { -1, -1, -1, -1, -1 }; for (int i = 0; i < 5; i++) p.right[i] = i; for (int i = p.goal - 1; i > 0 && kind == "wires"; i--) { int j = p.rng.Range(0, i + 1); (p.right[i], p.right[j]) = (p.right[j], p.right[i]); } for (int i = 0; i < p.goal; i++) p.seq.Add(p.rng.Range(0, 9)); p.Next(); p.showT = -.6f; return p;
        }
        public void Leave(bool won) { if (Now != this) return; Now = null; g.Hud.Cover(false); QueueFree(); if (won) done?.Invoke(Mathf.Max(0, 3 - miss)); }
        void Next() { arc = rng.Range(0f, Mathf.Tau); wide = .62f - level * .09f - step * .06f; spin = (step % 2 == 0 ? 1 : -1) * (2.3f + level * .5f + step * .35f); }
        void Win() { if (ended) return; ended = true; Sfx.Chime(); flash = .35f; } void Miss() { miss++; flash = -.35f; Sfx.Flick(); }
        Vector2 Mid => Size / 2 + new Vector2(0, 40); Vector2 Pad(int i) => Mid + new Vector2((i % 3 - 1) * 170, (i / 3 - 1) * 170); Vector2 Plug(int i, bool r) => Mid + new Vector2(r ? 330 : -330, (i - (goal - 1) * .5f) * 118); bool Showing => kind == "memory" && showT < goal * .62f + .2f;
        /// <summary>Un appui ; `i` : la touche ou la prise visée, pour les essais.</summary>
        public void Press(int i, bool r = false)
        {
            if (ended) return; if (kind == "dial") { float d = Mathf.Abs(Mathf.AngleDifference(a, arc)); if (d < wide * .5f) { step++; Sfx.Tick(); if (step >= goal) Win(); else Next(); } else Miss(); return; } if (i < 0) return;
            if (kind == "memory") { if (Showing) return; lit = i; flash = Mathf.Max(flash, .12f); if (seq[step] == i) { Sfx.Tick(); if (++step >= goal) Win(); } else { Miss(); step = 0; showT = -.5f; } return; } if (i >= goal) return; if (!r) { if (link[i] < 0) { held = i; Sfx.Tick(); } } else if (held >= 0) { if (right[i] == held) { link[held] = i; held = -1; Sfx.Tick(); if (++step >= goal) Win(); } else { held = -1; Miss(); } }
        }
        /// <summary>Bon geste suivant, pour les essais.</summary>
        public void Solve() { if (ended) return; if (kind == "dial") { a = arc; Press(0); } else if (kind == "memory") { showT = 99; Press(seq[step]); } else { int i = Array.IndexOf(link, -1); Press(i); Press(Array.IndexOf(right, i), true); } }
        public override void _GuiInput(InputEvent e)
        {
            if (e is not (InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })) return; var p = ((InputEventMouseButton)e).Position; if (new Rect2(Size.X - 230, 40, 190, 84).HasPoint(p)) { Leave(false); return; } if (kind == "dial") { Press(0); return; } if (kind == "memory") { for (int i = 0; i < 9; i++) if (Pad(i).DistanceTo(p) < 84) Press(i); return; } for (int i = 0; i < goal; i++) { if (Plug(i, false).DistanceTo(p) < 80) Press(i); if (Plug(i, true).DistanceTo(p) < 80) Press(i, true); }
        }
        public override void _Process(double dd) { float dt = (float)dd; a = Mathf.PosMod(a + spin * dt, Mathf.Tau); if (!ended) { float w = showT; showT += dt; if (kind == "memory" && Showing && showT > 0 && (int)(w / .62f) != (int)(showT / .62f)) Sfx.Tick(); } bool was = flash != 0; flash = Mathf.MoveToward(flash, 0, dt); if (ended && flash <= 0) { Leave(true); return; } if (was && flash == 0) lit = -1; if (g.Duty == null || g.Ending != Game.Fate.None) { Leave(false); return; } QueueRedraw(); }
        /// <summary>Texte écrit tout de suite, sur ce qui vient d'être peint.</summary>
        void Say(Font f, Vector2 p, string t, int size, Color k, HorizontalAlignment a = HorizontalAlignment.Left, float width = -1) => DrawString(f, p, t, a, width, size, k);
        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, Size), new Color(.02f, .05f, .07f, .55f)); var box = new Rect2(Mid - new Vector2(480, 370), new Vector2(960, 700)); DrawStyleBox(Ui.Box(new Color(.055f, .11f, .14f, .96f), 28, flash < 0 ? Ui.Red : flash > 0 && ended ? Ui.Green : new Color(1, 1, 1, .14f), 4, 18), box); Say(Ui.Bold, box.Position + new Vector2(0, 62), title, 34, Hud.Ink, HorizontalAlignment.Center, 960); string how = kind == "dial" ? (Pc.On ? "Click" : "Tap") + " when the needle is in the green" : kind == "wires" ? "Join the plugs of the same colour" : Showing ? "Watch" : "Repeat the sequence"; Say(Ui.Regular, box.Position + new Vector2(0, 104), how, 26, Ui.Dim, HorizontalAlignment.Center, 960);
            var x = new Rect2(Size.X - 230, 40, 190, 84); DrawStyleBox(Ui.Box(new Color(.115f, .205f, .245f, .95f), 16), x); Say(Ui.Bold, x.Position + new Vector2(0, 54), "Leave", 30, Hud.Ink, HorizontalAlignment.Center, 190); if (g.Duty is { } duty && duty.M.Now.Time > 0) Say(Ui.Bold, new Vector2(0, 90), $"{(int)duty.M.Left / 60}:{(int)duty.M.Left % 60:00}", 46, duty.M.Left < 15 ? Ui.Red : Hud.Amber, HorizontalAlignment.Center, Size.X);
            var m = Mid + new Vector2(0, 40); if (kind == "dial") { DrawArc(m, 200, 0, Mathf.Tau, 64, new Color(1, 1, 1, .12f), 34, true); DrawArc(m, 200, arc - wide * .5f, arc + wide * .5f, 24, Ui.Green, 34, true); var d = Vector2.FromAngle(a); DrawLine(m + d * 60, m + d * 226, Hud.Amber, 9, true); DrawCircle(m, 58, new Color(.75f, .78f, .8f)); DrawCircle(m, 40, new Color(.2f, .24f, .27f)); for (int i = 0; i < goal; i++) DrawCircle(m + new Vector2((i - 1) * 60, 258), 14, i < step ? Ui.Green : new Color(1, 1, 1, .16f)); return; }
            if (kind == "memory") { int on = Showing ? showT > 0 && Mathf.PosMod(showT, .62f) < .44f && (int)(showT / .62f) < goal ? seq[(int)(showT / .62f)] : -1 : lit; for (int i = 0; i < 9; i++) DrawStyleBox(Ui.Box(i == on ? flash < 0 ? Ui.Red : Hud.Amber : new Color(.15f, .26f, .31f), 22, new Color(1, 1, 1, .12f)), new Rect2(Pad(i) - new Vector2(76, 76) + new Vector2(0, 30), new Vector2(152, 152))); return; }
            for (int i = 0; i < goal; i++) { if (link[i] >= 0) Wire(Plug(i, false), Plug(link[i], true), Tones[i]); else if (held == i) Wire(Plug(i, false), Plug(i, false) + new Vector2(150, 0), Tones[i]); foreach (bool r in new[] { false, true }) { var p = Plug(i, r); var c = Tones[r ? right[i] : i]; DrawCircle(p, 40, new Color(.1f, .13f, .15f)); DrawCircle(p, 30, c); DrawCircle(p, 13, new Color(.1f, .13f, .15f)); } }
        }
        void Wire(Vector2 a, Vector2 b, Color c) { var p = new Vector2[17]; for (int i = 0; i <= 16; i++) { float k = i / 16f; p[i] = new Vector2(Mathf.Lerp(a.X, b.X, k), Mathf.Lerp(a.Y, b.Y, Mathf.SmoothStep(0, 1, k)) + Mathf.Sin(k * Mathf.Pi) * 26); } DrawPolyline(p, c.Darkened(.45f), 20, true); DrawPolyline(p, c, 11, true); }
    }
    public static partial class Sfx { static AudioStreamWav bell; public static AudioStreamWav Bell => bell ??= Make(1, true, t => { float b = Mathf.PosMod(t, .0625f); return (Mathf.Sin(t * 2 * Mathf.Pi * 1240) * .5f + Mathf.Sin(t * 2 * Mathf.Pi * 2870) * .3f) * Mathf.Exp(-b * 34) * .7f; }); }
}
