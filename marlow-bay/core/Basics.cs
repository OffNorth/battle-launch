using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Point au sol (x = est, z = nord), en mètres.</summary>
    [Serializable]
    public struct P2
    {
        public float X, Z;
        public P2(float x, float z) { X = x; Z = z; }
        public static P2 operator +(P2 a, P2 b) => new P2(a.X + b.X, a.Z + b.Z);
        public static P2 operator -(P2 a, P2 b) => new P2(a.X - b.X, a.Z - b.Z);
        public static P2 operator *(P2 a, float k) => new P2(a.X * k, a.Z * k);
        public float Length => (float)Math.Sqrt(X * X + Z * Z);
        public static float Distance(P2 a, P2 b) => (a - b).Length;
        public override string ToString() => $"({X:0.0}, {Z:0.0})";
    }

    /// <summary>Générateur déterministe : la même graine donne la même ville sur tous les appareils.</summary>
    public sealed class Rng
    {
        uint s;
        public Rng(int seed) { s = (uint)seed * 2654435761u + 0x9E3779B9u; if (s == 0) s = 1; Next(); Next(); }
        public uint Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s; }
        public float Value() => (Next() & 0xFFFFFF) / 16777216f;
        public float Range(float a, float b) => a + (b - a) * Value();
        public int Range(int a, int bExclusive) => a + (int)(Next() % (uint)Math.Max(1, bExclusive - a));
        public bool Chance(float p) => Value() < p;
        public T Pick<T>(IReadOnlyList<T> l) => l[Range(0, l.Count)];
    }

    /// <summary>Heure du jeu. Une journée dure 36 minutes réelles.</summary>
    [Serializable]
    public sealed class GameClock
    {
        public const float HoursPerSecond = 1f / 90f;
        public int Day = 1;
        public float Hour = 9f;
        public float Total => (Day - 1) * 24f + Hour;
        public bool IsNight => Hour < 6.2f || Hour > 19.8f;
        /// <summary>Avance et renvoie le nombre de minuits franchis.</summary>
        public int Advance(float hours)
        {
            int days = 0; Hour += hours;
            while (Hour >= 24f) { Hour -= 24f; Day++; days++; }
            return days;
        }
    }

    public enum Weather { Clear, Cloudy, Rain, Storm, Fog }

    public sealed class WeatherSystem
    {
        public Weather Current { get; private set; } = Weather.Clear;
        /// <summary>Intensité de la pluie et humidité du sol, lissées, de 0 à 1.</summary>
        public float Rain { get; private set; }
        public float Wetness { get; private set; }
        float left = 6f;
        readonly Rng rng;
        public WeatherSystem(int seed) { rng = new Rng(seed); }
        public void Force(Weather w) { Current = w; left = 5f; }
        public void Tick(float hours)
        {
            left -= hours;
            if (left <= 0)
            {
                float v = rng.Value();
                Current = Current == Weather.Rain && v < 0.25f ? Weather.Storm
                    : v < 0.5f ? Weather.Clear : v < 0.72f ? Weather.Cloudy : v < 0.92f ? Weather.Rain : Weather.Fog;
                left = rng.Range(2.5f, 8f);
            }
            float target = Current == Weather.Rain ? 0.6f : Current == Weather.Storm ? 1f : 0f;
            Rain = Approach(Rain, target, hours * 2f);
            Wetness = Approach(Wetness, target > 0 ? 1f : 0f, hours * (target > 0 ? 2f : 0.5f));
        }
        static float Approach(float a, float b, float d) => a < b ? Math.Min(b, a + d) : Math.Max(b, a - d);
    }
}
