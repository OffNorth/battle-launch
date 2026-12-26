using System;
using System.Collections.Generic;
using System.Linq;

namespace MarlowBay.Core
{
    /// <summary>Pêche : espèces, prise au hasard, lutte avec le poisson, vente et records.</summary>
    public static class Angling
    {
        public enum Water { Bay, Lake }
        /// <summary>Night : mord surtout la nuit. Odds : fréquence relative.</summary>
        public sealed record Fish(string Name, Water In, float Min, float Max, int Price, float Odds, bool Night, int Tone);
        public static readonly Fish[] All =
        {
            new("Harbor mackerel", Water.Bay, .3f, 1.4f, 34, 10, false, 0x3F6E86), new("Grey mullet", Water.Bay, .5f, 3.5f, 24, 8, false, 0x8A9296), new("Sea bass", Water.Bay, .8f, 6, 32, 6, false, 0x7F8C83), new("Red snapper", Water.Bay, 1, 9, 36, 4, false, 0xB5483C),
            new("Conger eel", Water.Bay, 3, 24, 21, 4, true, 0x3B3F42), new("Moon ray", Water.Bay, 4, 32, 24, 2.5f, true, 0x8C86A8), new("Yellowfin", Water.Bay, 15, 90, 26, 1, false, 0x2F4F78),
            new("Perch", Water.Lake, .2f, 1.6f, 34, 10, false, 0x7C8A3E), new("Rainbow trout", Water.Lake, .5f, 5.5f, 38, 7, false, 0x9C7F78), new("Carp", Water.Lake, 2, 18, 15, 5, false, 0x8A6A34), new("Pike", Water.Lake, 2, 15, 25, 3.5f, false, 0x5E6B3A), new("Tarn char", Water.Lake, 3, 12, 78, .9f, true, 0xA8552F),
        };
        public const int RodPrice = 60, ChartPrice = 250, Room = 12, FirstBonus = 50, LogBonus = 5000;
        /// <summary>Le comptoir d'appâts, sur le quai de la marina.</summary>
        public static readonly P2 Desk = new P2(2287.2f, 1827);
        public static int Pick(Rng r, Water w, float hour) { bool night = hour < 5.5f || hour > 20.5f; float Weight(Fish f) => f.In != w ? 0 : f.Odds * (f.Night == night ? 1.6f : f.Night ? .08f : .7f); float t = r.Range(0f, All.Sum(Weight)); for (int i = 0; i < All.Length; i++) if ((t -= Weight(All[i])) < 0) return i; return Array.FindIndex(All, f => f.In == w); }
        /// <summary>Les petits sont bien plus fréquents que les gros.</summary>
        public static float Weigh(Rng r, int kind) { var f = All[kind]; float u = r.Range(0f, 1f); return (float)Math.Round(f.Min + (f.Max - f.Min) * u * u, 1); }
        /// <summary>Attente avant une touche, en secondes : l'aube, le crépuscule et la pluie aident.</summary>
        public static float Wait(Rng r, float hour, bool rain) => r.Range(5f, 13f) * (Math.Abs(hour - 6.5f) < 1.5f || Math.Abs(hour - 19) < 1.5f ? .6f : 1) * (rain ? .7f : 1);
        public static int Worth(int kind, float kg) => Math.Max(1, (int)(All[kind].Price * kg));
        public static int Count(SaveData s) => s.Cooler.Count / 2;
        /// <summary>Range la prise dans la glacière. Vrai si l'espèce est nouvelle.</summary>
        public static bool Keep(SaveData s, int kind, float kg) { s.Cooler.Add(kind); s.Cooler.Add(kg); bool first = s.FishLog[kind] <= 0; s.FishLog[kind] = Math.Max(s.FishLog[kind], kg); s.FishCaught++; return first; }
        public static int Value(SaveData s) { int t = 0; for (int i = 0; i + 1 < s.Cooler.Count; i += 2) t += Worth((int)s.Cooler[i], s.Cooler[i + 1]); return t; }
        public static bool Full(SaveData s) => s.FishLog.All(k => k > 0);
        public static void Sanitize(SaveData s)
        {
            s.Cooler ??= new List<float>(); bool bad = s.Cooler.Count % 2 != 0 || s.Cooler.Count > Room * 2; for (int i = 0; i + 1 < s.Cooler.Count && !bad; i += 2) bad = !(s.Cooler[i] >= 0 && s.Cooler[i] < All.Length && s.Cooler[i + 1] > 0 && s.Cooler[i + 1] <= All[(int)s.Cooler[i]].Max); if (bad) s.Cooler.Clear();
            s.FishLog ??= new List<float>(); for (int i = 0; i < s.FishLog.Count && i < All.Length; i++) if (!(s.FishLog[i] >= 0 && s.FishLog[i] <= All[i].Max)) s.FishLog[i] = 0; while (s.FishLog.Count < All.Length) s.FishLog.Add(0); if (s.FishLog.Count > All.Length) s.FishLog.RemoveRange(All.Length, s.FishLog.Count - All.Length);
            s.FishCaught = Math.Max(0, s.FishCaught); s.Chests ??= new List<int>(); s.Chests.RemoveAll(i => i < 0 || i >= Sunken.Count); s.Chests = s.Chests.Distinct().ToList(); if (s.Chart < 0 || s.Chart > Sunken.Count || s.Chests.Contains(s.Chart - 1)) s.Chart = 0;
        }

        /// <summary>La lutte : mouliner tend le fil et rapproche le poisson ; il faut relâcher quand il tire.</summary>
        public sealed class Fight
        {
            public float Tension = .35f, Away, Strain, Slack; public readonly float Power; public bool Runs { get; private set; } public bool Won, Lost; public string Why = ""; float phase, time; readonly Rng r;
            public Fight(int kind, float kg, float away, Rng rng) { r = rng; Away = away; Power = Math.Min(1, .22f + .78f * (float)Math.Sqrt(kg / 45)); phase = 1.2f; }
            public void Tick(float dt, bool reel)
            {
                if (Won || Lost) return; time += dt; /* il se fatigue */ float Power = this.Power * Math.Max(.4f, 1 - time * .012f); if ((phase -= dt) <= 0) { Runs = !Runs; phase = Runs ? r.Range(.8f, 1.2f + Power * 1.6f) : r.Range(1.2f, 3.2f - Power * 1.2f); }
                float pull = Runs ? .35f + .55f * Power : .08f; Tension = Math.Clamp(Tension + dt * ((reel ? .42f + pull * .75f : -.62f + pull * .5f)), 0, 1.05f);
                Away += dt * (Runs ? 1 + Power * 1.1f : 0) * (reel ? .35f : 1); if (reel) Away -= dt * (2.6f - Power * 1.1f) * (Runs ? .45f : 1);
                Strain = Tension >= 1 ? Strain + dt : 0; Slack = Tension <= .02f ? Slack + dt : 0; if (Strain > .45f) { Lost = true; Why = "The line snapped."; } else if (Slack > 3.2f || Away > 45) { Lost = true; Why = Away > 45 ? "It ran off with all your line." : "The line went slack and it slipped the hook."; } else if (Away <= 2.2f) Won = true;
            }
        }
    }

    /// <summary>Dix coffres engloutis, toujours aux mêmes endroits, à portée de nage d'un rivage.</summary>
    public static class Sunken
    {
        public const int Count = 10; public const float Lung = 45; static P2[] spots; static readonly int[] Gold = { 600, 750, 900, 1000, 1150, 1300, 1500, 1800, 2200, 2600 };
        public static int Pay(int i) => Gold[i]; public const int All = 10000;
        /// <summary>Profondeur d'eau à cet endroit, sans tenir compte des ponts et des pontons.</summary>
        public static float Depth(P2 p) => Map.WaterLevel(p) - Map.Terrain(p);
        public static P2[] Spots
        {
            get
            {
                if (spots != null) return spots; var l = new List<P2>(); var r = new Rng(4177); foreach (var lake in Map.Lakes) if (lake.Name is "Silver Lake" or "Mirror Tarn") l.Add(lake.Center);
                for (int tries = 0; tries < 20000 && l.Count < Count; tries++)
                {
                    var p = new P2(r.Range(Map.BayX - Map.BayR, Map.BayX), r.Range(Map.BayZ - Map.BayR * .9f, Map.BayZ + Map.BayR * .9f)); double off = -Map.Shore(p.X, p.Z); if (off is < 45 or > 150 || l.Any(q => P2.Distance(p, q) < 170) || Map.Fields.Any(f => f.Has(p, 70))) continue;
                    bool deep = true; for (int k = 0; k < 8 && deep; k++) { double a = k * Math.PI / 4; var q = p + new P2((float)Math.Cos(a), (float)Math.Sin(a)) * 9; deep = Depth(q) > 5 && Map.Look(q).Y < Map.WaterLevel(q); } if (deep) l.Add(p);
                }
                return spots = l.ToArray();
            }
        }
        /// <summary>Marque sur la carte le coffre le plus proche qui n'a pas encore été trouvé.</summary>
        public static int Reveal(SaveData s, P2 from) { int best = -1; for (int i = 0; i < Spots.Length; i++) if (!s.Chests.Contains(i) && (best < 0 || P2.Distance(from, Spots[i]) < P2.Distance(from, Spots[best]))) best = i; s.Chart = best + 1; return best; }
    }
}
