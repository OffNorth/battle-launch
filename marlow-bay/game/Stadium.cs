using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Les matchs de South Cape Stadium : deux équipes autonomes jouent dès qu'on approche ; on peut entrer en jeu, courir, passer, tirer. Hors ligne seulement.</summary>
    public sealed class Stadium
    {
        readonly Game g; readonly List<Actor> men = new(); Football f; Node3D gear; MeshInstance3D ball; Label3D board; float look, away, left, power; bool wound; string shown = ""; int last = -1; Actor clerk;
        public Stadium(Game g) => this.g = g; SaveData S => g.Save; public Football Match => f; public bool Playing => f is { HumanTeam: >= 0 }; public float Power => power; public IReadOnlyList<Actor> Men => men; public static readonly int[] Kits = { 0x2459B8, 0xC8321F };
        static bool Ok(GodotObject o) => o != null && GodotObject.IsInstanceValid(o) && !(o is Node n && n.IsQueuedForDeletion()); static P2 C => Map.Stadium.Center; float Y => ground; float ground;
        bool Free => g.Player.Aboard == null && g.Duty == null && !g.InOnlineLife && !g.Online.On && g.Runner.Active == null && !g.Race.Active && !g.Drift.Active && !g.Player.Falling && g.Law.State == LawState.Clear && g.Ending == Game.Fate.None && g.Visitors.On == Invasion.Stage.None;
        public string Prompt() => Playing ? f.On == Football.Phase.Play && f.Owner == f.HumanId ? "PASS" : "" : Free && P2.Distance(g.Player.Pos, Map.Kickabout) < 3 ? "PLAY" : null;
        /// <summary>Le but à attaquer, montré à l'écran pendant qu'on joue.</summary>
        public P2? Aim => Playing && f.On != Football.Phase.Over ? C + Football.Mouth(f.HumanTeam) : null;
        public bool Use() { if (Playing) { if (f.On == Football.Phase.Play && f.Pass(Facing)) Sfx.Thud(g.Player.GlobalPosition, .35f); return true; } if (Prompt() != "PLAY") return false; g.Hud.TeamSheet(); return true; }
        P2 Facing => U.P(-g.Cam.GlobalBasis.Z);

        public void Join(int team) { if (!Free) return; Clear(); Raise(); f.HumanTeam = team; Cast(); g.Guns.PutAway(); var at = C + new P2(team == 0 ? -4 : 4, -8); g.Player.Teleport(U.V(at, Y + .1f)); g.Cam.Yaw = team == 0 ? 90 : 270; g.Cam.Pitch = 16; away = 0; power = 0; g.Hud.Banner($"{Football.Teams[0]} against {Football.Teams[1]}"); g.Hud.Say(Pc.On && g.Pc is { } pc ? $"Hold {pc.Cap(Act.Fire)} and let go to shoot. {pc.Cap(Act.Use)} passes the ball." : "Hold SHOOT and let go to strike. PASS finds a teammate."); }
        void Raise()
        {
            ground = U.City.Bed(C, out _); f = new Football(rng.Range(1, 99999)); last = -1; shown = ""; gear = new Node3D { Name = "Match" }; g.World.AddChild(gear); var k = new MeshKit { Skin = Art.City }; k.Ball(Vector3.Zero, Vector3.One * .17f, 0xF4F4F0, 16); for (int i = 0; i < 12; i++) { float a = i * 2.4f, h = 1 - (i + .5f) / 6; var n = new Vector3(Mathf.Cos(a) * Mathf.Sqrt(1 - h * h), h, Mathf.Sin(a) * Mathf.Sqrt(1 - h * h)); k.Ball(n * .128f, Vector3.One * .05f, 0x20242A, 7); } ball = k.Spawn("Ball", gear);
            gear.AddChild(board = new Label3D { Font = Ui.Bold, FontSize = 96, PixelSize = .0135f, Modulate = new Color(1, .82f, .4f), OutlineSize = 0, Position = U.V(C + new P2(65.6f, 0), Y + 10.4f), Rotation = new Vector3(0, -Mathf.Pi / 2, 0), HorizontalAlignment = HorizontalAlignment.Center, VisibilityRangeEnd = 260 });
        }
        readonly Rng rng = new((int)(Time.GetTicksUsec() & 0xFFFFF));
        void Cast()
        {
            for (int i = 0; i < f.Men.Length; i++) { if (i == f.HumanId) { men.Add(null); continue; } var m = f.Men[i]; var a = g.Population.Cast(Actor.Create(g, 40 + i, false, null)); a.Field(i, m.Role == 0 ? (m.Team == 0 ? 0xD8B13A : 0x3F8F5A) : Kits[m.Team], m.Team == 0 ? 0xF0EEE6 : 0x22262C); a.GlobalPosition = U.V(C + m.At, Y + .1f); a.ResetPhysicsInterpolation(); men.Add(a); }
        }
        public void Clear() { foreach (var a in men) if (Ok(a)) a.Finished = true; men.Clear(); if (Ok(gear)) gear.QueueFree(); gear = null; ball = null; board = null; f = null; power = 0; wound = false; }
        public void Leave() { Clear(); if (Ok(clerk)) clerk.Finished = true; clerk = null; }

        public void Tick(TouchState input, float dt)
        {
            float d = Map.Stadium.Edge(g.Player.Pos); if ((look -= dt) <= 0)
            {
                look = 1; bool off = g.InOnlineLife || g.Online.On; bool near = !off && d < 70; if (near && !Ok(clerk)) { clerk = g.Population.Cast(Actor.Create(g, 31, false, null)); var at = Map.Kickabout + new P2(2.2f, .3f); clerk.Staff(new Population.Post(at, at, 180, "talk", null, "We are always one short.", "Boots on, then? No? Come as you are.")); } else if (!near && Ok(clerk) && d > 95) { clerk.Finished = true; clerk = null; }
                bool high = g.Player.Aboard is { IsAir: true } v && v.Alt > 90; if (f == null && near && !high && g.Quality.MaxPeople > 0 && left <= 0) { Raise(); Cast(); } else if (f != null && !Playing && (off || d > 110 || high)) { Clear(); left = 0; }
            }
            if (f == null) { left -= dt; return; }
            for (int i = 0; i < men.Count; i++) if (i != f.HumanId && (!Ok(men[i]) || !men[i].Posted)) { /* un joueur touché ou effrayé : le match s'arrête, les autres se sauvent */ bool mine = Playing; foreach (var a in men) if (Ok(a) && a.Posted) a.Scare(g.Player.GlobalPosition, 8); men.Clear(); Clear(); left = 90; g.Hud.Toast(mine ? "Match abandoned." : "The match was called off."); return; }
            var me = g.Player.Pos - C; var was = f.On; f.Tick(dt, me, g.Player.Heading); if (Playing) Drive(input, dt, me); if (f == null) return;
            for (int i = 0; i < men.Count; i++) { if (men[i] is not { } a) continue; var m = f.Men[i]; a.GlobalPosition = U.V(C + m.At, Y + .1f); a.GlobalBasis = new Basis(Vector3.Up, -Mathf.DegToRad(m.Heading)); a.Pace = m.Speed; if (m.Kicked) Sfx.Thud(a.GlobalPosition, .3f); }
            var p = U.V(C + f.Ball, Y + .1f + .17f + f.High); var move = p - ball.GlobalPosition; ball.GlobalPosition = p; move.Y = 0; if (move.LengthSquared() is > 1e-7f and < 4) ball.GlobalBasis = (new Basis(new Vector3(move.Z, 0, -move.X).Normalized(), move.Length() / .17f) * ball.GlobalBasis).Orthonormalized();
            if (was != f.On && f.On == Football.Phase.Scored) { g.World.Sites.Excite = 6; Sfx.Cheer(U.V(C, Y)); g.Hud.Banner(Playing ? f.HumanTeam == f.LastGoal && f.Last == f.HumanId ? "GOAL! That one is yours" : f.HumanTeam == f.LastGoal ? "GOAL for your team!" : "They score" : null); }
            if (was != f.On && f.On == Football.Phase.Over) { Sfx.Cheer(U.V(C, Y)); left = 8; if (Playing) Whistle(); } if (f.On == Football.Phase.Over && (left -= dt) <= 0) { Clear(); left = 5; return; }
            int sec = Mathf.Max(0, (int)(Football.Length - f.Clock)); string line = $"{Football.Teams[0].ToUpperInvariant()}  {f.Score[0]} : {f.Score[1]}  {Football.Teams[1].ToUpperInvariant()}\n{sec / 60}:{sec % 60:00}"; if (line != shown) board.Text = shown = line;
        }
        /// <summary>Le joueur : tir chargé en gardant la touche, abandon si l'on quitte le terrain.</summary>
        void Drive(TouchState input, float dt, P2 me)
        {
            bool mine = f.Owner == f.HumanId && f.On == Football.Phase.Play; if (mine && input.Fire) { power = Mathf.Min(1, power + dt * 1.25f); wound = true; } else if (wound) { if (mine && f.Shoot(Facing, power)) Sfx.Thud(g.Player.GlobalPosition, .7f); wound = false; power = 0; }
            bool gone = g.Player.Aboard != null || Math.Abs(me.X) > Football.HalfL + 5 || Math.Abs(me.Z) > Football.HalfW + 5; away = gone ? away + dt : 0; if (gone && away < dt * 1.5f) g.Hud.Toast("Get back on the pitch, or you forfeit."); if (away > 8 || g.Ending != Game.Fate.None || g.Law.State != LawState.Clear) { Clear(); left = 20; g.Hud.Toast("You left the match."); }
        }
        void Whistle()
        {
            int t = f.HumanTeam, a = f.Score[t], b = f.Score[1 - t]; S.Caps++; if (a > b) S.CapsWon++; S.Goals += f.HumanGoals; g.Economy.Earn(f.Pay, a > b ? "Match won" : a == b ? "Match drawn" : "Match played"); g.Hud.Banner($"Full time: {a} to {b}"); g.SaveNow(false);
        }
    }

    public sealed partial class Actor
    {
        int kit, shorts; bool sport; public float Pace;
        /// <summary>Footballeur : le match le déplace ; il garde les réactions de tout le monde (peur, blessures).</summary>
        public void Field(int n, int top, int legs) { sport = true; kit = top; shorts = legs; Staff(new Population.Post(Map.Stadium.Center, Map.Stadium.Center, 0, "look", null)); }
    }

    public static partial class Sfx
    {
        static AudioStreamWav cheer;
        /// <summary>Clameur : beaucoup de voix floues qui montent puis retombent.</summary>
        public static void Cheer(Vector3 at) { float y = 0, z = 0; cheer ??= Make(3.4f, false, t => { float n = Hiss(t, 16000); y += (n - y) * .24f; z += (y - z) * .05f; float env = Mathf.Min(1, t * 3) * Mathf.Exp(-Mathf.Max(0, t - .9f) * 1.1f); return Mathf.Clamp((y - z) * (1.1f + .35f * Mathf.Sin(t * 31) * Mathf.Sin(t * 7.3f)) * env, -1, 1); }); Near(cheer, at, .75f, 240); }
    }

    /// <summary>Score, temps et puissance du tir pendant un match.</summary>
    public sealed partial class MatchView : HudView
    {
        protected override string State(float dt) { var s = G.Stadium; Visible = s is { Playing: true }; if (!Visible) return ""; var f = s.Match; return $"{f.Score[0]}|{f.Score[1]}|{(int)(Football.Length - f.Clock)}|{(int)(s.Power * 40)}|{f.HumanTeam}"; }
        protected override void Paint()
        {
            var s = G.Stadium; if (s.Match is not { } f) return; float w = Size.X; DrawStyleBox(Ui.Box(new Color(.04f, .085f, .11f, .74f), 20), new Rect2(0, 0, w, 84)); int sec = Mathf.Max(0, (int)(Football.Length - f.Clock)); for (int t = 0; t < 2; t++) { DrawStyleBox(Ui.Box(Art.Rgb(Stadium.Kits[t]), 6), new Rect2(t == 0 ? 18 : w - 30, 20, 12, 44)); Ui.Write(Ui.Bold, new Vector2(t == 0 ? 42 : w * .5f + 60, 52), Football.Teams[t], 27, f.HumanTeam == t ? Hud.Amber : Hud.Ink, t == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right, w * .5f - 104); }
            Ui.Write(Ui.Bold, new Vector2(w * .5f - 70, 46), $"{f.Score[0]} : {f.Score[1]}", 38, Hud.Ink, HorizontalAlignment.Center, 140); Ui.Write(Ui.Bold, new Vector2(w * .5f - 70, 74), $"{sec / 60}:{sec % 60:00}", 22, Hud.Amber, HorizontalAlignment.Center, 140); if (s.Power > .02f) { DrawStyleBox(Ui.Box(new Color(.04f, .085f, .11f, .74f), 8), new Rect2(w * .25f, 96, w * .5f, 20)); DrawStyleBox(Ui.Box(s.Power > .85f ? Ui.Red : Hud.Amber, 7), new Rect2(w * .25f + 3, 99, (w * .5f - 6) * s.Power, 14)); }
        }
    }

    public sealed partial class Hud
    {
        public void TeamSheet() { var s = g.Save; badge = "race"; Open("South Cape Stadium", $"Six a side, three minutes, and one team is always a player short.\nA win pays ${Football.Win}, a draw ${Football.Draw}, and each goal you score ${Football.PerGoal}.\nPlayed {s.Caps}, won {s.CapsWon}, goals {s.Goals}.", ("Play for Marlow Rovers, in blue", () => { Close(); g.Stadium.Join(0); }), ("Play for Cape Union, in red", () => { Close(); g.Stadium.Join(1); }), ("Just watch", Close)); }
    }
}
