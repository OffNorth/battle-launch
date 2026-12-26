using System;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class World3D
    {
        /// <summary>Raven Pass, par tronçons : glissières là où le versant tombe, chevrons dans les lacets.</summary>
        const int PassParts = 8;
        void PassRails(Draft d, int part)
        {
            var k = d.K; var r = Map.Raven; float L = r.Length, H = r.Half, s0 = Mathf.Max(20, L * part / PassParts), s1 = Mathf.Min(L - 22, L * (part + 1) / PassParts);
            for (float s = s0; s < s1; s += 4) foreach (int e in new[] { -1, 1 })
                {
                    float o = e * (H + 1.5f), z = Mathf.Min(s + 4, L - 20); P2 a = r.At(s, o), b = r.At(z, o), m = (a + b) * .5f; if (P2.Distance(m, Map.RavenDesk(true)) < 11 || P2.Distance(m, Map.RavenDesk(false)) < 11 || Map.Clear(m, 6) < .6f) continue; float drop = Sol(m) - Sol(r.At((s + z) * .5f, e * (H + 11))), turn = Mathf.Abs(Map.Bend(r, Mathf.Clamp(s, 12, L - 12), 9)); if (drop < 1.5f && !(turn > .03f && drop > .5f)) continue; float len = P2.Distance(a, b); if (len < .8f) continue;
                    var u = V3((b - a) * (1 / len), 0); float ya = Sol(a), yb = Sol(b); for (int q = 0; q < 2; q++) k.Tube(V3(a, ya + .42f + q * .24f), V3(b, yb + .42f + q * .24f), .085f, .085f, Alu, 5, false); k.Tube(V3(a, ya - .3f), V3(a, ya + .74f), .05f, .05f, Posts, 5); k.Stand(V3(m, (ya + yb) * .5f), u); d.Solid(0, .45f, 0, .22f, .9f, len); k.Rest();
                }
            for (float s = s0; s < s1; s += 7) { float b = Map.Bend(r, Mathf.Clamp(s, 12, L - 12), 9); if (Mathf.Abs(b) < .034f) continue; int e = -Math.Sign(b); var p = r.At(s, e * (H + 2.5f)); if (Map.Clear(p, 6) < 1) continue; foreach (int way in new[] { -1, 1 }) { var look = r.At(Mathf.Clamp(s - way * 14, 0, L)) - p; Base(d, p, Sol(p), look * (1 / look.Length)); if (way < 0) k.Tube(new Vector3(0, -.3f, 0), new Vector3(0, 1.7f, 0), .05f, .05f, Posts, 5); k.Box(new Vector3(0, 1.35f, .06f), new Vector3(.95f, .8f, .04f), 0xC23A2B); int to = e * way; for (int q = 0; q < 2; q++) foreach (int v in new[] { -1, 1 }) k.Tube(new Vector3(to * (q * .36f - .28f), 1.35f + v * .28f, .09f), new Vector3(to * (q * .36f - .06f), 1.35f, .09f), .045f, .045f, 0xF1ECE0, 4, false); k.Rest(); } }
        }
        /// <summary>Un bout du col : panneau et lampadaire.</summary>
        void PassMeet(Draft d, bool climb)
        {
            var k = d.K; var r = climb ? Map.RavenUp : Map.RavenDown; var p = Map.RavenDesk(climb); r.Project(p, out float s, out _); var dir = r.Dir(s); var road = r.At(s) - p; road = road * (1 / road.Length);
            var at = r.At(s + 7, r.Half + 3.6f); var back = dir * -1f; var face = back + road * .5f; Base(d, at, Sol(at), face * (1 / face.Length)); foreach (int e in new[] { -1, 1 }) k.Tube(new Vector3(e * 1.6f, -.4f, 0), new Vector3(e * 1.6f, 3.1f, 0), .07f, .07f, Posts, 6); k.Box(new Vector3(0, 2.35f, .04f), new Vector3(3.8f, 1.3f, .1f), 0x1F2A30); k.Box(new Vector3(0, 1.62f, .06f), new Vector3(3.8f, .1f, .1f), 0xE0A030); d.Signs.Add(("RAVEN PASS", k.M * new Vector3(0, 2.52f, .13f) + k.O, k.M * Vector3.Back, 3.3f, true)); d.Signs.Add((climb ? "UPHILL" : "DOWNHILL", k.M * new Vector3(0, 1.98f, .13f) + k.O, k.M * Vector3.Back, 1.6f, true)); d.Solid(0, 1.4f, 0, 3.4f, 3, .2f); k.Rest();
            var lamp = r.At(s - 7, r.Half + 3.4f); Base(d, lamp, Sol(lamp), road); k.Tube(new Vector3(0, -.4f, 0), new Vector3(0, 6.2f, 0), .1f, .07f, Posts, 7); k.Tube(new Vector3(0, 6.2f, 0), new Vector3(0, 6.5f, 1.7f), .06f, .05f, Posts, 5); k.Box(new Vector3(0, 6.46f, 1.8f), new Vector3(.34f, .12f, .7f), 0xE8E5DA); d.Solid(0, 2, 0, .3f, 4.8f, .3f); k.Rest();
        }
    }
}
