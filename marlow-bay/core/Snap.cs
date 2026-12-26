using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Contenu des messages entre joueurs.</summary>
    public static class Talk
    {
        public const byte State = 10, Shot = 11, Hit = 12, Down = 13, Say = 14, World = 15, Boom = 16, Took = 17, Cops = 18, Style = 19, Knock = 20, Garage = 21;
        public static readonly string[] Lines = { "Follow me!", "Over here!", "Get in!", "Wait for me!", "Race you!", "Constables!", "Nice one!", "Sorry!", "Thanks!", "See you!" };
    }

    [Flags] public enum Mark3 { None = 0, Aiming = 1, Swimming = 2, Canopy = 4, Braking = 8, Falling = 16, Hunted = 32, Working = 64, Indoors = 128 }

    /// <summary>Ce qu'un joueur montre aux autres à un instant donné : lui-même, et son véhicule s'il conduit.</summary>
    public struct Snap
    {
        public uint T; public Mark3 Marks; public float X, Y, Z, Yaw, Speed, Pitch, Health; public int Outfit, Persona, Weapon;
        /// <summary>Véhicule conduit : rang au catalogue plus un, 0 à pied. `CarId` le distingue d'un autre du même modèle.</summary>
        public int Car, Paint, CarId; public float Qx, Qy, Qz, Qw, Vx, Vy, Vz, Steer, Gas, CarHealth;
        /// <summary>Passager de ce joueur (0 : non), à cette place.</summary>
        public int RideOf, Seat;
        public const float Edge = 9000;
        public bool Has(Mark3 m) => (Marks & m) != 0;

        public byte[] Pack()
        {
            var p = new Packer().U8(Talk.State).U32(T).U8((int)Marks).F32(X).F32(Y).F32(Z).Part(Turn(Yaw), 180).Part(Speed, 200).Part(Pitch, 2).U8((int)Math.Clamp(Health, 0, 100)).U8(Outfit).U8(Persona).U8(Weapon).U8(RideOf).U8(Seat).U8(Car);
            if (Car > 0) p.U8(Paint).U16(CarId).Part(Qx, 1).Part(Qy, 1).Part(Qz, 1).Part(Qw, 1).Part(Vx, 200).Part(Vy, 200).Part(Vz, 200).Part(Steer, 1).Part(Gas, 1).U8((int)Math.Clamp(CarHealth, 0, 100)); return p.Done();
        }
        /// <summary>Relit l'état après son numéro. Faux si quoi que ce soit sort des bornes.</summary>
        public static bool Read(ReadOnlySpan<byte> d, int cars, int weapons, int outfits, out Snap s)
        {
            var u = new Unpacker(d); s = default; s.T = u.U32(); s.Marks = (Mark3)u.U8(); s.X = u.F32(); s.Y = u.F32(); s.Z = u.F32(); s.Yaw = u.Part(180); s.Speed = u.Part(200); s.Pitch = u.Part(2); s.Health = u.U8(); s.Outfit = u.U8(); s.Persona = u.U8(); s.Weapon = u.U8(); s.RideOf = u.U8(); s.Seat = u.U8(); s.Car = u.U8(); s.Qw = 1;
            if (s.Car > 0) { s.Paint = u.U8() % 8; s.CarId = u.U16(); s.Qx = u.Part(1); s.Qy = u.Part(1); s.Qz = u.Part(1); s.Qw = u.Part(1); s.Vx = u.Part(200); s.Vy = u.Part(200); s.Vz = u.Part(200); s.Steer = u.Part(1); s.Gas = u.Part(1); s.CarHealth = u.U8(); if (!Unit(ref s.Qx, ref s.Qy, ref s.Qz, ref s.Qw)) return false; }
            return !u.Bad && Math.Abs(s.X) < Edge && Math.Abs(s.Z) < Edge && s.Y > -200 && s.Y < 4000 && s.Car <= cars && s.Weapon <= weapons && s.Outfit < outfits && s.Seat < 8;
        }
        static bool Unit(ref float x, ref float y, ref float z, ref float w) { float l = MathF.Sqrt(x * x + y * y + z * z + w * w); if (l < .5f) return false; x /= l; y /= l; z /= l; w /= l; return true; }
        public static float Turn(float a) { a %= 360; return a > 180 ? a - 360 : a < -180 ? a + 360 : a; }

        /// <summary>État intermédiaire entre deux instants. Pour un véhicule, la courbe suit aussi les vitesses.</summary>
        public static Snap Mix(in Snap a, in Snap b, float k, float dt)
        {
            var r = k < .5f ? a : b; float L(float p, float q) => p + (q - p) * k; r.Yaw = a.Yaw + Turn(b.Yaw - a.Yaw) * k; r.Speed = L(a.Speed, b.Speed); r.Pitch = L(a.Pitch, b.Pitch); bool same = a.Car == b.Car && a.CarId == b.CarId; r.X = L(a.X, b.X); r.Y = L(a.Y, b.Y); r.Z = L(a.Z, b.Z); if (!same || b.Car == 0) return r;
            float k2 = k * k, k3 = k2 * k, h1 = k3 - 2 * k2 + k, h2 = k3 - k2, s = 3 * k2 - 2 * k3; float C(float p, float q, float v, float w) => p + (q - p) * s + (h1 * v + h2 * w) * dt; r.X = C(a.X, b.X, a.Vx, b.Vx); r.Y = C(a.Y, b.Y, a.Vy, b.Vy); r.Z = C(a.Z, b.Z, a.Vz, b.Vz); r.Vx = L(a.Vx, b.Vx); r.Vy = L(a.Vy, b.Vy); r.Vz = L(a.Vz, b.Vz); r.Steer = L(a.Steer, b.Steer); r.Gas = L(a.Gas, b.Gas);
            float dot = a.Qx * b.Qx + a.Qy * b.Qy + a.Qz * b.Qz + a.Qw * b.Qw < 0 ? -1 : 1; r.Qx = L(a.Qx, b.Qx * dot); r.Qy = L(a.Qy, b.Qy * dot); r.Qz = L(a.Qz, b.Qz * dot); r.Qw = L(a.Qw, b.Qw * dot); Unit(ref r.Qx, ref r.Qy, ref r.Qz, ref r.Qw); return r;
        }
    }

    /// <summary>
    /// Suite des états reçus d'un joueur. On le montre avec un léger retard, assez pour avoir toujours l'état suivant : le mouvement reste
    /// continu même quand les messages arrivent par à-coups. S'il en manque, on prolonge un court instant puis on s'arrête.
    /// </summary>
    public sealed class Track
    {
        readonly List<Snap> q = new List<Snap>(); double offset, jitter, play, before; bool set, rolling; public const float Reach = .3f; public int Count => q.Count; public Snap Last => q[q.Count - 1]; public double Heard { get; private set; }
        public double Lag => Math.Clamp(.09 + jitter * 2.5, .1, .45);
        public void Add(in Snap s, double now)
        {
            double t = s.T / 1000.0, d = now - t; if (!set || Math.Abs(d - offset) > 5) { offset = d; jitter = 0; set = true; rolling = false; q.Clear(); } if (q.Count > 0 && s.T <= Last.T) return; double late = d - offset; jitter += (Math.Abs(late) - jitter) * .08; offset += late < 0 ? late : late * .02; Heard = now;
            if (q.Count > 0) { var l = Last; float gap = Math.Max(.05f, (s.T - l.T) / 1000f), dx = s.X - l.X, dy = s.Y - l.Y, dz = s.Z - l.Z; if (MathF.Sqrt(dx * dx + dy * dy + dz * dz) > 25 + 160 * gap) q.Clear(); /* taxi, réveil à la clinique : on y est d'un coup */ } q.Add(s); if (q.Count > 40) q.RemoveAt(0);
        }
        public bool Sample(double now, out Snap s)
        {
            s = default; if (q.Count == 0) return false; double aim = now - offset - Lag, step = Math.Max(0, now - before); before = now; if (!rolling || Math.Abs(aim - play) > .8) { play = aim; rolling = true; } else play += step * (1 + Math.Clamp((aim - play) * 1.5, -.15, .15)); /* le retard s'ajuste en douceur, jamais d'un coup */ double t = play; while (q.Count > 2 && q[1].T / 1000.0 <= t) q.RemoveAt(0); var a = q[0]; double ta = a.T / 1000.0; if (t <= ta || q.Count == 1 && t < ta + .001) { s = a; return true; }
            if (q.Count > 1) { var b = q[1]; double tb = b.T / 1000.0; if (t < tb) { s = Snap.Mix(a, b, (float)((t - ta) / (tb - ta)), (float)(tb - ta)); return true; } a = b; ta = tb; }
            float on = (float)Math.Min(Reach, t - ta); s = a; if (a.Car > 0) { s.X += a.Vx * on; s.Y += a.Vy * on; s.Z += a.Vz * on; } else if (a.RideOf == 0) { float r = a.Yaw * MathF.PI / 180; s.X += MathF.Sin(r) * a.Speed * on; s.Z -= MathF.Cos(r) * a.Speed * on; } if (t - ta > Reach) { s.Speed = 0; s.Gas = 0; s.Vx = s.Vy = s.Vz = 0; } return true;
        }
    }
}
