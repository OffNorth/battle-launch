using System;

namespace MarlowBay.Core
{
    /// <summary>
    /// Terrain de foot d'un stade, dans le repère de son terrain : x le long de la rue, z vers elle, hauteur depuis la pelouse.
    /// Le décor, les collisions et le score lisent tous ces mesures : une cage dessinée est une cage qui compte.
    /// </summary>
    public sealed class Pitch
    {
        /// <summary>Rayon du ballon ; demi-largeur, hauteur et profondeur d'une cage ; muret autour du jeu ; demi-largeur et hauteur du tunnel.</summary>
        public const float Ball = .16f, Goal = 2.6f, Bar = 2.4f, Deep = 1.7f, Wall = 1.6f, Tunnel = 2.2f, Roof = 3.3f;
        public readonly Lot Lot;
        /// <summary>Demi-longueur et demi-largeur tracées, puis demi-mesures de l'espace libre jusqu'au muret.</summary>
        public readonly float Long, Wide, EdgeX, EdgeZ;
        public Pitch(Lot l) { Lot = l; (Long, Wide) = Size(l.W, l.D); EdgeX = Long + Deep + .7f; EdgeZ = Wide + 1.5f; }
        public static (float Long, float Wide) Size(float w, float d) => (Math.Max(12, w * .5f - 17), Math.Max(8, d * .5f - 17));
        /// <summary>Côté de la cage où le ballon vient d'entrer tout entier (+1 ou -1), 0 sinon.</summary>
        public int Scored(float x, float y, float z) => Math.Abs(x) - Ball > Long && Math.Abs(x) < Long + Deep + .1f && Math.Abs(z) < Goal && y < Bar ? Math.Sign(x) : 0;
        /// <summary>Le ballon est dans l'espace de jeu, muret non compris.</summary>
        public bool Holds(float x, float z, float margin = 0) => Math.Abs(x) < EdgeX + margin && Math.Abs(z) < EdgeZ + margin;
    }

    /// <summary>Score d'une partie : chaque équipe attaque la cage de l'autre.</summary>
    public sealed class FootballScore
    {
        public static readonly string[] Names = { "TEAL", "AMBER" };
        readonly int[] goals = new int[2]; public int this[int team] => goals[team]; public int Total => goals[0] + goals[1];
        /// <summary>TEAL garde la cage -1 et attaque la cage +1.</summary>
        public int Goal(int side) { int team = side > 0 ? 0 : 1; goals[team]++; return team; }
        public void Reset() => goals[0] = goals[1] = 0;
        public override string ToString() => $"{Names[0]} {goals[0]} - {goals[1]} {Names[1]}";
    }
}
