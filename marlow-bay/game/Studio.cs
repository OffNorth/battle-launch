using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Banc photo pour juger le rendu : godot --path . -- --studio=vues.txt . Une vue par ligne :
    /// nom ; x y z de la caméra ; x y z visé ; heure ; météo ; qualité 0-3 ; [champ] ; [véhicule ou « people »]. z = nord. Images dans user://shots.
    /// </summary>
    public sealed partial class Studio : Node
    {
        Game g; Camera3D cam; IEnumerator<double> run; double wait; readonly List<Node> props = new();
        public override void _Ready() { ProcessMode = ProcessModeEnum.Always; g = Game.I; cam = new Camera3D { Near = .1f, Far = 2200, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }; AddChild(cam); run = Go(FileAccess.GetFileAsString(OS.GetCmdlineUserArgs().First(a => a.StartsWith("--studio="))[9..])); }
        public override void _Process(double d) { if ((wait -= d) > 0) return; if (run.MoveNext()) wait = run.Current; else { SetProcess(false); GetTree().Quit(); } }
        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        static Vector3 At(string s) { var p = s.Trim().Split(' ', System.StringSplitOptions.RemoveEmptyEntries).Select(F).ToArray(); return new Vector3(p[0], p[1], -p[2]); }
        IEnumerator<double> Go(string text)
        {
            g.Hud.Visible = false; foreach (var line in text.Split('\n'))
            {
                if (line.Trim() == "" || line[0] == '#') continue; var p = line.Split(';').Select(s => s.Trim()).ToArray(); Vector3 from = At(p[1]), to = At(p[2]); foreach (var n in props) n.QueueFree(); props.Clear();
                g.Save.Quality = int.Parse(p[5]); g.ApplySettings(); g.Quality.MaxCars = g.Quality.MaxPeople = 0; string extra = p.Length > 7 ? p[7] : ""; if (extra == "people") { g.Quality.MaxPeople = 30; g.Quality.MaxCars = 14; }
                g.Clock.Hour = F(p[3]); for (int i = 0; i < 60; i++) { g.Weather.Force(System.Enum.Parse<Weather>(p[4])); g.Weather.Tick(.05f); } var me = U.P(to); g.World.LoadAround(me, 220); g.World.LoadAround(U.P(from), 170); g.Player.Teleport(U.V(me, U.GroundY(me) + .05f)); g.Player.Look.Visible = extra == "player"; g.Player.Hurt(-100);
                if (extra != "" && Catalog.Vehicle(extra) is { } spec) { var v = g.Population.Spawn(extra, p.Length > 8 ? int.Parse(p[8]) : 1, me, p.Length > 9 ? F(p[9]) : 30); props.Add(v); g.Population.Adopt(v); g.Player.Look.Visible = false; }
                // Troupe : « cast » ; geste ; premier numéro ; rangée(s). Des habitants alignés face à la caméra.
                if (extra == "cast")
                {
                    int first = p.Length > 9 ? int.Parse(p[9]) : 0, count = p.Length > 10 ? int.Parse(p[10]) : 8, per = p.Length > 11 ? int.Parse(p[11]) : 8; float gap = p.Length > 12 ? F(p[12]) : .95f, turn = p.Length > 13 ? F(p[13]) : 0; var back = from - to; back.Y = 0; back = back.Normalized(); var side = Vector3.Up.Cross(back); var moves = p[8].StartsWith("clip:") ? p[8][5..].Split(',') : null;
                    g.Player.Teleport(from + back * 6); for (int i = 0; i < count; i++)
                    {
                        var h = Human.Create(this); props.Add(h); if (first < 0) h.WearOutfit(Catalog.Outfits[i % Catalog.Outfits.Length]); else h.Wear(g.Society.People[first + i]); if (moves != null) h.Force = moves[i % moves.Length]; else { h.Pose = System.Enum.Parse<Pose>(p[8].Split('@')[0]); if (p[8].Contains('@')) h.Speed = F(p[8].Split('@')[1]); if (turn == 0) h.Watch = from; }
                        var at = to + side * ((i % per) - (per - 1) * .5f) * gap - back * (i / per) * 1.6f; at.Y = U.GroundY(U.P(at)); h.GlobalPosition = at; h.GlobalBasis = new Basis(Vector3.Up, Mathf.Atan2(-back.X, -back.Z) + Mathf.DegToRad(turn)); h.ResetPhysicsInterpolation(); h.Settle(1.3f + i * .37f);
                    }
                }
                cam.LookAtFromPosition(from, to); cam.Fov = p.Length > 6 && p[6] != "" ? F(p[6]) : 62; cam.MakeCurrent(); cam.Far = g.Cam.Far;
                int frames = extra == "people" ? 100 : extra == "cast" ? 7 : 12; while (frames-- > 0) { GetViewport().Scaling3DScale = frames > 0 ? .25f : 1; if (OS.HasEnvironment("STUDIO_FLAT")) { GetViewport().DebugDraw = Viewport.DebugDrawEnum.Unshaded; g.Env.E.TonemapMode = Godot.Environment.ToneMapper.Linear; g.Env.E.TonemapExposure = 1; } g.Clock.Hour = F(p[3]); g.Hud.Visible = false; cam.MakeCurrent(); if (OS.HasEnvironment("STUDIO_TIME")) GD.Print("image ", frames, " à ", Time.GetTicksMsec(), " ms"); yield return 0; }
                DirAccess.MakeDirRecursiveAbsolute("user://shots"); GetViewport().GetTexture().GetImage().SavePng("user://shots/" + p[0] + ".png");
                double M(Performance.Monitor m) => Performance.GetMonitor(m); GD.Print($"VUE {p[0]} ({Time.GetTicksMsec() / 1000} s) : {M(Performance.Monitor.RenderTotalDrawCallsInFrame):0} dessins, {M(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1000:0}k triangles, textures {M(Performance.Monitor.RenderTextureMemUsed) / 1e6:0} Mo, tampons {M(Performance.Monitor.RenderBufferMemUsed) / 1e6:0} Mo");
            }
        }
    }
}
