using System;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Version réaliste du personnage : 23 os, mouvements capturés, fondus entre les gestes, regard, clignements, paroles.
    /// En qualité basse, les mêmes corps avec moins de triangles et de petites textures (voir People.Lite).
    /// </summary>
    public sealed partial class Human
    {
        /// <summary>Ce que la personne tient en marchant ou en attendant.</summary>
        public enum Item { None, Phone, Drink }
        MeshInstance3D far; bool woman; int seed; readonly Quaternion[] b = new Quaternion[21], tmp = new Quaternion[21]; Vector3 hip; People.Clip clip; float ct, blinkAt, blinkT = 9, jaw, holdW, lookW; int turn; Vector2 gaze; string walk = "walk2"; float bodyScale = 1;
        /// <summary>Point regardé (repère du monde), s'il y en a un ; les gens tournent la tête vers lui.</summary>
        public Vector3? Watch; public bool Speaking; public Item Holding;
        /// <summary>Mouvement imposé (banc photo).</summary>
        public string Force; float forceRate = 1, forceFade = .35f;
        /// <summary>Joue un geste une fois, depuis son début.</summary>
        public void Play(string name, float speed = 1, float blend = .2f) { Force = name; forceRate = speed; forceFade = blend; again = true; }
        /// <summary>Points à saisir, dans le repère du corps : zéro laisse la main libre.</summary>
        public People.Hold Hands; People.Hold held; float handW;
        /// <summary>Geste précis à l'arrêt : mouvement de la bibliothèque. Les gestes courts sont refaits après une pause.</summary>
        public string Act; float rest;
        /// <summary>Au volant ou au guidon : où poser les mains.</summary>
        public People.Hold Grip;

        static readonly string[] Walks = { "walk0", "walk2", "walk3", "walk4", "walk5", "walk8", "walk2", "walk3" }, WalksF = { "walk6", "walk7", "walk3", "walk8", "walk6", "walk5", "walk0", "walk7" }, Idles = { "idle5", "idle4", "idle6", "idle0", "arms", "idle5", "look", "idle6", "idle4", "idle3", "idle5", "idle3", "idle6" }, Talks = { "talk0", "talk1", "talk2", "talk3", "talk4", "talk0", "arms", "talk2" }, Drills = { "jacks", "squat", "bends", "knees", "twist", "jacks" }, Dances = { "dance1", "dance2", "dance3", "dance0" };

        void Build()
        {
            People.Load(); for (int i = 0; i < 23; i++) { sk.AddBone("b" + i); if (People.Up[i] >= 0) sk.SetBoneParent(i, People.Up[i]); } if (far == null) { far = new MeshInstance3D(); sk.AddChild(far); far.Skeleton = far.GetPathTo(sk); far.VisibilityRangeBegin = 26; far.VisibilityRangeEnd = 150; } mesh.VisibilityRangeEnd = 26; mesh.CustomAabb = far.CustomAabb = new Aabb(new Vector3(-1.1f, -.4f, -1.1f), new Vector3(2.2f, 2.7f, 2.2f)); sexed = false;
        }
        bool sexed;
        /// <summary>Personnage invité (modèle d'auteur) plutôt qu'habitant assemblé.</summary>
        public bool Star { get; private set; }
        void Put(Look l, int id, int age, float scale)
        {
            Star = l.Guest; seed = id * 7919 & 0xFFFF; var f = own ?? (l.Woman ? People.Woman : People.Man); if (!sexed || l.Woman != woman) { woman = l.Woman; sexed = true; for (int i = 0; i < 23; i++) sk.SetBoneRest(i, new Transform3D(Basis.Identity, f.Local[i])); sk.ResetBonePoses(); mesh.Skin = far.Skin = f.Skin; }
            var (n, d) = People.Mesh(l); mesh.Mesh = n; far.Mesh = d; bodyScale = scale; walk = age > 66 ? "old" : (l.Woman ? WalksF : Walks)[seed / 5 % 8]; turn = seed % 97; Gaits();
        }

        // ---- Apparence ------------------------------------------------------------------
        static readonly string[] Races = { "african", "asian", "caucasian" }, Ages = { "young", "middleage", "old" }, ShortHair = { "short01", "short02", "short03", "short04", "short02", "short04" }, LongHair = { "bob01", "bob02", "long01", "ponytail01", "braid01", "long01", "short01", "bob02" };
        /// <summary>Traduit la tenue d'origine (couleurs, accessoires) en vêtements réels de mêmes couleurs.</summary>
        void Dress(int id, bool f, int age, float fat, Job? job, string outfit, int skin, int hair, int top, int legs, int shoes, int hat, int style, Extra e, float scale)
        {
            Put(Design(id, f, age, fat, job, outfit, skin, hair, top, legs, shoes, hat, style, e), id, age, scale); Scale = Vector3.One * scale;
        }
        static Look Design(int id, bool f, int age, float fat, Job? job, string outfit, int skin, int hair, int top, int legs, int shoes, int hat, int style, Extra e)
        {
            if (top == 0xF2C9A0) top = 0xB9A5CF; /* un haut couleur chair passerait pour de la peau */ var r = new Rng(id * 31 + 11); int race = skin is 0x8D5A3B or 0x5E3B28 or 0x7A4A30 ? 0 : skin is 0xE0AC80 or 0xB57B52 && r.Chance(.5f) || skin == 0xC98F65 && outfit == null && r.Chance(.4f) ? 1 : 2, years = age > 60 ? 2 : age > 38 ? 1 : 0; string big = fat > 1.09f ? "_big" : "", body; int deco = 0, roll = r.Range(0, 12); bool pack = (e & Extra.Pack) != 0; if (race == 0 && hair != 0xC9C9C4) hair = r.Chance(.7f) ? 0x17171A : 0x2A1C14; else if (race == 1 && hair is 0xB98A4A or 0x9A4A24) hair = 0x2A1C14;
            if ((e & Extra.Tie) != 0 || outfit is "suit" or "gala") body = "suit"; else if (outfit == "dock" || job is Job.Docker or Job.Worker or Job.Mechanic) body = "work"; else if ((e & Extra.Coat) != 0 || outfit is "courier" or "leather" or "ranger" || job == Job.Courier) body = "jacket"; else if (outfit == "track" || job == Job.Officer) body = "sweat";
            else if (f) body = (e & Extra.Skirt) != 0 ? "skirt" : (e & Extra.Shorts) != 0 ? "shorts" : job == Job.Trainer ? "sport" : style == 1 ? "sweat" : r.Chance(.3f) ? "shirt" : "tee"; else body = (e & Extra.Shorts) != 0 ? "shorts" : outfit == "linen" ? "stripe" : style == 1 ? r.Chance(.4f) ? "stripe" : "sweat" : r.Chance(.45f) ? "shirt" : "tee";
            if (job == null && outfit == null && body is "tee" or "sweat" or "shorts" or "shirt") deco = roll switch { 0 or 1 => 3, 2 or 3 => 4, 4 => 5, 5 or 6 => 7, _ => 0 };
            if ((e & Extra.Vest) != 0) deco = 1; if ((e & Extra.Apron) != 0) deco = 2; if (job == Job.Officer) deco = 6; if (outfit == "surf") deco = 4;
            bool swim = (e & Extra.Swim) != 0 || outfit == "swim"; if (swim) { body = f ? style == 1 ? "swimsuit" : "bikini" : "trunks"; deco = 0; pack = false; }
            string h = f ? LongHair[r.Range(0, 8)] : ShortHair[r.Range(0, 6)]; if (race == 0 && r.Chance(.45f)) h = "afro01"; if ((e & Extra.Bun) != 0) h = r.Chance(.5f) ? "braid01" : "ponytail01"; if (outfit != null && id == 4) h = "short02"; bool bald = !f && outfit == null && age > 34 && r.Chance(.22f) && (e & Extra.Bun) == 0;
            string top_ = hat < 0 ? null : job switch { Job.Officer => "police", Job.Docker or Job.Worker => "hardhat", Job.Cook => "toque", Job.Farmer => "fedora", _ => outfit is "linen" or "ranger" ? "fedora" : outfit != null || r.Chance(.72f) ? "cap" : "fedora" }; if (top_ != null && h == "afro01") h = "short01"; if (top_ == "fedora" && h is "braid01" or "ponytail01") h = "bob01";
            string eyes = (e & Extra.Glasses) == 0 ? null : swim || r.Chance(.35f) ? "shades" : "glasses", back = pack ? "pack" : swim ? null : f && job == null && r.Chance(.35f) || !f && job == null && r.Chance(.1f) ? "bag" : null; if (body == "suit" && job is Job.Clerk or Job.Teacher) top = Art.Mix(legs, 0x26282E, .35f); if (job is Job.Mechanic) legs = top;
            int beard = f ? 0 : (e & Extra.Beard) != 0 ? 15 : outfit != null ? 3 : r.Range(0, 5); int[] bags = { 0x7A3B2E, 0x2A2D33, 0x4A3A28, 0x8A6B4A, 0x26384A, 0x9A8F7C, 0x5C2F38 };
            return new Look(f, body + big, Races[race] + "_" + Ages[years], bald ? null : "hair_" + h, top_, eyes, back, null, race * 6 + (f ? 0 : 3) + years, skin, hair, top, legs, shoes, Mathf.Max(hat, 0), r.Pick(bags), race == 2 ? r.Range(0, 4) : 0, beard, deco);
        }

        // ---- Mouvement --------------------------------------------------------------------
        const float SwingTime = .42f; float swing = 9;
        /// <summary>Frappe un ballon du pied droit, sans arrêter la marche ni la course.</summary>
        public void Kick() => swing = 0;
        /// <summary>La jambe s'arme en arrière, passe devant, puis revient dans l'allure en cours.</summary>
        void Swing()
        {
            if (swing >= SwingTime) return; float t = swing / SwingTime, w = Mathf.SmoothStep(0, .15f, t) * (1 - Mathf.SmoothStep(.75f, 1, t)), through = Mathf.SmoothStep(.12f, .5f, t); Quaternion Turn(float deg) => new(Vector3.Right, Mathf.DegToRad(deg));
            q[17] = q[17].Slerp(Turn(Mathf.Lerp(-34, 62, through)), w).Normalized(); q[18] = q[18].Slerp(Turn(Mathf.Lerp(-80, -8, Mathf.SmoothStep(.2f, .5f, t))), w).Normalized();
        }
        static float Noise(float t) => Mathf.Sin(t) * .5f + Mathf.Sin(t * 2.17f + 1.3f) * .3f + Mathf.Sin(t * 4.31f + .7f) * .2f;
        People.Clip Pick(out float rate, out float fade)
        {
            rate = 1; fade = .35f; string n; float v = Speed / bodyScale; int hash = seed + turn * 31;
            if (Force != null) { rate = forceRate; fade = forceFade; return People.Move(Force == "getup" ? Risen() : Force); } if (Pose != Pose.Down) laid = null;
            if (Act != null && v < .15f && Pose is Pose.Move or Pose.Phone or Pose.Lift or Pose.Talk or Pose.Dance)
            {
                var c = People.Move(Act); if (c.Loop) { rate = .92f + seed % 7 * .025f; return c; }
                if (clip == c && ct >= c.Length - .03f && rest <= 0) { rest = 1.6f + (seed + turn * 13) % 30 * .12f; turn++; } if (rest <= 0) return c; return People.Move(Idles[hash % 4]);
            }
            switch (Pose)
            {
                case Pose.Swim: n = Speed > .5f ? "swim" : "float"; break; case Pose.Sit: n = "drive"; rate = .7f; break; case Pose.Bench: n = hash % 3 == 0 ? "sittalk" : "sit"; rate = .8f; break; case Pose.Dance: n = Dances[hash % 4]; if (n == "dance0") rate = .9f; break; case Pose.Phone: n = "phone"; rate = .8f; break;
                case Pose.Lift: n = "squat"; rate = .62f; break; case Pose.Stretch: n = Drills[hash % 6]; break; case Pose.Lie: n = "getup"; rate = 0; fade = .8f; break; case Pose.Wave: n = "idle0"; break; case Pose.Cower: n = "cower"; fade = .2f; break; case Pose.Talk: n = Talks[hash % 8]; rate = .9f; break; case Pose.Down: n = Fallen(); fade = .16f; break;
                default:
                    if (v < .15f) { n = Idles[hash % 13]; rate = n is "arms" or "look" ? .85f : 1; fade = .45f; break; }
                    fade = .3f; return gaits[0]; /* l'allure exacte est mélangée par Gait */
            }
            // Une personne sur deux est gauchère : ses attentes et ses conversations sont en miroir.
            return People.Move(seed / 2 % 2 == 1 && Pose is Pose.Move or Pose.Talk or Pose.Bench && n != "look" ? n + "~" : n);
        }
        void Animate(float dt, float dist)
        {
            if (Slump()) return; Feel(dt); var want = Fly(dt, out float rate, out float fade, out float start); bool wasMoving = moving; float leave = fade; if (want == null) { want = Pick(out rate, out fade); moving = want == gaits[0] && Force == null && Pose == Pose.Move; if (leave == .34f) fade = leave; } else moving = false;
            bool first = clip == null, change = !first && (want != clip || moving != wasMoving || again || start >= 0); again = false; if (first) { clip = want; ct = moving ? seed % 100 * .01f : seed % 100 * .01f * want.Length; if (!want.Loop) ct = 0; }
            else if (change) { clip = want; ct = laidDown && Pose == Pose.Down ? want.Length : start >= 0 ? start : moving ? lead : want.Loop ? seed % 10 * .1f * want.Length : 0; }
            if (change) laidDown = false; rest -= dt; if (moving) Gait(pace / bodyScale, dt, Backward && Aiming ? -1 : 1, b, out hip);
            else { ct += dt * rate; if (ct < 0) ct += clip.Length; if (clip.Loop && ct >= clip.Length) { ct %= clip.Length; if (clip.Speed == 0 && (clip.Length > 5 || turn++ % 3 == 2)) turn += 7; } clip.Sample(ct, b, out hip); }
            // Pivoter sur place : de petits pas, au lieu de glisser comme sur un plateau.
            stepW = Mathf.MoveToward(stepW, !moving && Force == null && landing == null && !Air && Pose is Pose.Move or Pose.Talk or Pose.Phone && Mathf.Abs(turnRate) > .7f ? Mathf.Min(.6f, Mathf.Abs(turnRate) * .28f) : 0, dt * 3); if (stepW > .01f) { phase2 = Mathf.PosMod(phase2 + dt * 1.05f, 1); gaits[0].Sample(phase2 * gaits[0].Length, tmp, out var h2, 13, 21); for (int i = 13; i < 21; i++) b[i] = b[i].Slerp(tmp[i], stepW).Normalized(); hip.Y = Mathf.Lerp(hip.Y, h2.Y, stepW); }
            if (Pose == Pose.Lie) hip.Y += .02f; if (Pose == Pose.Sit) hip = new Vector3(0, .95f - sk.GetBoneRest(0).Origin.Y, 0);
            if (first) { Array.Copy(b, last, 21); hipLast = hip; } if (change) Begin(fade, dist); Settle2(dt); Array.Copy(last, last2, 21); Array.Copy(b, last, 21); hipLast2 = hipLast; hipLast = hip; lastDt = dt;
            // Bras droit occupé : téléphone à l'oreille en marchant.
            holdW = Mathf.MoveToward(holdW, Holding == Item.Phone && Pose == Pose.Move ? 1 : 0, dt * 3); if (holdW > 0) { People.Move("phone").Sample(time * .7f, tmp, out _, 9, 13); for (int i = 9; i < 13; i++) tmp[i] = b[i].Slerp(tmp[i], holdW).Normalized(); } if (Pose == Pose.Wave) { tmp[9] = b[9]; tmp[10] = U.Eul(-28, 0, 118).GetRotationQuaternion(); tmp[11] = U.Eul(-18, 0, 34 + Mathf.Sin(time * 7) * 20).GetRotationQuaternion(); tmp[12] = b[12]; }
            bool arm = holdW > 0 || Pose == Pose.Wave; for (int i = 0; i < 21; i++) q[i] = arm && i is >= 9 and < 13 ? tmp[i] : b[i];
            // Les pieds visent l'endroit prévu par la capture, même quand le corps se penche ou s'accroupit.
            swing += dt; bool feet = dist < 24 && Force == null && swing > SwingTime && Pose is Pose.Move or Pose.Talk or Pose.Phone or Pose.Wave; Vector3 aL = default, aR = default; Quaternion rL = default, rR = default; if (feet) { var f = Frame; Ankle(f, 13, out aL, out rL); Ankle(f, 17, out aR, out rR); } else { footW = 0; grade = 0; }
            LeanIn(); Swing(); if (dist < 40) Alive(dt); if (Grip != null && Pose == Pose.Sit) People.Grasp(q, Frame, hip, Grip); 
            if (armed != null || gunW > 0) HoldGun(dt);
            // Mains tendues vers une poignée ou vers quelqu'un.
            if (Hands != null) held = Hands; handW = Mathf.MoveToward(handW, Hands != null ? 1 : 0, dt * 6); if (handW > 0 && held != null) { Array.Copy(q, tmp, 21); People.Grasp(tmp, Frame, hip, held, false); float w = handW * handW * (3 - 2 * handW); for (int i = 1; i < 13; i++) q[i] = q[i].Slerp(tmp[i], w).Normalized(); }
            if (feet) Feet(dt, aL, rL, aR, rR);
            for (int i = 0; i < 21; i++) sk.SetBonePoseRotation(i, q[i]); sk.SetBonePosePosition(0, sk.GetBoneRest(0).Origin + hip);
        }
        /// <summary>Fait passer du temps sans rien dessiner (banc photo).</summary>
        public void Settle(float seconds) { for (float t = 0; t < seconds; t += .05f) { time += .05f; Animate(.05f, 0); } }
        /// <summary>Petits signes de vie : respiration, regard, clignements, lèvres.</summary>
        void Alive(float dt)
        {
            breath += dt * (1.5f + 3.6f * effort); float br = Mathf.Sin(breath + seed); var tilt = new Quaternion(Vector3.Right, br * (.012f + .032f * effort)); q[2] = (q[2] * tilt).Normalized(); q[3] = (q[3] * tilt.Inverse()).Normalized();
            var aim = new Vector2(Noise(time * .31f + seed) * .45f, Noise(time * .23f + seed * 2) * .12f); float w = Speed > .3f ? .55f : .8f; aim.X += Mathf.Clamp(turnRate * .16f, -.55f, .55f); bool free = Pose is Pose.Move or Pose.Bench or Pose.Talk or Pose.Phone or Pose.Wave;
            if (free && Watch is { } p) { var to = GlobalBasis.Inverse() * (p - (GlobalPosition + GlobalBasis.Y * 1.62f)); var flat = new Vector2(to.X, to.Z).Length(); float yaw = Mathf.Atan2(-to.X, -to.Z); if (Mathf.Abs(yaw) < 1.75f && flat > .4f) { aim = new Vector2(Mathf.Clamp(yaw, -1.15f, 1.15f), Mathf.Clamp(Mathf.Atan2(to.Y, flat), -.5f, .45f)); w = 1; } }
            lookW = Mathf.MoveToward(lookW, free ? w : 0, dt * 2); gaze = gaze.Lerp(aim, U.Exp(5, dt)); if (lookW > .01f) { float y = gaze.X * lookW, x = gaze.Y * lookW; q[2] = (q[2] * new Quaternion(Vector3.Up, y * .15f)).Normalized(); q[3] = (q[3] * new Quaternion(Vector3.Up, y * .35f) * new Quaternion(Vector3.Right, x * .4f)).Normalized(); q[4] = (q[4] * new Quaternion(Vector3.Up, y * .5f) * new Quaternion(Vector3.Right, x * .6f)).Normalized(); }
            var f = Frame; if (time > blinkAt) { blinkAt = time + 1.6f + (seed * 13 + turn++ * 57) % 100 * .035f; blinkT = 0; } blinkT += dt; float lid = Pose is Pose.Lie or Pose.Down ? 1 : Mathf.Max(0, 1 - Mathf.Abs(blinkT - .09f) / .09f); sk.SetBonePosePosition(People.Lids, f.Local[People.Lids] + f.Lid * lid);
            jaw = Mathf.Lerp(jaw, Speaking ? Mathf.Max(0, Noise(time * 9.5f + seed) * .7f + .35f) : 0, U.Exp(18, dt)); sk.SetBonePoseRotation(People.Jaw, new Quaternion(Vector3.Right, -jaw * .2f));
        }
    }
}
