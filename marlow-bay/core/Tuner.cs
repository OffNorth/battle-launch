using System;

namespace MarlowBay.Core
{
    /// <summary>
    /// Cherche tout seul le plus beau niveau de graphismes que le téléphone tient sans ralentir : il monte d'un cran quand tout est fluide depuis
    /// un moment, redescend vite si l'image peine ou si la mémoire manque, et retient le niveau qui n'a pas tenu pour ne pas y revenir.
    /// </summary>
    public sealed class Tuner
    {
        /// <summary>Durées en secondes : calme exigé avant de monter, essai d'un nouveau niveau, peine tolérée avant de descendre.</summary>
        public const float Calm = 40, Proof = 30, Pain = 9, Settle = 6; const float Rise = 900, Floor = 260; // Mo libres pour monter, et sous lesquels on descend
        float easy, hard, wait = Settle, age = 1e6f; int seen = -1;
        /// <summary>Plus haut niveau encore permis (3 au départ).</summary>
        public int Ceiling = 3;
        /// <summary>Le système réclame de la mémoire : à traiter tout de suite.</summary>
        public bool Alarm;
        /// <summary>Repart de zéro, par exemple quand l'écran de chargement ou un menu a faussé les mesures.</summary>
        public void Rest(float s = Settle) { wait = Math.Max(wait, s); easy = hard = 0; }

        /// <param name="frame">Durée lissée d'une image, en secondes.</param><param name="budget">Durée visée.</param>
        /// <param name="scale">Résolution 3D actuelle, et <paramref name="top"/> la plus haute de ce niveau.</param><param name="free">Mémoire libre en Mo, ou une valeur négative si elle est inconnue.</param>
        /// <returns>Le niveau à prendre, ou <paramref name="level"/> pour ne rien changer. Ne passe jamais par Low, qui referait toute la ville.</returns>
        public int Tick(float dt, int level, float frame, float budget, float scale, float top, float free)
        {
            if (level != seen) { if (seen >= 0) age = 0; seen = level; easy = hard = 0; wait = Settle; }
            if (level < 1) return level; age += dt; if (Alarm || free >= 0 && free < Floor) { Alarm = false; if (level > 1 && age > 3) return Down(level); }
            if ((wait -= dt) > 0) return level; bool fluid = frame < budget * 1.08f && scale > top - .02f, sick = frame > budget * 1.25f || scale < top - .24f;
            easy = fluid ? easy + dt : Math.Max(0, easy - dt * 2); hard = sick ? hard + dt : Math.Max(0, hard - dt);
            // Pendant l'essai d'un niveau tout neuf, on est deux fois moins patient.
            if (hard > (age < Proof ? Pain * .5f : Pain) && level > 1) return Down(level);
            return easy > Calm && level < Math.Min(3, Ceiling) && (free < 0 || free > Rise) ? level + 1 : level;
        }
        int Down(int level) { Ceiling = level - 1; return level - 1; }
    }
}
