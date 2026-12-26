using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>État des commandes, rempli par l'écran tactile (ou clavier/souris sur ordinateur).</summary>
    public sealed class TouchState
    {
        public Vector2 Move, Look; public bool Run, Gas, Brake, Handbrake, Fire; public float Steer; bool jump, use, cam;
        public void Jump() => jump = true; public void Use() => use = true; public void Cam() => cam = true;
        public bool TakeJump() { bool v = jump; jump = false; return v; } public bool TakeUse() { bool v = use; use = false; return v; } public bool TakeCam() { bool v = cam; cam = false; return v; }
        public void Clear() { Move = Look = Vector2.Zero; Run = Gas = Brake = Handbrake = Fire = jump = use = cam = false; Steer = 0; }
    }

    /// <summary>Lecture et écriture des sauvegardes, préparées à la compilation : l'iPhone n'autorise pas la découverte des champs à l'exécution.</summary>
    [JsonSourceGenerationOptions(IncludeFields = true)]
    [JsonSerializable(typeof(SaveData))]
    [JsonSerializable(typeof(List<CitizenSave>))]
    public sealed partial class SaveJson : JsonSerializerContext { }

    /// <summary>Sauvegarde locale : écriture dans un fichier temporaire puis remplacement, avec copie de secours.</summary>
    public static class SaveFile
    {
        public static string Path = "user://save.json"; static string Backup => Path + ".bak";
        public static SaveData Load() => Read(Path) ?? Read(Backup) ?? Fresh(); /// <summary>Partie neuve, complète : les listes attendues ont déjà leur taille.</summary>
        public static SaveData Fresh() { var s = new SaveData(); s.Sanitize(); return s; }
        static SaveData Read(string p) { try { if (!FileAccess.FileExists(p)) return null; var d = JsonSerializer.Deserialize(FileAccess.GetFileAsString(p), SaveJson.Default.SaveData); return d != null && d.Sanitize() ? d : null; } catch (Exception e) { GD.PushWarning("Sauvegarde illisible : " + e.Message); return null; } }
        // La vie des habitants est volumineuse : fichier à part, écrit en arrière-plan pour ne pas figer l'image.
        static string LivesPath => Path + ".lives4"; static System.Threading.Tasks.Task writing;
        public static List<CitizenSave> LoadLives() { try { return FileAccess.FileExists(LivesPath) ? JsonSerializer.Deserialize(FileAccess.GetFileAsString(LivesPath), SaveJson.Default.ListCitizenSave) : null; } catch (Exception e) { GD.PushWarning("Vies illisibles : " + e.Message); return null; } }
        public static void WriteLives(List<CitizenSave> l)
        {
            if (writing is { IsCompleted: false }) return; string to = ProjectSettings.GlobalizePath(LivesPath); writing = System.Threading.Tasks.Task.Run(() => { try { System.IO.File.WriteAllText(to + ".tmp", JsonSerializer.Serialize(l, SaveJson.Default.ListCitizenSave)); System.IO.File.Move(to + ".tmp", to, true); } catch (Exception e) { Console.Error.WriteLine("Vies non sauvegardées : " + e.Message); } });
        }
        public static void Flush() => writing?.Wait(3000);
        public static bool Write(SaveData d)
        {
            try
            {
                string tmp = Path + ".tmp"; using (var f = FileAccess.Open(tmp, FileAccess.ModeFlags.Write)) { if (f == null) return false; f.StoreString(JsonSerializer.Serialize(d, SaveJson.Default.SaveData)); }
                if (FileAccess.FileExists(Path)) DirAccess.CopyAbsolute(Path, Backup); return DirAccess.RenameAbsolute(tmp, Path) == Error.Ok;
            }
            catch (Exception e) { GD.PushError("Sauvegarde impossible : " + e.Message); return false; }
        }
        public static void Erase() { foreach (var p in new[] { Path, Backup, LivesPath }) if (FileAccess.FileExists(p)) DirAccess.RemoveAbsolute(p); }
    }

    /// <summary>
    /// Filet de sécurité des graphismes : un petit fichier reste présent tant qu'un réglage n'a pas fait ses preuves. S'il est encore là au
    /// démarrage, le jeu s'est arrêté brutalement : on repart avec le réglage de repli qu'il contient. Quitter ou mettre en pause l'efface.
    /// </summary>
    public static class Trial
    {
        const string Path = "user://graphics.trial"; const float Proof = 120; static float left;
        public static bool Running => left > 0;
        public static void Begin(int fallback) { left = Proof; using var f = FileAccess.Open(Path, FileAccess.ModeFlags.Write); f?.StoreString(fallback.ToString()); }
        public static void Tick(float dt) { if (left > 0 && (left -= dt) <= 0) End(); }
        public static void End() { left = 0; if (FileAccess.FileExists(Path)) DirAccess.RemoveAbsolute(Path); }
        /// <summary>Niveau de repli si la dernière partie a planté, sinon -1.</summary>
        public static int Failed() => !FileAccess.FileExists(Path) ? -1 : int.TryParse(FileAccess.GetFileAsString(Path), out int q) ? Mathf.Clamp(q, 0, 3) : 0;
    }

    public sealed partial class FollowCamera : Camera3D
    {
        public float Yaw, Pitch = 14; public bool Interior; /* tenue par un autre écran (atelier, dialogue) */ public bool Held; float dist = 4, idle, arm, lead, tilt, give, ride, buzz, bumps, swing, shake, backing, high = 12, acro; Vector3 pivot, pace; Quaternion chase = Quaternion.Identity;
        /// <summary>Vue hors de l'habitacle : 0 derrière, 1 de loin, 2 au ras de la route. La vue de l'habitacle est à part (Interior).</summary>
        public int View;
        /// <summary>Le bouton de vue : derrière, habitacle, de loin, pare-chocs, puis derrière à nouveau. Renvoie le nom de la nouvelle vue.</summary>
        public string Cycle(bool air) { if (Interior) { Interior = false; View = 1; } else if (View == 0) Interior = true; else View = View == 1 && !air ? 2 : 0; return Interior ? "Cockpit view" : View == 0 ? "Chase view" : View == 1 ? "Far view" : "Bumper view"; }
        public static FollowCamera Create(Node p) { var c = new FollowCamera { Name = "Camera", Near = .12f, Fov = 62, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }; p.AddChild(c); c.MakeCurrent(); return c; }
        /// <summary>Ce que la caméra ressent en voiture : elle regarde dans le virage, recule à l'accélération, penche à peine, amortit les bosses et vibre à grande vitesse ou dans la terre.</summary>
        void Drive(Vehicle v, Vector3 at, float dt)
        {
            bool road = v != null && !v.IsAir && !v.IsBoat && dt > 0; float speed = road ? v.Speed : 0; if (v == null || v.IsAir || Mathf.Abs(ride - at.Y) > 1.2f) ride = at.Y; else ride = Mathf.Lerp(ride, at.Y, U.Exp(v.IsBoat ? 6 : 13, dt));
            // Un choc : la vitesse change d'un coup, la caméra le ressent.
            var now = road ? v.LinearVelocity : Vector3.Zero; float blow = road ? (now - pace).Length() : 0; pace = now; if (blow > 4 && blow < 45) shake = Mathf.Max(shake, Mathf.Min(1, (blow - 4) / 14)); shake = Mathf.MoveToward(shake, 0, dt * 2.2f);
            lead = Mathf.Lerp(lead, road && v.Forward > 6 ? Mathf.Clamp(Mathf.RadToDeg(v.Across / Mathf.Max(8, speed)) * .32f, -11, 11) : 0, U.Exp(3.2f, dt)); tilt = Mathf.Lerp(tilt, road ? -Mathf.DegToRad(Mathf.Clamp(v.Across * .13f, -1.8f, 1.8f)) : 0, U.Exp(4, dt)); give = Mathf.Lerp(give, road ? Mathf.Clamp(v.Along * .07f, -.5f, .75f) : 0, U.Exp(3.5f, dt));
            float rough = !road ? 0 : v.Dusty ? Mathf.Clamp(speed / 22, 0, 1) * .022f : Mathf.Clamp((speed - 34) / 40, 0, 1) * .014f; bumps = Mathf.Lerp(bumps, rough, U.Exp(5, dt)); buzz = Mathf.PosMod(buzz + dt * (22 + speed * .5f), Mathf.Tau * 10); swing = Mathf.Lerp(swing, road ? v.Skate * Mathf.Clamp(v.SlipAngle / 40, -1, 1) : 0, U.Exp(4, dt)); /* en glisse : champ plus large, caméra décalée vers l'extérieur */ if (road && v.Kick > .3f) buzz += .4f;
        }
        public void Snap(Player p) { pivot = p.GlobalPosition + Vector3.Up * 1.6f; Yaw = p.Heading; shake = backing = 0; pace = p.Car?.LinearVelocity ?? Vector3.Zero; }
        public void Tick(Player p, Vector2 look, float sens, float dt)
        {
            if (Held) return; Yaw += look.X * .16f * sens; Pitch = Mathf.Clamp(Pitch + look.Y * .12f * sens, -25, 70); idle = look.LengthSquared() > .01f ? 0 : idle + dt; var v = p.Aboard; var body = v != null ? v.GetGlobalTransformInterpolated() : p.GetGlobalTransformInterpolated(); float head = U.Yaw(body.Basis); bool over = Game.I.Ending != Game.Fate.None; if (over) { Yaw += dt * 7; Pitch = Mathf.Lerp(Pitch, 30, U.Exp(1.2f, dt)); idle = 0; }
            if (p.Car != null && Interior)
            {
                Drive(v, body.Origin, dt); if (idle > 1.2f) { Yaw = U.LerpAngle(Yaw, head + lead * .8f, U.Exp(4, dt)); /* le regard part vers la sortie du virage */ Pitch = Mathf.Lerp(Pitch, v.IsAir ? 0 : 4, dt * 3); } if (v.Wild) Yaw = head; float rel = Mathf.Clamp(U.Delta(head, Yaw), -130, 130); Yaw = head + rel; GlobalTransform = new Transform3D(body.Basis.Orthonormalized() * U.Eul(Pitch - 2 + Mathf.Sin(buzz * 9) * shake * 1.6f, rel), body * v.Eye.Position + Vector3.Up * (Mathf.Sin(buzz * 2.3f + 1) * bumps * .4f)); Fov = Mathf.Lerp(Fov, 70 + Mathf.Clamp(v.Speed * .2f, 0, 11), U.Exp(4, dt)); p.Look.Visible = false; return;
            }
            p.Look.Visible = true; Drive(v, body.Origin, dt); backing = v != null && !v.IsAir && v.Forward < -3 ? backing + dt : 0;
            // La hauteur que le joueur a choisie en glissant le doigt est gardée.
            if (v != null && !v.IsAir && Mathf.Abs(look.Y) > .01f) high = Mathf.Clamp(Pitch, 2, 35);
            if (p.Car != null && View == 2 && !v.IsAir && !over && idle > .8f)
            {
                // Au ras de la route, devant le pare-chocs : la caméra suit le nez de la voiture.
                Yaw = head + (backing > .8f ? 180 : lead * .5f); var nose = backing > .8f ? v.Spec.Length * .52f : -v.Spec.Length * .52f; var eye = body * new Vector3(0, Mathf.Clamp(v.Spec.Height * .55f, .65f, 1.5f), nose); eye.Y = Mathf.Max(eye.Y, U.GroundY(eye) + .35f); var basis = body.Basis.Orthonormalized() * U.Eul(1 + Mathf.Sin(buzz * 9) * shake * 1.6f, backing > .8f ? 180 : lead * .5f); GlobalTransform = new Transform3D(basis, eye + Vector3.Up * (Mathf.Sin(buzz * 2.3f + 1) * bumps)); Fov = Mathf.Lerp(Fov, 68 + Mathf.Clamp(v.Speed * .3f, 0, 17), U.Exp(4, dt)); return;
            }
            if (v != null && idle > 1.6f && (Mathf.Abs(v.Forward) > 3 || v.IsAir && v.Speed > 3))
            {
                bool fly = v.IsAir && !v.Landed; float way = head; if (!v.IsAir && !v.IsBoat && v.Forward > 6) way = U.LerpAngle(head, U.Yaw(U.P(v.LinearVelocity)), .45f) + lead; /* en dérapage, on regarde où l'on va ; en virage, vers la sortie */
                // Le retour derrière commence doucement. Il faut reculer un moment pour que la caméra se retourne : une manœuvre ne la fait pas basculer.
                float soft = Mathf.SmoothStep(1.6f, 2.6f, idle); Yaw = U.LerpAngle(Yaw, way + (backing > .8f ? 180 : 0), U.Exp((fly ? 3.6f : 2.4f + Mathf.Clamp(v.Speed * .06f, 0, 2.2f)) * soft, dt));
                // En côte la caméra se relève pour voir le haut, en descente elle plonge.
                float slope = Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(-body.Basis.Z.Y, -1, 1))) * (v.Forward < 0 ? -1 : 1); Pitch = Mathf.Lerp(Pitch, fly && !v.Spec.Heli ? 7 - slope * .8f : v.IsAir || v.IsBoat ? 12 : Mathf.Clamp(high - slope * .7f, -8, 40), U.Exp(2 * soft, dt));
            }
            var guns = Game.I.Guns; arm = Mathf.MoveToward(arm, v != null || guns == null || !guns.Drawn ? 0 : guns.Zoom ? 1 : .45f, dt * 4); bool sail = v == null && Game.I.Player.Canopy; float want = sail ? 13 : v == null ? Mathf.Lerp(3.9f, 1.55f, arm) : (v.Spec.Length * 1.05f + 2.6f) * (View == 1 ? 1.65f : 1) + Mathf.Clamp(v.Speed * .035f, 0, 2) + give; if (over) want += 2.4f; var focus = body.Origin + Vector3.Up * (v != null ? v.Spec.Height + .35f : sail ? 3.4f : over && p.Out ? .6f : p.Flung ? .9f : p.Under ? .7f : 1.6f); if (v != null && !v.IsAir) focus = new Vector3(focus.X, ride + v.Spec.Height + .35f, focus.Z); pivot = v != null ? focus : pivot.Lerp(focus, U.Exp(16, dt)); var rot = U.Eul(Pitch, Yaw);
            // Voltige : la caméra bascule avec l'avion, puis revient à l'horizon.
            bool wild = v != null && v.IsAir && v.Wild; var aim = body.Basis.Orthonormalized().GetRotationQuaternion() * new Quaternion(Vector3.Right, -.12f); chase = acro < .01f ? aim : chase.Slerp(aim, U.Exp(5.5f, dt)).Normalized(); acro = Mathf.MoveToward(acro, wild && idle > .6f && !over ? 1 : 0, dt * 1.6f); if (acro > 0) { rot = new Basis(rot.GetRotationQuaternion().Slerp(chase, Mathf.SmoothStep(0, 1, acro))); if (wild) Yaw = U.LerpAngle(Yaw, head, U.Exp(2, dt)); }
            var back = rot.Z; var pivot2 = pivot; if (arm > 0) { float off = Mathf.Lerp(0, .62f, Mathf.Min(1, arm * 1.5f)); if (U.Ray(p, pivot, pivot + rot.X * (off + .2f), U.World, out var wall)) off = Mathf.Max(0, pivot.DistanceTo(wall) - .2f); pivot2 += rot.X * off; } 
            float free = U.Ray(p, pivot2, pivot2 + back * (want + .3f), U.World, out var hit) ? Mathf.Max(.4f, pivot2.DistanceTo(hit) - .3f) : want;
            // En véhicule, deux rayons de côté évitent de voir à travers un coin de mur.
            if (v != null) for (int side = -1; side <= 1; side += 2) if (U.Ray(p, pivot2, pivot2 + back * (want + .3f) + rot.X * (side * .45f), U.World, out var edge)) free = Mathf.Min(free, Mathf.Max(.4f, pivot2.DistanceTo(edge) - .3f));
            dist = free < dist ? free : Mathf.Lerp(dist, free, Mathf.Min(1, dt * (v != null ? 3 : 6)));
            // Serrée contre un mur, la caméra monte au lieu d'entrer dans la carrosserie.
            if (v != null && !v.IsAir) { rot = U.Eul(Mathf.Min(65, Pitch + Mathf.Clamp(1 - dist / want, 0, 1) * 30), Yaw); back = rot.Z; if (U.Ray(p, pivot2, pivot2 + back * dist, U.World, out var roof)) dist = Mathf.Max(.4f, pivot2.DistanceTo(roof) - .3f); } var at = pivot2 + back * dist + rot.X * (Mathf.Sin(buzz * 1.7f) * bumps - swing * .55f) + rot.Y * (Mathf.Sin(buzz * 2.3f + 1) * bumps) + (rot.X * Mathf.Sin(buzz * 11) + rot.Y * Mathf.Sin(buzz * 14)) * (shake * .16f); at.Y = Mathf.Max(at.Y, p.Under ? U.GroundY(at) + .25f : Mathf.Max(U.GroundY(at) + .25f, Map.WaterLevel(U.P(at)) + .3f)); if (p.Under) at.Y = Mathf.Min(at.Y, Map.WaterLevel(U.P(at)) - .25f); GlobalTransform = new Transform3D(rot * new Basis(Vector3.Back, tilt), at); Fov = Mathf.Lerp(Fov, v != null ? 60 + Mathf.Clamp(v.Speed * .34f, 0, 19) + Mathf.Abs(swing) * 6 : Mathf.Lerp(64, 50, arm), Mathf.Min(1, dt * 4));
        }
    }

    public sealed partial class Game : Node3D
    {
        public static Game I { get; private set; }
        public Soundscape Scape; public City City; public World3D World; public Env Env; public Finish Finish; public Player Player; public FollowCamera Cam; public Society Society; public Population Population; public Police Police; public LawSystem Law = new(); public Economy Economy; public SaveData Save; public GameClock Clock = new(); public WeatherSystem Weather; public Quality Quality = new(); public TouchState Input = new(); public MissionRunner Runner = new(); public List<Mission> Missions; public Hud Hud; public Birds Birds; public Boarding Boarding; public Guns Guns; public Garrison Garrison; public Racing Race; public Drifting Drift; public Kickabout Kickabout; public Interior Inn; public Heists Heists; public Online Online; public Fx Fx; readonly List<(float t, Action act, Node who)> later = new(); public Mission RandomEvent; public Favor Favor; Human passenger; Vehicle ferry;
        public double LightTime, StepMs, StepWorst; float autosave = 45, eventIn = 60, reckless; bool ready; int events; readonly Rng rng = new((int)(Time.GetTicksUsec() & 0xFFFF)); Node3D beacon, eventBeacon; readonly Dictionary<string, Node3D> starts = new(); readonly Dictionary<int, Node3D> markers = new();

        public override void _Ready() { I = this; GetTree().AutoAcceptQuit = false; GetTree().QuitOnGoBack = false; Boot(); }
        /// <summary>Construit la partie sans jamais figer l'écran : les calculs tournent à part, la pose se fait par petites étapes.</summary>
        async void Boot()
        {
            GetTree().Paused = true; GetViewport().Disable3D = true; /* pas ProcessMode.Disabled : Jolt donnerait des positions invalides aux corps créés ainsi */ var splash = Splash.Create(this); async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); bool Gone() => !IsInstanceValid(this) || !IsInsideTree();
            async Task<bool> Away(Task t) { while (!t.IsCompleted) { await Frame(); if (Gone()) return false; } if (t.IsFaulted) GD.PushError(t.Exception.InnerException?.ToString()); return !Gone(); }
            await Frame(); await Frame(); if (Gone()) return; Art.Init(); Save = SaveFile.Load(); Save.Me ??= Self.From(Save.Persona, Catalog.Outfit(Save.Outfit)); if (Save.Quality < 0) Save.Quality = Quality.Suggest(); int back = Trial.Failed(); if (back >= 0 && Save.Extra > 0) Save.Extra = 0; if (back >= 0) Save.View = 0; bool eased = back >= 0 && back < Save.Quality; if (eased) { Save.Quality = back; Save.GfxTop = Mathf.Max(1, back); } Trial.Begin(Mathf.Max(0, Save.Quality - 1)); splash.Show(.05f, "Mixing the paint"); await Frame(); if (Gone()) return; Art.SetRich(Save.Quality > 0); Economy = new Economy(Save); Clock.Day = Save.Day; Clock.Hour = Save.Hour; Weather = new WeatherSystem(Save.Day * 31 + 4);
            splash.Show(.15f, "Drawing the coastline"); if (!await Away(Task.Run(() => City = new City()))) return; Missions = Story.Build(City); World = World3D.Create(City); splash.Show(.3f, "Paving the streets"); var build = Task.Run(World.Reckon);
            if (!await Away(Task.Run(() =>
            {
                Society = new Society(City, Society.Size, 11); Society.Import(SaveFile.LoadLives()); for (int i = 0; i < Mathf.Min(Save.KnownIds.Count, Save.KnownOpinions.Count); i++) if (Save.KnownIds[i] >= 0 && Save.KnownIds[i] < Society.People.Count) Society.People[Save.KnownIds[i]].Relations[Citizen.PlayerId] = Mathf.Clamp(Save.KnownOpinions[i], -1, 1); Society.Start(Clock.Total);
            })) || !await Away(build)) return;
            Env = Env.Create(this); Finish = Finish.Create(this); AddChild(World); foreach (int n in World.Raise()) { splash.Show(.55f + .3f * n / World3D.Steps, n < 3 ? "Planting the trees" : "Raising the skyline"); await Frame(); if (Gone()) return; }
            splash.Show(.87f, "Waking everyone up"); await Frame(); if (Gone()) return; Cam = FollowCamera.Create(this); Player = Player.Create(this); Player.Health = Save.Health; Player.Look.WearMe(Save.Me); Police = Police.Create(this); Population = Population.Create(this); Mates = new Mates(this); Birds = Birds.Create(this); Inn = new Interior(this); Heists = new Heists(this); Boarding = new Boarding(this); Fx = Fx.Create(this); Guns = new Guns(this); Garrison = new Garrison(this); Race = new Racing(this); Ghost = new Ghost(this); Around = new Happenings(this); Visitors = new Invasion(this); Army = new Army(this); Angler = new Angler(this); Stadium = new Stadium(this); Neon = new NeonLife(this); Drift = new Drifting(this); Kickabout = Kickabout.Create(this); Online = Online.Create(this); var at = new P2(Save.X, Save.Z); Player.Teleport(U.V(at, U.GroundY(at) + .1f));
            splash.Show(.9f, "Parking the cars"); foreach (int _ in Vehicle.Warm(Population, Population.Common)) { await Frame(); if (Gone()) return; } while (World.Fill(at, 170)) { await Frame(); if (Gone()) return; }
            if (!await Away(Task.Run(Tidy))) return; Hud = Hud.Create(this); Pc = Pc.Create(this); Motors = Motors.Create(this); Scape = Soundscape.Create(this); Radio = Radio.Create(this); Pc.Window(Save); ApplySettings(); Player.Teleport(U.V(at, U.GroundY(at) + .1f)); Cam.View = Save.CamView; Cam.Snap(Player); BuildMarkers();
            Economy.MoneyChanged += (d, why) => { Hud.Toast((d > 0 ? "+$" : "-$") + Mathf.Abs(d) + "  " + why); if (d > 0) Sfx.Chime(); }; Law.Changed += OnLaw; Hud.Toast(Save.MissionsDone.Count == 0 ? "Welcome to Marlow Bay. Walk to the amber light to start your first job." : "Welcome back to Marlow Bay."); if (eased) Hud.Toast($"The game stopped suddenly last time. Graphics are now on {Quality.Names[Save.Quality]}."); GetTree().Paused = false; ready = true;
            if (Save.MissionsDone.Count > 0) Save.Made = true; bool trial = OS.GetCmdlineUserArgs().Any(a => a.StartsWith("--autotest") || a.StartsWith("--studio"));
            foreach (var arg in OS.GetCmdlineUserArgs()) if (arg == "--autotest") { Save.AutoGfx = false; Quality.Hold = DisplayServer.GetName() != "headless"; AddChild(new AutoTest()); } else if (arg.StartsWith("--studio=")) { Save.AutoGfx = false; Quality.Hold = DisplayServer.GetName() != "headless"; AddChild(new Studio()); }
            GetViewport().Disable3D = false; splash.Show(1, "Welcome"); for (int i = 0; i < (trial ? 4 : 12); i++) { await Frame(); if (Gone()) return; } /* quelques images de jeu avant la pause de l'accueil : le ciel, la lumière et les passants se mettent en place */ Pace.Loading = Time.GetTicksMsec() / 1000f; if (!trial) Hud.Title(); splash.QueueFree();
        }
        /// <summary>Vrai pendant un chargement : la ville n'est pas prête.</summary>
        public bool Busy => !ready;
        /// <summary>Réglage automatique : le plus beau niveau que le téléphone tient. Les menus et l'arrière-plan ne comptent pas.</summary>
        void Tune(float dt)
        {
            if (!Save.AutoGfx) return; if (Hud.MenuOpen || GetTree().Paused || dt > .5f) { Quality.Tuner.Rest(); return; } Quality.Tuner.Ceiling = Save.GfxTop; int to = Quality.Advise(dt); if (Save.GfxTop != Quality.Tuner.Ceiling) Save.GfxTop = Quality.Tuner.Ceiling; if (to != Save.Quality && !Trial.Running) SetQuality(to); else if (to < Save.Quality) SetQuality(to);
        }
        /// <summary>Choix du joueur : un niveau précis, ou -1 pour laisser le jeu chercher.</summary>
        public void PickQuality(int level, int extra = 0) { Save.AutoGfx = level < 0; Save.Extra = extra; Save.GfxTop = 3; Quality.Tuner.Rest(); SetQuality(level < 0 ? Mathf.Max(Save.Quality, Quality.Suggest()) : level); }
        /// <summary>Change le niveau de graphismes. Entrer dans Low ou en sortir change toutes les matières : la ville est alors refaite derrière l'écran de chargement.</summary>
        public void SetQuality(int level)
        {
            level = Mathf.Clamp(level, 0, 3); if (!ready) return; if (level == Save.Quality) { if (Quality.Extra != Save.Extra) { Trial.Begin(Save.Extra > 0 ? 3 : level); ApplySettings(); SaveNow(false); } return; } Trial.Begin(Mathf.Min(level, Save.Quality)); if (level > 0 == Art.Rich) { Save.Quality = level; ApplySettings(); SaveNow(false); } else Remodel(level);
        }
        /// <summary>Refait la ville sans figer l'écran ni garder l'ancienne en mémoire : on retire, on laisse le moteur libérer, puis on reconstruit par étapes.</summary>
        async void Remodel(int level)
        {
            async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); bool Gone() => !IsInstanceValid(this) || !IsInsideTree(); async Task<bool> Away(Task t) { while (!t.IsCompleted) { await Frame(); if (Gone()) return false; } if (t.IsFaulted) GD.PushError(t.Exception.InnerException?.ToString()); return !Gone(); }
            bool lobby = Hud.AtHome; Boarding.Finish(); SaveNow(false); ready = false; Hud.Close(); Input.Clear(); Hud.Visible = false; Hud.ProcessMode = ProcessModeEnum.Disabled; GetTree().Paused = true; GetViewport().Disable3D = true; var splash = Splash.Create(this); splash.Show(.05f, "Packing up the city"); await Frame(); await Frame(); if (Gone() || !await Away(World.Settle())) return;
            Around.Clear(); Visitors.Clear(); Army.Clear(); Angler.Clear(); Stadium.Leave(); Population.Emptying = true; World.Clear(); Population.Emptying = false; await Frame(); await Frame(); if (Gone() || !await Away(Task.Run(Tidy))) return; splash.Show(.2f, "Mixing the paint"); await Frame(); if (Gone()) return; Save.Quality = level; Art.SetRich(level > 0); splash.Show(.3f, "Paving the streets"); if (!await Away(Task.Run(World.Reckon))) return;
            foreach (int n in World.Raise()) { splash.Show(.35f + .4f * n / World3D.Steps, n < 3 ? "Planting the trees" : "Raising the skyline"); await Frame(); if (Gone()) return; }
            splash.Show(.8f, "Waking everyone up"); await Frame(); if (Gone()) return; Human.ForgetGuns(); Player.Look.Rearm(); Population.Redress(); Online.Redress(); Player.Look.WearMe(Save.Me); splash.Show(.88f, "Parking the cars"); foreach (int _ in Vehicle.Warm(Population, Population.Common)) { await Frame(); if (Gone()) return; } while (World.Fill(Player.Pos, 170)) { await Frame(); if (Gone()) return; }
            if (!await Away(Task.Run(Tidy))) return; ApplySettings(); Hud.ProcessMode = ProcessModeEnum.Always; Hud.Visible = true; GetTree().Paused = false; GetViewport().Disable3D = false; ready = true; SaveNow(false); Hud.Toast("Graphics: " + Quality.Title(Save)); splash.Show(1, "Welcome"); for (int i = 0; i < (lobby ? 12 : 4); i++) { await Frame(); if (Gone()) return; } if (lobby) Hud.Title(); splash.QueueFree();
        }
        /// <summary>Rend au système la mémoire de travail d'un chargement : plusieurs centaines de Mo, précieux sur téléphone.</summary>
        static void Tidy() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true); }
        public void ApplySettings() { Vehicle.Helped = Save.SteerHelp; Quality.Apply(Save.Quality, Save.Extra, Pc.Rate(Save), World, Env, Finish, Cam, GetViewport()); Quality.Reach(Save.View, World, Cam, Env); Quality.Share(Save.People, Save.Traffic); Sfx.Desk(); Sfx.Mix(Save); Hud?.Pad?.Fit(Save); }
        Node3D Pillar(int color, float r, float h) { var k = new MeshKit(); for (int i = 0; i < 10; i++) { float a = i * Mathf.Pi / 5; k.Tube(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), new Vector3(Mathf.Cos(a) * r, .5f, Mathf.Sin(a) * r), .06f, .06f, color, 4, true, true); } k.Loft(new Vector3(0, h, 0), Vector2.One * .05f, Vector2.One * .7f, .7f, Vector2.Zero, color, true); return k.Spawn("Marker", this, false); }
        void BuildMarkers()
        {
            beacon = Pillar(0x35D0BA, 3.2f, 3.4f); eventBeacon = Pillar(0xF4F0E0, 1.5f, 2.6f); beacon.Visible = eventBeacon.Visible = false; foreach (var m in Missions) { var g = Pillar(m.Kind == MissionKind.Main ? 0xFFB020 : m.Kind == MissionKind.Side ? 0x8FD14F : 0xFF6A3C, 1.5f, 2.6f); g.Position = U.V(m.Start, U.GroundY(m.Start)); starts[m.Id] = g; }
            { var m = Pillar(0x7F9A5A, 1.5f, 2.6f); m.Position = U.V(Service.Desk, U.GroundY(Service.Desk)); } foreach (var c in Racing.Courses) { var m = Pillar(0xE8E4DA, 1.5f, 2.6f); m.Position = U.V(c.Desk, U.GroundY(c.Desk)); }
            for (int i = 0; i < City.TideMarkers.Count; i++) if (!Save.Markers.Contains(i)) { var k = new MeshKit(); k.Loft(Vector3.Zero, Vector2.One * .05f, Vector2.One * .45f, .4f, Vector2.Zero, 0x3FE0E8, true); k.Loft(Vector3.Up * .4f, Vector2.One * .45f, Vector2.One * .02f, .5f, Vector2.Zero, 0x3FE0E8, true); var g = k.Spawn("Tide", this, false); var p = City.TideMarkers[i]; g.Position = U.V(p, U.GroundY(p) + .6f); g.VisibilityRangeEnd = 160; markers[i] = g; }
        }

        public override void _PhysicsProcess(double d)
        {
            if (!ready) return; long began = System.Diagnostics.Stopwatch.GetTimestamp(); float dt = (float)d; { long m0 = Meter.Go(); Hud.ReadInput(Input); Meter.End(Meter.Of.Input, m0); } int nights = Online.Hold && Online.On ? 0 : Clock.Advance(dt * GameClock.HoursPerSecond); LightTime += d; Seasons.Tick(Clock.Total); Slippery(dt); Weather.Tick(dt * GameClock.HoursPerSecond); if (nights > 0) Economy.CollectIncome(nights); Society.Raining = Weather.Current is MarlowBay.Core.Weather.Rain or MarlowBay.Core.Weather.Storm; { long m0 = Meter.Go(); Society.Tick(Clock.Total, 24); Meter.End(Meter.Of.Society, m0); }
            var v = Player.Car; if (Input.TakeCam() && v != null) { string view = Cam.Cycle(v.IsAir); v.SetInterior(Cam.Interior); Cam.Yaw = Player.Heading; Cam.Pitch = Cam.Interior ? 4 : 12; Save.CamView = Cam.View; Hud.Toast(view); }
            if (v != null)
            {
                bool back = Input.Brake && v.Forward < 1.5f; v.Throttle = Input.Gas ? 1 : back ? -.8f : 0; v.BrakeInput = Input.Brake && !back ? 1 : 0; v.Handbrake = Input.Handbrake; float turn = Mathf.Clamp(Input.Steer * Save.SteerSensitivity, -1, 1); v.Steer = turn * Mathf.Lerp(.4f, 1, Mathf.Abs(turn)); /* fin au centre, franc en butée */ if (v.IsAir) { v.Stick = Input.Move.Y; v.Lift = Input.Gas ? 1 : Input.Brake ? -1 : 0; v.Trigger = v.Spec.Armed && (Input.Fire || Input.Handbrake); if (v.Trigger) Guns.Cannon(v); }
                if (v.Punctured && v.Speed > 15) v.Throttle = Mathf.Min(v.Throttle, 0);
                if (Race.Hold || Duty is { Hold: true }) { v.Throttle = v.Steer = 0; v.BrakeInput = 1; v.Handbrake = false; }
                if (v.Speed > 24 && !Race.Active && Duty is not { Racing: true } && !Drift.Active && Police.SeesPlayer && Law.State == LawState.Clear && !v.IsBoat && !v.IsAir) { reckless += dt; if (reckless > 2.5f) { reckless = 0; Report(Crime.RecklessDriving, "Speeding past a patrol"); } } else reckless = Mathf.Max(0, reckless - dt);
            }
            for (int i = later.Count - 1; i >= 0; i--) { var (t, act, who) = later[i]; if ((t -= dt) > 0) { later[i] = (t, act, who); continue; } later.RemoveAt(i); if (IsInstanceValid(who)) act(); }
            Online.Tick(dt); Online.Trample(); Boarding.Tick(dt); Mates.Tick(dt); { long m0 = Meter.Go(); Angler.Tick(Input, dt); Stadium.Tick(Input, dt); Neon.Tick(dt); Guns.Tick(Input, dt); Meter.End(Meter.Of.Guns, m0); } { long m0 = Meter.Go(); Player.Tick(Input, Cam.Yaw, dt); Meter.End(Meter.Of.Player, m0); } long mw = Meter.Go(); World.Refresh(Online.Focus, LightTime, Player.Aboard is { IsAir: true } || Player.Falling ? Player.GlobalPosition.Y - U.GroundY(Player.GlobalPosition) : 0); Meter.End(Meter.Of.World, mw); { long m0 = Meter.Go(); Garrison.Tick(dt); Meter.End(Meter.Of.Garrison, m0); } Inn.Tick(dt); Heists.Tick(dt); Needs.Tick(Save, dt * GameClock.HoursPerSecond, Player.Car == null && Player.Speed > 4 ? 1 : 0); Economy.Interest(); Population.Tick(dt); { long m0 = Meter.Go(); Race.Tick(dt); Drift.Tick(dt); Kickabout.Tick(dt); Around.Tick(dt); Visitors.Tick(dt); Army.Tick(dt); Arrive(); Police.Tick(dt); Meter.End(Meter.Of.Police, m0); } if (Ending == Fate.None && Law.Tick(Present(dt), Player.Pos, Police.SeesPlayer, Police.Nearest, Player.Speed, v != null ? v.Id : -1) && !Police.Cuff()) Arrested(); if (Player.Health <= 0 && Ending == Fate.None) Collapse(); TickEnd(dt); Free(dt);
            { long m0 = Meter.Go(); TickMission(dt); TickEvents(dt); TickMarkers(); Meter.End(Meter.Of.Mission, m0); } if (Input.TakeUse()) Use(); if ((autosave -= dt) <= 0) SaveNow(false); double ms = System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds; StepMs += (ms - StepMs) * .02; StepWorst = Math.Max(StepWorst, ms);
        }
        public override void _Process(double d) { if (!ready) return; float dt = (float)d; Trial.Tick(dt); Quality.Tick(dt, GetViewport()); Tune(dt); { long m0 = Meter.Go(); Cam.Tick(Player, Input.Look, Save.LookSensitivity, dt); Meter.End(Meter.Of.Camera, m0); } Input.Look = Vector2.Zero; { long m0 = Meter.Go(); Env.Refresh(Clock, Weather, Cam.GlobalPosition, dt); Meter.End(Meter.Of.Env, m0); } Birds.Tick(dt, Player.GlobalPosition); }

        /// <summary>Fait quelque chose un peu plus tard, si l'objet concerné existe encore.</summary>
        public void Later(float s, Action act, Node who) => later.Add((s, act, who));

        // ---- Missions disponibles ----------------------------------------------
        public bool Available(Mission m) => !InOnlineLife && !Save.MissionsDone.Contains(m.Id) && (m.Requires == null || Save.MissionsDone.Contains(m.Requires));
        public Mission NextMain() { foreach (var m in Missions) if (m.Kind == MissionKind.Main && Available(m)) return m; return null; }

        // ---- Action contextuelle ---------------------------------------------
        public string Prompt()
        {
            if (Boarding.Active || Police.Cuffing || Player.Falling || Player.Flung || Ending != Fate.None) return ""; if (Duty != null && (Duty.Working || Duty.Prompt() != null)) return Duty.Working ? "" : Duty.Prompt(); if (Heists.Prompt() is { } look) return look; if (Angler.Prompt() is { } sea) return sea; if (Stadium.Prompt() is { } kick) return kick; if (Neon.Prompt() is { } stall) return stall; if (Kickabout.CanKick) return "KICK"; if (Inn.Active) return Inn.Prompt(); if (Player.Lift is { } lift) return lift.IsAir && lift.Alt > 16 ? "BAIL" : lift.Speed < 6 && (!lift.IsAir || lift.Alt < 1.5f) ? "EXIT" : ""; if (Player.Car is { IsAir: true } a) return a.Alt < 1.2f && a.Speed < 5 ? "EXIT" : a.Alt > 16 ? "BAIL" : ""; if (Race.Offer != null) return "RACE"; if (Drift.Offer) return "DRIFT"; if (Army.Offer) return "REPORT"; if (GaragePrompt() is { } keep) return keep; if (Player.Car != null) return MissionAt() != null ? "START" : ShopAt() is Lot g && g.Kind == LotKind.Garage ? "GARAGE" : Leaps ? "JUMP OUT" : "EXIT";
            if (NeedsTalk()) return "TALK"; if (Online.Offer().f != null) return "RIDE"; if (MissionAt() != null) return "START"; if (Inn.Hatch() != null) return "GO DOWN"; if (AtDoor() != null) return "ENTER"; if (Population.ClosestVehicle(Player.GlobalPosition, 2.6f) is { } near) return near.IsAir ? "FLY" : "DRIVE"; if (Mates.Near() != null) return "TALK"; if (Garrison.Supplies) return "TAKE"; if (Population.Closest(Player.Pos, 2.6f) != null) return "TALK"; var s = ShopAt(); return s != null ? "ENTER" : Police.CanYield ? "GIVE UP" : Angler.CanCast ? "FISH" : "";
        }
        bool Leaps => Player.Car is { IsAir: false, IsBoat: false } c && c.Speed >= Leap;
        bool NeedsTalk() => Runner.Active != null && Runner.Step.Kind == StepKind.Talk && P2.Distance(Player.Pos, Runner.Step.At) < Runner.Step.Radius;
        Mission MissionAt() { if (Runner.Active != null || Duty != null || Player.Speed > 4) return null; if (RandomEvent != null && P2.Distance(RandomEvent.Start, Player.Pos) < 6) return RandomEvent; foreach (var m in Missions) if (Available(m) && P2.Distance(m.Start, Player.Pos) < 6) return m; return null; }
        /// <summary>La porte passe avant le passant ou la voiture qui la gêne : toujours pendant un travail, sinon si elle est nettement plus près.</summary>
        Lot AtDoor()
        {
            var s = ShopAt(); if (s == null || Player.Car != null) return null; float d = P2.Distance(Player.Pos, s.Door); if (Duty != null) return d < 2.2f ? s : null;
            return d < 1.2f && !(Population.Closest(Player.Pos, 2.6f) is { } b && P2.Distance(b.Pos, Player.Pos) < d + .3f) ? s : null;
        }
        Lot ShopAt()
        {
            if (P2.Distance(City.Terminal.Door, Player.Pos) < 3.5f) return City.Terminal;
            foreach (var l in City.Lots) { if (l.Kind == LotKind.House && Home("flat") != l || l.Kind == LotKind.Villa && Home("villa") != l && Home("estate") != l || l.Kind == LotKind.Warehouse && Home("warehouse") != l || l.Kind == LotKind.Factory && Home("works") != l || l.Open || l.Kind is LotKind.Farm || l.Hall && Player.GlobalPosition.Y > l.Y + 4) continue; if (P2.Distance(l.Door, Player.Pos) < (l.Kind == LotKind.Garage && Player.Car != null ? 9 : 3) || l.Kind == LotKind.Garage && Player.Car != null && P2.Distance(l.Curb, Player.Pos) < 9) return l; } return null;
        }
        public Lot Home(string property) { var p = Catalog.Property(property); foreach (var l in City.Lots) if (l.Kind == p.Kind && l.District == p.District) return l; return null; }

        void Use()
        {
            if (Boarding.Active || Police.Cuffing || Player.Falling || Player.Flung || Ending != Fate.None) return; if (Duty != null && Duty.Prompt() != null) { Duty.Use(); return; } if (Heists.Prompt() is { } look) { if (look != "") Heists.Use(); return; } if (Angler.Prompt() != null && Angler.Use()) return; if (Stadium.Use() || Neon.Use()) return; if (Kickabout.CanKick) { Kickabout.Kick(); return; } if (Inn.Active) { Inn.Use(); return; } if (Player.Lift is { } lift) { if (lift.IsAir ? lift.Alt > 16 || lift.Alt < 1.5f && lift.Speed < 6 : lift.Speed < 6) Player.Hopoff(); else Hud.Toast(lift.IsAir ? "Too low to jump." : "Too fast to get out."); return; } if (Player.Car is { IsAir: true } a) { if (a.Alt < 1.2f && a.Speed < 5) { Cam.Interior = false; Boarding.Leave(); } else if (a.Alt > 16) BailOut(); else Hud.Toast("Land and stop first."); return; } if (NeedsTalk()) { Runner.TalkRequested = true; return; } if (Online.Offer() is { f: { } friend } seat) { Player.Hop(friend, seat.seat); Hud.Toast("Riding with " + friend.Title + "."); return; } var m = MissionAt(); if (m != null) { Hud.MissionCard(m, () => Begin(m)); return; }
            if (Race.Offer is { } track) { Hud.RaceMenu(track); return; } if (Drift.Offer) { Hud.DriftMenu(); return; } if (Army.Offer) { Hud.ArmyDesk(); return; } if (GarageHere() is { } keep) { UseGarage(keep); return; } var s = ShopAt(); if (Player.Car != null) { if (s != null && s.Kind == LotKind.Garage && Player.Speed < 3) { Hud.Shop(s); return; } if (Player.Speed < Leap) { Cam.Interior = false; Boarding.Leave(); } else if (!Leaps) Hud.Toast("Slow down first."); else JumpOut(); return; }
            if (Inn.Hatch() is { } hatch) { Inn.Down(hatch); return; } if (AtDoor() is { } door) { Visit(door); return; } var v = Population.ClosestVehicle(Player.GlobalPosition, 2.6f); if (v != null) { EnterCar(v); return; } if (Mates.Near() is { } pal) { Hud.Company(pal); return; } if (Garrison.Supplies) { Garrison.Take(); return; } var b = Population.Closest(Player.Pos, 2.6f); if (b != null) { b.Chat(Player.GlobalPosition); Hud.Talk(b.Who); return; } if (s != null) Visit(s); else if (Police.CanYield) Police.Yield(); else Angler.Cast();
        }
        /// <summary>Pousse la porte d'un lieu ; ceux qui n'ont pas d'intérieur, ou qui sont à vendre, gardent leur guichet.</summary>
        void Visit(Lot l) { bool mine = true; foreach (var p in Catalog.Properties) if (Home(p.Id) == l && l.Kind is LotKind.House or LotKind.Villa) mine = Save.Properties.Contains(p.Id); if (Doors.Opens(l.Kind) && mine) Inn.Enter(l); else Hud.Shop(l); }
        int lessons;
        void EnterCar(Vehicle v)
        {
            bool occupied = v.Driver != null || v.Rail != null || v.Manned, mine = v.Owned != null || v.Spec.Class == VehicleClass.Boat || Army.Cleared(v); var driver = v.Driver; if (occupied && v.Speed > 5) return; if (v.Fallen) v.Raise(); Population.Adopt(v); Online.Took(v); if (driver != null) driver.Embodied = true; v.Halt(); if (v.Spec.Class == VehicleClass.Police) Police.Lose(v); Boarding.Enter(v, driver); Hud.Toast(v.Spec.Name); if (v.IsAir && lessons++ < 4) Hud.Toast(v.Spec.Heli ? "UP climbs, DOWN descends. Push the stick to fly forward." : "Hold GAS to take off. Pull the stick back to climb, push it to dive."); if (v.Spec.Livery >= 0 && Garrison.Inside && !Army.Cleared(v)) Garrison.Provoke();
            if (driver != null) driver.Remember(MemoryKind.Hurt, Citizen.PlayerId, Clock.Total); if (v.Club) { if (!v.IsAir) Hud.Toast("Club car. It's free: go and slide."); return; } if (mine) return; if (v.IsAir) Report(Crime.AircraftTheft, "Aircraft stolen", Garrison.Inside); else if (occupied) Report(Crime.CarTheft, "Vehicle taken from its driver"); else if (Police.SeesPlayer || v.Spec.Class == VehicleClass.Police) Report(Crime.CarTheft, "Vehicle theft");
            else if (rng.Chance(.35f)) Report(Crime.CarTheft, "Someone's car is missing");
        }

        // ---- Police -----------------------------------------------------------
        public void Report(Crime c, string text, bool seen = false)
        {
            if (Police.Cuffing || Ending != Fate.None || c == Crime.Shooting && (Visitors.On != Invasion.Stage.None || Army.On)) return; bool cop = seen || Police.SeesPlayer || Population.OfficerSees(Player.GlobalPosition); if (c != Crime.RecklessDriving) { Society.Alarm(Player.Pos, 25); string where = City.PlaceName(Player.Pos), c2 = Guns.Hot > 0 ? "They fought the constables in " : "They rammed a patrol car in "; Society.PlayerDeed(c switch { Crime.CarTheft => "They stole a car in ", Crime.HitPedestrian => "They ran somebody over in ", Crime.RammedPolice => c2, Crime.Shooting => "They fired a gun in ", Crime.ArmedAssault => "They shot at people in ", Crime.Trespass => "They broke into ", Crime.AircraftTheft => "They stole an aircraft in ", _ => "They caused trouble in " } + where + ".", c is Crime.HitPedestrian or Crime.ArmedAssault ? -.6f : -.35f, Player.Pos, 40); }
            Present(0); int callers = Society.Witness(Player.Pos, 40, MemoryKind.SawCrime, Clock.Total); Law.Report(c, Player.Pos, cop, callers, (Player.Car ?? Boarding.Car)?.Id ?? -1); if (c != Crime.RecklessDriving) Population.Panic(Player.GlobalPosition, 25, 6); Hud.Toast(text);
        }
        void OnLaw(LawState s) { if (s == LawState.Clear && (Law.Caught || Ending != Fate.None)) return; if (s == LawState.Stop) Hud.Toast("A patrol wants you to pull over."); else if (s == LawState.Pursuit) Hud.Toast("Constables are after you!"); else if (s == LawState.Searching) Hud.Toast("They lost sight of you. Stay hidden."); else if (s == LawState.Investigating) Hud.Toast("Constables are investigating nearby."); else Hud.Toast("The heat is off."); }
        public void PedestrianHit(Body b, Vehicle v) { b.Who.Remember(MemoryKind.Hurt, Citizen.PlayerId, Clock.Total); b.KnockDown(); b.Strike(v); Sfx.Crash(b.GlobalPosition, .4f); Report(Crime.HitPedestrian, b.Who.Name + " was knocked down"); }
        public void OnCrash(Vehicle v, Vehicle o, float hit)
        {
            if (!v.PlayerDriven) return; Drift.Crash(hit); if (hit > 3) Player.Look.Flinch(v.Forward < 0 ? v.GlobalBasis.Z : -v.GlobalBasis.Z, Mathf.Min(1.6f, hit * .09f)); if (Race.Active) hit *= .7f; if (hit > 16) Player.Hurt(Mathf.Min(45, (hit - 16) * (v.Spec.Class == VehicleClass.Motorcycle ? 2.2f : .8f))); if (o == null) return; if (o.Driver != null) o.Driver.Remember(MemoryKind.Hurt, Citizen.PlayerId, Clock.Total); if (hit < 5) return; if (Race.Active) return; if (hit > 8) Population.Attract(v.GlobalPosition, 2, 9); bool cop = o.Spec.Class == VehicleClass.Police; if (cop || Police.SeesPlayer) Report(cop ? Crime.RammedPolice : Crime.PropertyDamage, cop ? "You rammed a patrol car" : "Traffic collision");
        }

        // ---- Missions ---------------------------------------------------------
        public void Take(Mission m) => Begin(m);
        /// <summary>Contrat en cours (braquage, partie en ligne) et point à rejoindre, contrat ou mission.</summary>
        public NeonLife Neon; public Duty Duty; public Ghost Ghost; public Happenings Around; public Invasion Visitors; public Angler Angler; public Stadium Stadium; public Pc Pc; public Motors Motors; public Radio Radio; public int[] LastWish = new int[2]; public P2? Aim => Duty != null ? Duty.Aim : Stadium?.Aim ?? Runner.Target ?? Around?.Aim ?? Visitors?.Aim ?? Pin; public bool Engaged => Duty != null || Runner.Active != null;
        void Begin(Mission m) { Runner.Begin(m); if (Favor != null && m == Favor.Job) Favor.Who.Hold = Favor.Kind == FavorKind.Ride ? 2 : 0; if (m == RandomEvent) eventBeacon.Visible = false; Hud.Banner(m.Title); StepStarted(); }
        void StepStarted() { var s = Runner.Step; if (s.RaisesHeat) Law.Report(Crime.EscapedArrest, Player.Pos, true, 0, Player.Car != null ? Player.Car.Id : -1); }
        void TickMission(float dt)
        {
            if (Runner.Active != null)
            {
                var v = Player.Car; var step = Runner.Step; if (Favor is { Kind: FavorKind.Thief } th && Runner.Active == th.Job) step.At = th.Other.Position; Ferry(v); var r = Runner.Tick(dt, new PlayerState { Pos = Player.Pos, InVehicle = v != null, Class = v != null ? v.Spec.Class : default, VehicleHealth = v != null ? v.Health : 100, Heat = Law.Heat, Down = false, Foes = Army.On ? Army.Left : 0, Aloft = v is { IsAir: true } && !v.Landed });
                if (r == MissionEvent.StepDone || r == MissionEvent.Gate || r == MissionEvent.Completed) { Sfx.Chime(); if (r != MissionEvent.Gate && step.Line != "") Hud.Say(step.Line); }
                if (r == MissionEvent.StepDone) StepStarted(); else if (r == MissionEvent.Completed) EndMission(true, ""); else if (r == MissionEvent.Failed) EndMission(false, Runner.FailReason);
            }
            var t = Runner.Target; beacon.Visible = t != null; if (t != null) { beacon.Position = U.V(t.Value, Mathf.Max(U.GroundY(t.Value), City.SeaLevel)); beacon.RotateY(-dt * .7f); }
            foreach (var m in Missions) starts[m.Id].Visible = Runner.Active == null && Available(m) && P2.Distance(m.Start, Player.Pos) < 220;
        }
        void EndMission(bool win, string why)
        {
            var m = Runner.Active; Runner.Cancel(); if (m == RandomEvent) { RandomEvent = null; eventIn = InCab ? 6 : 45; } if (Favor != null && m == Favor.Job) { Ferry(null); Society.Settle(Favor, win); if (win) Hud.Say(Favor.Who.First + ": \"" + (Favor.Kind == FavorKind.Ride ? "You're a lifesaver. Thank you!" : Favor.Kind == FavorKind.Thief ? "I can't believe it. My money!" : "I won't forget this.") + "\""); Favor = null; }
            if (m == Army.Errand) { Army.Finished(win, why); return; } if (m == Heists.Errand) { if (win) Heists.Finished(m); else Hud.Banner("Job failed. " + why); return; } if (win) { if (m.Kind != MissionKind.Event) Save.MissionsDone.Add(m.Id); Economy.Earn(m.Reward, m.Title); Hud.Banner("Job done: " + m.Title); if (m.Kind == MissionKind.Side) { var b = Population.Closest(Player.Pos, 25); if (b != null) b.Who.Remember(MemoryKind.Helped, Citizen.PlayerId, Clock.Total); } SaveNow(false); }
            else Hud.Banner("Job failed. " + why);
        }
        public void Quit() => Duty?.Leave("You walked away.");
        public void CancelMission() { if (Runner.Active != null) EndMission(false, "You walked away."); }
        bool InCab => Player.Car != null && Player.Car.Spec.Id == "cab";
        /// <summary>Montre le passager assis à droite du conducteur.</summary>
        void Ferry(Vehicle v)
        {
            bool aboard = v != null && Favor is { Kind: FavorKind.Ride } && Favor.Who.Hold == 2; if (aboard && ferry == v && passenger != null) return; if (passenger != null && IsInstanceValid(passenger)) passenger.QueueFree(); passenger = null; ferry = null; if (!aboard) return;
            ferry = v; passenger = Human.Create(v.Seat); passenger.Wear(Favor.Who); passenger.Scale = Vector3.One; passenger.Pose = Pose.Sit; bool behind = v.Spec.Class is VehicleClass.Motorcycle or VehicleClass.Bus; passenger.Grip = v.Legs(0); passenger.Position = behind ? new Vector3(0, .05f, .6f) : new Vector3(-v.Seat.Position.X * 2 + (v.Seat.Position.X == 0 ? .5f : 0), 0, 0);
        }
        void Forget() { if (Favor != null) Favor.Who.Hold = 0; Favor = null; RandomEvent = null; eventBeacon.Visible = false; }
        void TickEvents(float dt)
        {
            if (Favor != null && Runner.Active != RandomEvent && (Favor.Who.Fear > .5f || Favor.Who.Injury > .6f)) { Forget(); eventIn = 30; return; }
            if (RandomEvent != null) { bool idle = Runner.Active != RandomEvent; eventBeacon.Visible = idle && Runner.Active == null; if (idle && P2.Distance(RandomEvent.Start, Player.Pos) > 260) { Forget(); eventIn = 15; } return; }
            if (InOnlineLife || Engaged || (eventIn -= dt * (InCab ? 5 : 1)) > 0) return; eventIn = 30; Favor = Society.FindFavor(Player.Pos, InCab); RandomEvent = Favor?.Job ?? (InCab ? null : Story.RandomEvent(City, Player.Pos, rng, events++)); if (RandomEvent == null) return; if (InCab) RandomEvent.Reward = RandomEvent.Reward * 3 / 2; eventBeacon.Position = U.V(RandomEvent.Start, U.GroundY(RandomEvent.Start)); Hud.Toast(Favor != null ? Favor.Who.Name + (InCab ? " is waving for a cab (white light)." : " needs a hand (white light).") : "Someone nearby needs a hand (white light).");
        }
        void TickMarkers()
        {
            int got = -1; foreach (var kv in markers) { kv.Value.RotateY(-.02f); if (P2.Distance(U.P(kv.Value.Position), Player.Pos) < 2.4f) got = kv.Key; } if (got < 0 || InOnlineLife) return;
            markers[got].QueueFree(); markers.Remove(got); Save.Markers.Add(got); Economy.Earn(Save.Markers.Count == City.TideMarkers.Count ? 10000 : 250, "Tide marker " + Save.Markers.Count + "/" + City.TideMarkers.Count);
        }

        /// <summary>Place libre le long du trottoir devant un lieu ; à défaut, la file devant la porte.</summary>
        (P2, float) Bay(Lot l)
        {
            Berth? best = null; float bd = 45; foreach (var b in City.Blocks) if (Mathf.Abs(b.Center.X - l.Curb.X) < 125 && Mathf.Abs(b.Center.Z - l.Curb.Z) < 125) foreach (var q in b.Berths) { float d = P2.Distance(q.Pos, l.Curb); if (d >= bd) continue; bool free = true; foreach (var v in Population.All) if (P2.Distance(v.Pos, q.Pos) < 5.5f) { free = false; break; } if (free) { bd = d; best = q; } }
            return best is { } k ? (k.Pos, U.Yaw(k.Dir)) : (l.Stop, U.Yaw(l.Road.Dir(l.S) * l.Side));
        }

        // ---- Garage -----------------------------------------------------------
        public void Retrieve(OwnedVehicle o, Lot at0 = null)
        {
            o.Garage = null;
            foreach (var v in Population.All) if (v.Owned == o) { if (v == Player.Car) return; Population.Loose.Remove(v); v.QueueFree(); break; }
            var spec = Catalog.Vehicle(o.Id); P2 at; float yaw = 90; if (spec.Class == VehicleClass.Boat) { at = City.BoatDocks[0] + City.Docks[0].Dir * 9; yaw = U.Yaw(City.Docks[0].Dir); Hud.Toast("Your boat is waiting at the harbor dock."); } else if (spec.Flies) { (at, yaw) = Hangar(spec); Hud.Toast("Your " + spec.Name + " is waiting at Gannet Airfield."); } else { var l = at0 ?? City.Nearest(LotKind.Garage, Player.Pos); var d = City.Nearest(LotKind.Dealership, Player.Pos); if (at0 == null && P2.Distance(d.Door, Player.Pos) < P2.Distance(l.Door, Player.Pos)) l = d; (at, yaw) = Bay(l); Hud.Toast("Your " + spec.Name + " is at the curb."); }
            var n = Vehicle.Create(Population, spec, o.Paint, U.V(at, spec.Class == VehicleClass.Boat ? City.SeaLevel + .1f : U.GroundY(at) + .1f), yaw); n.Owned = o; if (o.Parts != null) n.Fit(o.Parts); n.BrakeInput = 1; n.Crashed = OnCrash; Population.Loose.Add(n);
        }

        /// <summary>Course en taxi vers un autre quartier : le temps passe, le monde continue.</summary>
        public void CabTo(Lot l)
        {
float far = P2.Distance(l.Curb, Player.Pos); if (!Economy.Spend(Fare(far), "Cab fare")) { Hud.Toast("You can't afford that."); return; } Ride(l.Curb, far); Hud.Fade(City.DistrictName(l.District));
        }

        /// <summary>Retrouve un ami : on arrive à côté de lui, sans frais ni temps perdu.</summary>
        public void Visit(Vector3 at, string who)
        {
            Boarding.Clear(); if (Player.Lift != null) Player.Hopoff(); if (Player.Car != null) Player.Exit(); Cam.Interior = false; var p = U.P(at); World.LoadAround(p, 150); Player.Teleport(U.V(p, U.GroundY(p, at.Y + 1) + .1f)); Cam.Snap(Player); Hud.Fade("With " + who);
        }

        public bool SaveNow(bool tell)
        {
            autosave = 45; Save.X = Inn.Street.X; Save.Z = Inn.Street.Z; Save.Health = Player.Health > 0 ? Player.Health : 100; Save.Day = Clock.Day; Save.Hour = Clock.Hour; Save.KnownIds.Clear(); Save.KnownOpinions.Clear(); foreach (var c in Society.People) if (c.Relations.TryGetValue(Citizen.PlayerId, out float o)) { Save.KnownIds.Add(c.Id); Save.KnownOpinions.Add(o); }
            if (!InOnlineLife) SaveFile.WriteLives(Society.Export()); bool ok = SaveFile.Write(Save); if (tell || !ok) Hud.Toast(ok ? "Game saved." : "Could not save the game."); return ok;
        }
        public override void _Notification(int what)
        {
            if (what == NotificationOsMemoryWarning) Quality.Tuner.Alarm = true;
            if (what == NotificationApplicationPaused || what == NotificationWMCloseRequest) Trial.End();
            if (what == NotificationApplicationPaused && ready) { SaveNow(false); SaveFile.Flush(); } else if (what == NotificationWMCloseRequest) { if (ready) SaveNow(false); SaveFile.Flush(); GetTree().Quit(); } else if (what == NotificationWMGoBackRequest && ready) Hud.PauseMenu();
        }
        public override void _ExitTree() { if (I == this) I = null; }
        public void NewGame() { Online.Leave(null); profile = null; ready = false; SaveFile.Flush(); SaveFile.Erase(); Ghost.Erase(); SaveFile.Write(new SaveData { Quality = Save.Quality, AutoGfx = Save.AutoGfx, GfxTop = Save.GfxTop, Extra = Save.Extra, Full = Save.Full, Keys = Save.Keys, Fps60 = Save.Fps60, Rate = Save.Rate, Gauge = Save.Gauge, PadSize = Save.PadSize, PadInk = Save.PadInk, Lefty = Save.Lefty, Pads = Save.Pads, Volume = Save.Volume, VolMusic = Save.VolMusic, VolEngine = Save.VolEngine, VolRain = Save.VolRain, VolFx = Save.VolFx, Radio = Save.Radio, People = Save.People, View = Save.View, Traffic = Save.Traffic, LookSensitivity = Save.LookSensitivity, SteerSensitivity = Save.SteerSensitivity, Wheel = Save.Wheel, SteerHelp = Save.SteerHelp, Nick = Save.Nick, Persona = Save.Persona, Server = Save.Server }); Trial.End(); GetTree().Paused = false; GetTree().ReloadCurrentScene(); }
    }
}
