using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Nuit d'invasion : une soucoupe descend près du joueur, dépose trois vagues de visiteurs armés, puis découvre son réacteur, que l'on peut abattre.
    /// Partir assez loin suffit pour l'éviter. Seulement hors ligne : les autres joueurs ne la verraient pas.
    /// </summary>
    public sealed class Invasion
    {
        public enum Stage { None, Arrive, Fight, Core, Fall, Leave }
        readonly Game g; readonly Rng rng = new(977); public Stage On { get; private set; } public int Wave { get; private set; } public float Hull { get; private set; } public Vector3 At => ship?.GlobalPosition ?? Vector3.Zero; public P2 Site { get; private set; } public int Beaten { get; private set; }
        readonly List<Actor> crew = new(); public IReadOnlyList<Actor> Crew => crew; Node3D ship; MeshInstance3D beam; OmniLight3D glow; AudioStreamPlayer3D hum; float t, next, bolt, fear, high, spin, look = 10; int due; bool smoking; readonly List<(MeshInstance3D m, Vector3 v, float t)> bolts = new();
        public Invasion(Game g) => this.g = g; static bool Ok(GodotObject o) => o != null && GodotObject.IsInstanceValid(o) && !(o is Node n && n.IsQueuedForDeletion());
        public P2? Aim => On is Stage.Arrive or Stage.Fight or Stage.Core ? Site : null; public string News => On is Stage.Arrive or Stage.Fight or Stage.Core ? "Strange lights over " + City.DistrictName(City.DistrictAt(Site)) + ". Stay indoors." : null;
        bool Light => g.Save.Quality == 0; bool Room => !g.InOnlineLife && !g.Engaged && !g.Race.Active && !g.Drift.Active && !g.Inn.Active && g.Law.State == LawState.Clear && g.Ending == Game.Fate.None && g.Player.Aboard is not { IsAir: true } and not { IsBoat: true } && !g.Player.Swimming && !Map.Base.Has(g.Player.Pos, 260);

        public void Tick(float dt)
        {
            Fly(dt); if (On == Stage.None) { if ((look -= dt) > 0) return; look = 5; if (g.Clock.Hour > 21.5f && g.Save.Invaded < g.Clock.Day && Invaders.Tonight(g.Clock.Day) && Room) Start(); return; }
            t += dt; crew.RemoveAll(a => !Ok(a) || a.Finished || a.Gone); if (On is Stage.Fall or Stage.Leave) return; float d = P2.Distance(g.Player.Pos, Site); if (g.Ending != Game.Fate.None || g.InOnlineLife || d > 210) { Withdraw(d > 210 ? "The visitors lost your trail." : null); return; }
            if ((fear -= dt) <= 0) { fear = 5; g.Population.Panic(U.V(Site, U.GroundY(Site)), 90, 8); }
            switch (On)
            {
                case Stage.Arrive: if (t > 7) { On = Stage.Fight; Call(1); } break;
                case Stage.Fight: if (due > 0) { if ((next -= dt) <= 0) { next = 1.1f; Drop(); } } else if (crew.Count == 0) { if (Wave < Invaders.Waves) Call(Wave + 1); else { On = Stage.Core; t = 0; bolt = 3; g.Hud.Banner("The ship is opening up"); g.Hud.Toast("Its reactor is exposed. Shoot it before it leaves!"); } } break;
                case Stage.Core: if ((bolt -= dt) <= 0) { bolt = 2.6f; Fire(); } if (t > 75) { g.Economy.Earn(Invaders.Held, "Held off the visitors"); Withdraw("They are leaving. You held the street."); } break;
            }
        }
        /// <summary>Fait venir la soucoupe au-dessus d'une rue dégagée, à portée de vue ; faux s'il n'y a pas la place.</summary>
        public bool Start(P2? here = null)
        {
            if (On != Stage.None) return false; bool found = here != null; P2 at = here ?? default; float y = U.GroundY(at); for (int i = 0; i < 24 && !found; i++) { if (!g.Population.Lane(g.Player.Pos, 34, 80, out at, out _, out y)) return false; y = U.GroundY(at, y + 2); found = true; for (int k = 0; k < 5 && found; k++) { var o = new Vector3(at.X + (k == 1 ? 7 : k == 2 ? -7 : 0), y + 2.5f, -at.Z + (k == 3 ? 7 : k == 4 ? -7 : 0)); if (U.Ray(g, o, o + Vector3.Up * 60, U.World, out _)) found = false; } }
            if (!found) return false; Site = at; high = y; g.Save.Invaded = g.Clock.Day; On = Stage.Arrive; t = 0; Wave = 0; Beaten = 0; due = 0; Hull = Invaders.Hull; smoking = false; Build(); ship.GlobalPosition = U.V(at, y + 190); ship.ResetPhysicsInterpolation(); g.Hud.Banner("Something is coming down"); g.Hud.Toast(g.Save.Weapons.Count > 0 ? "Visitors! Draw your weapon, or get well away from the light." : "Visitors! You are unarmed: get well away from the light."); return true;
        }
        void Call(int n) { Wave = n; due = Invaders.Wave(n, Light); next = .2f; g.Hud.Banner($"Wave {n} of {Invaders.Waves}"); }
        void Drop()
        {
            due--; bool chief = Wave == Invaders.Waves && due == 0; float a = rng.Value() * Mathf.Tau; var p = Site + new P2(Mathf.Cos(a), Mathf.Sin(a)) * 2.4f; var m = g.Population.Cast(Actor.Create(g, rng.Range(0, 9999), false, null)); m.Land(U.V(p, ship.GlobalPosition.Y - 2), chief); crew.Add(m); Sfx.Beam(U.V(p, high));
        }
        /// <summary>Un visiteur vient de tomber sous les coups du joueur.</summary>
        public void Down() { Beaten++; g.Economy.Earn(Invaders.Kill, "Visitor down"); }
        /// <summary>Le réacteur prend une balle.</summary>
        public void Struck(float dmg)
        {
            if (On != Stage.Core) return; Hull -= dmg; if (!smoking && Hull < Invaders.Hull * .5f) { smoking = true; g.Hud.Toast("It is failing. Keep shooting!"); } if (Hull > 0) return; On = Stage.Fall; t = 0; g.Hud.Banner("You brought it down!"); g.Economy.Earn(Invaders.Downed, "Brought down the ship"); { int won = new[] { 18, 19, 20 }.FirstOrDefault(v => Self.Gift(g.Save, Trait.Wear, v)); if (won > 0) g.Hud.Toast(Self.Of(Trait.Wear).Items[won].Name + " salvaged from the wreck. It is in your wardrobe."); } g.Society.PlayerDeed("They fought off the visitors in " + City.PlaceName(Site), .7f, Site, 260);
        }
        /// <summary>Pour les photos : passe tout de suite au réacteur découvert.</summary>
        public void Expose() { Wave = Invaders.Waves; due = 0; On = Stage.Core; t = 0; bolt = 99; }
        void Withdraw(string why) { if (On is Stage.None or Stage.Leave or Stage.Fall) return; On = Stage.Leave; t = 0; foreach (var a in crew) if (Ok(a)) a.Finished = true; crew.Clear(); if (why != null) g.Hud.Toast(why); }
        public void Clear() { foreach (var a in crew) if (Ok(a)) a.Finished = true; crew.Clear(); foreach (var b in bolts) b.m.QueueFree(); bolts.Clear(); if (Ok(ship)) ship.QueueFree(); ship = null; On = Stage.None; }
        public void Marks(List<Guns.Mark> l) { if (On == Stage.Core && Ok(ship)) l.Add(new Guns.Mark(ship.GlobalPosition + Vector3.Down * 3.2f, 2.6f, true, this, 1.5f)); }

        // ---- La soucoupe -----------------------------------------------------------------------------
        void Fly(float dt)
        {
            for (int i = bolts.Count - 1; i >= 0; i--) { var (m, v, life) = bolts[i]; var a = m.GlobalPosition; var b = a + v * dt; bool hit = U.Ray(g, a, b, U.World | U.Vehicles, out var at) || b.DistanceTo(g.Player.GlobalPosition + Vector3.Up) < 1.1f; if (!hit && (life -= dt) > 0) { m.GlobalPosition = b; bolts[i] = (m, v, life); continue; } bolts.RemoveAt(i); m.QueueFree(); if (hit) g.Guns.Blast(b, 3.6f, 20, false); }
            if (!Ok(ship)) { if (On is Stage.Fall or Stage.Leave) On = Stage.None; return; } spin += dt * (On == Stage.Core ? 1.4f : .7f); var p = ship.GlobalPosition; float want = high + (On switch { Stage.Core => 15, Stage.Leave => 260, _ => 21 }); float sway = Mathf.Sin(spin * 1.3f) * .5f; var tilt = Vector3.Zero;
            if (On == Stage.Fall) { float k = Mathf.Min(1, t / 2.6f); p.Y = Mathf.Lerp(high + 15, high + 1.4f, k * k); tilt = new Vector3(k * .3f, 0, k * .22f); if (k >= 1) { g.Guns.Blast(p, 8, 45, false); g.Fx.Fire(p + new Vector3(3, 0, 2), 6); ship.QueueFree(); ship = null; On = Stage.None; foreach (var b in bolts) b.m.QueueFree(); bolts.Clear(); return; } }
            else { p.Y = Mathf.MoveToward(p.Y, want + sway, dt * Mathf.Clamp(Mathf.Abs(want - p.Y) * .9f, 1.2f, 70)); if (On == Stage.Leave && p.Y > high + 235) { ship.QueueFree(); ship = null; On = Stage.None; return; } }
            ship.GlobalPosition = p; ship.Basis = Basis.FromEuler(new Vector3(tilt.X, spin, tilt.Z)); bool lit = On == Stage.Fight && (due > 0 || crew.Exists(a => Ok(a) && a.Sinking)); beam.Visible = lit; if (lit) { float h = p.Y - 1 - high; beam.GlobalTransform = new Transform3D(Basis.FromScale(new Vector3(1, h, 1)), new Vector3(p.X, high + h * .5f, p.Z)); } glow.LightEnergy = On == Stage.Core ? 5 + Mathf.Sin(spin * 9) * 2 : 3.4f; glow.LightColor = On is Stage.Core or Stage.Fall ? new Color(1, .45f, .25f) : new Color(.45f, 1, .7f);
        }
        void Fire()
        {
            var from = ship.GlobalPosition + Vector3.Down * 3.4f; var to = g.Player.GlobalPosition + Vector3.Up * .8f; if (U.Ray(g, from, to, U.World, out _)) return; var m = new MeshInstance3D { Mesh = new SphereMesh { Radius = .38f, Height = .76f, RadialSegments = 10, Rings = 5, Material = Shine(new Color(.5f, 1, .65f)) }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; g.AddChild(m); m.GlobalPosition = from; m.ResetPhysicsInterpolation(); bolts.Add((m, (to - from).Normalized() * 17, 6)); Sfx.Shot("plasma", from);
        }
        static StandardMaterial3D Shine(Color c, bool add = false) => new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = c, Transparency = add ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled, BlendMode = add ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix, CullMode = add ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back };
        void Build()
        {
            if (Ok(ship)) ship.QueueFree(); g.AddChild(ship = new Node3D { Name = "Visitors" }); var k = new MeshKit(); int n = Light ? 18 : 36; const int hull = 0xB6BCC0, dark = 0x6A7178; void Ring(float y0, float r0, float y1, float r1, int c, bool lit = false) => k.Tube(new Vector3(0, y0, 0), new Vector3(0, y1, 0), r0, r1, c, n, false, lit);
            Ring(-2.1f, 1.7f, -1.5f, 3.4f, dark); Ring(-1.5f, 3.4f, -.45f, 7.6f, hull); Ring(-.45f, 7.6f, -.1f, 8.1f, dark); Ring(-.1f, 8.1f, .16f, 8.1f, 0x3FE0E8, true); Ring(.16f, 8.1f, .5f, 7.5f, dark); Ring(.5f, 7.5f, 1.5f, 3.3f, hull); Ring(1.5f, 3.3f, 1.75f, 3, dark); k.Ball(new Vector3(0, 1.7f, 0), new Vector3(2.8f, 2.1f, 2.8f), 0x33475B, Light ? 10 : 18); k.Ball(new Vector3(0, -2.2f, 0), new Vector3(1.5f, 1.1f, 1.5f), 0xFF8A3C, 12, true);
            for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); k.Ball(d * 5.4f + Vector3.Down * 1.15f, Vector3.One * .34f, i % 2 == 0 ? 0x3FE0E8 : 0xFFE9A8, 8, true); if (i % 3 == 0) k.Tube(d * 3.3f + Vector3.Up * 1.55f, d * 7.3f + Vector3.Up * .62f, .16f, .1f, dark, 6); }
            k.Spawn("Hull", ship); var cone = new CylinderMesh { TopRadius = 1.6f, BottomRadius = 4.2f, Height = 1, RadialSegments = 28, Rings = 1, CapTop = false, CapBottom = false, Material = Shine(new Color(.2f, .55f, .36f, .4f), true) }; ship.AddChild(beam = new MeshInstance3D { Mesh = cone, TopLevel = true, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off });
            ship.AddChild(glow = new OmniLight3D { Position = Vector3.Down * 5, OmniRange = 44, OmniAttenuation = .8f, LightEnergy = 3.4f }); ship.AddChild(hum = new AudioStreamPlayer3D { Bus = Sfx.Effects, Stream = Sfx.HumLoop, MaxDistance = 190, UnitSize = 16, VolumeDb = -7 }); hum.Play();
        }
    }

    public sealed partial class Actor
    {
        /// <summary>Visiteur venu de la soucoupe ; `Gone` : il est tombé pour de bon.</summary>
        public bool Alien, Raider, Gone; WeaponSpec arm = Invaders.Ray; public bool Sinking => sink > 0; bool chief; float sink, dodge; int turns; static readonly string[] Breeds = { "Grey visitor", "Green visitor", "Reptilian guard", "Violet reptilian", "Grey visitor" };
        public void Land(Vector3 at, bool boss)
        {
            Alien = Raider = Hostile = true; chief = boss; Life = boss ? 260 : 58; mode = Mode.Guard; Look.WearMe(Self.Suit(Self.Clean(null), Self.Costumes.First(c => c.Name == (boss ? "Brute" : Breeds[seed % Breeds.Length])))); Look.Arm(boss ? "rifle" : "smg"); GlobalPosition = at; Face(g.Player.GlobalPosition - at, 9); ResetPhysicsInterpolation(); sink = 1; shot = 1.2f + seed % 5 * .3f;
        }
        /// <summary>Descend dans le faisceau, avance vers le joueur, tire par rafales dès qu'il le voit.</summary>
        void Raid(float dt)
        {
            var me = g.Player.GlobalPosition; Look.Pose = Pose.Move; if (sink > 0) { var q = GlobalPosition; float floor = U.GroundY(U.P(q), q.Y); q.Y -= 15 * dt; if (q.Y <= floor + .02f) { q.Y = floor; sink = 0; } GlobalPosition = q; Face(me - q, dt); return; }
            var chest = me + Vector3.Up * 1.1f; var eye = GlobalPosition + Vector3.Up * 1.5f; float d = eye.DistanceTo(chest); if ((sight -= dt) <= 0) { sight = .25f; seen = d < 60 && !U.Ray(this, eye, chest, U.World, out _); } Look.Aiming = false; Look.Watch = null; float near = chief ? 11 : 13 + seed % 9;
            if ((dodge -= dt) < -3.2f - seed % 4 * .6f) { dodge = 1.3f; turns++; }
            if (dodge > 0 && seen && d < near + 9) { var side = (me - GlobalPosition).Normalized().Rotated(Vector3.Up, (seed + turns) % 2 == 0 ? 1.25f : -1.25f); Step(GlobalPosition + side * 6, chief ? 2.2f : 3.6f, dt); return; } // change de place entre deux rafales
            if (seen && d < near + 20) { var to = chest - (GlobalPosition + Vector3.Up * 1.42f); Face(to, dt); Look.Aiming = true; Look.AimPitch = Mathf.Atan2(to.Y, new Vector2(to.X, to.Z).Length()); if ((shot -= dt) <= 0 && Look.AimWeight > .9f) { if (--burst <= 0) { burst = chief ? 4 : 2; shot = 1.5f + seed % 5 * .25f; } else shot = .22f; g.Guns.Against(Look, arm, d < 12 ? .3f : .22f); } if (d < near) return; }
            float a = seed % 7 / 7f * Mathf.Tau; Step(me + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Mathf.Min(6, d * .4f), chief ? 2.6f : 3.9f, dt);
        }
    }
    static partial class Sfx
    {
        static AudioStreamWav humming, beam; public static AudioStreamWav HumLoop => humming ??= Make(2, true, t => { float w = .6f + .4f * Mathf.Sin(Mathf.Tau * 3 * t); return (Mathf.Sin(Mathf.Tau * 58 * t) * .5f + Mathf.Sin(Mathf.Tau * 87 * t) * .28f * w + Mathf.Sin(Mathf.Tau * 232 * t) * .07f * w) * .7f; });
        public static void Beam(Vector3 at) => Near(beam ??= Make(.9f, false, t => Mathf.Sin(Mathf.Tau * (620 - t * 330) * t + Mathf.Sin(t * 60) * 1.5f) * Mathf.Clamp(t * 12, 0, 1) * Mathf.Exp(-t * 3.2f) * .32f), at, .7f, 90);
    }
}
