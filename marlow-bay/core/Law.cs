using System;

namespace MarlowBay.Core
{
    public enum Crime { RecklessDriving, HitPedestrian, CarTheft, PropertyDamage, RammedPolice, EscapedArrest, Shooting, ArmedAssault, Trespass, AircraftTheft }
    public enum LawState { Clear, Investigating, Pursuit, Searching }

    /// <summary>
    /// Pression policière (« Heat », 0 à 5). Un crime vu déclenche une poursuite ; un crime sans témoin ouvre une enquête
    /// à l'endroit du crime. Hors de vue assez longtemps, la recherche s'arrête.
    /// </summary>
    public sealed class LawSystem
    {
        public LawState State { get; private set; }
        public float Points { get; private set; }
        public int Heat => State == LawState.Clear || State == LawState.Investigating ? 0 : Math.Max(1, Math.Min(5, (int)Math.Ceiling(Points / 20f)));
        /// <summary>Dernier endroit où la police pense trouver le joueur.</summary>
        public P2 LastSeen { get; private set; }
        public int SuspectVehicle { get; private set; } = -1;
        public float SearchLeft { get; private set; }
        public float ArrestProgress { get; private set; }
        public int CrimesOnRecord;
        public event Action<LawState> Changed;

        static float Weight(Crime c) => c switch { Crime.RecklessDriving => 6, Crime.PropertyDamage => 8, Crime.CarTheft => 18, Crime.HitPedestrian => 24, Crime.RammedPolice => 26, Crime.Shooting => 9, Crime.ArmedAssault => 30, Crime.Trespass => 34, Crime.AircraftTheft => 40, _ => 15 };

        public void Report(Crime c, P2 where, bool seenByPolice, int callers, int vehicleId)
        {
            CrimesOnRecord++;
            float w = Weight(c);
            if (State == LawState.Pursuit || State == LawState.Searching) { Points = Math.Min(100, Points + w); if (seenByPolice || callers > 0) { LastSeen = where; Go(LawState.Pursuit); } return; }
            Points = Math.Min(100, Points + w); LastSeen = where; SuspectVehicle = vehicleId;
            if (seenByPolice || callers > 0 && (w >= 15 || c == Crime.Shooting)) Go(LawState.Pursuit);
            else { SearchLeft = 45f; Go(LawState.Investigating); }
        }

        /// <param name="visible">Une patrouille voit le joueur.</param>
        /// <param name="nearestCop">Distance de l'agent le plus proche.</param>
        public bool Tick(float dt, P2 player, bool visible, float nearestCop, float playerSpeed, int vehicleId)
        {
            switch (State)
            {
                case LawState.Clear: Points = Math.Max(0, Points - dt * 0.5f); return false;
                case LawState.Investigating:
                    SearchLeft -= dt;
                    // Revenir sur les lieux avec le véhicule signalé suffit à être reconnu.
                    if (visible && P2.Distance(player, LastSeen) < 60f && vehicleId == SuspectVehicle && vehicleId != -1) { Go(LawState.Pursuit); return false; }
                    if (SearchLeft <= 0) { Points *= 0.5f; Go(LawState.Clear); }
                    return false;
                case LawState.Pursuit:
                    if (visible) { LastSeen = player; Points = Math.Min(100, Points + dt * 0.25f); SearchLeft = SearchTime(); }
                    else Go(LawState.Searching);
                    break;
                case LawState.Searching:
                    if (visible) { LastSeen = player; Go(LawState.Pursuit); break; }
                    SearchLeft -= dt;
                    if (SearchLeft <= 0) { Points = 0; SuspectVehicle = -1; Go(LawState.Clear); return false; }
                    break;
            }
            ArrestProgress = visible && nearestCop < 5f && playerSpeed < 1.5f ? ArrestProgress + dt / 3f : Math.Max(0, ArrestProgress - dt);
            if (ArrestProgress < 1f) return false;
            ClearAll(); return true;
        }

        float SearchTime() => 12f + Heat * 7f;
        public void ChangeOfLook() { if (State == LawState.Searching) SearchLeft *= 0.35f; SuspectVehicle = -1; }
        public void ClearAll() { Points = 0; ArrestProgress = 0; SuspectVehicle = -1; Go(LawState.Clear); }
        void Go(LawState s) { if (s == LawState.Searching) SearchLeft = SearchTime(); if (s == State) return; State = s; if (s == LawState.Clear) ArrestProgress = 0; Changed?.Invoke(s); }
    }
}
