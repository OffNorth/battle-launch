using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Vrais enregistrements de véhicules (assets/sounds.bin, fabriqué par tools/assets/motors.py) : boucles à régime constant et sons courts, tous du domaine public.</summary>
    public static partial class Sfx
    {
        static Dictionary<string, (float Rpm, AudioStreamWav W)> reel;
        static Dictionary<string, (float Rpm, AudioStreamWav W)> Reel
        {
            get
            {
                if (reel != null) return reel; reel = new(); var d = FileAccess.GetFileAsBytes("res://assets/sounds.bin"); if (d == null || d.Length < 12 || d[3] != '1') { GD.PushError("Sons : assets/sounds.bin illisible."); return reel; } int rate = BitConverter.ToInt32(d, 4), count = BitConverter.ToInt32(d, 8), o = 12;
                for (int i = 0; i < count; i++) { int l = d[o++]; string n = System.Text.Encoding.ASCII.GetString(d, o, l); o += l; float rpm = BitConverter.ToSingle(d, o); int c = BitConverter.ToInt32(d, o + 4); o += 8; bool loop = n != "horn"; reel[n] = (rpm, new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = d[o..(o + c * 2)], LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled, LoopEnd = c }); o += c * 2; } return reel;
            }
        }
        /// <summary>Un enregistrement par son nom, ou le son calculé s'il manque.</summary>
        public static AudioStreamWav Real(string name, Func<AudioStreamWav> other = null) => Reel.TryGetValue(name, out var r) ? r.W : other?.Invoke(); public static float RealRpm(string name) => Reel.TryGetValue(name, out var r) ? r.Rpm : 0; public static int Recordings => Reel.Count;
        public static void Honk(Vector3 at, float pitch) => Near(Real("horn"), at, .5f * pitch, 70);
    }

    /// <summary>Voix des moteurs. Chaque sorte a trois vrais enregistrements : pied levé, en charge, haut régime. Le rotatif, sans enregistrement libre trouvé, reste calculé : chaque cylindre donne son coup d'échappement, à sa place dans le cycle. Deux boucles par moteur, pied levé et pied au plancher.</summary>
    public static class Motor
    {
        public enum Kind { Four, Six, Eight, Twin, Diesel, Rotary }
        /// <summary>Tours par minute auxquels la boucle est écrite.</summary>
        public const float Written = 1800; static readonly AudioStreamWav[] made = new AudioStreamWav[12];
        public static Kind Of(Vehicle v) => v.Got(Part.Swap) switch { 1 => Kind.Six, 2 => Kind.Rotary, 3 => Kind.Eight, _ => v.Spec.Class switch { VehicleClass.Motorcycle => Kind.Twin, VehicleClass.Truck or VehicleClass.Bus => Kind.Diesel, VehicleClass.Super => Kind.Eight, VehicleClass.Sports => Kind.Six, _ => Kind.Four } };
        public static float Rpm(Kind k, float revs) => Mathf.Lerp(k switch { Kind.Diesel => 620, Kind.Twin => 900, Kind.Eight => 780, _ => 880 }, k switch { Kind.Diesel => 2300, Kind.Twin => 6400, Kind.Rotary => 9000, Kind.Eight => 6700, Kind.Six => 7300, _ => 6600 }, Mathf.Clamp((revs - .16f) / .84f, 0, 1.06f)); /* .16 : aiguille au ralenti */
        /// <summary>Boucle d'une sorte de moteur et régime auquel elle a été enregistrée ; niveau 0 pied levé, 1 en charge, 2 haut régime.</summary>
        public static (AudioStreamWav W, float Rpm) Layer(Kind k, int level) { string n = k switch { Kind.Four => "four", Kind.Six => "six", Kind.Eight => "eight", Kind.Twin => "twin", Kind.Diesel => "diesel", _ => "" }; if (k == Kind.Twin) level = Math.Min(level, 1); if (k != Kind.Diesel) n += level; return Sfx.Real(n) is { } w ? (w, Sfx.RealRpm(n)) : (Loop(k, level > 0), Written); }
        /// <summary>Part du haut régime dans le mélange.</summary>
        public static float High(float rpm) => Mathf.SmoothStep(1500, 3300, rpm);
        public static AudioStreamWav Loop(Kind k, bool load) => made[(int)k * 2 + (load ? 1 : 0)] ??= Sfx.Wave(Write(k, load));
        /// <summary>Huit cycles de quatre temps, bouclés sans couture : la fin d'un coup déborde au début.</summary>
        public static float[] Write(Kind k, bool load)
        {
            const int Rate = 22050, Cycles = 8; int cycle = (int)(Rate * 120 / Written), n = cycle * Cycles; var d = new float[n]; var r = new Rng(17 + (int)k);
            // Instants d'allumage dans le cycle, et force de chaque cylindre : le V8 et le V-twin sont irréguliers, c'est ce qui les fait gronder.
            float[] at = k switch { Kind.Six => new[] { 0, .1667f, .3333f, .5f, .6667f, .8333f }, Kind.Eight => new[] { 0, .125f, .25f, .375f, .5f, .625f, .75f, .875f }, Kind.Twin => new[] { 0, .42f }, _ => new[] { 0, .25f, .5f, .75f } }, force = k switch { Kind.Six => new[] { 1, .9f, .96f, 1, .9f, .96f }, Kind.Eight => new[] { 1, .55f, .95f, .62f, .6f, 1, .58f, .92f }, Kind.Twin => new[] { 1, .86f }, Kind.Rotary => new[] { 1, .5f, 1, .46f }, _ => new[] { 1, .84f, .93f, .8f } };
            var (body, ring, hiss, fall) = k switch { Kind.Six => (128f, 470f, .16f, 62f), Kind.Eight => (84f, 260f, .15f, 44f), Kind.Twin => (108f, 390f, .22f, 40f), Kind.Diesel => (66f, 930f, .34f, 50f), Kind.Rotary => (152f, 610f, .3f, 70f), _ => (104f, 350f, .17f, 58f) }; float hard = load ? 1 : .45f;
            for (int c = 0; c < Cycles; c++) for (int i = 0; i < at.Length; i++)
                {
                    float amp = force[i] * r.Range(.93f, 1.07f); int o = (int)((c + at[i] + r.Range(-.0025f, .0025f)) * cycle); float y = 0; int len = (int)(Rate * 4.5f / fall); for (int j = 0; j < len; j++) { float t = j / (float)Rate, e = Mathf.Exp(-t * fall) * Mathf.Min(1, j / 9f); y += (r.Range(-1f, 1f) - y) * (load ? .55f : .3f); d[((o + j) % n + n) % n] += amp * e * (Mathf.Sin(Mathf.Tau * body * t) + hard * .55f * Mathf.Sin(Mathf.Tau * ring * t) * Mathf.Exp(-t * fall * 1.2f) + hard * .22f * Mathf.Sin(Mathf.Tau * ring * 2.7f * t) * Mathf.Exp(-t * fall * 2.5f) + hiss * hard * y * 2); }
                }
            // Pleine charge : l'échappement sature un peu. Même force moyenne pour tous.
            float sum = 0, mean = 0; foreach (float x in d) mean += x; mean /= n; for (int i = 0; i < n; i++) { d[i] = load ? MathF.Tanh((d[i] - mean) * 1.7f) : d[i] - mean; sum += d[i] * d[i]; } float gain = .24f / Mathf.Sqrt(sum / n); for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(d[i] * gain, -.98f, .98f); return d;
        }
    }

    /// <summary>On entend les voitures proches passer : les cinq plus présentes ont une voix placée dans l'espace, avec l'effet Doppler.</summary>
    public sealed partial class Motors : Node
    {
        sealed class Voice { public AudioStreamPlayer3D A; public Vehicle V; public float Was, Pitch = 1, Rpm = Motor.Written; } Game g; readonly List<Voice> voices = new(); float next; readonly List<(float loud, Vehicle v)> heard = new();
        public static Motors Create(Game g) { var m = new Motors { g = g, Name = "Motors" }; g.AddChild(m); for (int i = 0; i < 5; i++) { var a = new AudioStreamPlayer3D { Bus = Sfx.Engines, MaxDistance = 95, UnitSize = 7, VolumeDb = -80 }; m.AddChild(a); m.voices.Add(new Voice { A = a }); } return m; }
        public int Heard { get { int n = 0; foreach (var v in voices) if (v.V != null) n++; return n; } }
        public override void _Process(double dd)
        {
            float dt = (float)dd; var ear = g.Cam.GlobalPosition; if ((next -= dt) <= 0)
            {
                next = .3f; heard.Clear(); if (g.Quality.Extra >= 0 && !g.Inn.Active) foreach (var v in g.Population.All) { if (!IsInstanceValid(v) || v.IsQueuedForDeletion() || v.PlayerDriven || v.IsAir || v.IsBoat || v.Wrecked || !v.Manned && v.Speed < .5f) continue; float d = v.GlobalPosition.DistanceTo(ear); if (d < 80) heard.Add(((6 + v.Speed) / (8 + d), v)); } heard.Sort((a, b) => b.loud.CompareTo(a.loud)); if (heard.Count > voices.Count) heard.RemoveRange(voices.Count, heard.Count - voices.Count);
                foreach (var w in voices) if (w.V != null && !heard.Exists(h => h.v == w.V)) { w.V = null; w.A.Stop(); }
                foreach (var (_, v) in heard) if (!voices.Exists(w => w.V == v)) { var w = voices.Find(x => x.V == null); if (w == null) break; w.V = v; w.Was = v.GlobalPosition.DistanceTo(ear); { var y = Motor.Layer(Motor.Of(v), v.Pro ? 2 : 0); w.A.Stream = y.W; w.Rpm = y.Rpm; } w.A.Play(GD.Randf() * .4f); }
            }
            foreach (var w in voices)
            {
                if (w.V == null) continue; if (!IsInstanceValid(w.V)) { w.V = null; w.A.Stop(); continue; } var v = w.V; var k = Motor.Of(v); w.A.GlobalPosition = v.GlobalPosition + Vector3.Up * .5f; float d = v.GlobalPosition.DistanceTo(ear), toward = dt > 0 ? Mathf.Clamp((w.Was - d) / dt, -60, 60) : 0; w.Was = d;
                float revs = v.Rail == null && v.Pro ? v.Revs : .06f + v.Speed % 11 / 11 * .34f + Mathf.Min(.2f, v.Speed / 90); w.Pitch = Mathf.Lerp(w.Pitch, Motor.Rpm(k, revs) / w.Rpm * (343 / (343 - toward)), U.Exp(7, dt)); w.A.PitchScale = Mathf.Max(.1f, w.Pitch); w.A.VolumeDb = Mathf.LinearToDb((v.Pro || v.Scared > 0 ? .8f : .34f) * (.45f + Mathf.Min(1, v.Speed / 16) * .55f));
            }
        }
    }
    public static partial class Sfx { public static AudioStreamWav Wave(float[] d) => Wav(d, true); }
}
