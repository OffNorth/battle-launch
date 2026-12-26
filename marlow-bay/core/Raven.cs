using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Pilote du col : on les bat dans l'ordre, du plus tranquille au plus rapide.</summary>
    public sealed class PassRival { public string Name, Car, Kit, Line; public float Skill; public int Prize; }

    /// <summary>Raven Pass, le col de touge : tracés de montée et de descente, points de rendez-vous, adversaires.</summary>
    public static partial class Map
    {
        static Road raven, up, down;
        /// <summary>La route elle-même, du village vers le sommet.</summary>
        public static Road Raven { get { Ready(); return raven ??= Roads.Find(r => r.Name == "Raven Pass"); } }
        /// <summary>Marge laissée à chaque bout, pour se ranger et pour freiner.</summary>
        public const float RavenGrid = 46, RavenRun = 58;
        static Road Part(bool climb) { var r = Raven; var p = new List<P2>(); int n = Math.Max(2, (int)((r.Length - 24) / 4)); for (int i = 0; i <= n; i++) { float s = 12 + (r.Length - 24) * i / n; p.Add(r.At(climb ? s : r.Length - s)); } var o = new Road { Name = "Raven Pass", Class = r.Class }; o.Shape(p.ToArray()); return o; }
        public static Road RavenUp => up ??= Part(true); public static Road RavenDown => down ??= Part(false);
        /// <summary>Rendez-vous au bord de la route : en bas à la sortie du village, en haut près de Ridge Road.</summary>
        public static P2 RavenDesk(bool climb) { var r = climb ? RavenUp : RavenDown; return r.At(RavenGrid - 22, r.Half + 2.6f); }
        public static readonly PassRival[] Rivals =
        {
            new PassRival { Name = "Nell Ashby", Car = "minnow", Kit = "Body1+Rims1+Color3", Skill = .89f, Prize = 600, Line = "I drive this road to work. Try to keep up." },
            new PassRival { Name = "Koji Marr", Car = "sable", Kit = "Body2+Wing1+Rims1+Color2", Skill = .905f, Prize = 1100, Line = "Brake late, turn early. That is all there is." },
            new PassRival { Name = "Vera Lund", Car = "kestrel", Kit = "Body1+Wing2+Rims3+Color5", Skill = .92f, Prize = 1800, Line = "The guard rail and I are old friends." },
            new PassRival { Name = "Old Tanner", Car = "sable", Kit = "Body3+Wing3+Rims2+Color0+Turbo2+Tyres3", Skill = .94f, Prize = 2900, Line = "Forty years on this hill. Never lost my hat." },
            new PassRival { Name = "The Raven", Car = "vesper", Kit = "Body1+Wing1+Rims2+Color1+Finish1", Skill = .95f, Prize = 6000, Line = "..." }
        };
    }
}
