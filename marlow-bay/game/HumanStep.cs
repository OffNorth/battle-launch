using System;
using Godot;

namespace MarlowBay
{
    /// <summary>
    /// Ce qui donne du poids aux mouvements capturés : allures mélangées selon la vitesse, transitions qui gardent leur élan, corps penché
    /// dans les virages, pieds posés sur le terrain, sauts, réceptions, et sursauts quand on encaisse un coup.
    /// </summary>
    public sealed partial class Human
    {
        /// <summary>En l'air (saut, chute) et vitesse verticale : tenus par celui qui déplace le corps.</summary>
        public bool Air; public float Rise;
        readonly Quaternion[] last = new Quaternion[21], last2 = new Quaternion[21]; readonly Vector3[] off = new Vector3[21], offV = new Vector3[21]; Vector3 hipLast, hipLast2, hipOff, hipOffV; float ease, easeT = -1, easeLen, lastDt = .016f; bool moving, again;
        readonly People.Clip[] gaits = new People.Clip[4]; static readonly string[] Faster = { "jog", "run", "sprint" }; float phase2, stepW, yaw0 = float.NaN, turnRate, pace, leanFwd, leanSide, effort, breath, airT, sink; Vector3 at0; People.Clip air, landing; float landT, landEnd, lead; string laid;
        float dip, dipV, footW, footL, footR, pelvis, grade; Vector3 jolt, joltV, pushed; float pushT = 9;
        /// <summary>Allure affichée, pour les essais : nom du mouvement en cours.</summary>
        public string Motion => landing?.Name ?? clip?.Name ?? ""; public float Lean => leanSide; public Vector3 Joint(int bone) => sk.GetBoneGlobalPose(bone).Origin; public float FootDrop => Mathf.Max(footL, footR) - Mathf.Min(footL, footR);

        static Vector3 Log(Quaternion d) { if (d.W < 0) d = new Quaternion(-d.X, -d.Y, -d.Z, -d.W); var v = new Vector3(d.X, d.Y, d.Z); float s = v.Length(); return s < 1e-6f ? v * 2 : v * (2 * Mathf.Atan2(s, d.W) / s); }
        static Quaternion Exp(Vector3 v) { float a = v.Length(); return a < 1e-6f ? Quaternion.Identity : new Quaternion(v / a, a); }

        // ---- Allures ------------------------------------------------------------------------
        void Gaits() { bool m = seed % 2 == 1; string s = m ? "~" : ""; gaits[0] = People.Move(walk + s); for (int i = 0; i < 3; i++) gaits[i + 1] = People.Move(Faster[i] + s); }
        /// <summary>Marche, petite foulée, course et sprint se fondent l'un dans l'autre ; les pieds restent en phase.</summary>
        void Gait(float v, float dt, float way, Quaternion[] o, out Vector3 h)
        {
            var (a, k) = v < 2.6f ? (0, Mathf.SmoothStep(1.85f, 2.5f, v)) : v < 4.1f ? (1, Mathf.SmoothStep(3.2f, 4, v)) : (2, Mathf.SmoothStep(4.6f, 6.1f, v)); var A = gaits[a]; var B = gaits[a + 1]; float len = Mathf.Lerp(A.Length, B.Length, k), v0 = Mathf.Lerp(A.Speed, B.Speed, k), rate = Mathf.Clamp(v / v0, .55f, 1.75f) * way;
            ct = Mathf.PosMod(ct + dt * rate / len, 1); A.Sample(ct * A.Length, o, out h); if (k <= .001f) return; B.Sample(ct * B.Length, tmp, out var h2); for (int i = 0; i < 21; i++) o[i] = o[i].Slerp(tmp[i], k).Normalized(); h = h.Lerp(h2, k);
        }

        // ---- Transitions --------------------------------------------------------------------
        /// <summary>Changement de geste : l'écart avec la pose précédente et son élan sont gardés, puis s'éteignent.</summary>
        void Begin(float fade, float dist)
        {
            easeLen = Mathf.Max(.05f, fade); ease = 5.4f / easeLen; easeT = 0; bool fine = dist < 40; float inv = 1 / Mathf.Max(lastDt, .008f); if (fine) clip.Sample((moving ? ct * clip.Length : ct) + .033f, tmp, out _);
            for (int i = 0; i < 21; i++) { off[i] = Log(last[i] * b[i].Inverse()); offV[i] = !fine ? Vector3.Zero : (Log(last[i] * last2[i].Inverse()) * inv - Log(tmp[i] * b[i].Inverse()) * 30).LimitLength(4); }
            hipOff = hipLast - hip; hipOffV = fine ? ((hipLast - hipLast2) * inv).LimitLength(1.5f) : Vector3.Zero;
        }
        void Settle2(float dt)
        {
            if (easeT < 0) return; easeT += dt; float e = Mathf.Exp(-ease * dt); for (int i = 0; i < 21; i++) { var j = offV[i] + off[i] * ease; off[i] = (off[i] + j * dt) * e; offV[i] = (offV[i] - j * ease * dt) * e; b[i] = (Exp(off[i]) * b[i]).Normalized(); }
            var k = hipOffV + hipOff * ease; hipOff = (hipOff + k * dt) * e; hipOffV = (hipOffV - k * ease * dt) * e; hip += hipOff; if (easeT > easeLen * 2.4f) easeT = -1;
        }

        // ---- Élan ---------------------------------------------------------------------------
        /// <summary>Mesure ce que fait le corps : virage, accélération, essoufflement.</summary>
        void Feel(float dt)
        {
            float y = Mathf.Atan2(GlobalBasis.Z.X, GlobalBasis.Z.Z); if (float.IsNaN(yaw0)) { yaw0 = y; at0 = GlobalPosition; } float spin = Mathf.Clamp(Mathf.Wrap(y - yaw0, -Mathf.Pi, Mathf.Pi) / dt, -7, 7); yaw0 = y; turnRate = Mathf.Lerp(turnRate, spin, U.Exp(9, dt)); float push = Speed - pace; pace += push * U.Exp(9, dt); var go = GlobalPosition - at0; at0 = GlobalPosition;
            bool sit = Pose == Pose.Sit, on = Pose == Pose.Move && Force == null && landing == null && !Air; float side = 0, fwd = 0;
            if (on) { side = Mathf.Clamp(Mathf.Atan(pace * turnRate / 9.8f) * .6f, -.24f, .24f); fwd = Mathf.Clamp(push * .055f, -.17f, .15f) + Mathf.Clamp(grade * .3f, -.08f, .12f) * Mathf.Min(1, pace); if (Backward && Aiming) fwd = -fwd; }
            else if (sit && Grip is not { Lean: > 0 }) { float v = go.Length() / dt; if (v < 90) side = -Mathf.Clamp(v * turnRate * .011f, -.13f, .13f); }
            leanSide = Mathf.Lerp(leanSide, side, U.Exp(7, dt)); leanFwd = Mathf.Lerp(leanFwd, fwd, U.Exp(8, dt)); effort = Mathf.Clamp(effort + dt * (Speed > 3.4f && !sit ? .11f : -.08f), 0, 1);
            // Sursaut : ressort amorti ; flexion des jambes à la réception.
            pushT += dt; joltV += (-jolt * 190 - joltV * 19) * Mathf.Min(dt, .03f); jolt += joltV * Mathf.Min(dt, .03f); dipV += (-dip * 170 - dipV * 20) * Mathf.Min(dt, .03f); dip = Mathf.Clamp(dip + dipV * Mathf.Min(dt, .03f), -.02f, .3f);
        }
        /// <summary>Coup reçu : le buste part dans le sens de la poussée puis revient. k : force (1 = une balle).</summary>
        public void Flinch(Vector3 dir, float k)
        {
            var d = GlobalBasis.Orthonormalized().Inverse() * dir; d.Y = 0; if (d.LengthSquared() < 1e-6f) return; d = d.Normalized(); pushed = d; pushT = 0; joltV = (joltV + new Vector3(d.Z, 0, -d.X) * k * 6.5f).LimitLength(13);
        }
        /// <summary>Penche tout le corps autour des pieds, la tête reste presque droite.</summary>
        void LeanIn()
        {
            if (Pose == Pose.Sit) { if (Mathf.Abs(leanSide) > .002f) { var r = new Quaternion(Vector3.Back, leanSide * .5f); q[1] = (r * q[1]).Normalized(); q[2] = (r * q[2]).Normalized(); q[4] = (new Quaternion(Vector3.Back, -leanSide * .6f) * q[4]).Normalized(); } }
            else if (Mathf.Abs(leanSide) + Mathf.Abs(leanFwd) > .003f) { var r = new Quaternion(Vector3.Back, leanSide) * new Quaternion(Vector3.Right, -leanFwd); var root = sk.GetBoneRest(0).Origin; hip = r * (root + hip) - root; q[0] = (r * q[0]).Normalized(); var back = Quaternion.Identity.Slerp(r.Inverse(), .38f); q[3] = (back * q[3]).Normalized(); q[4] = (back * q[4]).Normalized(); }
            if (jolt.LengthSquared() > 1e-6f) { var j = Exp(jolt * .5f); q[1] = (j * q[1]).Normalized(); q[2] = (j * q[2]).Normalized(); q[4] = (Exp(jolt * -.45f) * q[4]).Normalized(); }
        }

        // ---- Sauts --------------------------------------------------------------------------
        /// <summary>Geste imposé par un saut ou une réception ; nul au sol.</summary>
        People.Clip Fly(float dt, out float rate, out float fade, out float start)
        {
            rate = 1; fade = .17f; start = -1; lead = 0; bool on = Pose == Pose.Move && Force == null; if (!on) { air = landing = null; airT = 0; return null; }
            if (Air)
            {
                landing = null; airT += dt; sink = Rise; bool odd = seed % 2 == 1; string m = odd ? "~" : ""; if (air == null) { bool jump = Rise > 1, far = jump && pace > 2.2f; air = People.Move((far ? "leap" : jump ? "jump" : "fall") + (far ? ct > .5f != odd ? "~" : "" : m)); /* appel sur le pied qui porte */ start = !jump ? 0 : far ? .06f : .22f; airT = 0; if (!jump) fade = .3f; }
                else if (!air.Loop && (ct >= air.Length - .05f || Rise < -7)) { air = People.Move("fall" + m); start = 0; fade = .35f; } rate = air.Loop ? 1.3f : air.Name[0] == 'l' ? .86f : 1.35f; return air;
            }
            if (air != null) { float hit = -sink; if (air.Name[0] == 'l') lead = air.Name[^1] == '~' != (seed % 2 == 1) ? 0 : .5f; air = null; footW = 1; airT = 0; if (hit > 8.5f) { bool roll = Speed > 1.5f; landing = People.Move(roll ? "roll" : "land"); landT = start = roll ? .2f : .1f; landEnd = roll ? 1.32f : 1.2f; fade = roll ? .24f : .17f; rate = roll ? 1.25f : 1.1f; return landing; } if (hit > 2) dipV = Mathf.Min(6.5f, hit * 1.05f); }
            if (landing != null) { bool roll = landing.Name == "roll"; rate = roll ? 1.25f : 1.1f; landT += dt * rate; if (landT < landEnd && (roll || Speed < .8f || landT < .3f)) return landing; landing = null; fade = .34f; }
            return null;
        }
        /// <summary>Chute à terre : vers l'avant si le coup vient de derrière, du côté gauche ou droit au hasard.</summary>
        string Fallen() { if (laid == null) { bool front = pushT < .6f ? pushed.Z < 0 : (seed + turn) % 3 == 0; laid = (front ? "downf" : "down") + ((seed / 3 + turn) % 2 == 0 ? "" : "~"); turn++; } return laid; }
        string Risen() => laid == null ? "getup" : (laid.StartsWith("downf") ? "getupf" : "getup") + (laid.EndsWith('~') ? "~" : "");

        // ---- Pieds --------------------------------------------------------------------------
        /// <summary>Position de la cheville et orientation du pied, dans le repère du corps.</summary>
        void Ankle(People.Frame f, int leg, out Vector3 at, out Quaternion rot) { var p = f.Joint[0] + hip; var g = q[0]; p += g * f.Local[leg]; g *= q[leg]; p += g * f.Local[leg + 1]; g *= q[leg + 1]; at = p + g * f.Local[leg + 2]; rot = (g * q[leg + 2]).Normalized(); }
        float Under(Vector3 local, float y) { var p = GlobalTransform * new Vector3(local.X, 0, local.Z); float g = U.GroundY(new Vector3(p.X, y, p.Z)) - y; return Mathf.Abs(g) > .42f ? 0 : g / Mathf.Max(.5f, Scale.Y); }
        /// <summary>Pose chaque pied sur le terrain (pente, trottoir), plie les genoux pour cela, et suit la pente avec la semelle.</summary>
        void Feet(float dt, in Vector3 left, in Quaternion turnL, in Vector3 right, in Quaternion turnR)
        {
            float y = GlobalPosition.Y; float mid = U.GroundY(GlobalPosition) - y; bool ground = !Air && landing == null && Mathf.Abs(mid) < .2f; footW = Mathf.MoveToward(footW, ground ? 1 : 0, dt * 6);
            float gl = 0, gr = 0, gd = 0; if (ground) { gl = Under(left, y); gr = Under(right, y); gd = Mathf.Clamp((Under(new Vector3(0, 0, -.3f), y) - Under(new Vector3(0, 0, .3f), y)) / .6f, -.5f, .5f); }
            float s = U.Exp(18, dt); footL = Mathf.Lerp(footL, gl, s); footR = Mathf.Lerp(footR, gr, s); grade = Mathf.Lerp(grade, gd, U.Exp(10, dt)); pelvis = Mathf.Lerp(pelvis, Mathf.Clamp(Mathf.Min(footL, footR), -.3f, 0), U.Exp(14, dt)); float w = footW;
            if (w <= .01f || Mathf.Abs(footL) + Mathf.Abs(footR) + dip * 4 + Mathf.Abs(grade) + Mathf.Abs(leanSide) + Mathf.Abs(leanFwd) < .006f) return;
            var f = woman ? People.Woman : People.Man; hip.Y += pelvis * w - Mathf.Max(0, dip) * w; var tilt = new Quaternion(Vector3.Right, Mathf.Atan(grade) * w);
            People.Leg(q, f, hip, 13, left + Vector3.Up * footL * w, (tilt * turnL).Normalized(), w); People.Leg(q, f, hip, 17, right + Vector3.Up * footR * w, (tilt * turnR).Normalized(), w);
        }
    }
}
