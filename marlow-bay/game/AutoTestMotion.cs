using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Animations (partie m) : allures, sauts, roulade, chutes, pente, sursauts ; aucun geste ne doit « sauter » d'une image à l'autre.</summary>
        IEnumerator<double> PartMotion()
        {
            var inp = g.Input; g.Quality.MaxPeople = 0; g.Quality.MaxCars = 0; yield return .5; g.SetQuality(2); while (g.Busy) yield return 0; Calm(); NoTraffic(); g.Police.Enabled = false; g.Weather.Force(Weather.Clear); var pl = g.Player; var h = pl.Look;
            int[] marks = { People.Head, People.HandL, People.HandR, 15, 19 }; var was = new Vector3[5]; float worst = 0, scale = h.Scale.Y; string where = ""; bool fresh = true; bool bad = false;
            void Watch() { for (int i = 0; i < 5; i++) { var p = h.Joint(marks[i]); if (!p.IsFinite()) bad = true; float v = fresh ? 0 : p.DistanceTo(was[i]) * 60; if (v > worst) { worst = v; where = $"os {marks[i]}, {h.Motion}, à {pl.Speed:0.0} m/s"; } was[i] = p; } fresh = false; }
            IEnumerable<double> Run(double s, Action each = null) { for (int i = 0; i < s * 60; i++) { each?.Invoke(); Watch(); yield return 0; } }
            void Fresh() { worst = 0; fresh = true; } string Show() => $"{worst:0.0} m/s, {where}";
            var st = Straight(RoadClass.Avenue, 90); float cap = U.Yaw(st.r.Dir(st.s)); Go(st.r.At(st.s, st.r.Lane(0)), cap); foreach (var x in Run(1)) yield return x; Fresh();

            // Du pas au sprint et retour : les pieds avancent sans à-coup.
            var seen = new HashSet<string>(); for (float m = .2f; m <= 1; m += .2f) { inp.Move = new Vector2(0, m); foreach (var x in Run(.5)) yield return x; } inp.Run = true; foreach (var x in Run(1.2)) yield return x; Check("le joueur sprinte", pl.Speed > 6, $"{pl.Speed:0.0} m/s"); inp.Run = false; inp.Move = Vector2.Zero; foreach (var x in Run(1)) yield return x; Check("allures et arrêt sans saut d'image", worst < 15 && !bad, Show());
            // Virage serré en courant : le corps se penche du bon côté.
            Go(st.r.At(st.s, st.r.Lane(0)), cap); Fresh(); inp.Run = true; inp.Move = new Vector2(0, 1); foreach (var x in Run(1)) yield return x; float lean = 0; float a = 0; foreach (var x in Run(1, () => { a += .035f; inp.Move = new Vector2(Mathf.Sin(a), Mathf.Cos(a)); if (Mathf.Abs(h.Lean) > Mathf.Abs(lean)) lean = h.Lean; })) yield return x; Check("penché vers l'intérieur du virage à droite", lean < -.05f && lean > -.3f, $"{Mathf.RadToDeg(lean):0} degrés"); inp.Run = false; inp.Move = Vector2.Zero;
            foreach (var x in Run(1)) yield return x; Check("virage sans saut d'image", worst < 15 && !bad, Show()); Check("puis redressé", Mathf.Abs(h.Lean) < .01f);

            // Sauts : sur place, puis en courant.
            Go(st.r.At(st.s, st.r.Lane(0)), cap); foreach (var x in Run(.6)) yield return x; Fresh(); seen.Clear(); inp.Jump(); float low = 9; bool flew = false; foreach (var x in Run(1.6, () => { seen.Add(h.Motion.TrimEnd('~')); flew |= h.Air; if (flew && !h.Air) low = Mathf.Min(low, h.Joint(0).Y); })) yield return x; Check("saut sur place : élan et réception", seen.Contains("jump") && !h.Air, string.Join(" ", seen)); float stand = h.Joint(0).Y; Check("genoux pliés à la réception", low < stand - .04f, $"{(stand - low) * 100:0} cm"); Check("saut sans saut d'image", worst < 15 && !bad, Show());
            Fresh(); seen.Clear(); inp.Run = true; inp.Move = new Vector2(0, 1); foreach (var x in Run(.8)) yield return x; inp.Jump(); foreach (var x in Run(1.4, () => seen.Add(h.Motion.TrimEnd('~')))) yield return x; Check("saut en course : grande enjambée", seen.Contains("leap") && !h.Air && !seen.Contains("roll"), string.Join(" ", seen)); Check("enjambée sans saut d'image", worst < 17 && !bad, Show());
            // Chute de quatre mètres en courant : roulade ; à l'arrêt : réception accroupie.
            foreach (bool moving in new[] { true, false }) { Go(st.r.At(st.s, st.r.Lane(0)), cap); pl.Health = 100; inp.Run = moving; inp.Move = moving ? new Vector2(0, 1) : Vector2.Zero; pl.Teleport(pl.GlobalPosition + Vector3.Up * 4); seen.Clear(); Fresh(); foreach (var x in Run(2.6, () => seen.Add(h.Motion.TrimEnd('~')))) yield return x; string want = moving ? "roll" : "land"; Check(moving ? "chute en courant : roulade" : "chute à l'arrêt : réception", seen.Contains("fall") && seen.Contains(want) && h.Motion.TrimEnd('~') is not ("roll" or "land"), string.Join(" ", seen)); Check("chute sans saut d'image", worst < (moving ? 22 : 17) && !bad, Show()); /* dans la roulade, les mains vont déjà à 19 m/s */ }
            inp.Run = false; inp.Move = Vector2.Zero;

            // Sursaut : le buste part puis revient.
            foreach (var x in Run(.8)) yield return x; var head = h.Joint(People.Head); float far = 0; h.Flinch(pl.GlobalBasis.Z, 1); foreach (var x in Run(.4, () => far = Mathf.Max(far, h.Joint(People.Head).Z - head.Z))) yield return x; foreach (var x in Run(1)) yield return x; Check("coup reçu : le buste recule", far > .03f && far < .4f, $"{far * 100:0} cm"); Check("puis revient", h.Joint(People.Head).DistanceTo(head) < .16f);
            // Chute à terre des deux côtés, puis relevé qui correspond.
            foreach (bool front in new[] { false, true }) { var man = Human.Create(this); man.WearOutfit(Catalog.Outfits[0]); man.GlobalPosition = pl.GlobalPosition + new Vector3(1.5f, 0, 0); yield return .5; man.Flinch(front ? -man.GlobalBasis.Z : man.GlobalBasis.Z, 1); man.Pose = Pose.Down; yield return 1.8; string d = man.Motion; float top = man.Joint(People.Head).Y; man.Pose = Pose.Move; man.Play("getup", 1, .3f); yield return .3; string u = man.Motion; yield return 1.6; man.Force = null; yield return .8; Check(front ? "touché dans le dos : tombe en avant, se relève sur les mains" : "touché de face : tombe en arrière, se relève assis", d.StartsWith("downf") == front && u.StartsWith("getupf") == front && top < .5f && man.Joint(People.Head).Y > 1.4f, $"{d}, {u}, tête à {top:0.00} puis {man.Joint(People.Head).Y:0.00} m"); man.QueueFree(); }

            // Pente : chaque semelle suit le terrain.
            foreach (var x in Run(.5)) yield return x; float flat = Mathf.Min(h.Joint(15).Y, h.Joint(19).Y) * scale; Road up = null; float at = 0, steep = 0; foreach (var r in Map.Roads) for (float s = r.TrimA + 8; s < r.Length - r.TrimB - 8; s += 10) { float k = Mathf.Abs(U.GroundY(r.At(s + 1)) - U.GroundY(r.At(s - 1))) / 2; if (k > steep && k < .16f && r.Class is RoadClass.Street or RoadClass.Avenue && Mathf.Abs(U.GroundY(r.At(s)) - U.GroundY(r.At(s), 60)) < .01f) { steep = k; up = r; at = s; } }
            foreach (float turn in new[] { 0f, 90, 180 }) { float yaw = U.Yaw(up.Dir(at)) + turn; Go(up.At(at, 1), yaw); pl.GlobalBasis = new Basis(Vector3.Up, -Mathf.DegToRad(yaw)); foreach (var x in Run(1.5)) yield return x; float err = 0; foreach (int foot in new[] { 15, 19 }) { var w = h.GlobalTransform * h.Joint(foot); err = Mathf.Max(err, Mathf.Abs(w.Y - U.GroundY(w) - flat)); } Check($"pieds posés dans une pente de {steep * 100:0} %, cap {turn:0}", err < .045f, $"écart {err * 100:0.0} cm, pieds décalés de {h.FootDrop * 100:0.0} cm"); }
            // Tous les gestes, droits et en miroir, changés à chaque image dès la naissance : rien ne doit casser.
            var odd = Human.Create(this); odd.WearOutfit(Catalog.Outfits[1]); odd.GlobalPosition = pl.GlobalPosition; bool sane = true; foreach (var n in People.Moves) foreach (string s in new[] { "", "~" }) { odd.Play(n + s, 1, .1f); odd.Settle(.05f); for (int i = 0; i < 21; i++) sane &= odd.Joint(i).IsFinite(); } odd.Force = null; foreach (Pose p in Enum.GetValues<Pose>()) { odd.Pose = p; odd.Speed = (int)p % 3 * 2; odd.Air = (int)p % 2 == 0; odd.Settle(.05f); odd.Settle(.4f); sane &= odd.Joint(People.Head).IsFinite(); } odd.QueueFree(); Check($"{People.Moves.Length} gestes et leurs miroirs enchaînés sans erreur", sane);
            // Coût : tout le calcul d'une personne proche.
            var clock = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 2000; i++) h.Settle(.05f); double ms = clock.Elapsed.TotalMilliseconds / 2000; Check("calcul d'une personne proche", ms < .5, $"{ms * 1000:0} microsecondes");
        }
    }
}
