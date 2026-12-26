using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Garnison de Fort Petrel : sentinelles, mise en garde à l'entrée, riposte, caisse d'armes. Les gardes n'existent que lorsque le joueur approche.</summary>
    public sealed class Garrison
    {
        /// <summary>Calme, sommation, hostilités.</summary>
        public enum Mood { Calm, Warning, Hostile }
        readonly Game g; readonly List<Actor> guards = new(); float left, away; int taken = -1; public Mood State { get; private set; } public IReadOnlyList<Actor> Guards => guards; public static readonly P2 Crate = new(230, 1945.6f);
        /// <summary>Postes : ronde entre deux points ; hauteur de la plate-forme pour les miradors.</summary>
        static readonly (P2 a, P2 b, float perch)[] Posts =
        {
            (new P2(557, 1967.4f), new P2(557, 1967.4f), 0), (new P2(556, 1956.4f), new P2(540, 1956), 0), (new P2(470, 1950), new P2(470, 1905), 0), (new P2(396, 1950), new P2(432, 1950), 0), (new P2(300, 1926), new P2(380, 1926), 0), (new P2(236, 1942), new P2(280, 1942), 0),
            (new P2(100, 1940), new P2(200, 1940), 0), (new P2(80, 1916), new P2(80, 1892), 0), (new P2(550, 1849), new P2(550, 1849), 7.13f), (new P2(547, 1982), new P2(547, 1982), 7.13f), (new P2(-80, 1981), new P2(-80, 1981), 7.13f)
        };
        public Garrison(Game g) => this.g = g;
        /// <summary>Le joueur est-il dans l'enceinte ? À plus de 45 m de haut, il ne fait que survoler.</summary>
        public bool Inside => Map.Base.Has(g.Player.Pos, -1.5f) && g.Player.GlobalPosition.Y < Map.Base.Y + 45;
        public void Provoke() { if (State == Mood.Hostile) { away = 0; return; } State = Mood.Hostile; away = 0; bool first = true; foreach (var a in guards) if (a.Upright) { a.Hostile = true; if (first) { a.Say("Intruder! Open fire!"); first = false; } } if (guards.Count > 0) g.Hud.Toast("Fort Petrel opens fire. Get out!"); }
        void Calm() { State = Mood.Calm; foreach (var a in guards) a.Hostile = false; }
        public void Tick(float dt)
        {
            float d = Map.Base.Edge(g.Player.Pos); guards.RemoveAll(a => !GodotObject.IsInstanceValid(a) || a.Finished); if (d > 230) { foreach (var a in guards) a.Finished = true; if (guards.Count > 0) guards.Clear(); Calm(); return; } if (d > 160) return;
            if (guards.Count == 0) for (int i = 0; i < Posts.Length; i++) { if (g.Save.Quality == 0 && i is 5 or 7) continue; var (a, b, perch) = Posts[i]; var m = g.Population.Cast(Actor.Create(g, 60 + i * 7, false, null)); m.Post(a, b, perch); guards.Add(m); }
            if (State == Mood.Hostile) { away = d > 45 || g.Player.GlobalPosition.Y > 140 ? away + dt : 0; if (away > 14) Calm(); return; }
            if (!Inside || g.Army.Pass) { if (State == Mood.Warning && (away += dt) > 2.5f) Calm(); return; } away = 0; if (State == Mood.Calm) { State = Mood.Warning; left = 8; g.Hud.Toast("Restricted area. Leave now or the guards will shoot."); Closest()?.Say("Halt! This is a restricted area!"); return; }
            if ((left -= dt) > 0) return; Provoke(); g.Report(Crime.Trespass, "Trespassing at Fort Petrel", true);
        }
        Actor Closest() { Actor best = null; float d = 1e9f; foreach (var a in guards) { float q = a.GlobalPosition.DistanceTo(g.Player.GlobalPosition); if (a.Upright && q < d) { d = q; best = a; } } return best; }
        /// <summary>Caisse d'armes, garnie une fois par jour.</summary>
        public bool Supplies => g.Player.Car == null && taken != g.Clock.Day && P2.Distance(g.Player.Pos, Crate) < 2.4f;
        public void Take() { taken = g.Clock.Day; bool had = g.Save.Weapons.Exists(w => w.Id == "rifle"); Arsenal.Give(g.Save, "rifle", 3); foreach (var w in g.Save.Weapons) if (w.Id != "rifle") Arsenal.Give(g.Save, w.Id); Sfx.Clack(g.Player.GlobalPosition); g.Hud.Toast(had ? "Ammunition for all your weapons." : Arsenal.Of("rifle").Name + " is yours, with ammunition."); }
    }

    public sealed partial class Actor
    {
        P2 postA, postB; float perch, pause, shot, sight, stuck; int burst; bool seen, soldier, back; Vector3 last;
        public void Post(P2 a, P2 b, float up) { Guard = soldier = true; postA = a; postB = b; perch = up; mode = Mode.Guard; Life = 90; Dress(); Look.Arm("rifle"); var at = a + (b - a) * (seed % 7 / 7f); GlobalPosition = new Vector3(at.X, U.GroundY(at) + up, -at.Z); GlobalBasis = new Basis(Vector3.Up, -Mathf.DegToRad(up > 0 ? U.Yaw(at - Map.Base.Center) : 90)); ResetPhysicsInterpolation(); Hostile = g.Garrison.State == Garrison.Mood.Hostile; }
        void Watch(float dt)
        {
            var me = g.Player.GlobalPosition; var chest = me + Vector3.Up * 1.1f; var eye = GlobalPosition + Vector3.Up * 1.55f; float d = eye.DistanceTo(chest); Look.Pose = Pose.Move; Look.Aiming = false; Look.Watch = null; if ((sight -= dt) <= 0) { sight = .25f; seen = d < 130 && !U.Ray(this, eye, chest, U.World, out _); if (seen) last = me; }
            var mood = g.Garrison.State; if (mood == Garrison.Mood.Warning && seen && d < 60) { Look.Watch = chest; Face(me - GlobalPosition, dt); return; } Hostile = mood == Garrison.Mood.Hostile; if (!Hostile) { Patrol(dt); return; }
            if (seen && (d < 38 || perch > 0))
            {
                var to = chest - (GlobalPosition + Vector3.Up * 1.42f); Face(to, dt); Look.Aiming = true; Look.AimPitch = Mathf.Atan2(to.Y, new Vector2(to.X, to.Z).Length()); if ((shot -= dt) > 0 || Look.AimWeight < .95f) return; if (--burst <= 0) { burst = 3 + seed % 3; shot = .9f + seed % 5 * .22f; } else shot = .13f; g.Guns.Against(Look, Arsenal.Of("rifle"), d < 20 ? .34f : .24f); return;
            }
            if (perch <= 0 && last != Vector3.Zero && Map.Base.Has(U.P(last), 30)) Step(last, 4.6f, dt); else Patrol(dt);
        }
        /// <summary>Ronde à pas lents, avec un arrêt à chaque bout.</summary>
        void Patrol(float dt) { if (perch > 0 || P2.Distance(postA, postB) < 1) { if (P2.Distance(Pos, postA) > 1.5f && perch <= 0) Step(U.V(postA, 0), 2, dt); return; } if (pause > 0) { pause -= dt; return; } var goal = back ? postA : postB; if (P2.Distance(Pos, goal) < 1) { back = !back; pause = 2.5f + seed % 4; return; } Step(U.V(goal, 0), 1.35f, dt); }
        void Step(Vector3 goal, float v, float dt)
        {
            var dir = goal - GlobalPosition; dir.Y = 0; if (dir.LengthSquared() < 1) return; dir = dir.Normalized(); if ((probe -= dt) <= 0) { probe = .2f; var e = GlobalPosition + Vector3.Up; wall = U.Ray(this, e, e + dir * 1.8f, U.World | U.Vehicles, out _); if (wall) stuck = 1.1f; } if ((stuck -= dt) > 0) dir = dir.Rotated(Vector3.Up, seed % 2 == 0 ? 1.4f : -1.4f);
            var p = GlobalPosition + dir * v * dt; p.Y = Mathf.Lerp(p.Y, U.GroundY(p), Mathf.Min(1, dt * 12)); if (Raider ? U.GroundY(U.P(p), GlobalPosition.Y + 1) < GlobalPosition.Y - 2 : !Map.Base.Has(U.P(p), 14)) return; GlobalPosition = p; Face(dir, dt); Look.Speed = v;
        }
    }
    public sealed partial class Human
    {
        /// <summary>Treillis vert olive et casquette.</summary>
        public void WearSoldier(int look) { var r = new Rng(look % 36 + 1); int skin = r.Pick(Skins), hair = r.Pick(Hairs); var l = Design(look, look % 3 == 0, 30, 1, null, "dock", skin, hair, 0x5F664A, 0x4A5038, 0x1E1C18, 0x4A5038, 0, Extra.None); bool braid = l.Hair is "hair_braid01" or "hair_ponytail01"; Put(l with { Body = look % 4 == 1 ? "army" : "guard", Deco = 8, Hat = look % 5 == 2 ? "net" : "steel", Hair = braid ? "hair_bob01" : l.Hair, Mask = look % 7 == 3 ? "mask_cowl" : null }, look, 30, 1); }
    }
}
