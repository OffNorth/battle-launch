using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Vitesse (partie p) : ce que coûte chaque système par image dans les endroits les plus chargés, mémoire jetée, et à-coups en roulant.</summary>
        IEnumerator<double> PartSpeed()
        {
            g.SetQuality(3); while (g.Busy) yield return 0; g.Quality.Hold = true; g.Save.AutoGfx = false; g.Police.Enabled = false; g.Law.ClearAll(); var inp = g.Input; double all = 0, waste = 0; int n = 0;
            IEnumerable<double> Watch(string name, double sec) { Meter.Clear(); Meter.On = true; long b0 = GC.GetTotalAllocatedBytes(), c0 = GC.CollectionCount(0); int f0 = (int)Engine.GetProcessFrames(); for (double t = 0; t < sec; t += .1) yield return .1; Meter.On = false; Meter.Frames = Math.Max(1, (int)Engine.GetProcessFrames() - f0); double kb = (GC.GetTotalAllocatedBytes() - b0) / 1024.0 / Meter.Frames; all += Meter.Total; waste += kb; n++; GD.Print($"      {name} : {Meter.Total:0.00} ms par image, {kb:0.0} Ko jetés par image ({GC.CollectionCount(0) - c0} ramassages), {g.Population.Bodies.Count} passants, {g.Population.Traffic.Count} voitures\n       {Meter.Report()}"); }
            foreach (var (name, d, hour) in new[] { ("centre à midi", District.Downtown, 12.5f), ("lanternes le soir", District.Nightlife, 20.5f), ("campus", District.Campus, 13f) })
            {
                g.Weather.Force(Weather.Clear); To(hour); var st = Straight(RoadClass.Avenue, 80, d); Go(Walk(st, 30), Cap(st, 30)); for (int i = 0; i < 100; i++) { g.Clock.Advance(.004f); g.Society.Tick(g.Clock.Total, g.Society.People.Count); } yield return 9; foreach (var x in Watch(name, 6)) yield return x;
            }
            {
                var hw = Straight(RoadClass.Avenue, 170); float lane = hw.r.Lane(1); Go(hw.r.At(hw.s, lane), Cap(hw)); var v = Take("kestrel", hw.r.At(hw.s, lane), Cap(hw)); yield return 4; inp.Gas = true; Vehicle.Helped = true; foreach (var x in Watch("en voiture", 7)) yield return x; inp.Gas = false; g.Player.Exit();
            }
            {   // Habit de distance moyenne : pris au loin, quitté de près, même par une voiture garée.
                Calm(); var hw = Straight(RoadClass.Avenue, 120); var at = hw.r.At(hw.s + 60, hw.r.Lane(0)); var near = Take2("minnow", at, Cap(hw)); Go(hw.r.At(hw.s + 28, hw.r.Lane(0)), Cap(hw)); yield return 5; bool far = near.Middle; Go(hw.r.At(hw.s + 54, hw.r.Lane(0)), Cap(hw)); yield return 1; bool close = !near.Middle; g.Player.Enter(near); yield return .5; Check("voiture garée : allégée à 32 m, complète de près et au volant", far && close && !near.Middle, $"{far} {close}"); g.Player.Exit(); near.QueueFree();
            }
            GD.Print($"      moyenne : {all / n:0.00} ms par image, {waste / n:0.0} Ko jetés par image"); Check("mesures prises", n == 4); Check($"calcul : moins de 8 ms par image en moyenne sur ce processeur", all / n < 8); Check("mémoire jetée : moins de 260 Ko par image", waste / n < 260);
        }
    }
}
