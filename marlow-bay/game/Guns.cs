using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Armes du joueur (choix, visée, tir, rechargement) et tirs des autres. Les gens touchés tombent, les véhicules s'abîment.</summary>
    public sealed class Guns
    {
        readonly Game g; readonly Rng rng = new(71); float wait, reload, hold, alarm, bloom; bool was, zoom; public float Hot, HitMark; public int Hits;
        public Guns(Game g) { this.g = g; }
        SaveData Save => g.Save; public OwnedWeapon Current => Save.Weapon == "" ? null : Save.Weapons.Find(w => w.Id == Save.Weapon); public WeaponSpec Spec => Arsenal.Of(Save.Weapon);
        /// <summary>L'arme est-elle en main ? (à pied, hors de l'eau, hors d'une scène)</summary>
        public bool Drawn => Current != null && g.Player.Aboard == null && !g.Player.Scripted && !g.Player.Swimming && g.Angler is not { On: not Angler.Stage.None } && g.Stadium is not { Playing: true }; public bool Zoom => zoom && Drawn; public bool Ready => Drawn && (zoom || hold > 0); public bool Reloading => reload > 0; public float Bloom => (Spec?.Spread ?? 0) * (zoom ? .55f : 1.25f) + bloom + Mathf.Min(1.6f, g.Player.Speed * .25f);
        /// <summary>Passe à l'arme suivante ; après la dernière, on range tout.</summary>
        public void Swap() { if (Save.Weapons.Count == 0) { g.Hud.Toast("You carry no weapon. Visit a gun shop."); return; } int i = Save.Weapons.FindIndex(w => w.Id == Save.Weapon) + 1; Equip(i >= Save.Weapons.Count ? "" : Save.Weapons[i].Id); }
        public void Equip(string id) { Save.Weapon = id; reload = 0; zoom = false; hold = 0; wait = .25f; Sync(); }
        public void PutAway() { if (Current != null) Equip(""); }
        void Sync() { string want = Drawn ? Save.Weapon : null; if (g.Player.Look.Armed != want) g.Player.Look.Arm(want); }
        public void ToggleZoom() { if (Drawn) zoom = !zoom; }
        public void Reload() { if (!Drawn || reload > 0 || !Arsenal.CanReload(Current)) return; reload = Spec.Reload; g.Player.Look.ReloadFor(reload); Sfx.Clack(g.Player.GlobalPosition); }

        public void Tick(TouchState input, float dt)
        {
            Sync(); wait -= dt; alarm -= dt; hold -= dt; Hot -= dt; HitMark -= dt; bloom = Mathf.Max(0, bloom - dt * 5); if (!Drawn) { zoom = false; reload = 0; hold = 0; was = input.Fire; g.Player.Look.Aiming = false; return; }
            var w = Current; var s = Spec; if (reload > 0 && (reload -= dt) <= 0) { Arsenal.Reload(w); Sfx.Clack(g.Player.GlobalPosition); }
            if (input.Fire) { hold = 1.6f; if (reload <= 0 && wait <= 0 && g.Player.Look.AimWeight > .55f) { if (w.Loaded > 0) Shoot(w, s, was); else if (w.Ammo > 0) Reload(); else if (!was) { Sfx.Clack(g.Player.GlobalPosition); g.Hud.Toast("Out of ammunition."); wait = .4f; } } was = g.Player.Look.AimWeight > .55f; } else was = false;
            if (w.Loaded == 0 && w.Ammo > 0 && wait < -.35f && reload <= 0) Reload(); var l = g.Player.Look; l.Aiming = Ready; l.AimPitch = -Mathf.DegToRad(g.Cam.Pitch - (zoom ? 0 : 3)); if (Ready) l.Watch = g.Player.GlobalPosition + Vector3.Up * 1.6f + -g.Cam.GlobalBasis.Z * 20; else l.Watch = null;
        }
        void Shoot(OwnedWeapon w, WeaponSpec s, bool held)
        {
            Arsenal.Spend(w); wait = s.Auto || !held ? s.Delay : s.Delay * 1.7f; var cam = g.Cam.GlobalTransform; var pivot = g.Player.GlobalPosition + Vector3.Up * 1.5f; var dir = -cam.Basis.Z; float back = Mathf.Max(0, (pivot - cam.Origin).Dot(dir)); var eye = cam.Origin + dir * back; dir = Assist(eye, dir, s); g.Player.Look.Recoil(s.Kick); var muzzle = g.Player.Look.Muzzle; bool person = false, any = false; var mark = muzzle;
            for (int i = 0; i < s.Pellets; i++) { var d = Scatter(dir, Bloom); if (Trace(eye, d, s.Range, s.Damage, out var end, ref person)) any = true; if (i % 3 == 0) g.Fx.Tracer(muzzle, end); if (i == 0) mark = end; } g.Online.Shot(Arsenal.IndexOf(s.Id), mark); g.Fx.Muzzle(muzzle, dir, s.Pellets > 1 ? 1.6f : s.Long ? 1.1f : .85f); Sfx.Shot(s.Id, muzzle); bloom = Mathf.Min(2.6f, bloom + s.Kick * .7f); g.Cam.Pitch -= s.Kick * (zoom ? .55f : .8f); g.Cam.Yaw += rng.Range(-.3f, .3f) * s.Kick; if (any) { HitMark = .16f; Hits++; }
            g.Population.Panic(g.Player.GlobalPosition, 60, 9); if (person) { Hot = 60; return; } if (alarm > 0) return; alarm = 7; if (g.Police.Nearest < 160 || g.Population.Crowd(g.Player.GlobalPosition, 90) > 0) g.Report(Crime.Shooting, "Shots fired"); 
        }
        /// <summary>Canon de bord d'un appareil armé : tire vers le centre de l'écran, dans un cône devant le nez.</summary>
        static readonly WeaponSpec Gatling = new() { Id = "rifle", Name = "Nose cannon", Damage = 62, Range = 480, Spread = .55f, Delay = .1f, Kick = .2f, Auto = true };
        public void Cannon(Vehicle v)
        {
            if (wait > 0 || v.Health <= 0) return; wait = Gatling.Delay; var x = v.GlobalTransform; var f = -x.Basis.Z; var muzzle = x * new Vector3(0, v.Spec.Heli ? .92f : 1.55f, -v.Spec.Length * .5f - .9f); var cam = g.Cam.GlobalTransform; var look = -cam.Basis.Z; var q = PhysicsRayQueryParameters3D.Create(cam.Origin, cam.Origin + look * Gatling.Range, U.World | U.Vehicles, new Godot.Collections.Array<Rid> { v.GetRid() }); var r = g.GetWorld3D().DirectSpaceState.IntersectRay(q); var to = r.Count > 0 ? (Vector3)r["position"] : cam.Origin + look * Gatling.Range; var dir = (to - muzzle).Normalized(); if (dir.AngleTo(f) > Mathf.DegToRad(38)) dir = f;
            marks.Clear(); dir = Scatter(Assist(muzzle, dir, Gatling), Gatling.Spread); bool person = false; if (Trace(muzzle, dir, Gatling.Range, Gatling.Damage, out var end, ref person)) { HitMark = .16f; Hits++; } g.Online.Shot(Arsenal.All.Length, end); g.Fx.Tracer(muzzle, end); g.Fx.Muzzle(muzzle, dir, 1.5f); Sfx.Shot("rifle", muzzle); if (person) Hot = 60; if (alarm > 0) return; alarm = 7; g.Population.Panic(end, 60, 9); if (g.Garrison.Inside && !g.Army.Pass) g.Garrison.Provoke(); if (g.Population.Crowd(end, 90) > 0 || g.Police.Nearest < 160) g.Report(Crime.Shooting, "Shots fired");
        }
        Vector3 Scatter(Vector3 d, float deg) { float r = Mathf.DegToRad(deg) * Mathf.Sqrt(rng.Value()), a = rng.Value() * Mathf.Tau; var x = d.Cross(Vector3.Up).Normalized(); var y = x.Cross(d); return (d + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * r).Normalized(); }

        // ---- Personnes visées ------------------------------------------------------------
        /// <summary>Quelqu'un qu'une balle peut atteindre.</summary>
        public readonly struct Mark { public readonly Vector3 Foot; public readonly float Tall; public readonly bool Foe; public readonly object Who; /// <summary>Épaisseur : 30 cm pour une personne.</summary>
            public readonly float Wide; public Mark(Vector3 foot, float tall, bool foe, object who, float wide = .3f) { Wide = wide; Foot = foot; Tall = tall; Foe = foe; Who = who; } }
        readonly List<Mark> marks = new();
        List<Mark> Marks() { marks.Clear(); g.Population.Marks(marks); g.Police.Marks(marks); g.Online.Marks(marks); g.Visitors.Marks(marks); g.Army.Aimed(marks); return marks; }
        /// <summary>Aide à la visée : à l'écran tactile, un tir presque juste devient juste.</summary>
        Vector3 Assist(Vector3 eye, Vector3 dir, WeaponSpec s)
        {
            float best = 1; var pick = dir; foreach (var m in Marks()) { var c = m.Foot + Vector3.Up * m.Tall * .68f; var to = c - eye; float d = to.Length(); if (d > s.Range || d < .5f) continue; float off = Mathf.RadToDeg(dir.AngleTo(to)) / ((m.Foe ? 7.5f : 3) + 40 / Mathf.Max(5, d)); if (off < best && !U.Ray(g, eye, c, U.World, out _)) { best = off; pick = to / d; } } return pick;
        }
        /// <summary>Suit une balle du joueur. Vrai si elle touche quelqu'un ou un véhicule.</summary>
        bool Trace(Vector3 eye, Vector3 dir, float range, float damage, out Vector3 end, ref bool person)
        {
            var q = PhysicsRayQueryParameters3D.Create(eye, eye + dir * range, U.World | U.Vehicles); var r = g.GetWorld3D().DirectSpaceState.IntersectRay(q); float reach = r.Count > 0 ? eye.DistanceTo((Vector3)r["position"]) : range; Mark? who = null; foreach (var m in marks.Count > 0 ? marks : Marks()) { if (Meets(eye, dir, reach, m.Foot + Vector3.Up * .25f, m.Foot + Vector3.Up * (m.Tall - .12f), m.Wide, out float at)) { reach = at; who = m; } }
            end = eye + dir * reach; float force = damage * Mathf.Lerp(1, .55f, reach / range); if (who is { } hit) { g.Fx.Puff(end, -dir, new Color(.55f, .5f, .45f)); person |= hit.Who is not Friend and not Invasion and not Army.Mark and not Actor { Raider: true }; Strike(hit.Who, force); return true; }
            if (r.Count == 0) return false; var n = (Vector3)r["normal"]; if (r["collider"].AsGodotObject() is Vehicle v) { g.Fx.Puff(end, n, new Color(1, .8f, .4f)); Sfx.Ping(end); if (v.Remote != null) { g.Online.Hit(v.Remote, force, true); return true; } v.Shot(force); if (v.Driver != null) v.Driver.Remember(MemoryKind.Hurt, Citizen.PlayerId, g.Clock.Total); return true; } g.Fx.Puff(end, n, new Color(.62f, .58f, .5f)); return false;
        }
        /// <summary>Distance le long du rayon où il passe à moins de `r` d'un segment vertical.</summary>
        public static bool Meets(Vector3 o, Vector3 d, float max, Vector3 a, Vector3 b, float r, out float at)
        {
            at = 0; var u = b - a; var w = o - a; float uu = u.Dot(u), ud = u.Dot(d), uw = u.Dot(w), dw = d.Dot(w), den = uu - ud * ud; float s = den < 1e-6f ? 0 : Mathf.Clamp((uw - ud * dw) / den, 0, 1); float t = Mathf.Max(0, s * ud - dw); s = Mathf.Clamp((uw + t * ud) / uu, 0, 1); t = Mathf.Max(0, s * ud - dw); if (t > max || (o + d * t).DistanceTo(a + u * s) > r) return false; at = Mathf.Max(0, t - r * .8f); return true;
        }
        void Strike(object who, float dmg)
        {
            var hit = who switch { Friend x => x.Look, Body x => x.Shape, Actor x => x.Look, Police.Cop x => x.Look, _ => null }; if (GodotObject.IsInstanceValid(hit)) hit.Flinch(hit.GlobalPosition - g.Player.GlobalPosition, Mathf.Clamp(dmg * .035f, .6f, 1.8f));
            switch (who)
            {
                case Friend f: g.Online.Hit(f, dmg, false); break;
                case Body b: if (b.IsDown) return; b.Who.Remember(MemoryKind.Hurt, Citizen.PlayerId, g.Clock.Total); b.KnockDown("Got shot", 14); Hot = 60; g.Report(b.Who.Job == Job.Officer ? Crime.RammedPolice : Crime.ArmedAssault, b.Who.Name + " was shot"); break;
                case Invasion ship: ship.Struck(dmg); break;
                case Army.Mark m: g.Army.Struck(m, dmg); break;
                case Actor { Raider: true } x: x.Hit(dmg); break;
                case Actor a: { bool foe = a.Hostile; if (a.Guard) g.Garrison.Provoke(); if (a.Hit(dmg)) { Hot = 60; g.Report(a.Law ? Crime.RammedPolice : Crime.ArmedAssault, a.Guard ? "A guard is down" : "Someone was shot"); } else if (!foe) a.Scare(g.Player.GlobalPosition, 8); break; }
                case Police.Cop u: u.Life -= dmg; Hot = 60; if (u.Life <= 0 && !u.Down) { g.Police.Fell(u); g.Report(Crime.ArmedAssault, "A constable is down"); } break;
            }
        }

        // ---- Tirs des autres ----------------------------------------------------------------
        /// <summary>Quelqu'un tire sur le joueur : la balle part vraiment de son arme, et touche d'autant plus qu'il est proche et que l'on bouge peu.</summary>
        public void Against(Human who, WeaponSpec s, float skill)
        {
            var from = who.Muzzle; var me = g.Player; var chest = me.GlobalPosition + Vector3.Up * (me.Car != null ? .9f : 1.2f); float d = from.DistanceTo(chest), odds = skill * Mathf.Clamp(1.15f - d / s.Range, .12f, 1) * (me.Speed > 4.5f ? .55f : me.Speed > 1.5f ? .8f : 1); bool hit = rng.Chance(odds); var aim = hit ? chest : chest + new Vector3(rng.Range(-1f, 1f), rng.Range(-.6f, .9f), rng.Range(-1f, 1f)) * 1.1f; var dir = (aim - from).Normalized(); who.Recoil(s.Kick); g.Fx.Muzzle(from, dir); Sfx.Shot(s.Id, from); bool ray = s == Invaders.Ray;
            var q = PhysicsRayQueryParameters3D.Create(from, from + dir * (hit ? d : s.Range), U.World | U.Vehicles); if (me.Car != null) q.Exclude = new Godot.Collections.Array<Rid> { me.Car.GetRid() }; var r = g.GetWorld3D().DirectSpaceState.IntersectRay(q); var end = r.Count > 0 ? (Vector3)r["position"] : from + dir * (hit ? d : 60); g.Fx.Tracer(from, end, ray); if (r.Count > 0) { g.Fx.Puff(end, (Vector3)r["normal"], new Color(.62f, .58f, .5f)); if (r["collider"].AsGodotObject() is Vehicle v) v.Shot(s.Damage * .5f); return; } if (!hit) return;
            if (me.Car != null) { me.Car.Shot(s.Damage * .8f); me.Hurt(s.Damage * .12f); Sfx.Ping(chest); } else { me.Hurt(s.Damage * .3f); me.Look.Flinch(dir, Mathf.Clamp(s.Damage * .03f, .6f, 1.5f)); g.Fx.Puff(chest, -dir, new Color(.55f, .5f, .45f)); }
        }

        /// <summary>Explosion : souffle les véhicules, renverse les gens, blesse le joueur. `mine` : le joueur en est la cause.</summary>
        public void Blast(Vector3 at, float r, float damage, bool mine, Vehicle self = null)
        {
            g.Fx.Fire(at, r); Sfx.Boom(at); if (mine) g.Online.Boom(at, r); foreach (var v in g.Population.All) { float d = v.GlobalPosition.DistanceTo(at); if (v == self || d > r) continue; float k = 1 - d / r; v.Shot(damage * k * 4); v.Shove(((v.GlobalPosition - at).Normalized() + Vector3.Up * .8f) * k * 6); }
            foreach (var m in Marks()) { float d = m.Foot.DistanceTo(at); if (d > r) continue; switch (m.Who) { case Body b: b.KnockDown("Caught in an explosion", 14); break; case Actor a: a.Hit(damage * 2 * (1 - d / r)); break; case Police.Cop u: u.Life -= damage * (1 - d / r) * 2; if (u.Life <= 0 && !u.Down) g.Police.Fell(u); break; } }
            float me = g.Player.GlobalPosition.DistanceTo(at); if (me < r) { g.Player.Look.Flinch(g.Player.GlobalPosition - at, 2 * (1 - me / r)); g.Player.Hurt(damage * (1 - me / r)); } g.Population.Panic(at, 90, 10); if (mine && g.Population.Crowd(at, 120) > 0) g.Report(Crime.ArmedAssault, "Explosion reported");
        }
    }
}
