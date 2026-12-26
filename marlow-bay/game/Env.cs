using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Soleil, ciel, brouillard, pluie, éclairs.</summary>
    public sealed partial class Env : Node3D
    {
        public DirectionalLight3D Sun; public Godot.Environment E; ProceduralSkyMaterial sky; ShaderMaterial heaven; float wait; bool rich; Vector2 drift; CpuParticles3D rain, flakes; AudioStreamPlayer rainSound, sea, swell; float flash, flashWait = 9; readonly Random rnd = new();
        public static Env Create(Node parent)
        {
            var e = new Env { Name = "Environment", PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }; parent.AddChild(e); e.Sun = new DirectionalLight3D { ShadowEnabled = true, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, ShadowBias = .1f, ShadowNormalBias = 2.2f }; e.AddChild(e.Sun);
            e.sky = new ProceduralSkyMaterial { SunAngleMax = 6, SunCurve = .12f }; e.E = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = e.sky, RadianceSize = Sky.RadianceSizeEnum.Size64 }, AmbientLightSource = Godot.Environment.AmbientSource.Color, TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6, TonemapExposure = .66f, FogEnabled = true, FogMode = Godot.Environment.FogModeEnum.Exponential, FogSkyAffect = 0, ReflectedLightSource = Godot.Environment.ReflectionSource.Sky }; e.AddChild(new WorldEnvironment { Environment = e.E });
            e.rain = new CpuParticles3D { Emitting = false, Amount = 500, Lifetime = .7, LocalCoords = false, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(14, 1, 14), Direction = Vector3.Down, Spread = 2, InitialVelocityMin = 22, InitialVelocityMax = 26, Gravity = Vector3.Zero, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Mesh = new BoxMesh { Size = new Vector3(.012f, .7f, .012f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(.8f, .88f, .95f, .35f) } } }; e.AddChild(e.rain);
            e.flakes = new CpuParticles3D { Emitting = false, Amount = 420, Lifetime = 4.5, LocalCoords = false, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(13, 2, 13), Direction = new Vector3(.25f, -1, .1f), Spread = 16, InitialVelocityMin = 1.7f, InitialVelocityMax = 2.9f, Gravity = Vector3.Zero, ScaleAmountMin = .6f, ScaleAmountMax = 1.4f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Mesh = new QuadMesh { Size = new Vector2(.05f, .05f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(.95f, .97f, 1, .8f) } } }; e.AddChild(e.flakes);
            e.rainSound = Sfx.Loop(e, Sfx.Rain, Sfx.Ambience); var surf = Sfx.Real("sea", () => Sfx.Noise(.04f)); e.sea = Sfx.Loop(e, surf, Sfx.Ambience); /* la même houle, plus lente et décalée : les vagues ne se répètent jamais pareil */ e.swell = Sfx.Loop(e, surf, Sfx.Ambience); e.swell.PitchScale = .83f; e.swell.Seek(11); return e;
        }
        Room indoor; float hush = 1; /* la neige tombe sans bruit */ public bool Snowing => flakes.Emitting;
        /// <summary>À l'intérieur : plus de soleil ni de pluie, la lumière de la pièce ; null rend le ciel.</summary>
        public void Inside(Room r) { indoor = r; if (r == null) { E.AmbientLightEnergy = 1; E.FogEnabled = true; Sun.Visible = true; E.BackgroundMode = Godot.Environment.BGMode.Sky; Dress(); return; } Sun.Visible = false; E.FogEnabled = false; E.AmbientLightSource = Godot.Environment.AmbientSource.Color; E.AmbientLightSkyContribution = 0; E.BackgroundEnergyMultiplier = 1; if (r.Kind == LotKind.Metro) { E.BackgroundMode = Godot.Environment.BGMode.Color; E.BackgroundColor = new Color(.012f, .013f, .016f); } var warm = r.Fill3; E.Sky = new Sky { RadianceSize = Sky.RadianceSizeEnum.Size64, SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = warm * (.5f * r.Bright), SkyHorizonColor = warm * (1.05f * r.Bright), GroundHorizonColor = warm * (.6f * r.Bright), GroundBottomColor = warm * (.22f * r.Bright), SunAngleMax = .1f } }; }
        /// <summary>Ciel réaliste ou ciel d'origine, selon le jeu de matériaux.</summary>
        public void Dress()
        {
            rich = Art.Rich; wait = 0; if (indoor != null) return; if (rich && heaven == null) { heaven = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/shaders/sky.gdshader") }; heaven.SetShaderParameter("noise", Cloud()); }
            E.Sky = new Sky { SkyMaterial = rich ? heaven : sky, RadianceSize = rich ? Sky.RadianceSizeEnum.Size128 : Sky.RadianceSizeEnum.Size64, ProcessMode = Sky.ProcessModeEnum.Incremental }; E.AmbientLightSource = rich ? Godot.Environment.AmbientSource.Sky : Godot.Environment.AmbientSource.Color; E.AmbientLightSkyContribution = rich ? .5f : 1; E.TonemapExposure = rich ? .8f : .66f; E.TonemapMode = rich ? Godot.Environment.ToneMapper.Filmic : Godot.Environment.ToneMapper.Aces; E.TonemapWhite = 6; if (rich) E.AmbientLightEnergy = 1;
        }
        /// <summary>Bruit continu et répétable : la matière première des nuages.</summary>
        static ImageTexture Cloud()
        {
            const int S = 256; var g = new Rng(17); var d = new byte[S * S]; var f = new float[S * S]; float amp = .5f;
            for (int cells = 8; cells <= 128; cells *= 2, amp *= .5f)
            {
                var v = new float[cells * cells]; for (int i = 0; i < v.Length; i++) v[i] = g.Value();
                for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { float gx = x * cells / (float)S, gy = y * cells / (float)S; int i = (int)gx, j = (int)gy, k = (i + 1) % cells, l = (j + 1) % cells; gx -= i; gy -= j; gx = gx * gx * (3 - 2 * gx); gy = gy * gy * (3 - 2 * gy); f[y * S + x] += amp * Mathf.Lerp(Mathf.Lerp(v[j * cells + i], v[j * cells + k], gx), Mathf.Lerp(v[l * cells + i], v[l * cells + k], gx), gy); }
            }
            for (int i = 0; i < d.Length; i++) d[i] = (byte)Mathf.Clamp((f[i] - .48f) * 1.7f * 255 + 128, 0, 255); var im = Image.CreateFromData(S, S, false, Image.Format.L8, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im);
        }
        static Vector3 L(float r, float g, float b) => new(r, g, b);
        /// <summary>Lumière réaliste : un soleil fort, une ambiance donnée par le ciel, et une exposition qui s'adapte comme l'œil.</summary>
        void Daylight(float up, float day, float dusk, bool moon, float gloom, WeatherSystem w, float dt)
        {
            drift += new Vector2(.0021f, .0009f) * dt * (1 + w.Rain * 2); RenderingServer.GlobalShaderParameterSet("drift", drift); RenderingServer.GlobalShaderParameterSet("sun_dir", Sun.Basis.Z); float e = (moon ? .03f : 1.6f * Mathf.Clamp(up * 5 + .12f, 0, 1)) * (1 - gloom * .82f); Sun.LightEnergy = e + flash * 2;
            var warm = L(1, .94f, .84f).Lerp(L(1, .52f, .24f), dusk); Sun.LightColor = moon ? new Color(.62f, .74f, 1) : new Color(warm.X, warm.Y, warm.Z); E.TonemapExposure = Mathf.Lerp(1.75f, .78f, day) + dusk * .1f;
            // Moitié ciel, moitié lumière renvoyée par la rue et les murs : les ombres restent lisibles et à peine bleutées.
            var fill = L(.044f, .054f, .086f).Lerp(L(.60f, .60f, .60f), day).Lerp(L(.50f, .42f, .40f), dusk * .7f).Lerp(L(.40f, .42f, .44f) * (day + .05f), gloom); E.AmbientLightColor = new Color(fill.X, fill.Y, fill.Z).LinearToSrgb();
            Vector3 zen = L(.006f, .010f, .026f).Lerp(L(.12f, .29f, .70f), day).Lerp(L(.10f, .14f, .33f), dusk * .7f), hor = L(.022f, .030f, .052f).Lerp(L(.60f, .78f, .96f), day).Lerp(L(.86f, .46f, .24f), dusk * .75f); float grey = .03f + .42f * day; zen = zen.Lerp(L(.9f, .96f, 1.04f) * grey, gloom); hor = hor.Lerp(L(1.0f, 1.03f, 1.07f) * grey * 1.15f, gloom);
            var fog = hor.Lerp(zen, .15f) * .92f; E.FogLightColor = new Color(fog.X, fog.Y, fog.Z).LinearToSrgb(); E.FogSunScatter = moon ? 0 : .12f * day; E.FogDensity = Mathf.Max(Haze, w.Current == Weather.Fog ? .013f : Mathf.Lerp(.0009f, .0038f, w.Rain));
            // Les reflets se recalculent quand le ciel change : une fois par seconde suffit.
            if ((wait -= dt) > 0 && flash <= 0) return; wait = 1; heaven.SetShaderParameter("zenith", zen + Vector3.One * flash * .4f); heaven.SetShaderParameter("horizon", hor + Vector3.One * flash * .5f); heaven.SetShaderParameter("sun_color", moon ? L(.10f, .12f, .16f) : warm * (.35f + .9f * day)); heaven.SetShaderParameter("to_sun", Sun.Basis.Z);
            heaven.SetShaderParameter("street", L(.012f, .013f, .016f).Lerp(L(.17f, .165f, .155f), day * (1 - gloom * .5f))); heaven.SetShaderParameter("cover", w.Current switch { Weather.Clear => .30f, Weather.Cloudy => .72f, Weather.Fog => .9f, _ => 1.0f }); heaven.SetShaderParameter("stars", (1 - day) * (1 - gloom)); heaven.SetShaderParameter("disc", (moon ? .25f : 1) * (1 - gloom));
        }
        bool below;
        /// <summary>Sous l'eau : le bleu-vert avale vite le lointain, et tout s'assombrit en descendant.</summary>
        /// <summary>Brume qui cache l'horizon quand le joueur raccourcit la distance d'affichage.</summary>
        public float Haze;
        void Drown(float day, Vector3 cam) { float k = Mathf.Lerp(.16f, 1, day) * Mathf.Exp((cam.Y - Map.WaterLevel(U.P(cam))) * .055f); var c = new Color(.05f, .30f, .36f) * k; c.A = 1; E.FogLightColor = c; E.FogDensity = .062f; E.FogSunScatter = 0; E.AmbientLightColor = new Color(.42f, .78f, .84f); E.AmbientLightEnergy = .55f * k + .12f; Sun.LightEnergy *= .45f * k; }
        public void Refresh(GameClock c, WeatherSystem w, Vector3 cam, float dt)
        {
            float a = (c.Hour - 6) / 24 * 360, up = Mathf.Sin(Mathf.DegToRad(a)), day = Mathf.Clamp(up * 4 + .25f, 0, 1), dusk = Mathf.Clamp(1 - Mathf.Abs(up) * 4, 0, 1); bool moon = up < -.05f; float gloom = w.Current switch { Weather.Clear => 0, Weather.Cloudy => .35f, Weather.Fog => .45f, _ => .65f };
            Sun.Basis = Basis.FromEuler(new Vector3(-Mathf.DegToRad(moon ? 50 : Mathf.Max(6, Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(up, 0, 1))) * .8f)), Mathf.DegToRad(-60 - a * .5f), 0));
            Sun.LightColor = moon ? new Color(.55f, .68f, .95f) : new Color(1, .95f, .86f).Lerp(new Color(1, .6f, .34f), dusk); if (w.Current == Weather.Storm && (flashWait -= dt) <= 0) { flash = 1; flashWait = 5 + (float)rnd.NextDouble() * 9; } flash = Mathf.MoveToward(flash, 0, dt * 4);
            if (!rich) Sun.LightEnergy = (moon ? .75f : 1.25f * day) * (1 - gloom * .75f) + flash * 2;
            var top = new Color(.07f, .12f, .26f).Lerp(new Color(.16f, .4f, .74f), day).Lerp(new Color(.36f, .4f, .45f) * (day + .1f), gloom); var hor = new Color(.2f, .28f, .44f).Lerp(new Color(.62f, .76f, .86f), day).Lerp(new Color(.98f, .6f, .38f), dusk * .7f).Lerp(new Color(.5f, .54f, .58f) * (day + .12f), gloom); top.A = hor.A = 1;
            if (!rich) { sky.SkyTopColor = top; sky.SkyHorizonColor = hor; sky.GroundHorizonColor = hor; sky.GroundBottomColor = hor * .5f; E.AmbientLightColor = new Color(.5f, .6f, .85f).Lerp(new Color(.86f, .9f, .95f), day).Lerp(new Color(.95f, .78f, .72f), dusk * .8f); E.AmbientLightEnergy = Mathf.Lerp(.75f, .8f, day) + dusk * .1f + flash * .5f; E.FogLightColor = hor; E.FogDensity = Mathf.Max(Haze, w.Current == Weather.Fog ? .013f : Mathf.Lerp(.0011f, .004f, w.Rain)); }
            if (rich) Daylight(up, day, dusk, moon, gloom, w, dt);
            if (indoor != null && GodotObject.IsInstanceValid(indoor)) { Sun.LightEnergy = 0; E.AmbientLightColor = indoor.Fill3; E.AmbientLightEnergy = indoor.Bright; E.TonemapExposure = 1; E.FogDensity = 0; Art.SetNight(indoor.Dim); Art.SetWet(0); rain.Emitting = flakes.Emitting = false; Sfx.Volume(rainSound, w.Rain * .06f); Sfx.Volume(sea, 0); Sfx.Volume(swell, 0); return; }
            Art.SetNight(Mathf.Clamp(1.15f - day * 1.2f, 0, 1)); Art.SetWet(w.Wetness); below = cam.Y < Map.WaterLevel(U.P(cam)) - .1f && Game.I?.Player is { Under: true }; if (below) Drown(day, cam); rain.Position = cam + Vector3.Up * 9; { bool cold = Seasons.Cover(cam.Y + 4) > .25f && cam.Y < 200, falls = w.Rain > .05f; rain.Emitting = falls && !cold; flakes.Emitting = falls && cold; flakes.Position = cam + Vector3.Up * 5; hush = Mathf.MoveToward(hush, cold ? 0 : 1, dt); } RenderingServer.GlobalShaderParameterSet("snow_line", Seasons.Line > 150 ? 999f : Seasons.Line); RenderingServer.GlobalShaderParameterSet("autumn", Seasons.Gold); Sfx.Volume(rainSound, hush * (below ? .1f : 1) * w.Rain * (Game.I?.Player?.Car != null ? .17f : .26f)); { float s = Mathf.Clamp((110 - (float)Map.Shore(cam.X, -cam.Z)) / 100, 0, 1) * Mathf.Clamp(1.3f - (cam.Y - City.SeaLevel) / 90, 0, 1) * (below ? .15f : 1); Sfx.Volume(sea, s * s * .34f); Sfx.Volume(swell, s * .16f); }
        }
    }

    /// <summary>Quatre niveaux de graphismes et résolution dynamique.</summary>
    public sealed class Quality
    {
        public static readonly string[] Names = { "Low", "Medium", "High", "Ultra" }; public int Level { get; private set; } = -1; public int MaxPeople, MaxCars; public bool Flights = true; /// <summary>Résolution bloquée au maximum, pour les photos d'essai.</summary>
        public bool Hold; public readonly Tuner Tuner = new(); Finish finish; float scale = 1, top = 1, smooth = 1 / 30f, next; int good;
        /// <summary>Voir SaveData.Extra.</summary>
        public int Extra { get; private set; } public static string Title(SaveData s) => s.Extra < 0 ? "Potato" : s.Extra > 0 ? "Cinematic" : Names[Mathf.Clamp(s.Quality, 0, 3)];
        public static int Suggest() { if (Pc.On && RenderingServer.GetVideoAdapterType() == RenderingDevice.DeviceType.DiscreteGpu) return 3; double ram = (double)OS.GetMemoryInfo()["physical"] / 1e9; int c = OS.GetProcessorCount(); return ram > 7 && c >= 8 ? 2 : ram > 3.6 ? 1 : 0; }
        int people = 14, cars = 7; float sharePeople = 1, shareCars = 1;
        /// <summary>Part des piétons et des automobilistes que le joueur garde, de 0 à 1.</summary>
        public void Share(float p, float c, bool again = false) { if (!again && p == sharePeople && c == shareCars) return; sharePeople = p; shareCars = c; p *= 1 - Strain * .5f; c *= 1 - Strain * .5f; MaxPeople = p < .01f ? 0 : Mathf.Max(1, Mathf.RoundToInt(people * p)); MaxCars = c < .01f ? 0 : Mathf.Max(1, Mathf.RoundToInt(cars * c)); }
        static float Budget => 1f / Mathf.Clamp(Engine.MaxFps, 30, Pc.On ? 60 : 90);
        /// <summary>Effort demandé à la ville, de 0 à 1 : quand la résolution est déjà au plus bas et que l'appareil peine encore (il chauffe, par exemple), la rue se vide jusqu'à moitié, puis se repeuple lentement.</summary>
        public float Strain { get; private set; } public bool Eases = !System.Array.Exists(OS.GetCmdlineUserArgs(), a => a == "--autotest" || a.StartsWith("--studio"));
        void Ease(float budget) { if (!Eases) return; float was = Strain; if (smooth > budget * 1.12f && scale <= (Extra < 0 ? .41f : .51f)) Strain = Mathf.Min(1, Strain + .1f); else if (smooth < budget * 1.05f) Strain = Mathf.Max(0, Strain - .02f); if (Mathf.RoundToInt(was * 10) != Mathf.RoundToInt(Strain * 10)) Share(sharePeople, shareCars, true); }
        /// <summary>Pour les essais : une durée d'image imposée.</summary>
        public void Suppose(float frame, int steps, bool lowest) { float was = scale; scale = lowest ? .4f : 1; for (int i = 0; i < steps; i++) { smooth = frame; Ease(Budget); } scale = was; }
        /// <summary>Applique un niveau. Ni anticrénelage 3D (MSAA) ni lueur du moteur (voir Finish) : avec une résolution 3D réduite, le rendu OpenGL de Godot 4.5 recrée alors des tampons à chaque image sur certains téléphones, jusqu'à épuiser la mémoire.</summary>
        public void Apply(int level, int extra, int fps, World3D w, Env e, Finish f, Camera3D cam, Viewport vp)
        {
            Engine.MaxFps = fps; level = Mathf.Clamp(level, 0, 3); if (level == Level && extra == Extra) return; Level = level; Extra = extra; int k = extra < 0 ? 4 : extra > 0 ? 5 : level; Near = new[] { 150f, 220f, 300f, 420f, 105f, 540f }[k]; people = new[] { 10, 17, 25, 39, 5, 50 }[k]; cars = new[] { 6, 10, 15, 22, 4, 27 }[k]; Share(sharePeople, shareCars, true); deep = new[] { 700f, 1000f, 1500f, 2200f, 480f, 3400f }[k]; top = new[] { .7f, .85f, 1f, 1f, .5f, 1f }[k]; scale = top; good = 0; finish = f; f.Set(new[] { 0, 1, 2, 2, 0, 3 }[k], scale); vp.Scaling3DScale = scale;
            // Écart toléré, en points d'écran, avant de passer un personnage à un modèle plus léger : à peine visible sur un téléphone, sensible pour les ombres.
            vp.MeshLodThreshold = new[] { 2.5f, 1.4f, 1.2f, 1f, 4f, 1f }[k]; vp.Msaa3D = Viewport.Msaa.Disabled; e.E.GlowEnabled = false; e.Sun.ShadowEnabled = Level > 0; e.Sun.DirectionalShadowMaxDistance = new[] { 30f, 55f, 100f, 190f, 30f, 280f }[k]; e.Sun.DirectionalShadowMode = Level == 3 ? DirectionalLight3D.ShadowMode.Parallel4Splits : DirectionalLight3D.ShadowMode.Parallel2Splits; e.Sun.DirectionalShadowSplit1 = Level == 3 ? .06f : .2f; e.Sun.DirectionalShadowSplit2 = .17f; e.Sun.DirectionalShadowSplit3 = .45f; e.Sun.DirectionalShadowBlendSplits = Level >= 2; RenderingServer.DirectionalShadowAtlasSetSize(new[] { 512, 2048, 3072, 4096, 512, Pc.On ? 8192 : 4096 }[k], true); RenderingServer.DirectionalSoftShadowFilterSetQuality(extra > 0 ? RenderingServer.ShadowQuality.SoftUltra : Level == 3 ? RenderingServer.ShadowQuality.SoftHigh : Level > 0 ? RenderingServer.ShadowQuality.SoftLow : RenderingServer.ShadowQuality.Hard); e.Dress();
        }
        /// <summary>Distance d'affichage du niveau, en mètres : au-delà, la ville passe à sa version légère.</summary>
        public float Near { get; private set; } = 220; float deep = 1000;
        public const float Shortest = 100; /// <summary>Limite selon la mémoire : trop de quartiers détaillés d'un coup ferait fermer le jeu sur un petit téléphone.</summary>
        public static float Longest { get { if (Pc.On) return 700; double ram = (double)OS.GetMemoryInfo()["physical"] / 1e9; return ram > 7 ? 540 : ram > 5 ? 420 : 300; } }
        /// <summary>Distance choisie par le joueur (0 : celle du niveau). L'horizon suit ; raccourci, il se fond dans une brume légère au lieu d'être coupé net.</summary>
        public void Reach(float view, World3D w, Camera3D cam, Env e) { float r = view > 0 ? Mathf.Clamp(view, Shortest, Mathf.Max(Longest, Near)) : Near, m = r / Near; w.Radius = r; cam.Far = view > 0 ? Mathf.Clamp(deep * m, 480, Mathf.Max(3400, deep)) : deep; e.Haze = view > 0 && m < .98f ? Mathf.Min(1.9f / cam.Far, .0042f) : 0; }
        /// <summary>Baisse la résolution interne quand une image dépasse son budget, la remonte après quelques secondes de marge. Par grands pas : chaque changement recrée les tampons d'image.</summary>
        public void Tick(float dt, Viewport vp)
        {
            if (Hold) return; smooth = Mathf.Lerp(smooth, dt, .08f); if ((next -= dt) > 0) return; next = .5f; float budget = Budget, s = scale; Ease(budget); good = smooth < budget * 1.03f ? good + 1 : 0; if (smooth > budget * 1.12f) s -= .1f; else if (good >= 8) { s += .1f; good = 0; } s = Mathf.Clamp(s, Extra < 0 ? .4f : .5f, top); if (Mathf.Abs(s - scale) > .001f) { scale = s; vp.Scaling3DScale = s; finish?.Scale(s); }
        }
        /// <summary>Le niveau que le réglage automatique conseille maintenant.</summary>
        public int Advise(float dt) => Tuner.Tick(dt, Level, smooth, Budget, scale, top, Free());
        float free = -1, look; float Free() { if ((look -= .1f) > 0) return free; look = 6; var m = OS.GetMemoryInfo(); long a = (long)m["available"]; return free = a > 0 ? a / 1048576f : -1; }
        public float Fps => 1 / Mathf.Max(.001f, smooth); public float Scale => scale;
    }

    /// <summary>Sons synthétisés : aucun fichier audio.</summary>
    public static partial class Sfx
    {
        const int Rate = 22050; static AudioStreamWav hit, coin, engine, siren;
        static AudioStreamWav Wav(float[] d, bool loop) { var b = new byte[d.Length * 2]; for (int i = 0; i < d.Length; i++) { short s = (short)(Mathf.Clamp(d[i], -1, 1) * 32000); b[i * 2] = (byte)s; b[i * 2 + 1] = (byte)(s >> 8); } return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Data = b, LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled, LoopEnd = d.Length }; }
        static AudioStreamWav Make(float sec, bool loop, Func<float, float> f) { var d = new float[(int)(sec * Rate)]; for (int i = 0; i < d.Length; i++) d[i] = f(i / (float)Rate); return Wav(d, loop); }
        public static AudioStreamWav Noise(float cut)
        {
            var r = new Rng(3); float y = 0; int c = Rate * 3, fade = Rate / 4; var d = new float[c]; for (int i = 0; i < c; i++) { y += (r.Range(-1f, 1f) - y) * cut; d[i] = y * Mathf.Min(1.5f / Mathf.Sqrt(cut), 5) * .4f; }
            for (int i = 0; i < fade; i++) { float t = i / (float)fade; d[c - fade + i] = d[c - fade + i] * (1 - t) + d[i] * t; } return Wav(d[fade..], true); // boucle sans clic
        }
        public static AudioStreamWav EngineLoop => engine ??= Make(.5f, true, t => { float p = t * 60 * Mathf.Tau; return .35f * Mathf.Sin(p) + .25f * Mathf.Sin(p * 2 + .4f) + .15f * Mathf.Sin(p * 3) + .1f * Mathf.Sin(p * .5f) + .06f * Mathf.Sign(Mathf.Sin(p * 1.5f)); });
        static AudioStreamWav rotor, jet;
        public static AudioStreamWav RotorLoop => rotor ??= Make(.4f, true, t => { float b = Mathf.PosMod(t, .1f), n = Hiss(t, 5000); return (Mathf.Sin(b * 330) * .8f + n * .3f) * Mathf.Exp(-b * 30) * .8f + .08f * Mathf.Sin(Mathf.Tau * 220 * t); });
        public static AudioStreamWav JetLoop { get { if (jet != null) return jet; float y = 0; return jet = Make(1, true, t => { y += (Hiss(t, 16000) - y) * .16f; return y * .9f * Mathf.Min(1, Mathf.Min(t, 1 - t) * 40 + .6f) + .07f * Mathf.Sin(Mathf.Tau * 1400 * t); }); } }
        public static AudioStreamWav Siren => siren ??= Make(1.2f, true, t => { bool hi = t < .6f; float s = hi ? t : t - .6f; return .3f * Mathf.Sin(Mathf.Tau * (hi ? 700 : 520) * s) * Mathf.Clamp(s * 80, 0, 1) * Mathf.Clamp((.6f - s) * 80, 0, 1); });
        static AudioStreamWav Hit => hit ??= Make(.35f, false, t => (Mathf.PosMod(Mathf.Sin(Mathf.Floor(t * 9000) * 12.9898f) * 437.5f, 2) - 1) * Mathf.Exp(-t * 16) * .8f + Mathf.Sin(t * 420) * Mathf.Exp(-t * 11) * .6f);
        static AudioStreamWav Coin => coin ??= Make(.3f, false, t => Mathf.Sin(Mathf.Tau * (t < .08f ? 784 : 1175) * t) * Mathf.Exp(-t * 9) * .4f);
        public static AudioStreamPlayer Loop(Node p, AudioStream s, string bus = Effects) { var a = new AudioStreamPlayer { Stream = s, Bus = bus, VolumeDb = -80 }; p.AddChild(a); a.Play(); return a; }
        public static void Volume(AudioStreamPlayer a, float v) => a.VolumeDb = v < .001f ? -80 : Mathf.LinearToDb(v);
        static void Once(AudioStream s, float v) { var g = Game.I; if (g == null || v <= .02f) return; var a = new AudioStreamPlayer { Stream = s, Bus = Effects, VolumeDb = Mathf.LinearToDb(Mathf.Min(1, v)) }; g.AddChild(a); a.Finished += a.QueueFree; a.Play(); }
        public static void Crash(Vector3 at, float v) { if (Game.I != null) Once(Hit, v * Mathf.Clamp(1 - at.DistanceTo(Game.I.Player.GlobalPosition) / 80, 0, 1)); }
        static AudioStreamWav thud; static AudioStreamWav Slam => thud ??= Make(.22f, false, t => (Mathf.Sin(t * 520) * Mathf.Exp(-t * 26) + (Mathf.PosMod(Mathf.Sin(Mathf.Floor(t * 5000) * 78.233f) * 437.5f, 2) - 1) * Mathf.Exp(-t * 60) * .5f) * .8f);
        static void Near(AudioStream s, Vector3 at, float v, float reach) { if (Game.I != null) Once(s, v * Mathf.Clamp(1 - at.DistanceTo(Game.I.Player.GlobalPosition) / reach, 0, 1)); }
        public static void Thud(Vector3 at, float v) => Near(Slam, at, v, 45);
        static float Hiss(float t, float rate) => Mathf.PosMod(Mathf.Sin(Mathf.Floor(t * rate) * 12.9898f) * 43758.5453f, 2) - 1;
        static readonly Dictionary<string, AudioStreamWav> shots = new(); static AudioStreamWav clack, ping, boom;
        /// <summary>Coup de feu : claquement sec, corps grave et queue de réverbération, dosés selon l'arme.</summary>
        static AudioStreamWav Bang(string id)
        {
            if (shots.TryGetValue(id, out var w)) return w; if (id == "plasma") return shots[id] = Make(.34f, false, t => (Mathf.Sin(Mathf.Tau * (1500 * Mathf.Exp(-t * 9) + 180) * t) * .7f + Hiss(t, 9000) * .15f) * Mathf.Exp(-t * 11) * .6f); var (len, low, body, tail, bright) = id switch { "shotgun" => (.75f, 70f, 13f, 5f, 9000f), "rifle" => (.6f, 95f, 20f, 7f, 16000f), "smg" => (.32f, 150f, 30f, 13f, 14000f), _ => (.42f, 130f, 24f, 9f, 15000f) }; float y = 0;
            return shots[id] = Make(len, false, t => { float n = Hiss(t, bright); y += (n - y) * .22f; return Mathf.Clamp(n * Mathf.Exp(-t * body * 3.2f) * .95f + y * Mathf.Exp(-t * tail) * 1.1f + Mathf.Sin(Mathf.Tau * low * t * (1 - t * .6f)) * Mathf.Exp(-t * body) * .9f, -1, 1) * Mathf.Clamp((len - t) * 20, 0, 1); });
        }
        public static void Shot(string id, Vector3 at) => Near(Bang(id), at, .8f, 260);
        public static void Clack(Vector3 at) => Near(clack ??= Make(.16f, false, t => (Hiss(t, 11000) * (Mathf.Exp(-t * 90) + (t > .08f ? Mathf.Exp(-(t - .08f) * 110) : 0)) * .5f + Mathf.Sin(t * 9000) * Mathf.Exp(-t * 70) * .2f)), at, .7f, 20);
        public static void Ping(Vector3 at) => Near(ping ??= Make(.2f, false, t => Mathf.Sin(Mathf.Tau * (2300 - t * 1500) * t) * Mathf.Exp(-t * 26) * .4f + Hiss(t, 12000) * Mathf.Exp(-t * 80) * .4f), at, .5f, 60);
        public static void Boom(Vector3 at) { float y = 0; boom ??= Make(1.9f, false, t => { y += (Hiss(t, 7000) - y) * .09f; return Mathf.Clamp(y * 2.6f * Mathf.Exp(-t * 2.4f) + Mathf.Sin(Mathf.Tau * (52 - t * 14) * t) * Mathf.Exp(-t * 3) * .9f, -1, 1) * Mathf.Clamp((1.9f - t) * 6, 0, 1); }); Near(boom, at, 1, 420); }
        public static void Chime() => Once(Coin, .7f);
    }
}
