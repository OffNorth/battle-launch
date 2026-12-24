using System;
using System.Collections.Generic;
using System.IO;
using MarlowBay.Core;
using UnityEngine;

namespace MarlowBay
{
    /// <summary>État des commandes, rempli par l'écran tactile (ou clavier/souris dans l'éditeur).</summary>
    public sealed class TouchState
    {
        public Vector2 Move, Look; public bool Run, Gas, Brake, Handbrake; public float Steer; bool jump, use, cam;
        public void Jump() => jump = true; public void Use() => use = true; public void Cam() => cam = true;
        public bool TakeJump() { bool v = jump; jump = false; return v; } public bool TakeUse() { bool v = use; use = false; return v; } public bool TakeCam() { bool v = cam; cam = false; return v; }
        public void Clear() { Move = Look = Vector2.zero; Run = Gas = Brake = Handbrake = jump = use = cam = false; Steer = 0; }
    }

    /// <summary>Sauvegarde locale : écriture dans un fichier temporaire puis remplacement, avec copie de secours.</summary>
    public static class SaveFile
    {
        static string Main => Path.Combine(Application.persistentDataPath, "save.json"); static string Backup => Main + ".bak";
        public static SaveData Load() => Read(Main) ?? Read(Backup) ?? new SaveData();
        static SaveData Read(string p)
        {
            try { if (!File.Exists(p)) return null; var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(p)); return d != null && d.Sanitize() ? d : null; }
            catch (Exception e) { Debug.LogWarning("Sauvegarde illisible : " + e.Message); return null; }
        }
        public static bool Write(SaveData d)
        {
            try { string tmp = Main + ".tmp"; File.WriteAllText(tmp, JsonUtility.ToJson(d)); if (File.Exists(Main)) { File.Copy(Main, Backup, true); File.Delete(Main); } File.Move(tmp, Main); return true; }
            catch (Exception e) { Debug.LogError("Sauvegarde impossible : " + e.Message); return false; }
        }
        public static void Erase() { File.Delete(Main); File.Delete(Backup); }
    }

    public sealed class FollowCamera : MonoBehaviour
    {
        public float Yaw, Pitch = 14; public bool Interior; Camera cam; float dist = 4, idle; Vector3 pivot;
        public Camera Cam => cam;
        public static FollowCamera Create() { var g = new GameObject("Camera") { tag = "MainCamera" }; var f = g.AddComponent<FollowCamera>(); f.cam = g.AddComponent<Camera>(); f.cam.nearClipPlane = .12f; f.cam.fieldOfView = 62; g.AddComponent<AudioListener>(); return f; }
        public void Snap(Player p) { pivot = p.transform.position + Vector3.up * 1.6f; Yaw = p.transform.eulerAngles.y; }
        public void Tick(Player p, Vector2 look, float sens)
        {
            float dt = Time.deltaTime; Yaw += look.x * .16f * sens; Pitch = Mathf.Clamp(Pitch - look.y * .12f * sens, -25, 70); idle = look.sqrMagnitude > .01f ? 0 : idle + dt; var v = p.Car;
            if (v != null && Interior)
            {
                if (idle > 1.2f) { Yaw = Mathf.LerpAngle(Yaw, v.transform.eulerAngles.y, dt * 4); Pitch = Mathf.Lerp(Pitch, 4, dt * 3); }
                float rel = Mathf.Clamp(Mathf.DeltaAngle(v.transform.eulerAngles.y, Yaw), -130, 130); Yaw = v.transform.eulerAngles.y + rel; transform.position = v.Eye.position; transform.rotation = v.Eye.rotation * Quaternion.Euler(Pitch - 2, rel, 0); cam.fieldOfView = 72; p.Look.gameObject.SetActive(false); return;
            }
            if (!p.Look.gameObject.activeSelf) p.Look.gameObject.SetActive(true);
            if (v != null && idle > 1f && Mathf.Abs(v.Forward) > 3) { Yaw = Mathf.LerpAngle(Yaw, v.transform.eulerAngles.y + (v.Forward < -3 ? 180 : 0), dt * 2.6f); Pitch = Mathf.Lerp(Pitch, 12, dt * 2); }
            float want = v == null ? 3.9f : v.Spec.Length * 1.05f + 2.6f + Mathf.Clamp(v.Speed * .035f, 0, 2); Vector3 focus = (v != null ? v.transform.position + Vector3.up * (v.Spec.Height + .35f) : p.transform.position + Vector3.up * 1.6f); pivot = v != null ? focus : Vector3.Lerp(pivot, focus, 1 - Mathf.Exp(-16 * dt));
            var rot = Quaternion.Euler(Pitch, Yaw, 0); if (Physics.SphereCast(pivot, .22f, rot * Vector3.back, out var h, want, U.WorldMask)) dist = Mathf.Min(dist, h.distance); dist = Mathf.Lerp(dist, Physics.SphereCast(pivot, .22f, rot * Vector3.back, out h, want, U.WorldMask) ? h.distance : want, dt * 6);
            var at = pivot + rot * Vector3.back * dist; at.y = Mathf.Max(at.y, U.GroundY(U.P(at)) + .25f, City.SeaLevel + .3f); transform.SetPositionAndRotation(at, rot); cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, v != null ? 60 + Mathf.Clamp(v.Speed * .28f, 0, 16) : 62, dt * 4);
        }
    }

    public sealed class Game : MonoBehaviour
    {
        public static Game I { get; private set; }
        public City City; public World3D World; public Env Env; public Player Player; public FollowCamera Cam; public Society Society; public Population Population; public Police Police; public LawSystem Law = new LawSystem(); public Economy Economy; public SaveData Save; public GameClock Clock = new GameClock(); public WeatherSystem Weather; public Quality Quality = new Quality(); public TouchState Input = new TouchState(); public MissionRunner Runner = new MissionRunner(); public List<Mission> Missions; public Hud Hud; public Mission RandomEvent;
        public double LightTime; float autosave = 45, eventIn = 60, reckless; bool ready, downed; int events; readonly Rng rng = new Rng(Environment.TickCount & 0xFFFF); GameObject beacon, eventBeacon; readonly Dictionary<string, GameObject> starts = new Dictionary<string, GameObject>(); readonly Dictionary<int, GameObject> markers = new Dictionary<int, GameObject>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (I == null) new GameObject("Game").AddComponent<Game>(); }

        void Start()
        {
            I = this; Screen.sleepTimeout = SleepTimeout.NeverSleep; Screen.orientation = ScreenOrientation.LandscapeLeft; Time.fixedDeltaTime = 1 / 50f; Art.Init();
            for (int a = U.World; a <= U.PlayerLayer; a++) Physics.IgnoreLayerCollision(U.People, a, a != U.Vehicles && a != U.PlayerLayer);
            Save = SaveFile.Load(); Economy = new Economy(Save); Clock.Day = Save.Day; Clock.Hour = Save.Hour; City = new City(); Weather = new WeatherSystem(Save.Day * 31 + 4); Missions = Story.Build(City);
            Society = new Society(City, 300, 11); for (int i = 0; i < Mathf.Min(Save.KnownIds.Count, Save.KnownOpinions.Count); i++) if (Save.KnownIds[i] >= 0 && Save.KnownIds[i] < Society.People.Count) Society.People[Save.KnownIds[i]].Relations[Citizen.PlayerId] = Mathf.Clamp(Save.KnownOpinions[i], -1, 1); Society.Start(Clock.Total);
            Env = Env.Create(); World = World3D.Create(City); Cam = FollowCamera.Create(); Player = Player.Create(); Player.Health = Save.Health; Player.Look.WearOutfit(Catalog.Outfit(Save.Outfit)); Population = Population.Create(this); Police = Police.Create(this); Hud = Hud.Create(this); ApplySettings();
            var at = new P2(Save.X, Save.Z); World.LoadAround(at, 170); Player.Teleport(U.V(at, U.GroundY(at) + .3f)); Cam.Snap(Player); BuildMarkers();
            Economy.MoneyChanged += (d, why) => { Hud.Toast((d > 0 ? "+$" : "-$") + Mathf.Abs(d) + "  " + why); if (d > 0) Sfx.Chime(); }; Law.Changed += OnLaw;
            Hud.Toast(Save.MissionsDone.Count == 0 ? "Welcome to Marlow Bay. Walk to the amber light to start your first job." : "Welcome back to Marlow Bay."); ready = true;
        }
        public void ApplySettings() { if (Save.Quality < 0) Save.Quality = Quality.Suggest(); Quality.Apply(Save.Quality, Save.Fps60, World, Cam.Cam); AudioListener.volume = Save.Volume; }

        GameObject Pillar(int color, float r, float h) { var k = new MeshKit(); for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5; k.Tube(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), new Vector3(Mathf.Cos(a) * r, .5f, Mathf.Sin(a) * r), .06f, .06f, color, 4, true, true); } k.Loft(new Vector3(0, h, 0), Vector2.one * .05f, Vector2.one * .7f, .7f, Vector2.zero, color, true); return k.Spawn("Marker", transform, false); }
        void BuildMarkers()
        {
            beacon = Pillar(0x35D0BA, 3.2f, 3.4f); eventBeacon = Pillar(0xF4F0E0, 1.5f, 2.6f); beacon.SetActive(false); eventBeacon.SetActive(false);
            foreach (var m in Missions) { var g = Pillar(m.Kind == MissionKind.Main ? 0xFFB020 : m.Kind == MissionKind.Side ? 0x8FD14F : 0xFF6A3C, 1.5f, 2.6f); g.transform.position = U.V(m.Start, U.GroundY(m.Start)); starts[m.Id] = g; }
            for (int i = 0; i < City.TideMarkers.Count; i++) if (!Save.Markers.Contains(i)) { var k = new MeshKit(); k.Loft(Vector3.zero, Vector2.one * .05f, Vector2.one * .45f, .4f, Vector2.zero, 0x3FE0E8, true); k.Loft(Vector3.up * .4f, Vector2.one * .45f, Vector2.one * .02f, .5f, Vector2.zero, 0x3FE0E8, true); var g = k.Spawn("Tide", transform, false); var p = City.TideMarkers[i]; g.transform.position = U.V(p, U.GroundY(p) + .6f); markers[i] = g; }
        }
        public bool Available(Mission m) => !Save.MissionsDone.Contains(m.Id) && (m.Requires == null || Save.MissionsDone.Contains(m.Requires));
        public Mission NextMain() { foreach (var m in Missions) if (m.Kind == MissionKind.Main && Available(m)) return m; return null; }

        void Update()
        {
            if (!ready) return; float dt = Time.deltaTime; Quality.Tick(); Hud.ReadInput(Input); if (Time.timeScale == 0) { Hud.Refresh(); return; }
            int nights = Clock.Advance(dt * GameClock.HoursPerSecond); LightTime += dt; Weather.Tick(dt * GameClock.HoursPerSecond); if (nights > 0) Economy.CollectIncome(nights); Society.Tick(Clock.Total, 12);
            var v = Player.Car; if (Input.TakeCam() && v != null) { Cam.Interior = !Cam.Interior; v.SetInterior(Cam.Interior); }
            if (v != null)
            {
                Player.Look.Pose = Pose.Sit; bool back = Input.Brake && v.Forward < 1.5f; v.Throttle = Input.Gas ? 1 : back ? -.8f : 0; v.BrakeInput = Input.Brake && !back ? 1 : 0; v.Handbrake = Input.Handbrake; v.Steer = Mathf.Clamp(Input.Steer * Save.SteerSensitivity, -1, 1);
                if (v.Speed > 24 && Police.SeesPlayer && Law.State == LawState.Clear && !v.IsBoat) { reckless += dt; if (reckless > 2.5f) { reckless = 0; Report(Crime.RecklessDriving, "Speeding past a patrol"); } } else reckless = Mathf.Max(0, reckless - dt);
            }
            Player.Tick(Input, Cam.Yaw); World.Refresh(Player.Pos, LightTime); Population.Tick(dt); Police.Tick(dt); Env.Refresh(Clock, Weather, Cam.transform.position, Quality.Reflections);
            if (Law.Tick(dt, Player.Pos, Police.SeesPlayer, Police.Nearest, Player.Speed, v != null ? v.Id : -1)) Arrested(); if (Player.Health <= 0 && !downed) Collapse();
            TickMission(dt); TickEvents(dt); TickMarkers(); if (Input.TakeUse()) Use(); if ((autosave -= dt) <= 0) SaveNow(false); Hud.Refresh();
        }
        void LateUpdate() { if (!ready || Time.timeScale == 0) return; if (Player.Car != null) Player.Tick(Input, Cam.Yaw); Cam.Tick(Player, Input.Look, Save.LookSensitivity); Input.Look = Vector2.zero; }

        // ---- Action contextuelle ---------------------------------------------
        public string Prompt()
        {
            if (Player.Car != null) return MissionAt() != null ? "START" : ShopAt() is Lot g && g.Kind == LotKind.Garage ? "GARAGE" : "EXIT";
            if (NeedsTalk()) return "TALK"; if (MissionAt() != null) return "START"; if (Population.ClosestVehicle(Player.transform.position, 2.6f) != null) return "DRIVE"; if (Population.Closest(Player.transform.position, 2.6f) != null) return "TALK"; var s = ShopAt(); return s != null ? "ENTER" : "";
        }
        bool NeedsTalk() => Runner.Active != null && Runner.Step.Kind == StepKind.Talk && P2.Distance(Player.Pos, Runner.Step.At) < Runner.Step.Radius;
        Mission MissionAt() { if (Runner.Active != null || Player.Speed > 4) return null; if (RandomEvent != null && P2.Distance(RandomEvent.Start, Player.Pos) < 6) return RandomEvent; foreach (var m in Missions) if (Available(m) && P2.Distance(m.Start, Player.Pos) < 6) return m; return null; }
        Lot ShopAt()
        {
            foreach (var l in City.Lots) { if (l.Kind == LotKind.House && Home("flat") != l || l.Kind == LotKind.Villa && Home("villa") != l || l.Kind == LotKind.Warehouse && Home("warehouse") != l || l.Kind == LotKind.Tower || l.Kind == LotKind.Office || l.Kind == LotKind.Park || l.Kind == LotKind.Farm) continue; if (P2.Distance(l.Door, Player.Pos) < (l.Kind == LotKind.Garage ? 9 : 3) || l.Kind == LotKind.Garage && P2.Distance(l.Curb, Player.Pos) < 9) return l; } return null;
        }
        public Lot Home(string property) { var p = Catalog.Property(property); foreach (var l in City.Lots) if (l.Kind == p.Kind && l.District == p.District) return l; return null; }

        void Use()
        {
            if (NeedsTalk()) { Runner.TalkRequested = true; return; } var m = MissionAt(); if (m != null) { Hud.MissionCard(m, () => Begin(m)); return; }
            var s = ShopAt(); if (Player.Car != null) { if (s != null && s.Kind == LotKind.Garage && Player.Speed < 3) { Hud.Shop(s); return; } if (Player.Speed < 6) { Cam.Interior = false; Player.Exit(); } else Hud.Toast("Slow down first."); return; }
            var v = Population.ClosestVehicle(Player.transform.position, 2.6f); if (v != null) { EnterCar(v); return; } var b = Population.Closest(Player.transform.position, 2.6f); if (b != null) { b.Chat(Player.transform.position); Hud.Talk(b.Who); return; } if (s != null) Hud.Shop(s);
        }
        void EnterCar(Vehicle v)
        {
            bool occupied = v.Driver != null || v.Rail != null, mine = v.Owned != null || v.Spec.Class == VehicleClass.Boat; var driver = v.Driver; if (occupied && v.Speed > 5) return; Population.Adopt(v); Player.Enter(v); Hud.Toast(v.Spec.Name);
            if (driver != null) driver.Remember(MemoryKind.Hurt, Citizen.PlayerId, Clock.Total); if (mine) return; if (occupied) Report(Crime.CarTheft, "Vehicle taken from its driver"); else if (Police.SeesPlayer || v.Spec.Class == VehicleClass.Police) Report(Crime.CarTheft, "Vehicle theft");
            else if (rng.Chance(.35f)) Report(Crime.CarTheft, "Someone's car is missing");
        }

        // ---- Police -----------------------------------------------------------
        public void Report(Crime c, string text)
        {
            int callers = Society.Witness(Player.Pos, 40, MemoryKind.SawCrime, Clock.Total); Law.Report(c, Player.Pos, Police.SeesPlayer, callers, Player.Car != null ? Player.Car.Id : -1); if (c != Crime.RecklessDriving) Population.Panic(Player.transform.position, 25, 6); Hud.Toast(text);
        }
        void OnLaw(LawState s) { if (s == LawState.Pursuit) Hud.Toast("Constables are after you!"); else if (s == LawState.Searching) Hud.Toast("They lost sight of you. Stay hidden."); else if (s == LawState.Investigating) Hud.Toast("Constables are investigating nearby."); else Hud.Toast("The heat is off."); }
        public void PedestrianHit(Body b, Vehicle v) { b.Who.Remember(MemoryKind.Hurt, Citizen.PlayerId, Clock.Total); b.KnockDown(); Sfx.Crash(b.transform.position, .4f); Report(Crime.HitPedestrian, b.Who.Name + " was knocked down"); }
        public void OnCrash(Vehicle v, Collision c, float hit)
        {
            if (!v.PlayerDriven) return; if (hit > 12) Player.Hurt((hit - 12) * (v.Spec.Class == VehicleClass.Motorcycle ? 5 : 2)); var o = c.collider.GetComponentInParent<Vehicle>(); if (o == null) return; if (o.Driver != null) o.Driver.Remember(MemoryKind.Hurt, Citizen.PlayerId, Clock.Total); if (hit < 5) return; bool cop = o.Spec.Class == VehicleClass.Police; if (cop || Police.SeesPlayer) Report(cop ? Crime.RammedPolice : Crime.PropertyDamage, cop ? "You rammed a patrol car" : "Traffic collision");
        }
        void Arrested() { int f = Economy.Fine(200 + Save.Money / 10, "Fine paid"); Relocate(LotKind.Police, "Arrested. The constables let you go after a $" + f + " fine."); }
        void Collapse() { downed = true; int f = Economy.Fine(150 + Save.Money / 20, "Clinic bill"); if (Runner.Active != null) EndMission(false, "You were taken out of action."); Relocate(LotKind.Hospital, "You wake up at the clinic. Bill: $" + f + "."); Player.Health = 100; downed = false; }
        void Relocate(LotKind k, string text) { if (Player.Car != null) Player.Exit(); Cam.Interior = false; Law.ClearAll(); Police.StandDown(); if (Runner.Active != null) EndMission(false, "Job lost."); var l = City.Nearest(k, Player.Pos); World.LoadAround(l.Curb, 150); Player.Teleport(U.V(l.Curb, .4f)); Cam.Snap(Player); Hud.Fade(text); SaveNow(false); }

        // ---- Missions ---------------------------------------------------------
        void Begin(Mission m) { Runner.Begin(m); if (m == RandomEvent) eventBeacon.SetActive(false); Hud.Banner(m.Title); StepStarted(); }
        void StepStarted() { var s = Runner.Step; if (s.RaisesHeat) Law.Report(Crime.EscapedArrest, Player.Pos, true, 0, Player.Car != null ? Player.Car.Id : -1); }
        void TickMission(float dt)
        {
            if (Runner.Active != null)
            {
                var v = Player.Car; var step = Runner.Step; var r = Runner.Tick(dt, new PlayerState { Pos = Player.Pos, InVehicle = v != null, Class = v != null ? v.Spec.Class : default, VehicleHealth = v != null ? v.Health : 100, Heat = Law.Heat, Down = false });
                if (r == MissionEvent.StepDone || r == MissionEvent.Gate || r == MissionEvent.Completed) { Sfx.Chime(); if (r != MissionEvent.Gate && step.Line != "") Hud.Say(step.Line); }
                if (r == MissionEvent.StepDone) StepStarted(); else if (r == MissionEvent.Completed) EndMission(true, ""); else if (r == MissionEvent.Failed) EndMission(false, Runner.FailReason);
            }
            var t = Runner.Target; beacon.SetActive(t != null); if (t != null) { beacon.transform.position = U.V(t.Value, Mathf.Max(U.GroundY(t.Value), City.SeaLevel)); beacon.transform.Rotate(0, dt * 40, 0); }
            foreach (var m in Missions) starts[m.Id].SetActive(Runner.Active == null && Available(m) && P2.Distance(m.Start, Player.Pos) < 220);
        }
        void EndMission(bool win, string why)
        {
            var m = Runner.Active; Runner.Cancel(); if (m == RandomEvent) { RandomEvent = null; eventIn = 120; }
            if (win) { if (m.Kind != MissionKind.Event) Save.MissionsDone.Add(m.Id); Economy.Earn(m.Reward, m.Title); Hud.Banner("Job done: " + m.Title); if (m.Kind == MissionKind.Side || m.Kind == MissionKind.Event) { var b = Population.Closest(Player.transform.position, 25); if (b != null) b.Who.Remember(MemoryKind.Helped, Citizen.PlayerId, Clock.Total); } SaveNow(false); }
            else Hud.Banner("Job failed. " + why);
        }
        public void CancelMission() { if (Runner.Active != null) EndMission(false, "You walked away."); }
        void TickEvents(float dt)
        {
            if (RandomEvent != null) { bool idle = Runner.Active != RandomEvent; eventBeacon.SetActive(idle && Runner.Active == null); if (idle && P2.Distance(RandomEvent.Start, Player.Pos) > 320) { RandomEvent = null; eventBeacon.SetActive(false); eventIn = 40; } return; }
            if (Runner.Active != null || (eventIn -= dt) > 0) return; eventIn = 90; RandomEvent = Story.RandomEvent(City, Player.Pos, rng, events++); if (RandomEvent == null) return; eventBeacon.transform.position = U.V(RandomEvent.Start, U.GroundY(RandomEvent.Start)); Hud.Toast("Someone nearby needs a hand (white light).");
        }
        void TickMarkers()
        {
            int got = -1; foreach (var kv in markers) { kv.Value.transform.Rotate(0, Time.deltaTime * 60, 0); if (P2.Distance(U.P(kv.Value.transform.position), Player.Pos) < 2.4f) got = kv.Key; } if (got < 0) return;
            Destroy(markers[got]); markers.Remove(got); Save.Markers.Add(got); Economy.Earn(Save.Markers.Count == City.TideMarkers.Count ? 10000 : 250, "Tide marker " + Save.Markers.Count + "/" + City.TideMarkers.Count);
        }

        // ---- Garage -----------------------------------------------------------
        public void Retrieve(OwnedVehicle o)
        {
            foreach (var v in Population.All) if (v.Owned == o) { if (v == Player.Car) return; Population.Loose.Remove(v); Destroy(v.gameObject); break; }
            var spec = Catalog.Vehicle(o.Id); P2 at; float yaw = 90; if (spec.Class == VehicleClass.Boat) { at = City.BoatDocks[0] + new P2(6, 0); yaw = 0; Hud.Toast("Your boat is waiting at the harbor dock."); } else { var l = City.Nearest(LotKind.Garage, Player.Pos); var d = City.Nearest(LotKind.Dealership, Player.Pos); if (P2.Distance(d.Door, Player.Pos) < P2.Distance(l.Door, Player.Pos)) l = d; at = new P2(l.Center.X - l.W * .3f - 2, l.Street * City.Pitch - l.Facing * 3.6f); Hud.Toast("Your " + spec.Name + " is at the curb."); }
            var n = Vehicle.Create(spec, o.Paint, U.V(at, spec.Class == VehicleClass.Boat ? City.SeaLevel + .1f : U.GroundY(at) + .1f), yaw); n.Owned = o; n.BrakeInput = 1; n.Crashed = OnCrash; Population.Loose.Add(n);
        }

        public bool SaveNow(bool tell)
        {
            autosave = 45; Save.X = Player.Pos.X; Save.Z = Player.Pos.Z; Save.Health = Player.Health; Save.Day = Clock.Day; Save.Hour = Clock.Hour; Save.KnownIds.Clear(); Save.KnownOpinions.Clear();
            foreach (var c in Society.People) if (c.Relations.TryGetValue(Citizen.PlayerId, out float o)) { Save.KnownIds.Add(c.Id); Save.KnownOpinions.Add(o); }
            bool ok = SaveFile.Write(Save); if (tell || !ok) Hud.Toast(ok ? "Game saved." : "Could not save the game."); return ok;
        }
        void OnApplicationPause(bool p) { if (p && ready) SaveNow(false); }
        void OnApplicationQuit() { if (ready) SaveNow(false); }
        public void NewGame() { ready = false; SaveFile.Erase(); I = null; Time.timeScale = 1; foreach (var g in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (g != gameObject) Destroy(g); Destroy(gameObject); new GameObject("Game").AddComponent<Game>(); }
    }
}
