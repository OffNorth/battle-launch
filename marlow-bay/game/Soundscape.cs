using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Enregistrements de la ville et de la nature (assets/ambience, fabriqués par tools/assets/ambience.py), tous du domaine public.</summary>
    public static partial class Sfx
    {
        static readonly Dictionary<string, AudioStreamOggVorbis> takes = new();
        public static AudioStreamOggVorbis Take(string name) { if (takes.TryGetValue(name, out var s)) return s; return takes[name] = GD.Load<AudioStreamOggVorbis>($"res://assets/ambience/{name}.ogg"); }
        public static void TakeOnce(string name, float v, float pitch = 1, string bus = Effects) { var g = Game.I; if (g == null || v <= .02f || Take(name) is not { } s) return; var a = new AudioStreamPlayer { Stream = s, Bus = bus, VolumeDb = Mathf.LinearToDb(Mathf.Min(1, v)), PitchScale = pitch }; g.AddChild(a); a.Finished += a.QueueFree; a.Play(); }
        public static void TakeNear(string name, Vector3 at, float v, float reach, float pitch = 1, string bus = Effects) { if (Game.I != null) TakeOnce(name, v * Mathf.Clamp(1 - at.DistanceTo(Game.I.Player.GlobalPosition) / reach, 0, 1), pitch, bus); }
    }

    /// <summary>L'ambiance autour du joueur : des couches enregistrées (parc, aube, nuit, ville, rue, foule, vagues, mouettes, vent, pluie) dosées selon le quartier, l'heure, la météo, la côte et l'altitude ; le tonnerre, un chien au loin et les pas.</summary>
    public sealed partial class Soundscape : Node
    {
        public static readonly string[] Beds = { "park", "dawn", "night", "city", "street", "crowd", "waves", "gulls", "wind", "rain" };
        readonly AudioStreamPlayer[] layer = new AudioStreamPlayer[10]; readonly float[] now = new float[10], want = new float[10]; Game g; float think, thunder = -1, bark = 25, walked, flashed; int foot; readonly Rng r = new(29);
        /// <summary>Pour les essais : volume visé d'une couche, et nombre de pas entendus.</summary>
        public float Want(string bed) => want[System.Array.IndexOf(Beds, bed)]; public float Now(string bed) => now[System.Array.IndexOf(Beds, bed)]; public int Steps;
        public static Soundscape Create(Game g) { var s = new Soundscape { g = g, Name = "Soundscape" }; g.AddChild(s); for (int i = 0; i < Beds.Length; i++) { var w = Sfx.Take(Beds[i]); if (w != null) w.Loop = true; s.layer[i] = new AudioStreamPlayer { Stream = w, Bus = Sfx.Ambience, VolumeDb = -80 }; s.AddChild(s.layer[i]); } return s; }

        /// <summary>Part de verdure et part de ville d'un quartier, et monde sur les trottoirs.</summary>
        static (float Green, float Town, float Street, float Folk) Mood(District d) => d switch
        {
            District.Countryside => (1, 0, 0, 0), District.Greens => (1, .05f, 0, .1f), District.River => (.8f, .25f, 0, .15f), District.Villas => (.7f, .15f, 0, 0), District.Cay => (.7f, .05f, 0, 0),
            District.Residential => (.55f, .45f, .15f, .08f), District.Campus => (.6f, .35f, .1f, .45f), District.OldTown => (.3f, .55f, .35f, .55f), District.Downtown => (.1f, .8f, .8f, .5f),
            District.Shopping => (.15f, .7f, .75f, .8f), District.Halo => (.2f, .7f, .6f, .45f), District.Brick => (.25f, .6f, .4f, .35f), District.Rust => (.4f, .3f, .15f, .15f), District.Nightlife => (.1f, .75f, .6f, .6f), District.Port => (.15f, .7f, .2f, .1f), District.Industrial => (.1f, .9f, .3f, 0), _ => (.3f, .2f, 0, 0)
        };

        public override void _Process(double dd)
        {
            float dt = (float)dd; var p = g.Player; if (p == null || g.Env == null) return;
            if ((think -= dt) <= 0) { think = .25f; Mix(); }
            for (int i = 0; i < layer.Length; i++)
            {
                now[i] = Mathf.MoveToward(now[i], want[i], dt * .35f); var a = layer[i]; if (a.Stream == null) continue;
                // Une couche muette s'arrête : elle ne coûte plus rien.
                if (now[i] < .002f) { if (a.Playing) a.Stop(); continue; } if (!a.Playing) a.Play(r.Range(0f, (float)a.Stream.GetLength())); Sfx.Volume(a, now[i]);
            }
            Thunder(dt); Dog(dt); Feet(dt);
        }

        void Mix()
        {
            for (int i = 0; i < want.Length; i++) want[i] = 0; void Set(string n, float v) => want[System.Array.IndexOf(Beds, n)] = Mathf.Clamp(v, 0, 1);
            var w = g.Weather; /* la neige tombe sans bruit */ float rain = g.Env.Snowing ? 0 : w.Rain; if (g.Inn.Active) { Set("rain", rain * .12f); return; }
            var cam = g.Cam.GlobalPosition; var at = U.P(cam); float hour = (float)g.Clock.Hour, up = Mathf.Sin(Mathf.DegToRad((hour - 6) * 15)), day = Mathf.Clamp(up * 4 + .25f, 0, 1), dry = 1 - Mathf.Clamp(rain * 1.6f, 0, 1);
            float dawn = Mathf.Clamp(1 - Mathf.Abs(hour - 7) / 2.5f, 0, 1), shore = (float)Map.Shore(cam.X, -cam.Z), height = Mathf.Max(0, cam.Y - U.GroundY(at)), low = 1 - Mathf.Clamp((height - 8) / 60, 0, 1), peak = Mathf.SmoothStep(18, 75, U.GroundY(at));
            var (green, town, street, folk) = Mood(City.DistrictAt(at)); green = Mathf.Max(green, peak); town *= 1 - peak; street *= 1 - peak; folk *= 1 - peak;
            // Dans une voiture, la carrosserie assourdit le dehors.
            float ear = g.Player.Car != null ? .5f : 1; low *= ear;
            Set("park", green * day * (1 - dawn) * dry * low * .75f); Set("dawn", Mathf.Max(green, .35f) * dawn * dry * low * .8f); Set("night", green * (1 - day) * dry * low * .6f);
            Set("city", town * low * (.45f + .25f * day) + town * (1 - low) * .2f); Set("street", street * low * (.25f + .45f * day)); Set("crowd", folk * low * dry * Mathf.Max(day, City.DistrictAt(at) == District.Nightlife ? .9f : .12f) * .4f);
            float coast = Mathf.Clamp((110 - shore) / 100, 0, 1); Set("waves", coast * low * .8f); Set("gulls", Mathf.Clamp((160 - shore) / 120, 0, 1) * day * dry * low * .45f);
            Set("wind", (peak * .7f + Mathf.Clamp((height - 6) / 40, 0, 1) * .6f + (w.Current == Weather.Storm ? .5f : w.Current == Weather.Rain ? .2f : 0)) * ear);
            Set("rain", rain * (g.Player.Car != null ? .45f : .8f));
            // Sous l'eau, tout le dehors devient lointain.
            if (g.Player.Under) for (int i = 0; i < want.Length; i++) want[i] *= .12f;
        }

        /// <summary>Le tonnerre suit l'éclair, d'autant plus tard qu'il est loin.</summary>
        void Thunder(float dt)
        {
            float f = g.Env.Flash; if (f > .6f && flashed <= .6f && thunder < 0) thunder = r.Range(.3f, 2.8f); flashed = f;
            if (thunder >= 0 && (thunder -= dt) < 0) { bool near = r.Value() < .4f; Sfx.TakeOnce(near ? "thunder0" : "thunder1", (near ? .75f : .65f) * (g.Inn.Active ? .25f : 1), r.Range(.85f, 1.1f), Sfx.Ambience); }
        }

        void Dog(float dt)
        {
            if ((bark -= dt) > 0) return; bark = r.Range(25f, 80f); var d = City.DistrictAt(g.Player.Pos); if (!g.Inn.Active && g.Weather.Rain < .1f && d is District.Residential or District.Countryside or District.Villas) Sfx.TakeOnce("dog", r.Range(.12f, .3f), r.Range(.85f, 1.15f), Sfx.Ambience);
        }

        /// <summary>Les pas du joueur : herbe dans la nature, hors des chemins ; dur partout ailleurs.</summary>
        void Feet(float dt)
        {
            var p = g.Player; float v = p.Speed; if (p.Car != null || p.Aboard != null || p.Swimming || p.Scripted || !p.IsOnFloor() || v < .6f) { walked = .5f; return; }
            if ((walked += v * dt / (v > 4 ? 1.45f : .72f)) < 1) return; walked -= 1; Steps++; bool soft = false; if (!g.Inn.Active) { g.City.Height(p.Pos, p.GlobalPosition.Y, out var spot); soft = spot.Zone == Zone.Ground && Mood(City.DistrictAt(p.Pos)).Green >= .7f; }
            foot = (foot + 1 + (int)r.Range(0f, 2.99f)) % 4; Sfx.TakeOnce((soft ? "grass" : "road") + foot, Mathf.Clamp(.16f + v * .035f, 0, .45f), r.Range(.92f, 1.08f));
        }
    }
}
