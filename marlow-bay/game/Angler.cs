using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>La mer et les lacs : pêche au bord de l'eau, comptoir d'appâts, plongée, épaves et coffres. Hors ligne seulement.</summary>
    public sealed class Angler
    {
        public enum Stage { None, Cast, Wait, Bite, Fight }
        readonly Game g; Stage on; float t, look, life; int kind; float kg; Vector3 spot, tip; Node3D gear; MeshInstance3D rod, line, buoy; Actor clerk; Node3D wreck; int near = -1; Node3D lid; CpuParticles3D bubbles; MultiMeshInstance3D shoal; readonly Rng rng = new((int)(Time.GetTicksUsec() & 0xFFFFF)); Angling.Water water;
        public Angler(Game g) => this.g = g; SaveData S => g.Save; public Stage On => on; public Angling.Fight Fight { get; private set; } public int Caught { get; private set; } = -1; public float CaughtKg => kg; public Vector3 Float => spot; public int Near => near;
        static bool Ok(GodotObject o) => o != null && GodotObject.IsInstanceValid(o) && !(o is Node n && n.IsQueuedForDeletion());
        bool Free => g.Player.Aboard == null && !g.Player.Swimming && !g.Player.Falling && !g.Player.Scripted && !g.InOnlineLife && !g.Online.On && !g.Inn.Active && g.Law.State == LawState.Clear && g.Ending == Game.Fate.None;
        bool Desk => Free && P2.Distance(g.Player.Pos, Angling.Desk) < 2.8f;
        /// <summary>Ce qui passe avant tout le reste (ligne à l'eau, coffre, comptoir), puis ce qui ne vaut que si rien d'autre n'est proposé.</summary>
        public string Prompt() => on switch { Stage.Bite => "HOOK", Stage.None => Chest() ? "OPEN" : Desk ? "BAIT" : null, _ => "STOP" };
        public bool CanCast => S.Rod && on == Stage.None && Free && g.Runner.Active == null && g.Player.Speed < .5f && Aim(out _);
        /// <summary>Cherche de l'eau profonde devant le joueur, sans obstacle entre les deux.</summary>
        bool Aim(out Vector3 at)
        {
            var me = g.Player.GlobalPosition + Vector3.Up * 1.5f; var d = -g.Cam.GlobalBasis.Z; d.Y = 0; d = d.Normalized(); at = default; for (float r = 14; r >= 5; r -= 1.5f) { var p = U.P(me + d * r); float level = Map.WaterLevel(p); if (level - U.GroundY(p) < 1.1f || me.Y - level > 12 || me.Y < level) continue; at = U.V(p, level); if (!U.Ray(g, me, at + Vector3.Up * .2f, U.World | U.Props, out _)) return true; } return false;
        }
        bool Chest() => near >= 0 && !S.Chests.Contains(near) && g.Player.Aboard == null && g.Ending == Game.Fate.None && P2.Distance(g.Player.Pos, Sunken.Spots[near]) < 3.4f && g.Player.GlobalPosition.Y < U.GroundY(g.Player.GlobalPosition) + 2.6f;

        /// <summary>Bouton principal. Vrai si la pêche ou la plongée s'en est servie.</summary>
        public bool Use()
        {
            if (on == Stage.Bite) { on = Stage.Fight; Fight = new Angling.Fight(kind, kg, 13, rng); g.Hud.Say(Pc.On && g.Pc is { } pc ? $"Hold {pc.Cap(Act.Fire)} to reel in. Let go when it pulls." : "Hold REEL to bring it in. Let go when it pulls."); return true; }
            if (on != Stage.None) { Stop(); return true; } if (Chest()) { Open(near); return true; } if (Desk) { g.Hud.BaitShop(); return true; } return false;
        }
        public void Cast()
        {
            if (!CanCast || !Aim(out var at)) return; if (Angling.Count(S) >= Angling.Room) { g.Hud.Toast("Your cooler is full. Sell your catch at the marina."); return; } g.Guns.PutAway(); spot = at; water = Map.WaterLevel(U.P(at)) == Map.Sea ? Angling.Water.Bay : Angling.Water.Lake; on = Stage.Cast; t = 0; life = g.Player.Health; Caught = -1; Gear(); gear.Visible = true; buoy.Visible = line.Visible = false; Sfx.Whip(g.Player.GlobalPosition);
        }
        public void Stop() { on = Stage.None; Fight = null; if (Ok(gear)) gear.Visible = false; if (g.Player?.Look != null) { g.Player.Look.Hands = null; g.Player.Look.Force = null; } }
        public void Clear() { Stop(); if (Ok(clerk)) clerk.Finished = true; clerk = null; Leave(); }
        void Leave() { near = -1; if (Ok(wreck)) wreck.QueueFree(); wreck = null; lid = null; bubbles = null; shoal = null; }

        /// <summary>Avant le joueur : tant que la ligne est à l'eau, il reste sur place et la touche de tir mouline.</summary>
        public void Tick(TouchState input, float dt)
        {
            if ((look -= dt) <= 0) { look = .5f; Around(); } if (shoal != null) Swim(dt); if (on == Stage.None) return;
            if (!Free || g.Player.Health < life - 1) { Stop(); return; } life = g.Player.Health; t += dt; input.Move = Vector2.Zero; input.TakeJump(); var me = g.Player; var to = spot - me.GlobalPosition; to.Y = 0; me.GlobalBasis = me.GlobalBasis.Orthonormalized().Slerp(Basis.LookingAt(to.Normalized(), Vector3.Up), U.Exp(8, dt)).Orthonormalized();
            float swing = on == Stage.Cast ? t < .45f ? Mathf.Lerp(.2f, 1.25f, t / .45f) : Mathf.Lerp(1.25f, -.25f, Mathf.Min(1, (t - .45f) / .2f)) : on == Stage.Fight ? .3f + Fight.Tension * .35f : .12f; var hand = new Vector3(.2f, 1.08f + swing * .12f, -.36f + swing * .08f); me.Look.Hands = new People.Hold { R = hand, L = new Vector3(-.02f, .98f + swing * .1f, -.28f), Lean = swing * -.05f };
            var basis = me.GlobalBasis * new Basis(Vector3.Right, .5f + swing * .75f); rod.GlobalTransform = new Transform3D(basis, me.GlobalTransform * hand); tip = rod.GlobalTransform * new Vector3(0, 0, -2.5f);
            float bob = Mathf.Sin(t * 2.3f) * .03f; var end = spot;
            switch (on)
            {
                case Stage.Cast: if (t > .5f) { buoy.Visible = line.Visible = true; float k = Mathf.Min(1, (t - .5f) / .7f); end = tip.Lerp(spot, k) + Vector3.Up * Mathf.Sin(k * Mathf.Pi) * 3; bob = 0; } if (t > 1.2f) { on = Stage.Wait; t = 0; look = Mathf.Max(look, 0); wait = Angling.Wait(rng, g.Clock.Hour, g.Weather.Rain > .1f); Sfx.Plop(spot); Ripple(spot, 8); } break;
                case Stage.Wait: if (t > wait) { on = Stage.Bite; t = 0; kind = Angling.Pick(rng, water, g.Clock.Hour); kg = Angling.Weigh(rng, kind); Sfx.Plop(spot); Ripple(spot, 10); if (OS.HasFeature("mobile")) Input.VibrateHandheld(60); } else if (wait - t < 1.6f && Mathf.PosMod(t, .8f) < .15f) bob -= .07f; break;
                case Stage.Bite: bob = -.24f + Mathf.Sin(t * 26) * .05f; if (t > 1.5f) { on = Stage.Wait; t = 0; wait = Angling.Wait(rng, g.Clock.Hour, true); g.Hud.Toast("It got away with the bait."); } break;
                case Stage.Fight: Fight.Tick(dt, input.Fire); { var way = to.Normalized(); var side = new Vector3(-way.Z, 0, way.X); end = me.GlobalPosition + way * Mathf.Max(2.5f, Fight.Away) + side * Mathf.Sin(t * .9f) * Mathf.Min(3, Fight.Away * .2f); end.Y = spot.Y; bob = -.12f; if (Mathf.PosMod(t, Fight.Runs ? .28f : .8f) < dt) Ripple(end, Fight.Runs ? 7 : 3); if (input.Fire && (click -= dt) <= 0) { click = .11f; Sfx.Click(me.GlobalPosition); } } if (Fight.Lost) { g.Hud.Toast(Fight.Why); Stop(); return; } if (Fight.Won) { Land(); return; } break;
            }
            end.Y += bob; buoy.GlobalPosition = end; Rope(tip, end + Vector3.Up * .1f, on == Stage.Fight ? 1 - Fight.Tension : on == Stage.Wait ? .8f : .2f);
        }
        float wait, click;
        void Land()
        {
            if (S.Chart == 0 && water == Angling.Water.Bay && S.Chests.Count < Sunken.Count && rng.Chance(.08f)) { int at = Sunken.Reveal(S, g.Player.Pos); g.Hud.Banner("A bottle with a sea chart inside"); if (at >= 0) g.Pin = Sunken.Spots[at]; Stop(); g.SaveNow(false); return; }
            var f = Angling.All[kind]; bool first = Angling.Keep(S, kind, kg); Caught = kind; g.Hud.Banner($"{f.Name}, {kg:0.0} kg".Replace(',', '.').Replace(f.Name + ".", f.Name + ",")); Sfx.Plop(g.Player.GlobalPosition); if (first) { g.Economy.Earn(Angling.FirstBonus, "New catch: " + f.Name); if (Angling.Full(S)) g.Economy.Earn(Angling.LogBonus, "Every fish in the log"); } else g.Hud.Toast($"Worth ${Angling.Worth(kind, kg)}. Cooler {Angling.Count(S)}/{Angling.Room}."); Stop(); g.SaveNow(false);
        }
        public void Sell() { int v = Angling.Value(S), n = Angling.Count(S); if (n == 0) return; S.Cooler.Clear(); g.Economy.Earn(v, n == 1 ? "One fish sold" : n + " fish sold"); g.SaveNow(false); }
        public bool Chart() { if (S.Chart > 0 || S.Chests.Count >= Sunken.Count || S.Money < Angling.ChartPrice) return false; g.Economy.Spend(Angling.ChartPrice, "Sea chart"); int at = Sunken.Reveal(S, g.Player.Pos); g.Pin = Sunken.Spots[at]; g.Hud.Toast("The wreck is marked on your map. Look for bubbles, then dive."); g.SaveNow(false); return true; }

        // ---- Épaves ------------------------------------------------------------------------------------
        void Open(int i)
        {
            S.Chests.Add(i); if (S.Chart == i + 1) S.Chart = 0; if (Ok(lid)) lid.Rotation = new Vector3(-1.9f, 0, 0); if (Ok(bubbles)) bubbles.Emitting = false; Sfx.Clack(g.Player.GlobalPosition); g.Economy.Earn(Sunken.Pay(i), $"Sunken chest {S.Chests.Count}/{Sunken.Count}"); g.Hud.Banner($"Sunken chest {S.Chests.Count} of {Sunken.Count}"); if (S.Chests.Count == Sunken.Count) g.Economy.Earn(Sunken.All, "Every wreck emptied"); g.SaveNow(false);
        }
        void Around()
        {
            bool off = g.InOnlineLife; bool desk = !off && P2.Distance(g.Player.Pos, Angling.Desk) < 90; if (desk && !Ok(clerk)) { clerk = g.Population.Cast(Actor.Create(g, 23, false, null)); var at = Angling.Desk + new P2(2.6f, 0); clerk.Staff(new Population.Post(at, at, 270, "talk", null, "They bite at dawn. So do I.", "Bubbles on the water mean a wreck below.", "Yellowfin? Bring patience.")); } else if (!desk && Ok(clerk)) { clerk.Finished = true; clerk = null; }
            var p = Sunken.Spots; int best = -1; if (!off) for (int i = 0; i < p.Length; i++) if (P2.Distance(p[i], g.Player.Pos) < (i == near ? 210 : 170) && (best < 0 || P2.Distance(p[i], g.Player.Pos) < P2.Distance(p[best], g.Player.Pos))) best = i; if (best == near && (best < 0 || Ok(wreck))) return; Leave(); if (best >= 0) { near = best; Sink(best); }
        }
        /// <summary>Une vieille coque cassée posée sur le fond, son coffre, une colonne de bulles qui monte jusqu'à la surface et un banc de poissons.</summary>
        void Sink(int i)
        {
            var at = Sunken.Spots[i]; float bed = Map.Terrain(at), top = Map.WaterLevel(at); var r = new Rng(900 + i); wreck = new Node3D { Name = "Wreck" }; g.World.AddChild(wreck); wreck.GlobalTransform = new Transform3D(new Basis(Vector3.Up, r.Range(0f, 6.2f)), U.V(at, bed)); bool open = S.Chests.Contains(i); var old = new Ink(0x5B4A38, Surf.Bark, 1); var dark = new Ink(0x3F352B, Surf.Bark, 1); var k = new MeshKit();
            for (int n = -5; n <= 5; n++) { if (n is 0 or 1) continue; float z = n * 1.15f, w = 2.3f * Mathf.Sqrt(Mathf.Max(.05f, 1 - Mathf.Pow(n / 6.2f, 2))), h = r.Range(1.1f, 2.6f); foreach (int e in new[] { -1, 1 }) { if (r.Chance(.18f)) continue; k.Tube(new Vector3(0, .1f, z), new Vector3(e * w * .8f, .35f, z), .1f, .1f, dark, 6); k.Tube(new Vector3(e * w * .8f, .3f, z), new Vector3(e * w * 1.05f, h, z), .1f, .06f, dark, 6); } }
            k.Box(new Vector3(0, .08f, 0), new Vector3(.32f, .24f, 13.2f), dark); for (int n = 0; n < 4; n++) foreach (int e in new[] { -1, 1 }) k.Box(new Vector3(e * (1.75f + n * .1f), .45f + n * .42f, n % 2 == 0 ? -3.6f : 3.9f), new Vector3(.07f, .34f, r.Range(2.6f, 4.4f)), old); k.Tube(new Vector3(1.2f, .3f, -2), new Vector3(4.6f, 1.1f, 5.4f), .17f, .11f, old, 8);
            for (int n = 0; n < 16; n++) { float a = r.Range(0f, 6.28f), d = r.Range(3.4f, 9f); var q = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d); if (n % 3 == 0) k.Ball(q, new Vector3(r.Range(.4f, 1.1f), r.Range(.3f, .7f), r.Range(.4f, 1f)), new Ink(0x565B55, Surf.Bark, 1), 9); else for (int b = 0; b < 3; b++) { float h = Mathf.Min(top - bed - 1.2f, r.Range(1.2f, 3.6f)); var foot = q + new Vector3(b * .18f, 0, b % 2 * .2f); k.Tube(foot, foot + new Vector3(r.Range(-.5f, .5f), h, r.Range(-.5f, .5f)), .06f, .015f, 0x3C5A2E, 5); } }
            k.Box(new Vector3(.2f, .3f, .35f), new Vector3(1.05f, .55f, .66f), 0x6A4526); foreach (int e in new[] { -1, 1 }) k.Box(new Vector3(.2f + e * .36f, .31f, .35f), new Vector3(.09f, .58f, .7f), 0xB08A3C); if (!open) k.Box(new Vector3(.2f, .52f, .35f), new Vector3(.9f, .1f, .54f), 0xE0B13E, true); k.Spawn("Hull", wreck, false);
            var c = new MeshKit(); c.Box(new Vector3(0, .1f, -.33f), new Vector3(1.09f, .2f, .7f), 0x6A4526); foreach (int e in new[] { -1, 1 }) c.Box(new Vector3(e * .36f, .1f, -.33f), new Vector3(.1f, .23f, .73f), 0xB08A3C); c.Box(new Vector3(0, .02f, -.7f), new Vector3(.16f, .2f, .06f), 0xD9B24A); lid = new Node3D { Position = new Vector3(.2f, .6f, -.68f), Rotation = new Vector3(open ? -1.9f : 0, 0, 0) }; wreck.AddChild(lid); c.Spawn("Lid", lid, false);
            var bead = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(.78f, .92f, .95f, .6f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha }; float deep = top - bed; wreck.AddChild(bubbles = new CpuParticles3D { Emitting = !open, Amount = 46, Lifetime = deep / 1.6f, LocalCoords = false, Position = new Vector3(.2f, .7f, -.35f), Direction = Vector3.Up, Spread = 5, InitialVelocityMin = 1.45f, InitialVelocityMax = 1.65f, Gravity = Vector3.Zero, ScaleAmountMin = .5f, ScaleAmountMax = 1.9f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Mesh = new SphereMesh { Radius = .055f, Height = .11f, RadialSegments = 8, Rings = 4, Material = bead } });
            if (!open) { var ring = new MeshKit(); for (int n = 0; n < 14; n++) { float a = r.Range(0f, 6.28f), d = r.Range(0f, 1.1f); ring.Ball(new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d), new Vector3(1, .4f, 1) * r.Range(.03f, .085f), 0xBFD8DC, 7); } var foam = ring.Spawn("Foam", bubbles, false); foam.Position = new Vector3(0, deep - .68f, 0); }
            var body = new MeshKit(); body.Ball(Vector3.Zero, new Vector3(.05f, .1f, .24f), 0x9FB4BC, 8); body.Loft(new Vector3(0, -.08f, -.25f), new Vector2(.015f, .1f), new Vector2(.015f, .16f), .18f, Vector2.Zero, 0x6F8790); var hold = body.Spawn("Fish", wreck, false); var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = hold.Mesh, InstanceCount = 42 }; hold.QueueFree(); shoal = new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off, CustomAabb = new Aabb(new Vector3(-16, 0, -16), new Vector3(32, 14, 32)), VisibilityRangeEnd = 60 }; wreck.AddChild(shoal); age = 0; Swim(0);
        }
        float age;
        /// <summary>Banc de poissons : chacun tourne à son rythme autour de l'épave.</summary>
        void Swim(float dt)
        {
            age += dt; if (!Ok(shoal) || dt > 0 && P2.Distance(g.Player.Pos, U.P(wreck.GlobalPosition)) > 60) return; var m = shoal.Multimesh; for (int i = 0; i < m.InstanceCount; i++) { float ring = 3.2f + i % 7 * .8f, a = age * (.42f - ring * .025f) + i * .37f + (i % 3) * 2.1f, y = 1.6f + i % 5 * .55f + Mathf.Sin(age * .7f + i) * .3f; var at = new Vector3(Mathf.Cos(a) * ring, y, Mathf.Sin(a) * ring); var way = new Vector3(-Mathf.Sin(a), Mathf.Cos(age * .7f + i) * .12f, Mathf.Cos(a)).Normalized(); m.SetInstanceTransform(i, new Transform3D(Basis.LookingAt(way, Vector3.Up) * new Basis(Vector3.Up, Mathf.Sin(age * 9 + i * 1.7f) * .22f) * Basis.FromScale(Vector3.One * (.5f + i % 4 * .13f)), at)); }
        }

        // ---- Matériel ----------------------------------------------------------------------------------
        void Gear()
        {
            if (Ok(gear)) return; gear = new Node3D { Name = "Rod", TopLevel = true, PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off }; g.Player.AddChild(gear); var k = new MeshKit(); /* MeshKit compte la profondeur vers le nord : l'avant est positif */ k.Tube(new Vector3(0, 0, -.3f), new Vector3(0, 0, .12f), .02f, .017f, 0x2A2622, 8); k.Tube(new Vector3(0, 0, .12f), new Vector3(0, 0, 2.5f), .012f, .004f, 0x7A2E22, 6); k.Tube(new Vector3(-.04f, -.07f, .02f), new Vector3(.04f, -.07f, .02f), .045f, .045f, 0xB8BEC2, 10); k.Box(new Vector3(.07f, -.07f, -.02f), new Vector3(.02f, .02f, .09f), 0x2A2622); rod = k.Spawn("Rod", gear, false);
            var b = new MeshKit(); b.Ball(Vector3.Up * .03f, new Vector3(.07f, .07f, .07f), 0xD8402F, 10); b.Ball(Vector3.Down * .02f, new Vector3(.068f, .06f, .068f), 0xF2EFE6, 10); b.Tube(Vector3.Up * .08f, Vector3.Up * .2f, .008f, .008f, 0xD8402F, 5); buoy = b.Spawn("Float", gear, false); buoy.Scale = Vector3.One * 1.6f;
            gear.AddChild(line = new MeshInstance3D { Mesh = new ImmediateMesh(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(.85f, .88f, .9f, .7f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha } });
        }
        void Rope(Vector3 a, Vector3 b, float loose) { if (!line.Visible) return; var m = (ImmediateMesh)line.Mesh; m.ClearSurfaces(); m.SurfaceBegin(Mesh.PrimitiveType.LineStrip); for (int i = 0; i <= 14; i++) { float k = i / 14f; m.SurfaceAddVertex(a.Lerp(b, k) + Vector3.Down * Mathf.Sin(k * Mathf.Pi) * loose * Mathf.Min(1.1f, (a.Y - b.Y) * .45f)); } m.SurfaceEnd(); }
        void Ripple(Vector3 at, int n) { for (int i = 0; i < Mathf.Max(1, n / 5); i++) g.Fx.Puff(at + Vector3.Up * .05f, Vector3.Up, new Color(.82f, .92f, .95f)); }
    }

    public static partial class Sfx
    {
        static AudioStreamWav plop, cast, click;
        /// <summary>Petit « plouf » : bulle grave qui monte et gerbe courte.</summary>
        public static void Plop(Vector3 at) => Near(plop ??= Make(.4f, false, t => Mathf.Sin(Mathf.Tau * (170 + t * 900) * t) * Mathf.Exp(-t * 15) * .5f + Hiss(t, 6000) * Mathf.Exp(-t * 13) * .16f), at, .6f, 45);
        public static void Whip(Vector3 at) => Near(cast ??= Make(.8f, false, t => Hiss(t, 5200) * .1f * Mathf.Sin(Mathf.Pi * t / .8f) + Mathf.Sin(t * 5400) * Mathf.Exp(-Mathf.PosMod(t, .022f) * 260) * .12f * (1 - t / .8f)), at, .5f, 20);
        public static void Click(Vector3 at) => Near(click ??= Make(.05f, false, t => (Mathf.Sin(t * 14000) * .3f + Hiss(t, 9000) * .2f) * Mathf.Exp(-t * 130)), at, .4f, 14);
    }

    /// <summary>Tension du fil pendant la lutte, réserve d'air sous l'eau.</summary>
    public sealed partial class SeaView : HudView
    {
        protected override string State(float dt)
        {
            var f = G.Angler?.Fight; bool air = G.Player != null && G.Player.Air < .995f; Visible = f != null || air; if (!Visible) return ""; return f != null ? $"{(int)(f.Tension * 60)}|{(int)(f.Away * 4)}|{f.Runs}" : $"a{(int)(G.Player.Air * 90)}";
        }
        protected override void Paint()
        {
            float w = Size.X; DrawStyleBox(Ui.Box(new Color(.04f, .085f, .11f, .74f), 20), new Rect2(0, 0, w, 96)); void Bar(float v, Color c) { DrawStyleBox(Ui.Box(new Color(1, 1, 1, .16f), 8), new Rect2(24, 60, w - 48, 18)); if (v > .02f) DrawStyleBox(Ui.Box(c, 8), new Rect2(24, 60, (w - 48) * Mathf.Min(1, v), 18)); }
            if (G.Angler.Fight is { } f) { Ui.Write(Ui.Bold, new Vector2(24, 42), f.Runs ? "It is pulling! Let go" : "Reel it in", 30, f.Runs ? Ui.Red : Hud.Ink, HorizontalAlignment.Left, w); Ui.Write(Ui.Bold, new Vector2(24, 42), $"{f.Away:0} m", 30, Hud.Amber, HorizontalAlignment.Right, w - 48); Bar(f.Tension, f.Tension > .8f ? Ui.Red : f.Tension > .55f ? Hud.Amber : Ui.Teal); }
            else { float a = G.Player.Air; Ui.Write(Ui.Bold, new Vector2(24, 42), a <= 0 ? "Out of air! Swim up" : "Air", 30, a < .25f ? Ui.Red : Hud.Ink, HorizontalAlignment.Left, w); Ui.Write(Ui.Bold, new Vector2(24, 42), $"{a * Sunken.Lung:0} s", 30, Hud.Amber, HorizontalAlignment.Right, w - 48); Bar(a, a < .25f ? Ui.Red : Ui.Teal); }
        }
    }

    public sealed partial class Hud
    {
        public void BaitShop()
        {
            var s = g.Save; var l = new List<(string, Action)>(); badge = "coin"; if (!s.Rod) l.Add(($"Buy a rod  ${Angling.RodPrice}", () => { if (g.Economy.Spend(Angling.RodPrice, "Fishing rod")) { s.Rod = true; g.SaveNow(false); Toast("Stand by the water, look at it and press FISH."); } else Toast("You need $" + Angling.RodPrice + "."); BaitShop(); }));
            int n = Angling.Count(s); if (n > 0) l.Add(($"Sell the catch  ${Angling.Value(s):N0}", () => { g.Angler.Sell(); BaitShop(); })); if (s.Chart > 0) l.Add(("Show my sea chart", () => { g.Pin = Sunken.Spots[s.Chart - 1]; Close(); Toast("The wreck is marked on your map. Look for bubbles, then dive."); })); else if (s.Chests.Count < Sunken.Count) l.Add(($"Buy a sea chart  ${Angling.ChartPrice}", () => { if (s.Money < Angling.ChartPrice) { Toast("You need $" + Angling.ChartPrice + "."); return; } Close(); g.Angler.Chart(); }));
            l.Add(("Fishing log", () => FishLog(BaitShop))); l.Add(("Leave", Close)); Open("Bait and tackle", $"Rods, charts, and a fair price for fish.\nCooler: {n} of {Angling.Room}. Sunken chests found: {s.Chests.Count} of {Sunken.Count}.", l.ToArray());
        }
        public void FishLog(Action back) { var s = g.Save; badge = "news"; Open("Fishing log", string.Join("\n", Angling.All.Select((f, i) => s.FishLog[i] > 0 ? $"{f.Name}: best {s.FishLog[i]:0.0} kg".Replace(',', '.') : f.In == Angling.Water.Bay ? "Unknown, somewhere in the bay" : "Unknown, somewhere in the lakes")), ("Back", back)); }
    }
}
