using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Aide au volant : un écran tactile n'a ni butée ni retour de force, tenir un virage du pouce est épuisant. Quand le joueur ne tourne presque pas,
    /// la voiture suit la route et sa file ; dès qu'il tourne franchement, lui seul décide. Rien au frein à main, hors chaussée, ni dans un carrefour où l'on ne va pas tout droit.
    /// </summary>
    public sealed partial class Vehicle
    {
        /// <summary>Réglage du joueur ; angle donné par l'aide en ce moment (degrés).</summary>
        public static bool Helped = true; public float Help { get; private set; }
        /// <summary>Ralentissement avant un virage que les pneus ne tiendraient pas, de 0 à 1.</summary>
        public float Ease { get; private set; }
        Road way; bool wayUp; float wayT, keep, helpAim;

        float Follow(float fwd, float drift, float limit, float dt)
        {
            if (!PlayerDriven || !Helped || Handbrake || fwd < 5 || grounded < 2) { way = null; helpAim = Ease = 0; } else if ((wayT -= dt) <= 0) { wayT = .05f; helpAim = Aim(fwd) * Mathf.Clamp((fwd - 5) / 4, 0, 1) * Mathf.Clamp((16 - Mathf.Abs(drift)) / 6, 0, 1); }
            Help = Mathf.Lerp(Help, Mathf.Clamp(helpAim, -limit, limit), U.Exp(14, dt)); if (Mathf.Abs(Help) < .01f) Help = 0; if (way == null) return Steer * limit;
            // Petit geste : un écart autour de la trajectoire. Grand geste : le joueur a tout le volant.
            float u = Mathf.Abs(Steer), mine = Steer * (.5f + .5f * u) * limit, sum = Help * Mathf.Clamp(1.15f - u * 1.35f, 0, 1) + mine; return Help * Steer > 0 && Mathf.Abs(sum) < Mathf.Abs(Help) ? Help : sum;
        }
        /// <summary>Compare la vitesse à ce que permet la courbe, à plusieurs distances devant.</summary>
        float TooFast(Road r, float s, bool up, float fwd)
        {
            float grip = Spec.Grip * 10.4f * Hold(1), over = 0; for (float x = 3; x < fwd * 2.2f; x += 7)
            {
                float a = up ? s + x : s - x, b = up ? a + 9 : a - 9; if (Mathf.Min(a, b) < 0 || Mathf.Max(a, b) > r.Length) break; float bend = Mathf.DegToRad(Mathf.Abs(U.Delta(U.Yaw(r.Along(a)), U.Yaw(r.Along(b))))); if (bend < .02f) continue; float most = Mathf.Sqrt(grip * 9 / bend + 2 * Spec.Brake * .55f * Mathf.Max(0, x - 4)); over = Mathf.Max(over, fwd - most);
            }
            return Mathf.Clamp(over / 2.5f, 0, 1);
        }
        /// <summary>Devant une sortie, on reste sur l'autoroute tant que l'on ne tourne pas vers la bretelle : leurs voies se confondent sur les premiers mètres.</summary>
        static void Pass(P2 p, ref Road r, ref float s, ref float d)
        {
            foreach (int id in new[] { r.A, r.B }) { var n = Map.Nodes[id]; if (n.Kind != NodeKind.Gore) continue; foreach (var a in n.Arms) if (a.R.Class == RoadClass.Highway && a.R.Project(p, out float t, out float e) < a.R.Half + .2f && t > .1f && t < a.R.Length - .1f) { r = a.R; s = t; d = e; return; } }
        }
        float Aim(float fwd)
        {
            Ease = Mathf.MoveToward(Ease, 0, .1f); var p = Pos; var r = Map.Nearest(p, out float s, out float d, false, GlobalPosition.Y); if (r != null && r.Class == RoadClass.Ramp && way?.Class != RoadClass.Ramp && Steer < .12f) Pass(p, ref r, ref s, ref d); if (r == null || Mathf.Abs(d) > r.Half + .6f) { way = null; return 0; }
            float head = U.Yaw(Dir), along = U.Yaw(r.Dir(s)); bool up = Mathf.Abs(U.Delta(head, along)) < 90; float turn = Mathf.Abs(U.Delta(head, up ? along : along + 180)), share = Mathf.Clamp((42 - turn) / 18, 0, 1); if (share <= 0) { way = null; return 0; }
            // Place gardée sur la chaussée, comptée vers la droite dans le sens de la marche : celle que le joueur a choisie, ramenée doucement au milieu de la file.
            float right = up ? d : -d, edge = Mathf.Max(0, r.Half - Spec.Width * .5f - .45f); if (way != r || wayUp != up || Mathf.Abs(Steer) > .12f) { if (way == null || wayUp != up || Mathf.Abs(Steer) > .12f || Mathf.Abs(keep - right) > 1.5f) keep = right; way = r; wayUp = up; }
            else { /* Au milieu de la rue, on revient à droite : la file d'en face ne compte que si l'on y est vraiment. */ float file = 9, gap = 99; for (int k = 0; k < r.Lanes; k++) foreach (int q in Kit.Both) { float c = Mathf.Abs(q * r.Lane(k) - keep) + (q < 0 ? .9f : 0); if (c < gap) { gap = c; file = q * r.Lane(k); } } if (Mathf.Abs(file - keep) < 2.3f) keep = Mathf.MoveToward(keep, file, .035f); }
            keep = Mathf.Clamp(keep, -edge, edge); float look = 5 + fwd * .55f, to = up ? s + look : s - look; P2 aim; if (to >= 0 && to <= r.Length) aim = r.At(to, up ? keep : -keep);
            else
            {
                // La route finit : on continue tout droit s'il y a une suite, sinon le joueur choisit.
                var n = Map.Nodes[up ? r.B : r.A]; if (n.Kind == NodeKind.Round) return 0; float over = up ? to - r.Length : -to, best = 32, end = U.Yaw(up ? r.Dir(r.Length) : r.Dir(0) * -1f); int pick = -1; for (int i = 0; i < n.Arms.Length; i++) { var a = n.Arms[i]; if (a.R == r && a.Fwd != up) continue; float t = Mathf.Abs(U.Delta(end, U.Yaw(a.Dir(Mathf.Min(12, a.R.Length * .5f))))); if (t < best) { best = t; pick = i; } }
                if (pick < 0) return 0; var next = n.Arms[pick]; aim = next.At(Mathf.Min(over, next.R.Length), -Mathf.Min(keep, next.R.Half - Spec.Width * .5f - .45f));
            }
            if (way != null) Ease = Mathf.MoveToward(Ease, TooFast(r, s, up, fwd), .2f);
            var go = aim - p; float bearing = U.Delta(head, U.Yaw(go)); if (Mathf.Abs(bearing) > 50) return 0; return share * Mathf.RadToDeg(Mathf.Atan(2 * Spec.Length * .62f * Mathf.Sin(Mathf.DegToRad(bearing)) / Mathf.Max(3, go.Length))) * 1.08f;
        }
    }
}
