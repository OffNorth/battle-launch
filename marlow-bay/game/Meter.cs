using System.Diagnostics;
using System.Text;

namespace MarlowBay
{
    /// <summary>Chronomètre par système, pour les essais de vitesse. Éteint pendant une partie normale : il ne coûte alors qu'un test.</summary>
    public static class Meter
    {
        public enum Of { Input, Society, Boarding, Guns, Player, World, Garrison, Bodies, Traffic, Scan, Police, Mission, Human, Vehicle, Hud, Map, Env, Camera, Roll4, Ahead, Rail, Spawn, Reflex, Place }
        public static bool On; static readonly long[] sum = new long[24], most = new long[24]; static readonly int[] calls = new int[24]; public static int Frames;
        public static long Go() => On ? Stopwatch.GetTimestamp() : 0;
        public static void End(Of o, long from) { if (!On || from == 0) return; long d = Stopwatch.GetTimestamp() - from; sum[(int)o] += d; calls[(int)o]++; if (d > most[(int)o]) most[(int)o] = d; }
        public static void Clear() { System.Array.Clear(sum); System.Array.Clear(most); System.Array.Clear(calls); Frames = 0; }
        static double Ms(long t) => t * 1000.0 / Stopwatch.Frequency;
        /// <summary>Millisecondes par image pour chaque système, appels par image et pire appel.</summary>
        public static string Report() { var s = new StringBuilder(); var ids = new int[24]; for (int i = 0; i < 24; i++) ids[i] = i; System.Array.Sort(ids, (a, b) => sum[b].CompareTo(sum[a])); foreach (int i in ids) if (sum[i] > 0) s.Append($" {(Of)i} {Ms(sum[i]) / Frames:0.000} ({calls[i] / (double)Frames:0.#}×, pire {Ms(most[i]):0.0})"); return s.ToString(); }
        public static double Total { get { long t = 0; for (int i = 0; i < (int)Of.Ahead; i++) t += sum[i]; return Ms(t) / System.Math.Max(1, Frames); } }
    }
}
