using System;

namespace MarlowBay.Core
{
    public enum Crime { RecklessDriving, HitPedestrian, CarTheft, PropertyDamage, RammedPolice, EscapedArrest, Shooting, ArmedAssault, Trespass, AircraftTheft, Robbery }
    public enum LawState { Clear, Investigating, Pursuit, Searching, Stop }
    /// <summary>Ce que la police sait du suspect.</summary>
    [Flags] public enum Clue { None = 0, Face = 1, Outfit = 2, Vehicle = 4, Weapon = 8 }
    /// <summary>L'allure du joueur à un instant : visage, tenue, véhicule (0 à pied), visage caché, arme à la main.</summary>
    public struct Suspect { public int Face, Outfit, Vehicle; public bool Covered, Armed; }

    /// <summary>
    /// Pression policière (« Heat », 0 à 6). Un crime vu déclenche une poursuite ; un crime sans témoin ouvre une enquête
    /// à l'endroit du crime. Hors de vue assez longtemps, la recherche s'arrête.
    /// </summary>
    public sealed class LawSystem
    {
        public LawState State { get; private set; }
        public float Points { get; private set; }
        public int Heat => State == LawState.Clear || State == LawState.Investigating || State == LawState.Stop ? 0 : Math.Max(1, Math.Min(6, (int)Math.Ceiling(Points / 20f)));
        /// <summary>L'allure actuelle du joueur, donnée par le jeu à chaque instant.</summary>
        public Suspect Now; Suspect wanted;
        /// <summary>Signalement diffusé. La police ne reconnaît le joueur que si un de ces indices tient encore ; sans signalement, elle le reconnaît à vue.</summary>
        public Clue Known { get; private set; }
        public Clue Matching => Known & ((!Now.Covered && Now.Face == wanted.Face ? Clue.Face : 0) | (Now.Outfit == wanted.Outfit ? Clue.Outfit : 0) | (Now.Vehicle != 0 && Now.Vehicle == wanted.Vehicle ? Clue.Vehicle : 0) | (Now.Armed ? Clue.Weapon : 0));
        /// <summary>De tout près, un agent reconnaît toujours.</summary>
        bool Spotted(bool visible, float nearestCop) => visible && (Known == 0 || Matching != 0 || nearestCop < 4f);
        void Note() { wanted = Now; if (!Now.Covered) Known |= Clue.Face; else Known &= ~Clue.Face; Known |= Clue.Outfit; if (Now.Vehicle != 0) Known |= Clue.Vehicle; if (Now.Armed) Known |= Clue.Weapon; }
        /// <summary>Dernier endroit où la police pense trouver le joueur.</summary>
        public P2 LastSeen { get; private set; }
        public int SuspectVehicle { get; private set; } = -1;
        public float SearchLeft { get; private set; }
        public float ArrestProgress { get; private set; }
        public int CrimesOnRecord;
        /// <summary>Contrôle routier : patience de la patrouille (0 à 1), nombre de contrôles déjà subis.</summary>
        public float Evading { get; private set; } public int Stops { get; private set; }
        /// <summary>Rayon où la police cherche le joueur ; il grandit tant qu'elle ne le retrouve pas.</summary>
        public float Zone { get; private set; } = 60;
        /// <summary>Le joueur vient d'être pris.</summary>
        public bool Caught { get; private set; }
        readonly System.Collections.Generic.List<Crime> charges = new System.Collections.Generic.List<Crime>();
        static string Say(Crime c) => c switch { Crime.RecklessDriving => "reckless driving", Crime.HitPedestrian => "running somebody over", Crime.CarTheft => "vehicle theft", Crime.PropertyDamage => "property damage", Crime.RammedPolice => "assaulting a constable", Crime.EscapedArrest => "fleeing the constables", Crime.Shooting => "firing a weapon", Crime.ArmedAssault => "armed assault", Crime.Trespass => "trespassing", Crime.Robbery => "robbery", _ => "aircraft theft" };
        /// <summary>Motifs retenus depuis que la police s'intéresse au joueur, les trois plus graves.</summary>
        public string Charges { get { var l = new System.Collections.Generic.List<Crime>(charges); l.Sort((a, b) => Weight(b).CompareTo(Weight(a))); if (l.Count > 3) l.RemoveRange(3, l.Count - 3); var s = ""; for (int i = 0; i < l.Count; i++) s += (i == 0 ? "" : i == l.Count - 1 ? " and " : ", ") + Say(l[i]); return s; } }
        public event Action<LawState> Changed;

        static float Weight(Crime c) => c switch { Crime.RecklessDriving => 6, Crime.PropertyDamage => 8, Crime.CarTheft => 18, Crime.HitPedestrian => 24, Crime.RammedPolice => 26, Crime.Shooting => 9, Crime.ArmedAssault => 30, Crime.Trespass => 34, Crime.AircraftTheft => 40, Crime.Robbery => 36, _ => 15 };

        public void Report(Crime c, P2 where, bool seenByPolice, int callers, int vehicleId)
        {
            CrimesOnRecord++; Caught = false; if (State == LawState.Clear) { charges.Clear(); Known = 0; } if (seenByPolice || callers > 0) Note(); if (!charges.Contains(c)) charges.Add(c);
            float w = Weight(c);
            if (State == LawState.Pursuit || State == LawState.Searching) { Points = Math.Min(120, Points + w); if (seenByPolice || callers > 0) { LastSeen = where; Go(LawState.Pursuit); } return; }
            Points = Math.Min(120, Points + w); LastSeen = where; SuspectVehicle = vehicleId;
            // Une simple infraction au volant vaut un contrôle, pas une poursuite.
            if (seenByPolice && (c == Crime.RecklessDriving || c == Crime.PropertyDamage) && (State == LawState.Clear || State == LawState.Stop)) { if (State == LawState.Stop) Evading = Math.Min(1, Evading + .25f); else { Evading = 0; Quiet = 0; Stops++; Go(LawState.Stop); } return; }
            if (seenByPolice || callers > 0 && (w >= 15 || c == Crime.Shooting)) Go(LawState.Pursuit);
            else { SearchLeft = 45f; Go(LawState.Investigating); }
        }

        float Quiet;
        /// <summary>Contravention réglée : chacun reprend sa route.</summary>
        public void Settle() { if (State != LawState.Stop) return; Points = 0; charges.Clear(); Go(LawState.Clear); }
        /// <summary>Le joueur refuse le contrôle ou prend la fuite.</summary>
        public void Refuse(P2 where) { if (State == LawState.Stop) { Points = 0; Report(Crime.EscapedArrest, where, true, 0, SuspectVehicle); } }

        /// <param name="visible">Une patrouille voit le joueur.</param>
        /// <param name="nearestCop">Distance de l'agent le plus proche.</param>
        public bool Tick(float dt, P2 player, bool visible, float nearestCop, float playerSpeed, int vehicleId)
        {
            switch (State)
            {
                case LawState.Stop:
                    Evading = Math.Max(0, Math.Min(1, Evading + dt * (playerSpeed < 3 ? -.12f : playerSpeed < 9 ? .02f : visible || nearestCop < 60 ? .07f : .02f))); if (playerSpeed < 3) Quiet += nearestCop > 40 ? dt : 0; else if (nearestCop > 110) Quiet += dt; else Quiet = 0;
                    if (Evading >= 1) Refuse(player); else if (Quiet > 25) Settle(); return false;
                case LawState.Clear: Points = Math.Max(0, Points - dt * 0.5f); return false;
                case LawState.Investigating:
                    SearchLeft -= dt;
                    // Revenir sur les lieux avec le véhicule signalé suffit à être reconnu.
                    if (visible && P2.Distance(player, LastSeen) < 60f && (Known == 0 ? vehicleId == SuspectVehicle && vehicleId != -1 : Matching != 0)) { Go(LawState.Pursuit); return false; }
                    if (SearchLeft <= 0) { Points *= 0.5f; Go(LawState.Clear); }
                    return false;
                case LawState.Pursuit:
                    if (visible) { LastSeen = player; Points = Math.Min(120, Points + dt * 0.25f); SearchLeft = SearchTime(); }
                    else Go(LawState.Searching);
                    break;
                case LawState.Searching:
                    if (Spotted(visible, nearestCop)) { LastSeen = player; Go(LawState.Pursuit); break; }
                    // Sorti de la zone fouillée, on est oublié bien plus vite.
                    Zone = Math.Min(170, Zone + dt * 3.2f); SearchLeft -= dt * (P2.Distance(player, LastSeen) > Zone ? 2 : 1) * (Known != 0 && Matching == 0 ? 2 : 1);
                    if (SearchLeft <= 0) { Points = 0; SuspectVehicle = -1; Go(LawState.Clear); return false; }
                    break;
            }
            ArrestProgress = visible && nearestCop < 5f && playerSpeed < 1.5f ? ArrestProgress + dt / 3f : Math.Max(0, ArrestProgress - dt);
            if (ArrestProgress < 1f) return false;
            Caught = true; ClearAll(); return true;
        }

        float SearchTime() => 12f + Heat * 7f;
        public void ChangeOfLook() { if (State == LawState.Searching) SearchLeft *= 0.35f; SuspectVehicle = -1; }
        public void ClearAll() { Points = 0; ArrestProgress = 0; SuspectVehicle = -1; Go(LawState.Clear); }
        void Go(LawState s) { if (s == LawState.Clear) Known = 0; if (s == LawState.Searching) { SearchLeft = SearchTime(); Zone = 60; } if (s == State) return; State = s; if (s == LawState.Clear) ArrestProgress = 0; Changed?.Invoke(s); }
    }
}
