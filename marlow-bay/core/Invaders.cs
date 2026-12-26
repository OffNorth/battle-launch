using System;

namespace MarlowBay.Core
{
    /// <summary>Nuits d'invasion : rares, et connues d'avance par le calendrier. Tout est imaginaire et gentiment « série B ».</summary>
    public static class Invaders
    {
        public const int First = 3, Kill = 60, Held = 900, Downed = 2600; public const float Hull = 760;
        /// <summary>Visiteurs par vague ; la dernière compte un colosse.</summary>
        public static int Wave(int n, bool light) => Math.Max(2, 3 + n - (light ? 1 : 0)); public const int Waves = 3;
        /// <summary>Ce soir ? La troisième nuit, puis environ une sur six.</summary>
        public static bool Tonight(int day) { if (day <= First) return day == First; uint h = (uint)day * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return h % 6 == 0; }
        /// <summary>Arme des visiteurs : elle n'est pas en vente et ses traits sont verts.</summary>
        public static readonly WeaponSpec Ray = new WeaponSpec { Id = "plasma", Name = "Visitor ray", Damage = 22, Range = 62, Kick = .3f };
    }
}
