using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Abords de Cape Speedway : rail et grillage, panneaux de freinage, publicités, postes de commissaires, tribunes du stade, mâts d'éclairage, trace de gomme.</summary>
    public sealed partial class World3D
    {
        const float Fence = Map.LapHalf + 10.2f; /// <summary>Entrées de virage annoncées à 150, 100 et 50 m.</summary>
        internal static readonly float[] Corners = { 188, 452, 905 };
        /// <summary>Ligne droite des stands et sa tribune : ni rail ni panneau de ce côté.</summary>
        static bool PitSide(P2 p) => p.Z > -150 && p.X > -400 && p.X < -60;
        /// <summary>Écart de la trajectoire idéale à l'axe, là où la gomme noircit la piste.</summary>
        static float Groove(float s) => Mathf.Clamp(Map.Bend(Map.Lap, s, 16) * 40, -1, 1) * Map.LapHalf * .52f;
        void Rubbered(Draft d, float y)
        {
            var r = Map.Lap; float L = r.Length; int n = (int)(L / 5); var ink = new Ink(0x222327, Surf.Asphalt, 1.1f); for (int i = 0; i < n; i++) { float a = i * L / n, b = (i + 1) * L / n, oa = Groove(a), ob = Groove(b); if (d.Away(r.At(a)) > 26) continue; MeshKit.Pin P(float s, float o) => new(V3(r.At(Map.Wrap(s, L), o), y), Vector3.Up, ink.Rgb); d.Sheet(ink, P(a, oa - 1), P(b, ob - 1), P(b, ob + 1), P(a, oa + 1), true, false); }
        }
        /// <summary>Mâts tournés vers la piste : on y court aussi la nuit.</summary>
        void SpeedwayLamps()
        {
            var r = Map.Lap; float y = City.Bed(Map.Speedway.Center, out _); for (float s = 8; s < r.Length - 12; s += 34) foreach (int e in new[] { -1, 1 }) { var p = r.At(s, e * (Map.LapHalf + 9.4f)); if (PitSide(p) || r.Project(p, out _, out _) < Map.LapHalf + 8 || !Map.Speedway.Has(p, 4) || P2.Distance(p, new P2(-300, -172)) < 46 && Math.Abs(p.Z + 172) < 6) continue; lamps.Add(new LampPost { Foot = V3(p, y), Dir = V3(r.At(s) - p, 0).Normalized(), Tall = true }); break; }
        }
        void Trackside(Draft d, float y)
        {
            var k = d.K; var r = Map.Lap; float L = r.Length; var steel = new Ink(0xB9C0C4, Surf.Steel, .7f, .3f); var wire = MeshKit.Metal(0x8E9AA0); (string, int)[] ads = { ("TANARO MOTORS", 0xC23A2B), ("BAY RADIO", 0x1F6FA8), ("GULL MARINE", 0x2F6F73), ("KESTREL TYRES", 0xE0A030), ("MARLOW BANK", 0x24323A) }; int ad = 0, n = (int)(L / 4);
            for (int i = 0; i < n; i++)
            {
                float a = i * L / n, b = (i + 1) * L / n, m = (a + b) / 2; var p = r.At(m, -Fence); if (PitSide(p) || r.Project(p, out _, out _) < Fence - .5f || !Map.Speedway.Has(p, 3)) continue; var f = r.Dir(m); float w = P2.Distance(r.At(a, -Fence), r.At(b, -Fence)) + .12f; k.Stand(V3(p, y), new Vector3(f.Z, 0, -f.X));
                foreach (float h in new[] { .42f, .84f }) k.Box(new Vector3(0, h, .08f), new Vector3(w, .3f, .07f), steel); k.Tube(new Vector3(-w / 2, 0, 0), new Vector3(-w / 2, 2.9f, 0), .05f, .045f, Posts, 5); k.Tube(new Vector3(-w / 2, 2.9f, 0), new Vector3(-w / 2, 3.5f, .5f), .045f, .04f, Posts, 5); foreach (float h in new[] { 1.4f, 1.9f, 2.4f, 2.9f }) k.Tube(new Vector3(-w / 2, h, 0), new Vector3(w / 2, h, 0), .012f, .012f, wire, 3, false); for (int q = 1; q < 6; q++) k.Tube(new Vector3(-w / 2 + q * w / 6, 1.05f, 0), new Vector3(-w / 2 + q * w / 6, 2.9f, 0), .008f, .008f, wire, 3, false); d.Solid(0, 1.2f, 0, w, 2.4f, .22f);
                if (i % 7 == 3 && Math.Abs(Map.Bend(r, m, 9)) < .017f) { var (text, tone) = ads[ad++ % ads.Length]; Affiche(d, new Vector3(0, .72f, .2f), w - .1f, 1.1f, tone, text); } k.Rest();
            }
            foreach (float c in Corners) for (int i = 1; i <= 3; i++) { float s = Map.Wrap(c - i * 50, L); var p = r.At(s, -(Map.LapHalf + 2.6f)); var f = r.Dir(s); k.Stand(V3(p, y), new Vector3(-f.X, 0, -f.Z)); foreach (int e in new[] { -1, 1 }) k.Tube(new Vector3(e * .4f, 0, 0), new Vector3(e * .4f, .8f, 0), .03f, .03f, Posts, 5); k.Box(new Vector3(0, 1.35f, 0), new Vector3(1.3f, 1.2f, .06f), 0xEDE9DC); k.Box(new Vector3(0, .82f, .01f), new Vector3(1.3f, .14f, .07f), 0xC23A2B); d.Signs.Add(((i * 50).ToString(), k.M * new Vector3(0, 1.42f, .05f) + k.O, k.M * Vector3.Back, 1.05f, false)); k.Rest(); }
            foreach (float s in new[] { 215f, 405, 690, 935, 1085 }) { var p = r.At(s, -(Fence + 2.4f)); if (r.Project(p, out _, out _) < Fence + 1 || !Map.Speedway.Has(p, 2)) continue; var f = r.Dir(s); k.Stand(V3(p, y), new Vector3(f.Z, 0, -f.X)); k.Box(new Vector3(0, .6f, 0), new Vector3(2.4f, 1.2f, 2), Ciment); k.Box(new Vector3(0, 1.75f, .95f), new Vector3(2.4f, 1.1f, .08f), 0xE0702E); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) k.Tube(new Vector3(a * 1.1f, 1.2f, b * .9f), new Vector3(a * 1.1f, 3.5f, b * .9f), .05f, .05f, Posts, 5); k.Box(new Vector3(0, 3.55f, 0), new Vector3(2.8f, .12f, 2.4f), 0xE0702E); d.Solid(0, 1.2f, 0, 2.4f, 2.4f, 2); k.Rest(); }
            // Le stade : deux tribunes dans la poche que l'enchaînement contourne.
            Stand(d, -208, -272, y, North, 34, 10, true, 0x1F6FA8); Stand(d, -193, -306, y, East, 32, 7, false, 0xE0A030);
        }
    }

    public sealed partial class SiteLife
    {
        readonly List<MeshInstance3D> bulbs = new(); StandardMaterial3D red, dark; Label3D board; float boardT; int shown = -1; /// <summary>Feux de départ allumés (0 à 5).</summary>
        public int Lights; public int Lit => shown; public string Board => board?.Text ?? "";
        void Speedway()
        {
            float y = U.City.Bed(Map.Speedway.Center, out _); red = new StandardMaterial3D { AlbedoColor = new Color(1, .12f, .08f), EmissionEnabled = true, Emission = new Color(1, .1f, .05f), EmissionEnergyMultiplier = 2.4f }; dark = new StandardMaterial3D { AlbedoColor = new Color(.13f, .04f, .04f), Roughness = .4f }; var k = new MeshKit { Skin = Art.City }; k.Box(Vector3.Zero, new Vector3(.3f, .95f, 5.2f), 0x14181B); k.Spawn("StartLights", this).Position = new Vector3(-229.2f, y + 5.45f, 158);
            var ball = new SphereMesh { Radius = .3f, Height = .6f, RadialSegments = 14, Rings = 7 }; for (int i = 0; i < 5; i++) { var m = new MeshInstance3D { Mesh = ball, MaterialOverride = dark, Position = new Vector3(-229.36f, y + 5.45f, 156 + i), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 260 }; AddChild(m); bulbs.Add(m); }
            AddChild(board = new Label3D { Font = Ui.Bold, FontSize = 64, PixelSize = .0115f, Modulate = new Color(1, .95f, .82f), OutlineSize = 12, OutlineModulate = new Color(.05f, .1f, .12f), VisibilityRangeEnd = 220, Position = new Vector3(-180, y + 7.5f, 249.55f), RotationDegrees = new Vector3(0, 180, 0), Text = "1.31 KM" });
        }
        /// <summary>Feux, et classement en direct sur l'écran géant ; hors course, votre meilleur tour.</summary>
        void Director(Game g, float dt)
        {
            if (shown != Lights) { shown = Lights; for (int i = 0; i < bulbs.Count; i++) bulbs[i].MaterialOverride = i < shown ? red : dark; }
            if ((boardT -= dt) > 0 || P2.Distance(g.Player.Pos, Map.Speedway.Center) > 420) return; boardT = .5f; var w = g.Race; string s = g.Save.BestLap > 0 ? "YOUR BEST LAP\n" + Racing.Stamp(g.Save.BestLap) : "1.31 KM"; if (w.Active && w.On.Id == "speedway" && !w.Trial) { s = $"LAP {Mathf.Clamp(w.Mine.Lap + 1, 1, w.Laps)} / {w.Laps}"; var l = w.Order(); for (int i = 0; i < Math.Min(3, l.Count); i++) s += $"\n{i + 1}  {l[i].Name.ToUpperInvariant()}"; } if (board.Text != s) board.Text = s;
        }
    }
}
