using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>
    /// La rue autour du joueur. Quand elle se vide, un voisin éveillé, celui que l'envie de sortir travaille le plus, met le nez dehors :
    /// déjeuner, vitrines, parc ou pause. Il suit un vrai plan, avec ses effets, puis reprend sa vie.
    /// </summary>
    public sealed partial class Society
    {
        readonly List<Lot> around = new List<Lot>(); P2 aroundAt = new P2(1e6f, 1e6f);
        /// <summary>Part de la foule possible à cette heure et à cet endroit, de 0 à 1.</summary>
        public float Bustle(P2 at)
        {
            float h = Hour, day = h < 5.5f ? .08f : h < 7.5f ? .08f + (h - 5.5f) * .31f : h < 19 ? .7f + (h > 11.5f && h < 14 || h > 16.5f ? .2f : 0) : h < 23 ? .62f : .25f; var d = City.DistrictAt(at); bool night = h > 19 || h < 3;
            float place = d switch { District.Countryside => .16f, District.Port or District.Industrial => .4f, District.Villas => .4f, District.Cay => .7f, District.Nightlife => night ? 1.5f : .65f, District.Shopping => night ? .8f : 1.15f, District.Downtown or District.OldTown or District.Brick or District.Halo => 1.05f, _ => .75f }; return Math.Min(1, day * place * (Raining ? .4f : 1));
        }
        /// <summary>Fait sortir un habitant des environs. Rend faux si personne n'est disponible.</summary>
        public bool Stir(P2 me)
        {
            if (P2.Distance(aroundAt, me) > 25) { aroundAt = me; around.Clear(); foreach (var l in city.Lots) if (P2.Distance(l.Door, me) < 190) around.Add(l); }
            Citizen best = null; float top = 0; foreach (var p in People)
            {
                if (p.Route != null || p.Embodied || p.Hold != 0 || p.MetBy >= 0 || p.Injury > .3f || p.At == null || p.Now is Activity.Sleep or Activity.Jailed or Activity.Heal || p.Doing == null || p.Doing.Outside || p.Job == Job.Officer && p.Now == Activity.Work) continue;
                float d = P2.Distance(p.At.Door, me); if (d < 14 || d > 150) continue; float v = .2f + p.Boredom + p.Hunger * .5f + p.Loneliness * .3f + p.Traits.Outgoing * .3f - (p.Now == Activity.Work ? .35f : 0) - p.Fatigue * .4f + rng.Value() * .6f; if (v > top) { top = v; best = p; }
            }
            if (best == null) return false; Lot to = null; float s = -9; bool lunch = best.Hunger > .3f && best.Money > 40; foreach (var l in around)
            {
                if (l == best.At || l.Kind is LotKind.House or LotKind.Villa or LotKind.Police) continue; float d = P2.Distance(l.Door, best.At.Door); if (d < 40) continue; bool food = l.Kind is LotKind.Restaurant or LotKind.Cafe, open = IsOpen(l); if (food && (!open || Venues[l.Id].Stock < 2)) continue;
                float v = rng.Value() - d / 420f + best.Liking(l) * .5f + (food && lunch ? .9f : 0) + (l.Kind == LotKind.Park ? .45f : l.Kind is LotKind.Shop or LotKind.Clothes or LotKind.Mall or LotKind.Market or LotKind.Cinema or LotKind.Nightclub ? open ? .35f : -.2f : 0); if (v > s) { s = v; to = l; }
            }
            bool brief = best.Now == Activity.Work && !(lunch && Hour > 11 && Hour < 15); var act = Act.Of(brief && rng.Chance(.4f) || to == null ? best.Now == Activity.Work ? "break" : "porch" : to.Kind == LotKind.Park ? "stroll" : to.Kind is LotKind.Restaurant or LotKind.Cafe && lunch ? "eatout" : "window"); if (act.Id is "break" or "porch") { if (act.Id == "porch" && best.At != best.Home) return false; to = best.At; }
            Leave(best); best.Want = act.Id == "eatout" ? Want.Eat : Want.Fun; best.Plan.Clear(); best.Plan.Add((act, to)); best.StepIndex = 0; Begin(best); if (best.Route == null) return true; best.Driving = false;
            // Hors de vue, il est déjà en chemin.
            float lead = rng.Range(0f, Math.Min(90f, best.Route.Left * .6f)); while (lead > 0 && !best.Route.Done && P2.Distance(best.Route.Pos, me) > 48) { best.Route.Advance(4); lead -= 4; } return true;
        }
    }
}
