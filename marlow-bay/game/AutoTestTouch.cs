using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Lot A : commandes tactiles réglables, images par seconde, mesures, allègement quand l'appareil peine.</summary>
        IEnumerator<double> PartTouch()
        {
            Calm(); g.Quality.MaxPeople = 0; Driving = false; g.Weather.Force(Weather.Clear); g.Clock.Advance((13 - g.Clock.Hour + 24) % 24); var pad = g.Hud.Pad; var s = g.Save; s.Pads = null; s.PadSize = s.PadInk = 1; s.Lefty = false; g.ApplySettings(); yield return .3;
            Vector2 W(Vector2 p) => p + pad.GlobalPosition; void Mouse(PadEditor e, Vector2 a, Vector2 b) { e._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = a }); e._GuiInput(new InputEventMouseMotion { Position = b }); e._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = b }); }
            string All() { string bad = ""; foreach (bool drive in new[] { false, true }) foreach (string n in pad.Movable(drive)) { if (pad.Clash(n) is { } o) bad += $" {n}/{o}"; var p = pad.At(n); float r = pad.Radius(n); if (p.X < r || p.Y < r || p.X > pad.Size.X - r || p.Y > pad.Size.Y - r) bad += $" {n} dehors"; } return bad; }
            // ---- Dispositions : aucune commande n'en recouvre une autre, à toutes les tailles, des deux côtés.
            string bad = ""; foreach (bool left in new[] { false, true }) foreach (float z in new[] { .8f, 1, 1.2f }) { s.Lefty = left; s.PadSize = z; pad.Fit(s); string b = All(); if (b != "") bad += $" [{left} {z}:{b}]"; } Check("toutes les dispositions sont nettes", bad == "", bad); s.Lefty = false; s.PadSize = 1; pad.Fit(s);
            // ---- Éditeur.
            g.Hud.Touches(); yield return .3; Shot("150_reglages_tactiles"); var ed = g.Hud.PadMaker(false); yield return .3; Shot("151_editeur_pied"); var home = pad.At("JUMP"); var far = new Vector2(pad.Size.X * .55f, pad.Size.Y - 160); Mouse(ed, home, far); Check("JUMP se déplace au doigt", pad.At("JUMP").DistanceTo(far) < 3 && s.Pads?.Count == 4, $"{home} → {pad.At("JUMP")}");
            float r0 = pad.Radius("JUMP"); ed.Grow(.1f); ed.Grow(.1f); Check("et s'agrandit", Mathf.Abs(pad.Radius("JUMP") / r0 - 1.2f) < .02f, $"{r0:0} → {pad.Radius("JUMP"):0}"); var run = pad.At("RUN"); Mouse(ed, run, pad.At("JUMP") + new Vector2(20, 0)); Check("deux boutons ne se recouvrent pas", pad.At("RUN").DistanceTo(run) < 3 && All() == "", All()); Shot("152_bouton_deplace");
            var st = pad.At(TouchPad.Lever1); Mouse(ed, st, st + new Vector2(120, -60)); Check("le rond de marche se déplace", pad.At(TouchPad.Lever1).DistanceTo(st + new Vector2(120, -60)) < 3); ed = g.Hud.PadMaker(true); yield return .3; Shot("153_editeur_volant"); g.Hud.Close(); yield return .2;
            // ---- Les nouvelles places marchent vraiment.
            var road = Straight(RoadClass.Street, 60, District.Residential); Go(Walk(road), Cap(road)); yield return .5; float y = g.Player.GlobalPosition.Y; Finger(0, W(home), true); yield return .3; bool still = g.Player.GlobalPosition.Y < y + .2f; Finger(0, W(home), false); yield return .2; y = g.Player.GlobalPosition.Y; Finger(0, W(far), true); yield return .3; Check("on saute à la nouvelle place, plus à l'ancienne", still && g.Player.GlobalPosition.Y > y + .4f); Finger(0, W(far), false); yield return 1;
            var from = g.Player.Pos; var hub = W(pad.At(TouchPad.Lever1)); Finger(0, hub, true); Slide(0, hub + new Vector2(0, -150), new Vector2(0, -150)); yield return 1; Finger(0, hub, false); Check("on marche avec le rond déplacé", P2.Distance(from, g.Player.Pos) > 1.5f, $"{P2.Distance(from, g.Player.Pos):0.0} m"); yield return .3; Shot("154_en_jeu");
            var kept = System.Text.Json.JsonSerializer.Deserialize(System.Text.Json.JsonSerializer.Serialize(s, SaveJson.Default.SaveData), SaveJson.Default.SaveData); Check("la disposition est dans la sauvegarde", kept.Sanitize() && kept.Pads != null && kept.Pads.SequenceEqual(s.Pads));
            // ---- Mains inversées.
            s.Pads = null; s.Lefty = true; g.ApplySettings(); yield return .3; Go(Walk(road), Cap(road)); yield return .5; from = g.Player.Pos; hub = W(pad.At(TouchPad.Lever1)); Finger(0, hub, true); Slide(0, hub + new Vector2(0, -150), new Vector2(0, -150)); yield return 1; Finger(0, hub, false); Check("mains inversées : le rond est à droite et fait marcher", hub.X > pad.Size.X * .6f && P2.Distance(from, g.Player.Pos) > 1.5f); g.Hud.Toast("Messages move to the other side."); yield return .5; Shot("155_gaucher");
            var car = Take("kestrel", road.r.At(road.s + 5, road.r.Lane(0)), Cap(road, 5)); yield return .5; Shot("156_gaucher_volant"); var gas = W(pad.At("GAS")); Finger(0, gas, true); yield return 1.5; Finger(0, gas, false); Check("mains inversées : GAS à gauche fait avancer", gas.X < pad.Size.X * .4f && car.Speed > 3, $"{car.Speed * 3.6f:0} km/h"); g.Player.Exit(); foreach (var _ in Until(() => g.Player.Car == null, 5)) yield return .1; s.Lefty = false; g.ApplySettings();
            // ---- Images par seconde.
            var seen = new List<int>(); s.Rate = 30; for (int i = 0; i < 4; i++) { g.ApplySettings(); seen.Add(Engine.MaxFps); Pc.Faster(s); } Check("30, 45, 60 images par seconde au choix", seen[0] == 30 && seen[1] == 45 && seen[2] == 60 && seen[3] is 30 or 90, string.Join(", ", seen)); s.Rate = 0; s.Fps60 = false; g.ApplySettings(); Check("les anciennes sauvegardes gardent leur réglage", Engine.MaxFps == 30);
            // ---- Mesures.
            Pace.Clear(); for (int i = 0; i < 990; i++) Pace.Add(1 / 60f); for (int i = 0; i < 10; i++) Pace.Add(.1f); var (mean, low, late) = Pace.Read(); Check("moyenne, creux et à-coups justes", Mathf.Abs(mean - 1000 / 17.5f) < .2f && Mathf.Abs(low - 10) < .1f && Mathf.Abs(late - .01f) < .0005f, $"{mean:0.0}, {low:0.0}, {late:0.000}"); Pace.Clear(); yield return 1; int n0 = Pace.Count; g.Hud.PauseMenu(); yield return .5; int n1 = Pace.Count; yield return .5; Check("les menus ne comptent pas", n0 > 10 && Pace.Count == n1, $"{n0}, {n1}, {Pace.Count}"); g.Hud.Close();
            s.Gauge = true; yield return 1.2; var gauge = g.Hud.FindChildren("*", "", true, false).OfType<GaugeView>().First(); Check("mesure affichée à l'écran", gauge.Line.Contains("FPS") && Pace.Ram > 50, gauge.Line); g.Hud.Speeds(); yield return .3; Shot("157_performances"); g.Hud.Close(); yield return .3; Shot("158_mesure"); s.Gauge = false;
            // ---- Quand l'appareil peine.
            { var q = g.Quality; q.Share(1, 1, true); int p = q.MaxPeople, c = q.MaxCars; q.Eases = true; q.Suppose(.2f, 20, false); Check("tant que la résolution peut baisser, la rue reste pleine", q.MaxPeople == p); q.Suppose(.2f, 20, true); Check("au plus bas, la rue se vide de moitié", q.Strain > .9f && q.MaxPeople <= p * .6f && q.MaxCars <= c * .65f, $"{p} → {q.MaxPeople}, {c} → {q.MaxCars}"); g.Hud.Speeds(); yield return .1; g.Hud.Close(); q.Suppose(.01f, 80, true); Check("puis se repeuple", q.Strain < .01f && q.MaxPeople == p && q.MaxCars == c, $"{q.MaxPeople}/{p}"); q.Eases = false; }
            // ---- Distance d'affichage.
            {
                var q = g.Quality; s.View = 0; g.ApplySettings(); float own = g.World.Radius, deep = g.Cam.Far; g.Hud.Settings(); yield return .3; Shot("157_reglages"); g.Hud.Distance(); yield return .3; Shot("158_distance"); var bar = g.Hud.FindChildren("FadeView", "", true, false).OfType<Fader>().First(); int Near2() => g.World.GetChildren().OfType<Node3D>().Count(n => n.Name.ToString().StartsWith("Near"));
                bar.Set(1); float most = g.World.Radius; bool sane = Mathf.Abs(most - Mathf.Max(Quality.Longest, q.Near)) < 11 && g.Env.Haze == 0; g.Hud.Close(); Go(City.Start); yield return 14; int many = Near2(); s.View = Quality.Shortest; g.ApplySettings(); yield return 3; int few = Near2(); Check("distance d'affichage : le curseur change la ville dessinée", sane && g.World.Radius == Quality.Shortest && few < many && few > 0 && g.Cam.Far < deep && g.Env.Haze > 0, $"{own:0} m d'origine, {most:0} m au plus loin ({many} quartiers en détail), {g.World.Radius:0} m au plus près ({few})"); Shot("159_distance_courte");
                var back = System.Text.Json.JsonSerializer.Deserialize(System.Text.Json.JsonSerializer.Serialize(s, SaveJson.Default.SaveData), SaveJson.Default.SaveData); back.Sanitize(); g.ApplySettings(); bool held = g.World.Radius == Quality.Shortest; s.View = 0; g.ApplySettings(); Check("elle est gardée, et « automatic » rend celle du niveau", back.View == Quality.Shortest && held && g.World.Radius == own && g.Cam.Far == deep && g.Env.Haze == 0);
            }
            // ---- Peu de police quand on n'a rien fait.
            { Calm(); g.Police.Enabled = true; int peak = 0; float sum = 0; const int Steps = 2400; for (int i = 0; i < Steps; i++) { g.Police.Tick(.5f); int n = g.Police.Cars.Count(c => !c.V.IsQueuedForDeletion()); peak = Mathf.Max(peak, n); sum += n; if (i % 8 == 0) { g.Cam.Yaw += 40; /* il regarde autour de lui */ yield return .02; } } g.Police.StandDown(); g.Police.Enabled = false; Check("vingt minutes sans délit : jamais plus d'une patrouille, et presque jamais", peak == 1 && sum / Steps < .55f, $"au plus {peak}, présente {sum / Steps * 100:0} % du temps"); }
            Driving = true;
        }
    }
}
