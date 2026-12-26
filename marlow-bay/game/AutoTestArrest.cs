using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Quitter un véhicule en accélérant (partie D) : le moteur se tait, quelle que soit la façon de descendre.</summary>
        IEnumerator<double> PartHush()
        {
            yield return .5; g.Quality.MaxPeople = 0; float Loud(Vehicle v) => v.GetChildren().OfType<AudioStreamPlayer>().Max(a => a.VolumeDb);
            foreach (string id in new[] { "minnow", "kestrel", "wasp" }) foreach (string how in new[] { "descend", "saute en marche", "est éjecté", "est arrêté" })
            {
                Calm(); var st = Straight(RoadClass.Highway, 420); var at = st.r.At(st.s, st.r.Lane(0)); Go(at, Cap(st)); yield return .2; var v = Take2(id, at, Cap(st)); g.Player.Enter(v); yield return .2; g.Input.Gas = true; foreach (var x in Until(() => v.Speed > (how == "descend" ? 3.2f : 18), 14)) yield return x; float before = Loud(v), sp = v.Speed, revs = v.Revs;
                if (how is "descend" or "saute en marche") g.Input.Use(); else if (how == "est éjecté") g.Unseat(v, v.LinearVelocity, Vector3.Zero, 4); else { g.Arrested(); foreach (var x in Choose("Pay the fine and leave")) yield return x; } foreach (var x in Until(() => g.Player.Car == null, 5)) yield return x;
                yield return .3; bool here = IsInstanceValid(v) && !v.IsQueuedForDeletion(); float after = here ? Loud(v) : -80; Check($"{id}, le joueur {how} en accélérant : plus de bruit de moteur", before > -40 && g.Player.Car == null && after < -70, $"{sp:0} m/s, régime {revs:0.00} ; son {before:0} dB puis {after:0} dB"); g.Input.Clear(); if (here) v.QueueFree();
            }
        }
        /// <summary>Arrestation (parties C et B) : quelle que soit la situation, le joueur relâché remarche, devant chaque poste.</summary>
        IEnumerator<double> PartArrest(string mode)
        {
            yield return .5; g.Weather.Force(Weather.Clear); g.Clock.Hour = 13; g.Quality.MaxPeople = 0; string far = ""; float walked = 0;
            IEnumerable<double> Walks() { walked = 0; foreach (float yaw in new[] { 0f, 90, 180, 270 }) { g.Input.Clear(); g.Cam.Yaw = yaw; var a = g.Player.Pos; for (double t = 0; t < 1.2; t += .05) { g.Cam.Yaw = yaw; g.Input.Move = new Vector2(0, 1); yield return .05; } walked = Mathf.Max(walked, P2.Distance(a, g.Player.Pos)); } g.Input.Clear(); }
            string State() => $"{walked:0.0} m ; dirigé {g.Player.Scripted}, à terre {g.Player.Out}, chute {g.Player.Falling}, projeté {g.Player.Flung}, menottes {g.Police.Cuffing}, menu {g.Hud.MenuOpen}, couvert {g.Hud.Covered}, caméra {g.Cam.Held}, pause {GetTree().Paused}, fin {g.Ending}, dedans {g.Inn.Active}";
            // Vraies commandes : touches sur PC (--pc), doigt sinon ; la commande reste tenue ou non pendant l'arrestation.
            if (mode == "commandes")
            {
                Driving = false; void Key(Key k, bool on) => Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = k, Keycode = k, Pressed = on }); var size = GetViewport().GetVisibleRect().Size; var stick = new Vector2(250, size.Y - 240); int id = 0;
                void Go2(bool on) { if (Pc.On) Key(Godot.Key.W, on); else { Finger(id, stick, on); if (on) Input.ParseInputEvent(new InputEventScreenDrag { Index = id, Position = GetViewport().GetFinalTransform() * (stick + new Vector2(0, -120)) }); } }
                foreach (string how in new[] { "libre", "tenue puis lâchée sur l'écran", "tenue tout du long", "en voiture", "menu ouvert à la fin" })
                {
                    Calm(); Go2(false); g.Player.Health = 100; var st = Straight(RoadClass.Avenue, 60, District.Downtown); Go(Walk(st), Cap(st)); yield return .5; Vehicle car = null; if (how == "en voiture") { car = Take2("minnow", st.r.At(st.s, st.r.Lane(0)), Cap(st)); yield return .3; g.Player.Enter(car); yield return .3; } bool hold = how.StartsWith("tenue"); if (hold) { Go2(true); yield return .5; }
                    g.Arrested(); yield return .6; if (how.Contains("lâchée")) Go2(false); if (how.StartsWith("menu")) { g.Hud.PauseMenu(); yield return .5; g.Hud.Close(); } foreach (var x in Until(() => g.CanLeave, 5)) yield return x; yield return .3; var btn = g.Hud.FindChildren("*", "Button", true, false).OfType<Button>().LastOrDefault(b => b.IsVisibleInTree() && b.Text.StartsWith("Pay the fine")); if (Pc.On) { Key(Godot.Key.Enter, true); yield return .1; Key(Godot.Key.Enter, false); } else btn?.EmitSignal(BaseButton.SignalName.Pressed);
                    yield return .8; bool left = g.Ending == Game.Fate.None; if (how == "tenue tout du long") { Go2(false); yield return .2; } var a = g.Player.Pos; float most = 0; for (int i = 0; i < 4; i++) { g.Cam.Yaw = i * 90; Go2(true); a = g.Player.Pos; yield return 1; most = Mathf.Max(most, P2.Distance(a, g.Player.Pos)); Go2(false); yield return .2; } walked = most; Check((Pc.On ? "clavier, " : "doigt, ") + how + " : relâché, on remarche", left && most > 1.2f, $"bouton {btn != null} {State()}"); if (car != null && IsInstanceValid(car)) car.QueueFree();
                }
                Driving = true; yield break;
            }
            // Le joueur appuie sur l'action pendant qu'on le menotte : la portière à côté, la porte d'un café, le miroir, le passage en ligne.
            if (mode == "menottes")
            {
                if (Option("--when=") is null or "garde") { Calm(); Go(Walk(Straight(RoadClass.Avenue, 60, District.Downtown))); yield return .3; g.Player.Script(true); yield return 1; foreach (var x in Walks()) yield return x; Check("commandes perdues sans raison : elles reviennent", walked > 1.5f, State()); }
                foreach (string how in new[] { "monte en voiture", "enfourche une moto", "s'habille", "change de vie" }.Where(h => Option("--when=") is not { } w || h.Contains(w)))
                {
                    Calm(); g.Police.Enabled = true; var st = Straight(RoadClass.Avenue, 60, District.Downtown); var at = Walk(st); Go(at, Cap(st)); yield return .4; g.Law.Report(Crime.HitPedestrian, g.Player.Pos, true, 0, -1); foreach (var x in Until(() => g.Police.Cars.Any(c => c.Foot) && g.Police.Nearest < 6, 40)) yield return x;
                    Vehicle car = null; if (how.StartsWith("monte") || how.StartsWith("enf")) { car = Take2(how.StartsWith("enf") ? "wasp" : "minnow", g.Player.Pos + (st.r.At(st.s, 0) - at) * (1 / P2.Distance(st.r.At(st.s, 0), at)) * 2.4f, Cap(st)); yield return .2; } if (!g.Police.Cuffing) g.Police.Cuff(); bool cuffed = g.Police.Cuffing; yield return .2; string prompt = g.Prompt(); bool sat = false; Dresser d = null;
                    if (car != null) g.Input.Use(); else if (how == "s'habille") d = Dresser.Open(g, Dresser.Place.Home, "Clothes"); else { g.Swap(true); yield return .3; g.Swap(false); }
                    foreach (var x in Until(() => { sat |= g.Player.Car != null; return g.Ending != Game.Fate.None; }, how == "change de vie" ? 1 : 12)) yield return x; var end = g.Ending; if (end != Game.Fate.None) foreach (var x in Choose("Pay the fine and leave")) yield return x; d?.Leave(); yield return .6; foreach (var x in Walks()) yield return x; Check("menotté, le joueur " + how + " : ensuite, on remarche", cuffed && prompt == "" && !sat && walked > 1.5f, $"menottes {cuffed}, bouton « {prompt} », assis {sat}, {end} ; {State()}"); if (car != null && IsInstanceValid(car)) car.QueueFree();
                }
                yield break;
            }
            // La place de sortie est prise : voiture garée dessus, dans les deux sens et à plusieurs décalages.
            if (mode == "garée")
            {
                foreach (var l in g.City.Lots.Where(q => q.Kind == LotKind.Police)) foreach (float side in new[] { 0f, .8f, -.8f }) foreach (float turn in new[] { 0f, 90 })
                {
                    Calm(); Go(l.Door + l.Front * 30); yield return .2; var c = Take2(turn == 0 ? "minnow" : "liner", l.Curb + l.Front * side, U.Yaw(l.Front) + 90 + turn); yield return .4; var was = c.GlobalPosition; g.Arrested(); foreach (var x in Choose("Pay the fine and leave")) yield return x; yield return .8; float y = g.Player.GlobalPosition.Y - U.GroundY(g.Player.Pos); foreach (var x in Walks()) yield return x; Check($"{l.Name}, place prise ({side}, {turn}) : on remarche", walked > 1.5f, $"hauteur {y:0.00}, voiture à {P2.Distance(c.Pos, g.Player.Pos):0.0} m, bougée de {was.DistanceTo(c.GlobalPosition):0.0} m ; {State()}"); c.QueueFree();
                }
                yield break;
            }
            // Chaque poste, sans et avec circulation.
            foreach (var l in g.City.Lots.Where(q => q.Kind == LotKind.Police)) { Calm(); Go(l.Door + l.Front * 30); yield return .3; g.Arrested(); foreach (var x in Choose("Pay the fine and leave")) yield return x; yield return 1; foreach (var x in Walks()) yield return x; if (walked < 1.5f) far += $" {l.Name} {State()}"; } Check("devant chaque poste, on peut marcher", far == "", far);
            string only = mode; foreach (string how in new[] { "à pied", "mains en l'air", "en voiture", "en montant en voiture", "en descendant", "en sautant", "arme en main", "renversé", "en courant", "assis", "téléphone ouvert", "deux fois" }.Where(h => only == null || only.Split(',').Contains(h.Replace(' ', '-'))))
            {
                Calm(); g.Police.Enabled = true; g.Player.Health = 100; var st = Straight(RoadClass.Avenue, 60, District.Downtown); Go(Walk(st), Cap(st)); yield return .4; Vehicle car = null; string cuffed = "";
                if (how.Contains("voiture") || how == "en descendant") { car = Take2("minnow", st.r.At(st.s, st.r.Lane(0)), Cap(st)); yield return .4; if (how != "en montant en voiture") g.Player.Enter(car); }
                if (how == "assis") { var cafe = g.City.Lots.First(q => q.Kind == LotKind.Cafe); Go(cafe.Door); g.Inn.Enter(cafe); yield return .6; }
                g.Law.Report(Crime.HitPedestrian, g.Player.Pos, true, 0, -1); foreach (var x in Until(() => g.Police.Cuffing || g.Ending != Game.Fate.None || g.Police.Cars.Any(c => c.Foot) && g.Police.Nearest < 7, how == "assis" ? 1 : 40)) yield return x;
                if (how == "mains en l'air" && !g.Police.Cuffing) g.Police.Yield(); if (how == "en montant en voiture" && !g.Police.Cuffing) g.Boarding.Enter(car, null); if (how == "en descendant" && g.Player.Car != null) g.Boarding.Leave(); if (how == "en sautant") g.Input.Jump(); if (how == "arme en main") { Arsenal.Give(g.Save, "pistol", 3); g.Guns.Swap(); } if (how == "en courant") { g.Input.Run = true; g.Input.Move = new Vector2(0, 1); } if (how == "renversé") g.Player.Hurl(null, new Vector3(4, 4, 0), Vector3.Zero); if (how == "téléphone ouvert") g.Hud.Phone();
                yield return .3; g.Hud.Close(); if (!g.Police.Cuffing && g.Ending == Game.Fate.None) cuffed = g.Police.Cuff() ? "menottes" : "direct"; if (cuffed == "direct") g.Arrested(); foreach (var x in Until(() => g.Ending != Game.Fate.None, 15)) yield return x; var end = g.Ending; g.Input.Clear();
                foreach (var x in Choose("Pay the fine and leave")) yield return x; if (how == "deux fois") { g.Arrested(); foreach (var x in Choose("Pay the fine and leave")) yield return x; } yield return .6; foreach (var x in Walks()) yield return x; Check("relâché après une arrestation " + how + " : on remarche", end == Game.Fate.Busted && walked > 1.5f, $"{cuffed} {end} {State()}"); if (g.Inn.Active) g.Inn.Clear(); if (car != null && IsInstanceValid(car)) { if (g.Player.Car == car) g.Player.Exit(); car.QueueFree(); }
            }
        }
    }
}
