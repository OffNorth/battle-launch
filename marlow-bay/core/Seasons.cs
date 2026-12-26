using System;

namespace MarlowBay.Core
{
    /// <summary>
    /// Saisons : trois jours de jeu chacune, à partir de l'été. L'hiver, la neige descend de la crête jusqu'aux villas ; la ville, au niveau de la mer, n'en voit pas.
    /// En ligne, l'hôte donne la saison à tous, pour que chacun ait la même neige sous les roues.
    /// </summary>
    public static class Seasons
    {
        public const int Days = 3; public static readonly string[] Names = { "Summer", "Autumn", "Winter", "Spring" };
        /// <summary>Avancement dans l'année, de 0 à 4 ; `Line` : altitude où la neige commence ; `Gold` : feuillages d'automne, de 0 à 1.</summary>
        public static float Phase { get; private set; } public static float Line { get; private set; } = 999; public static float Gold { get; private set; }
        public static int Now => (int)Phase % 4; public static string Name => Names[Now]; static float shared = -1;
        public static float PhaseAt(float hours) { float d = Math.Max(0, hours) / 24f / Days; return d - 4 * MathF.Floor(d / 4); }
        /// <summary>Saison imposée par l'hôte de la partie ; null rend la nôtre.</summary>
        public static void Share(float? phase) => shared = phase is { } p && p >= 0 && p < 4 ? p : -1;
        public static void Tick(float hours) { Phase = shared >= 0 ? shared : PhaseAt(hours); Line = LineAt(Phase); Gold = GoldAt(Phase); }
        static float Ease(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
        public static float LineAt(float p) => p < 1.3f ? 160 : p < 2.25f ? 160 - 132 * Ease(1.3f, 2.25f, p) : p < 2.9f ? 28 : 28 + 132 * Ease(2.9f, 3.7f, p);
        public static float GoldAt(float p) => Ease(.9f, 1.35f, p) * (1 - Ease(2.7f, 3.2f, p));
        /// <summary>Neige au sol à cette altitude, de 0 à 1. Les salles, montées très haut, n'en ont pas.</summary>
        public static float Cover(float y) => y > 200 ? 0 : Ease(Line - 4, Line + 10, y);
        /// <summary>Ce qui reste d'adhérence : `tyre` est la part gardée sur la neige, `wet` celle de la pluie.</summary>
        public static float Grip(float y, float wet, float tyre) { float c = Cover(y); return wet + (Math.Min(wet, tyre) - wet) * c; }
    }
}
