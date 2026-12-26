using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Couleurs, polices et cadres communs à toute l'interface.</summary>
    public static class Ui
    {
        public static readonly Color Dark = new(.04f, .085f, .11f, .68f), Edge = new(1, 1, 1, .16f), Green = new(.45f, .86f, .52f), Red = new(1, .40f, .32f), Teal = new(.25f, .92f, .82f), Blue = new(.42f, .68f, 1), Dim = new(.78f, .84f, .86f, .85f);
        static Font Face(int w) => new FontVariation { BaseFont = GD.Load<FontFile>($"res://assets/fonts/barlow-{w}.woff2"), Fallbacks = new Godot.Collections.Array<Font> { ThemeDB.FallbackFont } };
        static Font regular, bold; public static Font Regular => regular ??= Face(500); public static Font Bold => bold ??= Face(700);
        public static StyleBoxFlat Box(Color c, int radius, Color? edge = null, int width = 2, int shadow = 0) { var s = new StyleBoxFlat { BgColor = c, AntiAliasingSize = 1 }; s.SetCornerRadiusAll(radius); if (edge is { } e) { s.BorderColor = e; s.SetBorderWidthAll(width); } if (shadow > 0) { s.ShadowColor = new Color(0, 0, 0, .28f); s.ShadowSize = shadow; } return s; }
        public static readonly StyleBoxFlat Card = Box(Dark, 20, Edge, 2, 6);
        public static float Wide(Font f, string t, int size) => f.GetStringSize(t, HorizontalAlignment.Left, -1, size).X;
        /// <summary>Texte posé sur sa ligne de base, avec une ombre légère pour rester lisible sur un fond clair.</summary>
        public static void Write(Font f, Vector2 p, string t, int size, Color k, HorizontalAlignment a = HorizontalAlignment.Left, float width = -1) => Pen.Text(f, p, t, size, k, a, width);
        public static void Bar(Rect2 r, float part, Color k)
        {
            float h = r.Size.Y / 2; void Pill(float x1, Color q) { var a = r.Position + new Vector2(h, h); var b = new Vector2(Mathf.Max(a.X, x1 - h), a.Y); Pen.Line(a, b, q, h * 2); Pen.Circle(a, h, q); Pen.Circle(b, h, q); }
            Pill(r.End.X, new Color(.16f, .22f, .25f)); if (part > .01f) Pill(r.Position.X + r.Size.X * Mathf.Clamp(part, .06f, 1), k);
        }
    }

    /// <summary>Élément redessiné seulement quand ce qu'il montre a changé.</summary>
    public abstract partial class HudView : Control
    {
        public Game G; string shown; protected float Age;
        protected HudView() { MouseFilter = MouseFilterEnum.Ignore; }
        protected abstract string State(float dt);
        protected abstract void Paint();
        public sealed override void _Draw() { Pen.Begin(this); Paint(); Pen.End(); }
        public void Tick(float dt) { Age += dt; string s = State(dt); if (s != shown) { shown = s; QueueRedraw(); } }
    }

    /// <summary>Argent, heure, temps qu'il fait, quartier, recherche par la police.</summary>
    public sealed partial class StatusView : HudView
    {
        float money = -1, flash; int target, delta; string place = "", clock = "", sky = ""; float placeT;
        protected override string State(float dt)
        {
            int m = G.Save.Money; if (money < 0) { money = target = m; } if (m != target) { delta = m - target; target = m; flash = 2.2f; } if (flash > 0) flash -= dt; money = Mathf.Abs(money - m) < 1 ? m : Mathf.Lerp(money, m, U.Exp(7, dt));
            if ((placeT -= dt) <= 0) { placeT = .4f; place = City.PlaceName(G.Player.Pos); } int h = (int)G.Clock.Hour, min = (int)((G.Clock.Hour - h) * 60); clock = $"{h:00}:{min:00}"; bool night = G.Clock.Hour < 6.2f || G.Clock.Hour > 19.8f; sky = G.Weather.Current switch { Weather.Rain or Weather.Storm => "rain", Weather.Cloudy or Weather.Fog => "cloud", _ => night ? "moon" : "sun" };
            bool blink = G.Law.State is LawState.Searching or LawState.Investigating && Time.GetTicksMsec() / 450 % 2 == 0; return $"{(int)money}|{clock}|{sky}|{place}|{G.Clock.Day}|{G.Law.State}|{G.Law.Heat}|{blink}|{(int)G.Law.Known}|{(int)G.Law.Matching}|{(G.Law.State == LawState.Stop ? (int)(G.Law.Evading * 40) + (Time.GetTicksMsec() / 450 % 2 == 0 ? 100 : 0) + (G.Player.Speed < 3 ? 1000 : 0) : 0)}|{(int)(Mathf.Max(0, flash) * 20)}|{Size.X}";
        }
        protected override void Paint()
        {
            float w = Size.X; DrawStyleBox(Ui.Card, new Rect2(0, 0, w, 122)); bool lit = flash > 0; var tone = lit ? delta > 0 ? Ui.Green : Ui.Red : Hud.Ink; string cash = $"${(int)Mathf.Round(money):N0}"; int fs = cash.Length > 9 ? 40 : 46;
            Icon.Draw("coin", new Vector2(36, 36), 17, Hud.Amber); Ui.Write(Ui.Bold, new Vector2(66, 52), cash, fs, tone); Icon.Draw(sky, new Vector2(w - 118, 36), 17, sky == "sun" ? Hud.Amber : Ui.Dim); Ui.Write(Ui.Bold, new Vector2(w - 96, 47), clock, 32, Hud.Ink);
            Pen.Line(new Vector2(20, 70), new Vector2(w - 20, 70), Ui.Edge, 2); Icon.Draw("pin", new Vector2(36, 96), 14, Ui.Teal); Ui.Write(Ui.Regular, new Vector2(60, 105), place.Length > 15 && lit ? place[..13] + "…" : place, 28, Hud.Ink); if (lit) Ui.Write(Ui.Bold, new Vector2(w - 190, 106), $"{(delta > 0 ? "+" : "-")}${Mathf.Abs(delta):N0}", 30, tone, HorizontalAlignment.Right, 170); else Ui.Write(Ui.Regular, new Vector2(w - 140, 105), "Day " + G.Clock.Day, 26, Ui.Dim, HorizontalAlignment.Right, 120);
            var law = G.Law.State; if (law == LawState.Clear) return; bool on = Time.GetTicksMsec() / 450 % 2 == 0; float y = 136;
            if (law == LawState.Investigating) { DrawStyleBox(Ui.Card, new Rect2(w - 236, y, 236, 50)); Icon.Draw("eye", new Vector2(w - 206, y + 25), 17, on ? Ui.Blue : Ui.Dim); Ui.Write(Ui.Regular, new Vector2(w - 178, y + 34), "Investigating", 27, Hud.Ink); return; }
            if (law == LawState.Stop) { DrawStyleBox(Ui.Box(new Color(.1f, .2f, .42f, .88f), 20, on ? Ui.Blue : Ui.Edge), new Rect2(w - 300, y, 300, 62)); Icon.Draw("star", new Vector2(w - 268, y + 27), 16, on ? Ui.Blue : Hud.Ink); Ui.Write(Ui.Bold, new Vector2(w - 240, y + 37), G.Player.Speed < 3 ? "WAIT HERE" : "PULL OVER", 28, Hud.Ink); Ui.Bar(new Rect2(w - 284, y + 48, 268, 6), G.Law.Evading, Ui.Red); return; }
            bool seek = law == LawState.Searching; float bw = seek ? 358 : 278; DrawStyleBox(Ui.Box(seek ? Ui.Dark : new Color(.42f, .07f, .06f, .8f), 20, seek ? Ui.Edge : Ui.Red), new Rect2(w - bw, y, bw, 56)); for (int i = 0; i < 6; i++) Icon.Draw("star", new Vector2(w - bw + 34 + i * 42, y + 29), 17, i < G.Law.Heat ? seek && on ? new Color(Hud.Amber, .35f) : Hud.Amber : new Color(1, 1, 1, .2f)); if (seek) Ui.Write(Ui.Bold, new Vector2(w - 88, y + 38), "HIDE", 27, Hud.Ink);
            // Le signalement : un indice allumé tient encore, un indice éteint n'aide plus la police.
            var known = G.Law.Known; if (known == 0) return; float x = w; y += 62; foreach (var (clue, label) in new[] { (Clue.Weapon, "GUN"), (Clue.Vehicle, "CAR"), (Clue.Outfit, "CLOTHES"), (Clue.Face, "FACE") })
            {
                if ((known & clue) == 0) continue; bool holds = (G.Law.Matching & clue) != 0; float cw = 24 + label.Length * 15; x -= cw; DrawStyleBox(Ui.Box(holds ? new Color(.42f, .07f, .06f, .9f) : Ui.Dark, 14, holds ? Ui.Red : Ui.Edge), new Rect2(x, y, cw - 6, 40)); Ui.Write(Ui.Bold, new Vector2(x, y + 28), label, 21, holds ? Hud.Ink : Ui.Dim, HorizontalAlignment.Center, cw - 6);
            }
        }
    }

    /// <summary>Santé et souffle, sous la mini-carte.</summary>
    public sealed partial class VitalsView : HudView
    {
        float life = 100;
        protected override string State(float dt) { life = Mathf.Lerp(life, G.Player.Health, U.Exp(9, dt)); bool low = G.Player.Health < 30 && Time.GetTicksMsec() / 350 % 2 == 0; return $"{(int)(life * 2)}|{(int)(G.Player.Stamina * 60)}|{low}|{(int)(G.Save.Food * .5f)}|{(int)(G.Save.Rest * .5f)}"; }
        protected override void Paint()
        {
            DrawStyleBox(Ui.Card, new Rect2(Vector2.Zero, Size)); bool low = G.Player.Health < 30, on = Time.GetTicksMsec() / 350 % 2 == 0; var c = low ? on ? Ui.Red : new Color(1, .7f, .6f) : life < 60 ? Hud.Amber : Ui.Green; float w = Size.X;
            Icon.Draw("heart", new Vector2(28, 22), 11, c); Ui.Bar(new Rect2(50, 15, w - 72, 14), life / 100, c); Icon.Draw("bolt", new Vector2(28, 48), 11, Ui.Blue); Ui.Bar(new Rect2(50, 43, w - 72, 9), G.Player.Stamina, Ui.Blue);
            // Faim et forme, côte à côte ; elles virent au rouge quand il est temps de s'en occuper.
            float half = (w - 72 - 44) * .5f; Color Tone(float v, Color ok) => v < Needs.Low ? Ui.Red : ok; var food = Tone(G.Save.Food, new Color(.96f, .7f, .36f)); var rest = Tone(G.Save.Rest, new Color(.7f, .62f, .96f)); Icon.Draw("fork", new Vector2(28, 72), 10, food); Ui.Bar(new Rect2(50, 68, half, 8), G.Save.Food / 100, food); Icon.Draw("bed", new Vector2(50 + half + 24, 72), 10, rest); Ui.Bar(new Rect2(50 + half + 44, 68, half, 8), G.Save.Rest / 100, rest);
        }
    }

    /// <summary>Compteur de vitesse en arc, nom et état du véhicule.</summary>
    public sealed partial class SpeedView : HudView
    {
        protected override string State(float dt) { var v = G.Player.Car; Visible = v != null; return v == null ? "" : $"{(int)(G.Player.Speed * 3.6f)}|{(int)v.Health}|{v.Id}|{v.Gear}|{(int)(v.Revs * 30)}" + (v.IsAir ? $"|{(int)v.Alt}|{(int)(v.Power * 40)}|{Time.GetTicksMsec() / 250 % 2}" : ""); }
        protected override void Paint()
        {
            var v = G.Player.Car; if (v == null) return; var c = new Vector2(Size.X / 2, 132); const float R = 112; float a0 = Mathf.DegToRad(160), a1 = Mathf.DegToRad(380), kmh = G.Player.Speed * 3.6f, top = v.Spec.TopSpeed * 3.6f, part = Mathf.Clamp(kmh / top, 0, 1);
            Pen.Circle(c, R + 14, Ui.Dark); Pen.Arc(c, R + 14, 0, Mathf.Tau, Ui.Edge, 2); Pen.Arc(c, R, a0, a1, new Color(1, 1, 1, .16f), 12); if (part > .005f) Pen.Arc(c, R, a0, Mathf.Lerp(a0, a1, part), part > .85f ? Ui.Red : Hud.Amber, 12);
            for (int i = 0; i <= 8; i++) { var d = Vector2.FromAngle(Mathf.Lerp(a0, a1, i / 8f)); Pen.Line(c + d * (R - 13), c + d * (R - (i % 2 == 0 ? 25 : 20)), new Color(1, 1, 1, .5f), 2.5f); }
            Ui.Write(Ui.Bold, c + new Vector2(-R, 18), $"{(int)kmh}", 74, Hud.Ink, HorizontalAlignment.Center, R * 2); bool stall = v.IsAir && !v.Spec.Heli && !v.Landed && v.Alt > 4 && G.Player.Speed < v.Spec.Stall * 1.05f; Ui.Write(Ui.Regular, c + new Vector2(-R, 48), v.IsAir ? $"km/h   {(int)Mathf.Max(0, v.Alt)} m" : "km/h", 25, Ui.Dim, HorizontalAlignment.Center, R * 2);
            if (!v.IsAir && !v.IsBoat) { Pen.Arc(c, R - 34, a0, a1, new Color(1, 1, 1, .14f), 5); if (v.Revs > .02f) Pen.Arc(c, R - 34, a0, Mathf.Lerp(a0, a1, Mathf.Min(1, v.Revs)), v.Revs > .93f ? Ui.Red : Ui.Teal, 5); Ui.Write(Ui.Bold, c + new Vector2(-R, -40), v.Gear < 0 ? "R" : v.Gear == 0 ? "N" : v.Gear.ToString(), 30, Hud.Amber, HorizontalAlignment.Center, R * 2); }
            if (v.IsAir && !v.Spec.Heli) { Pen.Arc(c, R - 34, a0, a1, new Color(1, 1, 1, .14f), 5); if (v.Power > .01f) Pen.Arc(c, R - 34, a0, Mathf.Lerp(a0, a1, v.Power), Ui.Teal, 5); if (stall && Time.GetTicksMsec() / 250 % 2 == 0) Ui.Write(Ui.Bold, c + new Vector2(-R, -44), "STALL", 28, Ui.Red, HorizontalAlignment.Center, R * 2); }
            var k = v.Health < 30 ? Ui.Red : v.Health < 60 ? Hud.Amber : Ui.Green; Icon.Draw("garage", c + new Vector2(-48, 76), 10, k); Ui.Bar(new Rect2(c.X - 30, c.Y + 71, 82, 10), v.Health / 100, k);
        }
    }

    /// <summary>Arme en main, chargeur et réserve.</summary>
    public sealed partial class AmmoView : HudView
    {
        protected override string State(float dt) { var g = G.Guns; Visible = g.Drawn; if (!Visible) return ""; var w = g.Current; return $"{w.Id}|{w.Loaded}|{w.Ammo}|{g.Reloading}"; }
        protected override void Paint()
        {
            var g = G.Guns; if (!g.Drawn) return; var w = g.Current; var s = g.Spec; DrawStyleBox(Ui.Card, new Rect2(Vector2.Zero, Size)); Icon.Draw("gun", new Vector2(44, 40), 22, Hud.Amber); Ui.Write(Ui.Regular, new Vector2(84, 32), s.Name, 25, Ui.Dim); bool low = w.Loaded <= s.Magazine / 4; string n = w.Loaded.ToString(); Ui.Write(Ui.Bold, new Vector2(84, 70), g.Reloading ? "Reloading" : n, 38, g.Reloading ? Ui.Teal : low ? Ui.Red : Hud.Ink); if (!g.Reloading) Ui.Write(Ui.Regular, new Vector2(94 + Ui.Wide(Ui.Bold, n, 38), 69), "/ " + w.Ammo, 28, Ui.Dim);
            float x0 = 236, wide = Size.X - x0 - 24, part = (float)w.Loaded / s.Magazine; Ui.Bar(new Rect2(x0, 52, wide, 10), part, low ? Ui.Red : Hud.Amber);
        }
    }

    /// <summary>Réticule : il s'ouvre quand on bouge ou qu'on tire, et se marque quand on touche.</summary>
    public sealed partial class AimView : HudView
    {
        float gap = 20;
        protected override string State(float dt) { var g = G.Guns; bool ship = G.Player.Car is { IsAir: true, Spec.Armed: true } && !G.Cam.Interior; Visible = g.Drawn || ship; if (!Visible) return ""; if (ship) { gap = 13; return $"ship|{g.HitMark > 0}"; } float k = Size.Y * .5f / Mathf.Tan(Mathf.DegToRad(G.Cam.Fov * .5f)); gap = Mathf.Lerp(gap, 7 + Mathf.Tan(Mathf.DegToRad(g.Bloom)) * k, U.Exp(16, dt)); return $"{(int)(gap * 2)}|{g.HitMark > 0}|{g.Ready}"; }
        protected override void Paint()
        {
            var g = G.Guns; var c = Size / 2; float a = g.Ready || G.Player.Car != null ? .95f : .55f; var ink = new Color(1, 1, 1, a); var dark = new Color(0, 0, 0, a * .5f); foreach (var d in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right }) { Pen.Line(c + d * (gap - 1), c + d * (gap + 14), dark, 6); Pen.Line(c + d * gap, c + d * (gap + 13), ink, 3); } Pen.Circle(c, 2.6f, ink);
            if (g.HitMark > 0) foreach (var d in new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) }) Pen.Line(c + d * 11, c + d * 22, Hud.Amber, 4);
        }
    }

    /// <summary>Objectif en cours, distance et temps restant.</summary>
    public sealed partial class GoalView : HudView
    {
        string text = "", head = "", time = ""; float left; readonly TextParagraph par = new();
        protected override string State(float dt)
        {
            if (G.Duty is { Over: false } duty) return Contract(duty); var r = G.Runner; if (G.Race.Active) { var w = G.Race; Visible = true; string q = w.Hold ? "Get ready" : $"{Racing.Stamp(w.Clock)}    lap {Racing.Stamp(w.Clock - w.Mine.LapAt)}" + (w.Trial ? G.Ghost.Gap(w.Mine.V.GlobalPosition, out float gap) ? $"    {(gap >= 0 ? "+" : "-")}{Mathf.Abs(gap):0.0}".Replace(',', '.') : "" : w.On.Open ? "" : "\n" + w.Gaps()); if (w.On.Open && !w.Hold) q = $"{Racing.Stamp(w.Clock)}    {Mathf.Clamp((int)(100 * w.Mine.Gone / Racing.Span(w.On)), 0, 100)}%"; head = w.On.Open ? w.Foe == null ? "TOUGE   AGAINST THE CLOCK" : $"TOUGE   {(w.Lead >= 0 ? "AHEAD" : "BEHIND")} {Mathf.Abs((int)w.Lead)} M" : $"LAP {Mathf.Clamp(w.Mine.Lap + 1, 1, w.Laps)} OF {w.Laps}" + (w.Trial ? "   TIME TRIAL" : w.Cup ? $"   CAPE CUP   {w.Place} OF {w.Field.Count}" : $"   POSITION {w.Place} OF {w.Field.Count}"); time = ""; if (q != text) { text = q; par.Clear(); par.Width = Size.X - 116; par.AddString(q, Ui.Bold, 32); } return head + text; } Visible = r.Active != null; if (r.Active == null) { text = ""; return ""; } var s = r.Step; string t = s.Text; if (s.Needs != null && (G.Player.Car == null || G.Player.Car.Spec.Class != s.Needs)) t += $"\nYou need a {s.Needs.ToString().ToLowerInvariant()}.";
            head = s.Kind == StepKind.Race ? $"GATE {r.GateIndex + 1} OF {s.Gates.Length}" : r.Active.Title.ToUpperInvariant(); if (r.Target is { } to) { float d = P2.Distance(to, G.Player.Pos); head += d < 1000 ? $"   {(int)(d / 10) * 10} m" : $"   {d / 1000:0.0} km"; } left = s.TimeLimit > 0 ? r.TimeLeft / s.TimeLimit : -1; time = s.TimeLimit > 0 ? $"{(int)r.TimeLeft / 60}:{(int)r.TimeLeft % 60:00}" : "";
            if (t != text) { text = t; par.Clear(); par.Width = Size.X - 116; par.AddString(t, Ui.Bold, 32); } return head + text + time + (left is > 0 and < .2f && Time.GetTicksMsec() / 300 % 2 == 0);
        }
        /// <summary>Objectifs d'un contrat : ceux qui restent, les siens d'abord.</summary>
        string Contract(Duty d)
        {
            Visible = true; var m = d.M; string q; if (m.State == Run.Count) q = d.Job.Brief; else if (m.Now.Goals[0].Kind == Do.Race) { var o = m.Now.Goals[0]; q = $"{Racing.Stamp(m.Clock)}" + (o.Laps > 1 ? $"    lap {Mathf.Min(o.Laps, d.Mine.Passed / o.Gates.Length + 1)} of {o.Laps}" : $"    gate {Mathf.Min(d.Mine.Passed + 1, Match.Gates(o))} of {Match.Gates(o)}") + (d.Mine.Best > 0 && o.Laps > 1 ? $"    best {Racing.Stamp(d.Mine.Best)}" : ""); } else if (m.Now.Goals[0].Kind == Do.Drift) q = $"{d.Mine.Points:N0} points"; else { var a = new System.Collections.Generic.List<string>(); foreach (bool own in new[] { true, false }) foreach (var (t, part, mine) in d.Lines()) if (part < 1 && mine == own && a.Count < 3) a.Add(t + (part > .01f ? $"  {(int)(part * 100)}%" : "")); q = a.Count > 0 ? string.Join("\n", a) : "Hold on"; }
            head = d.Job.Title.ToUpperInvariant() + (m.Now.Versus && m.State == Run.Go ? (d.Job.Stages.Count > 1 ? $"   ROUND {m.Stage + 1}" : "") + $"   POSITION {d.Mine.Rank} OF {m.People.Count}" : $"   {m.Stage + 1} OF {d.Job.Stages.Count}"); if (G.Aim is { } to && !G.Inn.Active) { float f = P2.Distance(to, G.Player.Pos); head += f < 1000 ? $"   {(int)(f / 10) * 10} m" : $"   {f / 1000:0.0} km"; } bool timed = m.State == Run.Go && m.Now.Time > 0; left = timed ? m.Left / m.Now.Time : -1; time = timed ? $"{(int)m.Left / 60}:{(int)m.Left % 60:00}" : "";
            if (q != text) { text = q; par.Clear(); par.Width = Size.X - 116; par.AddString(q, Ui.Bold, 30); } return head + text + time + (left is > 0 and < .2f && Time.GetTicksMsec() / 300 % 2 == 0);
        }
        protected override void Paint()
        {
            if (text == "") return; var q = par.GetSize(); float h = q.Y + 62, w = Size.X; DrawStyleBox(Ui.Card, new Rect2(0, 0, w, h)); DrawStyleBox(Ui.Box(Hud.Amber, 4), new Rect2(16, 18, 6, h - 36)); Icon.Draw("diamond", new Vector2(52, h / 2), 19, Ui.Teal); Ui.Write(Ui.Bold, new Vector2(88, 36), head, 23, Hud.Amber); par.Draw(GetCanvasItem(), new Vector2(88, 44), Hud.Ink); if (time == "") return;
            bool hurry = left < .2f; var c = hurry ? Time.GetTicksMsec() / 300 % 2 == 0 ? Ui.Red : new Color(1, .75f, .7f) : Hud.Ink; var box = new Rect2(w / 2 - 92, h + 10, 184, 60); DrawStyleBox(Ui.Card, box); Icon.Draw("clock", box.Position + new Vector2(36, 26), 15, c); Ui.Write(Ui.Bold, box.Position + new Vector2(64, 38), time, 36, c); Ui.Bar(new Rect2(box.Position + new Vector2(20, 48), new Vector2(144, 5)), left, c);
        }
    }

    /// <summary>Notifications empilées sous la mini-carte : elles glissent, restent un moment, puis s'effacent.</summary>
    public sealed partial class ToastView : HudView
    {
        sealed class Note { public string Icon; public Color Tone; public float T, Life, H; public TextParagraph Text; } readonly List<Note> notes = new(); readonly Queue<string> wait = new(); const float Room = 270;
        public void Add(string t) { if (wait.Count < 6 && !(notes.Count > 0 && last == t && notes[^1].T < 1.5f)) { wait.Enqueue(t); last = t; } } string last = "";
        protected override string State(float dt)
        {
            float used = 0; foreach (var n in notes) { n.T += dt; used += n.H + 10; } notes.RemoveAll(n => n.T > n.Life); bool Has(string t, params string[] w) { foreach (var x in w) if (t.Contains(x)) return true; return false; }
            if (wait.Count > 0) { string t = wait.Peek(); var p = new TextParagraph { Width = Size.X - 92 }; p.AddString(t, Ui.Regular, 27); float h = Mathf.Max(56, p.GetSize().Y + 26); if (used + h <= Room || notes.Count == 0) { wait.Dequeue(); var (icon, tone) = t.StartsWith("+$") ? ("coin", Ui.Green) : t.StartsWith("-$") ? ("coin", Ui.Red) : Has(t, "Constables", "Stay hidden") ? ("alert", Ui.Red) : Has(t, "The heat is off", "saved", "is yours", "You own") ? ("check", Ui.Green) : Has(t, "can't", "Could not", "Not possible", "first.", "No cab") ? ("cross", Hud.Amber) : ("info", Ui.Teal); notes.Add(new Note { Icon = icon, Tone = tone, Text = p, H = h, Life = 3.2f + t.Length * .035f }); } }
            string s = ""; foreach (var n in notes) { bool still = n.T > .3f && n.T < n.Life - .4f; s += still ? n.GetHashCode() + ";" : n.T.ToString("0.000"); } return s;
        }
        protected override void Paint()
        {
            float y = 0; foreach (var n in notes)
            {
                float a = Mathf.Min(Mathf.Clamp(n.T / .25f, 0, 1), Mathf.Clamp((n.Life - n.T) / .35f, 0, 1)), x = -46 * (1 - a) * (1 - a), w = Mathf.Min(Size.X, n.Text.GetSize().X + 92); var b = Ui.Box(new Color(Ui.Dark, Ui.Dark.A * a), 16, new Color(Ui.Edge, Ui.Edge.A * a)); DrawStyleBox(b, new Rect2(x, y, w, n.H)); Icon.Draw(n.Icon, new Vector2(x + 34, y + n.H / 2), 15, new Color(n.Tone, a)); n.Text.Draw(GetCanvasItem(), new Vector2(x + 66, y + (n.H - n.Text.GetSize().Y) / 2), new Color(Hud.Ink, a)); y += n.H + 10;
            }
        }
    }

    /// <summary>Grand titre au milieu de l'écran et répliques en bas.</summary>
    public sealed partial class TitleView : HudView
    {
        string title = "", say = ""; float t, sayT, sayLife; Color tone; string icon = ""; readonly TextParagraph line = new() { Alignment = HorizontalAlignment.Center };
        public string Shown => t > 0 ? title : ""; public void Show(string s) { (icon, tone) = s.StartsWith("Job done") ? ("check", Ui.Green) : s.StartsWith("Job failed") ? ("cross", Ui.Red) : ("", Hud.Amber); title = s; t = 4; }
        public void Say(string s) { say = s; sayT = 0; sayLife = 3.5f + s.Length * .04f; line.Clear(); line.Width = 860; line.AddString(s, Ui.Regular, 34); }
        protected override string State(float dt) { if (t > 0) t -= dt; if (say != "" && (sayT += dt) > sayLife) say = ""; bool move = t > 3.6f || t is > 0 and < .5f || say != "" && (sayT < .3f || sayT > sayLife - .4f); return move ? Age.ToString("0.000") : $"{t > 0}{title}{say}{G.Player.Car != null}"; }
        protected override void Paint()
        {
            if (t > 0)
            {
                float a = Mathf.Min(Mathf.Clamp((4 - t) / .35f, 0, 1), Mathf.Clamp(t / .5f, 0, 1)), w = Size.X, y = Size.Y * .5f - 250; var mid = new Color(.03f, .07f, .09f, .78f * a); var off = new Color(mid, 0); void Band(float x0, float x1, Color l, Color r) => Pen.Quad(new Vector2(x0, y), new Vector2(x1, y), new Vector2(x1, y + 118), new Vector2(x0, y + 118), l, r); Band(w * .12f, w * .38f, off, mid); Band(w * .38f, w * .62f, mid, mid); Band(w * .62f, w * .88f, mid, off);
                float half = w * .2f * a; foreach (float e in new[] { 0, 118f }) Pen.Line(new Vector2(w / 2 - half, y + e), new Vector2(w / 2 + half, y + e), new Color(tone, .9f * a), 3); int fs = title.Length > 42 ? 44 : 62; float tw = Ui.Wide(Ui.Bold, title, fs), x = w / 2 - tw / 2 + (icon != "" ? 34 : 0); if (icon != "") Icon.Draw(icon, new Vector2(x - 48, y + 59), 25, new Color(tone, a)); Ui.Write(Ui.Bold, new Vector2(x, y + 59 + fs * .34f), title, fs, new Color(Hud.Ink, a));
            }
            if (say != "") { float a = Mathf.Min(Mathf.Clamp(sayT / .2f, 0, 1), Mathf.Clamp((sayLife - sayT) / .4f, 0, 1)); var q = line.GetSize(); float tw = 0; for (int i = 0; i < line.GetLineCount(); i++) tw = Mathf.Max(tw, line.GetLineWidth(i)); float h = q.Y + 30, y = Size.Y - (G.Player.Car != null ? 300 : G.Guns.Drawn ? 120 : 70) - h, x = Size.X / 2; DrawStyleBox(Ui.Box(new Color(Ui.Dark, .74f * a), 18, new Color(Ui.Edge, .16f * a)), new Rect2(x - tw / 2 - 34, y, tw + 68, h)); line.Draw(GetCanvasItem(), new Vector2(x - 430, y + 14), new Color(Hud.Ink, a)); }
        }
    }

    /// <summary>Repère de l'objectif posé sur la vue : un losange et la distance, collé au bord quand la cible est hors champ.</summary>
    public sealed partial class TargetView : HudView
    {
        Vector2 spot; bool edge, on; string far = ""; Color tone;
        protected override string State(float dt)
        {
            var t = G.Aim; tone = Ui.Teal; Vector3? near = G.Duty != null ? G.Duty.Spot : G.Heists.Next; if (near is { } n0) t = U.P(n0); if (t == null && !G.Engaged && G.Save.MissionsDone.Count == 0 && G.NextMain() is { } first) { t = first.Start; tone = Hud.Amber; } var cam = GetViewport().GetCamera3D(); on = t != null && cam != null && (near != null ? P2.Distance(t.Value, G.Player.Pos) > 1.2f : P2.Distance(t.Value, G.Player.Pos) > 14); if (!on) return "";
            float d = P2.Distance(t.Value, G.Player.Pos); far = d < 1000 ? $"{(int)d} m" : $"{d / 1000:0.0} km"; var w = near is { } n1 ? n1 + Vector3.Up * 1.5f : U.V(t.Value, U.GroundY(t.Value) + 2.6f); var local = cam.GlobalTransform.AffineInverse() * w; bool back = local.Z > -.5f; var mid = Size / 2; Vector2 p = back ? mid + new Vector2(local.X, 0).Normalized() * Size.X : cam.UnprojectPosition(w) - GlobalPosition;
            var lo = new Vector2(400, 200); var hi = Size - (G.Guns.Drawn ? new Vector2(700, 420) : new Vector2(570, 330)); spot = p.Clamp(lo, hi); edge = spot != p; return $"{(int)spot.X}|{(int)spot.Y}|{far}|{edge}";
        }
        protected override void Paint()
        {
            if (!on) return; Pen.Circle(spot, 25, new Color(.03f, .07f, .09f, .6f)); Pen.Arc(spot, 25, 0, Mathf.Tau, new Color(tone, .8f), 2.5f); Icon.Draw("diamond", spot, 14, tone); if (edge) { var d = (spot - Size / 2).Normalized(); var s = new Vector2(-d.Y, d.X); Pen.Poly(new[] { spot + d * 44, spot + d * 31 + s * 9, spot + d * 31 - s * 9 }, tone); }
            Ui.Write(Ui.Bold, spot + new Vector2(-80, 54), far, 25, Hud.Ink, HorizontalAlignment.Center, 160);
        }
    }
}
