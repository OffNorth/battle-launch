using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Quand le joueur tombe ou se fait arrêter : la ville continue autour de lui, la caméra prend du recul, et c'est lui qui choisit où repartir.
    /// Rien n'est payé ni déplacé avant son choix.
    /// </summary>
    public sealed partial class Game
    {
        public enum Fate { None, Down, Busted }
        /// <summary>Une façon de repartir : ce que dit le bouton, ce que cela coûte.</summary>
        public sealed class Exit { public string Label, Icon; public int Price; public Action Go; }
        public Fate Ending { get; private set; } public float EndT { get; private set; } public string EndTitle = "", EndText = ""; public readonly List<Exit> Exits = new(); Mission lost;
        /// <summary>Les boutons n'apparaissent qu'après un court instant, pour qu'un doigt resté sur l'écran ne choisisse pas à la place du joueur.</summary>
        public bool CanLeave => Ending != Fate.None && EndT > 1.1f;

        void End(Fate f, string title, string text) { Ending = f; EndT = 0; EndTitle = title; EndText = text; Exits.Clear(); Input.Clear(); Boarding.Clear(); lost = Runner.Active != null && Runner.Active != RandomEvent && Runner.Active != Army.Errand ? Runner.Active : null; if (Player.Lift != null) Player.Hopoff(); if (Player.Car != null) { Player.Car.Throttle = Player.Car.Steer = 0; Player.Car.BrakeInput = 1; Player.Car.Handbrake = false; if (Player.Car.IsBike && f == Fate.Down) Player.Exit(); } Cam.Interior = false; Player.Car?.SetInterior(false); Law.ClearAll(); }

        /// <summary>Le joueur est à terre.</summary>
        void Collapse()
        {
            string by = Online.Fallen(); End(Fate.Down, "You're down", by != null ? by + " took you out." : Player.Car != null ? "That crash was too much for you." : "You lost consciousness in " + City.PlaceName(Player.Pos) + "."); Player.Out = true; if (Runner.Active != null) EndMission(false, "You were taken out of action."); if (Guns.Hot > 0 || by != null) Population.Panic(Player.GlobalPosition, 18, 4); else Population.Attract(Player.GlobalPosition, 0, 30);
            int full = by != null ? 0 : Mathf.Min(Save.Money, 150 + Save.Money / 20), half = full / 2; Exits.Add(new Exit { Label = "Respawn", Icon = "play", Price = full, Go = () => Wake(Refuge(Player.Pos), full, "Back on your feet.") }); if (lost != null) { var m = lost; Exits.Add(new Exit { Label = "Retry the job", Icon = "restart", Price = full, Go = () => { Wake(m.Start, full, m.Title); Begin(m); } }); }
            Exits.Add(new Exit { Label = "Wake up at the clinic", Icon = "heart", Price = half, Go = () => Wake(City.Nearest(LotKind.Hospital, Player.Pos).Curb, half, "You wake up at the clinic.") }); foreach (var id in new[] { "estate", "villa", "flat" }) if (Save.Properties.Contains(id) && Home(id) is { } h) { Exits.Add(new Exit { Label = "Wake up at home", Icon = "home", Go = () => Wake(h.Curb, 0, "Home, sweet home.") }); break; }
        }
        void Wake(P2 at, int bill, string text) { if (bill > 0) Economy.Fine(bill, "Clinic bill"); Move(at, text); }

        /// <summary>Pris par la police : l'amende est payée à la sortie du poste.</summary>
        public void Arrested()
        {
            int fine = Mathf.Min(Save.Money, 200 + Save.Money / 10); var kept = Law.Charges; End(Fate.Busted, "Busted", kept.Length > 0 ? "You are charged with " + kept + "." : "The constables take you in."); if (Runner.Active != null) EndMission(false, "You were arrested.");
            Exits.Add(new Exit { Label = "Pay the fine and leave", Icon = "play", Price = fine, Go = () => { Economy.Fine(fine, "Fine paid"); Move(City.Nearest(LotKind.Police, Player.Pos).Curb, "Released. Stay out of trouble."); } });
        }

        /// <summary>Le trottoir le plus proche qui ne soit pas l'endroit même de la chute.</summary>
        P2 Refuge(P2 me)
        {
            P2 best = City.Start; float d = 1e9f; void Try(P2 p) { float q = P2.Distance(p, me); if (q > 45 && q < d) { d = q; best = p; } } foreach (var l in City.Lots) if (!l.Open) Try(l.Curb); foreach (var h in City.Havens) Try(h); return best;
        }
        /// <summary>Remet le joueur debout quelque part, en pleine forme et oublié de la police.</summary>
        void Move(P2 at, string text)
        {
            Boarding.Clear(); if (Player.Lift != null) Player.Hopoff(); if (Player.Car != null) Player.Exit(); Ending = Fate.None; Exits.Clear(); lost = null; Player.Out = false; Player.Look.Act = Player.Look.Force = null; Player.Look.Hands = null; Player.Health = 100; Player.Stamina = 1; Cam.Interior = false; Law.ClearAll(); Police.StandDown(); Player.Script(false); World.LoadAround(at, 150); Player.Teleport(U.V(at, U.GroundY(at) + .1f)); Player.Look.Pose = Pose.Move; Cam.Snap(Player); Hud.Fade(text); Online.Risen(); SaveNow(false);
        }
        /// <summary>Le joueur a choisi. Vrai si le choix est pris.</summary>
        public bool Leave(int i) { if (!CanLeave || i < 0 || i >= Exits.Count) return false; Exits[i].Go(); return true; }
        float idle;
        /// <summary>Une scène a pris les commandes au joueur et la tient encore.</summary>
        bool Led => Boarding.Active || Police.Cuffing || Player.Flung || Player.Car != null || Inn.Active || Dresser.Now != null || Online.Seen != null || Ending != Fate.None;
        /// <summary>Garde-fou : si plus aucune scène ne mène le joueur, ses commandes lui reviennent.</summary>
        void Free(float dt) { idle = Player.Scripted && !Led ? idle + dt : 0; if (idle < .5f) return; idle = 0; GD.PushWarning("Joueur resté dirigé sans scène : commandes rendues."); Player.Script(false); Player.Look.Hands = null; }
        void TickEnd(float dt) { if (Ending != Fate.None) EndT += dt; }
    }
}
