using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public partial class Game
    {
        bool shaken;
        /// <summary>Dit à la police à quoi ressemble le joueur en ce moment, et le prévient quand plus aucun indice ne tient. Rend le pas reçu.</summary>
        float Present(float dt)
        {
            var me = Save.Me; int Mix(params Trait[] t) { int h = 17; foreach (var x in t) h = h * 31 + Self.Get(me, x); return h; }
            var car = Player.Car ?? Boarding.Car;
            Law.Now = new Suspect
            {
                Face = Mix(Trait.Face, Trait.Skin, Trait.Hair, Trait.HairTone, Trait.Beard, Trait.Breed), Outfit = Mix(Trait.Wear, Trait.Print, Trait.Top, Trait.Legs, Trait.Shoes) * 31 + (Save.Outfit ?? "").GetHashCode(),
                Covered = Self.Get(me, Trait.Mask) > 0 || Self.Get(me, Trait.Hat) > 0 || Self.Get(me, Trait.Glasses) > 0, Vehicle = car == null ? 0 : car.Id * 4096 + car.PaintHue % 4093 + 1, Armed = Guns.Drawn
            };
            bool clean = Law.State == LawState.Searching && Law.Known != 0 && Law.Matching == 0; if (clean && !shaken) Hud.Toast("They no longer have your description."); shaken = clean;
            return dt;
        }
    }
}
