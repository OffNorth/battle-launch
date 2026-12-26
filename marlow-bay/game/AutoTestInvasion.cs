using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Nuit d'invasion (partie M) : la soucoupe vient seule le bon soir, on repousse trois vagues au fusil, on l'abat ; on peut aussi fuir.</summary>
        IEnumerator<double> PartInvasion()
        {
            var x = g.Visitors; var s = g.Save; Fresh(); g.Weather.Force(Weather.Clear); Go(City.Start); yield return .5; int day = g.Clock.Day; g.Clock.Day = 2; g.Clock.Hour = 22; yield return 6; Check("deuxième soir : une nuit ordinaire", x.On == Invasion.Stage.None); g.Clock.Day = Invaders.First; g.Clock.Hour = 20; yield return 5.5; Check("avant 21 h 30, rien", x.On == Invasion.Stage.None); g.Clock.Hour = 22;
            for (float q = 0; q < 14 && x.On == Invasion.Stage.None; q += .25f) yield return .25; float far = P2.Distance(x.Site, g.Player.Pos); Check("troisième soir : elle descend près du joueur", x.On == Invasion.Stage.Arrive && far is > 25 and < 85 && x.At.Y > 60 && g.Visitors.News != null, $"{x.On} à {far:0} m"); g.Player.Look.Visible = true;
            Arsenal.Give(s, "rifle", 6); g.Guns.Equip("rifle"); int cash = s.Money, killed = 0; float hurt = 0, life = 100; bool shot = false, core = false; double busy = 0; string seen = ""; var was = x.On;
            for (float q = 0; q < 200 && x.On is not (Invasion.Stage.None or Invasion.Stage.Fall); q += .05f)
            {
                if (g.Player.Health < life) hurt += life - g.Player.Health; g.Player.Health = life = 100; g.Law.ClearAll(); if (x.On == Invasion.Stage.Core && !core) { core = true; Shot("251_reacteur"); }
                Vector3? goal = null; var me = g.Player.GlobalPosition + Vector3.Up * 1.5f; if (x.On == Invasion.Stage.Core) goal = x.At + Vector3.Down * 2.2f; else { var c = x.Crew.Where(a => a.Upright && a.GlobalPosition.Y < me.Y + 4 && !U.Ray(g, me, a.GlobalPosition + Vector3.Up * 1.2f, U.World, out _)).OrderBy(a => P2.Distance(a.Pos, g.Player.Pos)).FirstOrDefault(); if (c != null) goal = c.GlobalPosition + Vector3.Up * 1.15f; }
                if (goal is { } to) { var cam = g.Cam.GlobalPosition; var d = to - cam; g.Cam.Yaw = U.Yaw(new P2(d.X, -d.Z)); g.Cam.Pitch = -Mathf.RadToDeg(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length())); g.Input.Fire = true; } else g.Input.Fire = false; if (!shot && x.Crew.Count(a => a.Upright) >= 3 && q > 8) { shot = true; Shot("250_visiteurs"); }
                g.Input.Move = x.On == Invasion.Stage.Core && goal is { } t2 && U.Ray(g, me, t2, U.World, out _) ? new Vector2(0, 1) : q % 9 > 8 ? new Vector2((int)(q / 9) % 2 * 2 - 1, 0) : Vector2.Zero; if (g.Guns.Current is { } w) w.Ammo = 300; if (was != x.On || x.Wave > killed) { was = x.On; killed = x.Wave; seen += $" {q:0}s:{x.On}{x.Wave}"; } busy = System.Math.Max(busy, x.Crew.Count); yield return .05;
            }
            g.Input.Clear(); int all = Enumerable.Range(1, Invaders.Waves).Sum(n => Invaders.Wave(n, s.Quality == 0)); Check("trois vagues repoussées, puis la soucoupe abattue", x.On == Invasion.Stage.Fall && x.Beaten == all, $"{x.Beaten}/{all} visiteurs, coque {x.Hull:0},{seen}"); Check("les visiteurs se défendent, sans massacre", hurt is > 5 and < 400, $"{hurt:0} points perdus"); Check("primes versées", s.Money - cash == all * Invaders.Kill + Invaders.Downed, $"+${s.Money - cash}"); Check("aucun délit : ce ne sont pas des habitants", g.Law.State == LawState.Clear);
            yield return 4; Check("elle s'écrase et disparaît", x.On == Invasion.Stage.None && x.Crew.Count == 0); yield return 11; Check("une seule fois par soir", x.On == Invasion.Stage.None);
            g.Player.Health = 100; bool ok = false; for (int i = 0; i < 6 && !ok; i++) { ok = x.Start(); yield return .2; } for (float q = 0; q < 14 && x.Crew.Count < 2; q += .25f) yield return .25; Go(x.Site + new P2(0, -260)); yield return 1; Check("s'éloigner suffit pour leur échapper", ok && x.On is Invasion.Stage.Leave or Invasion.Stage.None && x.Crew.Count == 0); for (float q = 0; q < 12 && x.On != Invasion.Stage.None; q += .25f) yield return .25; Check("la soucoupe repart", x.On == Invasion.Stage.None); g.Guns.PutAway(); g.Clock.Day = day; g.Clock.Hour = 12;
        }
    }
}
