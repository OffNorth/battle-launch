using System;

namespace MarlowBay.Core
{
    /// <summary>
    /// Match de football à six contre six, sans rien du moteur : ballon, joueurs autonomes, gardiens, score. Un joueur humain peut prendre la place d'un attaquant.
    /// Repère : centre du terrain, x vers l'est, z vers le nord. L'équipe 0 attaque vers l'est. Des panneaux entourent le terrain : le ballon rebondit, il n'y a pas de touche.
    /// </summary>
    public sealed class Football
    {
        public const float HalfL = 40, HalfW = 25, Goal = 3.66f, Bar = 2.44f, Radius = .16f, Length = 180; public const int Side = 6, Human = 5; public enum Phase { Kickoff, Play, Scored, Over }
        public sealed class Man { public int Team, Role; public P2 At, Going; public float Speed, Heading, Rest; public bool Kicked; }
        /// <summary>Places de base, pour l'équipe qui attaque vers l'est : gardien, deux défenseurs, un milieu, deux attaquants.</summary>
        static readonly P2[] Shape = { new P2(-39, 0), new P2(-24, -9), new P2(-24, 9), new P2(-11, 0), new P2(-3, 12), new P2(-3, -8) };
        public readonly Man[] Men = new Man[Side * 2]; public readonly int[] Score = new int[2]; public P2 Ball, Drift; public float High, Rise, Clock, Wait; public Phase On { get; private set; } public int Owner { get; private set; } = -1; public int Last { get; private set; } = -1; public int LastGoal { get; private set; } = -1; public int Shots, HumanTeam = -1, HumanGoals; int serve, turn; readonly Rng r;
        public int HumanId => HumanTeam < 0 ? -1 : HumanTeam * Side + Human;
        public Football(int seed) { r = new Rng(seed); for (int i = 0; i < Men.Length; i++) Men[i] = new Man { Team = i / Side, Role = i % Side }; serve = seed & 1; Lineup(true); }
        static float Way(int team) => team == 0 ? 1 : -1; static P2 Flip(P2 p, int team) => team == 0 ? p : new P2(-p.X, -p.Z);
        public static P2 Mouth(int team) => new P2(HalfL * Way(team), 0); /* but visé par une équipe */
        void Lineup(bool now) { Ball = new P2(0, 0); Drift = default; High = Rise = 0; Owner = -1; On = Phase.Kickoff; Wait = 1.6f; foreach (var m in Men) { m.Going = Flip(Shape[m.Role], m.Team); if (m.Team == serve && m.Role == 4) m.Going = new P2(-1.2f * Way(m.Team), .4f); if (now) { m.At = m.Going; m.Heading = m.Team == 0 ? 90 : 270; } } }
        /// <summary>Fait avancer le match. `me` et `facing` : place et direction (degrés) du joueur humain, s'il y en a un.</summary>
        public void Tick(float dt, P2 me = default, float facing = 0)
        {
            foreach (var m in Men) { m.Kicked = false; m.Rest = Math.Max(0, m.Rest - dt); } if (HumanId >= 0) { var h = Men[HumanId]; h.Speed = P2.Distance(h.At, me) / Math.Max(dt, 1e-4f); h.At = me; h.Heading = facing; }
            if (On == Phase.Over) { foreach (var m in Men) if (Array.IndexOf(Men, m) != HumanId) Move(m, m.Going, 1.5f, dt); return; }
            if (On == Phase.Scored) { Roll(dt); if ((Wait -= dt) <= 0) Lineup(false); foreach (var m in Men) if (Array.IndexOf(Men, m) != HumanId) Move(m, Flip(Shape[m.Role], m.Team), 3, dt); return; }
            if (On == Phase.Kickoff) { bool ready = true; for (int i = 0; i < Men.Length; i++) if (i != HumanId) { Move(Men[i], Men[i].Going, 4.5f, dt); ready &= P2.Distance(Men[i].At, Men[i].Going) < 1.5f; } Wait -= dt; if (Wait <= 0 && (ready || Wait < -8)) On = Phase.Play; return; }
            Clock += dt; if (Clock >= Length) { On = Phase.Over; Owner = -1; foreach (var m in Men) m.Going = m.At; return; } Roll(dt); if (On != Phase.Play) return; Possess(); turn ^= 1; for (int k = 0; k < Men.Length; k++) { int i = turn == 0 ? k : Men.Length - 1 - k; /* aucun camp ne joue toujours le premier */ if (i != HumanId) Think(i, dt); }
        }
        // ---- Ballon ------------------------------------------------------------------------------------
        void Roll(float dt)
        {
            if (Owner >= 0 && On == Phase.Play) { var o = Men[Owner]; double a = o.Heading * Math.PI / 180; var to = o.At + new P2((float)Math.Sin(a), (float)Math.Cos(a)) * .75f; to = new P2(Math.Clamp(to.X, -HalfL + .3f, HalfL - .3f), Math.Clamp(to.Z, -HalfW + .3f, HalfW - .3f)); Ball += (to - Ball) * Math.Min(1, dt * 14); High = 0; Rise = 0; Drift = new P2((float)Math.Sin(a), (float)Math.Cos(a)) * o.Speed; return; }
            var was = Ball; Ball += Drift * dt; High += Rise * dt; Rise -= 9.8f * dt; if (High <= 0) { High = 0; Rise = Rise < -1.2f ? -Rise * .52f : 0; } Drift *= MathF.Exp(-dt * (High > .05f ? .12f : .75f));
            if (Math.Abs(Ball.X) >= HalfL && On == Phase.Play) { float k = (HalfL - Math.Abs(was.X)) / Math.Max(1e-4f, Math.Abs(Ball.X) - Math.Abs(was.X)), z = was.Z + (Ball.Z - was.Z) * Math.Clamp(k, 0, 1); int team = Ball.X > 0 ? 0 : 1; if (Math.Abs(z) < Goal - Radius && High < Bar - Radius) { Score[team]++; LastGoal = team; if (Last == HumanId && Last >= 0 && HumanTeam == team) HumanGoals++; serve = 1 - team; On = Phase.Scored; Wait = 3.2f; Owner = -1; } else { Ball.X = Math.Sign(Ball.X) * (HalfL - .02f); Drift.X *= -.55f; } }
            else if (On == Phase.Scored) { float deep = HalfL + 1.7f; if (Math.Abs(Ball.X) > deep) { Ball.X = Math.Sign(Ball.X) * deep; Drift *= .1f; } if (Math.Abs(Ball.Z) > Goal - .2f && Math.Abs(Ball.X) > HalfL) { Ball.Z = Math.Sign(Ball.Z) * (Goal - .2f); Drift.Z *= -.2f; } }
            if (Math.Abs(Ball.Z) >= HalfW) { Ball.Z = Math.Sign(Ball.Z) * (HalfW - .02f); Drift.Z *= -.55f; }
        }
        /// <summary>Qui a le ballon ? Le plus proche à portée de pied ; le gardien arrête aussi les ballons en l'air, s'ils ne vont pas trop vite.</summary>
        void Possess()
        {
            int best = -1; float bd = 9; for (int n = 0; n < Men.Length; n++) { int i = turn == 0 ? n : Men.Length - 1 - n; var m = Men[i]; if (m.Rest > 0) continue; bool keeper = m.Role == 0 && Math.Abs(m.At.X) > HalfL - 12; float reach = keeper ? 1.5f : i == HumanId ? 1.35f : 1.05f, d = P2.Distance(m.At, Ball); if (High > (keeper ? 2.3f : .9f) || d > reach || d >= bd) continue; if (Owner >= 0 && Owner != i && Men[Owner].Team == m.Team) continue; bd = d; best = i; }
            if (best < 0) { if (Owner >= 0 && P2.Distance(Men[Owner].At, Ball) > 2.2f) Owner = -1; return; } if (best == Owner) return;
            var b = Men[best]; if (Owner >= 0) { /* duel : le défenseur ne réussit pas à chaque fois */ if (P2.Distance(b.At, Ball) > .95f) return; if (r.Chance(best == HumanId ? .75f : .3f)) { Men[Owner].Rest = 1.3f; Owner = best; Last = best; } else b.Rest = 1.6f; return; }
            float v = Drift.Length; if (Last >= 0 && Men[Last].Team != b.Team && v > 13) { float miss = b.Role == 0 ? (v - 13) * .034f + P2.Distance(b.At, Ball) * .12f : .6f; if (r.Chance(Math.Min(.85f, miss))) { b.Rest = .5f; Drift *= .8f; return; } } Owner = Last = best;
        }
        public void Kick(int who, P2 dir, float speed, float up) { var m = Men[who]; if (Owner != who) return; Owner = -1; Last = who; m.Rest = .55f; m.Kicked = true; float l = Math.Max(1e-3f, dir.Length); Drift = dir * (speed / l); Rise = up; High = .05f; }
        /// <summary>Tir du joueur humain : `power` de 0 à 1 ; une petite aide ramène vers le cadre un tir qui passerait tout près.</summary>
        public bool Shoot(P2 dir, float power)
        {
            int i = HumanId; if (i < 0 || Owner != i || On != Phase.Play) return false; var goal = Mouth(HumanTeam); float l = Math.Max(1e-3f, dir.Length); dir *= 1 / l; if (dir.X * Way(HumanTeam) > .2f) { float t = (goal.X - Ball.X) / dir.X, z = Ball.Z + dir.Z * t; if (Math.Abs(z) > Goal - .7f && Math.Abs(z) < Goal + 3.5f) dir = new P2(goal.X, Math.Sign(z) * (Goal - .7f)) - Ball; } Shots++; Kick(i, dir, 12 + power * 18, 1 + power * 4.2f); return true;
        }
        /// <summary>Passe du joueur humain : au coéquipier le mieux placé dans la direction regardée.</summary>
        public bool Pass(P2 dir) { int i = HumanId; if (i < 0 || Owner != i || On != Phase.Play) return false; int to = Mate(i, dir * (1 / Math.Max(1e-3f, dir.Length)), .2f); if (to < 0) { Kick(i, dir, 14, .5f); return true; } Feed(i, to); return true; }
        void Feed(int from, int to) { var m = Men[to]; var d = m.At + new P2(Way(m.Team) * 2.2f, 0) - Ball; Kick(from, d, Math.Clamp(7 + d.Length * .55f, 9, 22), .4f); }
        int Mate(int from, P2 dir, float min) { int best = -1; float bs = -1e9f; for (int i = 0; i < Men.Length; i++) { var m = Men[i]; if (i == from || m.Team != Men[from].Team || m.Role == 0) continue; var d = m.At - Men[from].At; float l = d.Length; if (l < 4 || l > 36) continue; float c = (d.X * dir.X + d.Z * dir.Z) / l; if (c < min) continue; float s = c * 4 + Math.Min(6, Foe(m)) - l * .07f + d.X * Way(m.Team) * .16f; foreach (var o in Men) if (o.Team != m.Team) { var q = o.At - Men[from].At; float u = (q.X * d.X + q.Z * d.Z) / (l * l); if (u is > .05f and < 1 && P2.Distance(q, d * u) < 1.8f) s -= 5; } if (min < .15f && s < 0) continue; if (s > bs) { bs = s; best = i; } } return best; }
        float Foe(Man m) { float d = 99; foreach (var o in Men) if (o.Team != m.Team) d = Math.Min(d, P2.Distance(o.At, m.At)); return d; }
        // ---- Joueurs autonomes -------------------------------------------------------------------------
        void Think(int i, float dt)
        {
            var m = Men[i]; float way = Way(m.Team); if (m.Role == 0 && Owner != i) { bool shot = Drift.X * -way > 9 && Owner < 0; float z = Math.Clamp(shot ? Ball.Z + Drift.Z * Math.Max(0, (Ball.X * way + HalfL) / Math.Max(1, Math.Abs(Drift.X))) : Ball.Z * .22f, -Goal, Goal); var at = new P2(-way * (HalfL - 1.2f), z); if (Owner < 0 && !shot && Math.Abs(Ball.Z) < 9 && Ball.X * -way > HalfL - 10) at = Ball; Move(m, at, shot ? 5.2f : 3.6f, dt); return; }
            if (Owner == i)
            {
                var goal = Mouth(m.Team); var to = goal - m.At; float dist = to.Length, foe = Foe(m); if (m.Rest <= 0 && dist < 19 && r.Chance(dt * (dist < 11 ? 4 : 1.5f))) { float far = r.Range(-1f, 1f); var aim = goal + new P2(0, far * (Goal + .9f)) - Ball; Shots++; Kick(i, aim, r.Range(15f, 23f), r.Range(.4f, 3.2f)); return; }
                if (m.Role == 0 ? r.Chance(dt * 1.5f) : foe < 2.4f && r.Chance(dt * 1.1f) || r.Chance(dt * .12f)) { int mate = Mate(i, new P2(way, 0), m.Role == 0 ? .1f : -.35f); if (mate >= 0) { Feed(i, mate); return; } if (m.Role == 0) { Kick(i, new P2(way, r.Range(-.5f, .5f)), 20, 5); return; } }
                float side = 0; foreach (var o in Men) if (o.Team != m.Team) { var d = o.At - m.At; if (d.X * way is > 0 and < 7 && Math.Abs(d.Z) < 3) side += d.Z > 0 ? -1 : 1; } Move(m, m.At + new P2(to.X / dist, to.Z / dist + Math.Clamp(side, -1, 1) * .9f) * 6, 5.3f, dt); return;
            }
            bool ours = Owner >= 0 && Men[Owner].Team == m.Team, press = !ours && m.Rest <= .2f && Closest(i); if (press) { var lead = Ball + Drift * Math.Min(.7f, P2.Distance(m.At, Ball) * .08f); Move(m, lead, 5.6f, dt); return; }
            var home = Flip(Shape[m.Role], m.Team); float push = Ball.X * .62f + way * (ours ? 11 : -2); var spot = new P2(Math.Clamp(home.X + push + way * 6, -HalfL + 3, HalfL - 3), Math.Clamp(home.Z * (ours ? 1.25f : .8f) + Ball.Z * .28f, -HalfW + 2, HalfW - 2)); if (m.Role is 1 or 2) spot.X = way > 0 ? Math.Min(spot.X, 6) : Math.Max(spot.X, -6); Move(m, spot, P2.Distance(m.At, spot) > 9 ? 5.6f : 3.4f, dt);
        }
        /// <summary>Est-ce le joueur de champ de son équipe le plus proche du ballon ? Le joueur humain ne compte pas : ses coéquipiers n'attendent pas après lui.</summary>
        bool Closest(int i) { float d = P2.Distance(Men[i].At, Ball); for (int k = 0; k < Men.Length; k++) if (k != i && k != HumanId && Men[k].Team == Men[i].Team && Men[k].Role != 0 && Men[k].Rest <= .2f && P2.Distance(Men[k].At, Ball) < d) return false; return true; }
        void Move(Man m, P2 to, float speed, float dt)
        {
            var d = to - m.At; float l = d.Length, want = l < .25f ? 0 : Math.Min(speed, l * 2.5f); foreach (var o in Men) if (o != m) { var a = m.At - o.At; float q = a.Length; if (q is > .01f and < .8f) m.At += a * (dt * 1.6f / q); } m.Speed += Math.Clamp(want - m.Speed, -dt * 12, dt * 9); if (l > .02f && m.Speed > .05f) { m.At += d * (Math.Min(l, m.Speed * dt) / l); float yaw = (float)(Math.Atan2(d.X, d.Z) * 180 / Math.PI), turn = ((yaw - m.Heading) % 360 + 540) % 360 - 180; m.Heading += Math.Clamp(turn, -dt * 540, dt * 540); } else { var b = Ball - m.At; float yaw = (float)(Math.Atan2(b.X, b.Z) * 180 / Math.PI), turn = ((yaw - m.Heading) % 360 + 540) % 360 - 180; m.Heading += Math.Clamp(turn, -dt * 200, dt * 200); }
            m.At = new P2(Math.Clamp(m.At.X, -HalfL + .2f, HalfL - .2f), Math.Clamp(m.At.Z, -HalfW + .3f, HalfW - .3f));
        }
        // ---- Récompenses -------------------------------------------------------------------------------
        public const int Win = 600, Draw = 200, Loss = 80, PerGoal = 100;
        public int Pay => HumanTeam < 0 ? 0 : (Score[HumanTeam] > Score[1 - HumanTeam] ? Win : Score[0] == Score[1] ? Draw : Loss) + HumanGoals * PerGoal;
        public static readonly string[] Teams = { "Marlow Rovers", "Cape Union" };
    }
}
