using MarlowBay.Core;

namespace MarlowBay
{
    // Ce que le joueur apprend des saisons : la nouvelle saison, et la première neige sous ses roues.
    public sealed partial class Game
    {
        int seasonSeen = -1; float slipT;
        void Slippery(float dt)
        {
            int now = Seasons.Now; if (seasonSeen != now) { bool first = seasonSeen < 0; seasonSeen = now; if (!first) Hud.Toast(now switch { 1 => "Autumn. The leaves are turning.", 2 => "Winter. Snow on the mountain roads: fit winter tyres before you climb.", 3 => "Spring. The snow is melting.", _ => "Summer is here." }); }
            slipT -= dt; if (slipT > 0 || Player?.Car is not { IsAir: false, IsBoat: false } v || Seasons.Cover(v.GlobalPosition.Y) < .3f) return; slipT = 240; Hud.Toast(v.Tune.Snow > .8f ? "Snow. Your winter tyres are holding." : "Snow on the road: brake early, turn gently. A workshop sells winter tyres.");
        }
    }
}
