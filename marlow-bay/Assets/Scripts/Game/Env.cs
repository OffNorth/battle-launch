using MarlowBay.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MarlowBay
{
    /// <summary>Soleil, ciel, brouillard, pluie, éclairs.</summary>
    public sealed class Env : MonoBehaviour
    {
        public Light Sun; ParticleSystem rain; AudioSource rainSound, sea; ReflectionProbe probe; float flash, probeAt;
        public static Env Create()
        {
            var e = new GameObject("Environment").AddComponent<Env>(); e.Sun = new GameObject("Sun").AddComponent<Light>(); e.Sun.type = LightType.Directional; e.Sun.shadows = LightShadows.Soft; e.Sun.transform.SetParent(e.transform);
            RenderSettings.skybox = Art.Sky; RenderSettings.sun = e.Sun; RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            var g = new GameObject("Rain"); g.transform.SetParent(e.transform); e.rain = g.AddComponent<ParticleSystem>(); var m = e.rain.main; m.startLifetime = .7f; m.startSpeed = 0; m.startSize = .05f; m.maxParticles = 900; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var v = e.rain.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = 1.5f; v.y = -24; v.z = 0; var s = e.rain.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(26, .1f, 26);
            var r = g.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 1; r.velocityScale = .04f; r.mesh = null; r.sharedMaterial = Resources.Load<Material>("Mat/Rain"); r.shadowCastingMode = ShadowCastingMode.Off;
            e.rainSound = Sfx.Loop(g, Sfx.Noise(.35f)); e.sea = Sfx.Loop(e.gameObject, Sfx.Noise(.04f));
            e.probe = new GameObject("Probe").AddComponent<ReflectionProbe>(); e.probe.transform.SetParent(e.transform); e.probe.mode = ReflectionProbeMode.Realtime; e.probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting; e.probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces; e.probe.resolution = 128; e.probe.size = Vector3.one * 500; e.probe.farClipPlane = 350; e.probe.enabled = false;
            return e;
        }
        public void Refresh(GameClock c, WeatherSystem w, Vector3 cam, bool reflections)
        {
            float a = (c.Hour - 6f) / 24f * 360f, up = Mathf.Sin(a * Mathf.Deg2Rad), day = Mathf.Clamp01(up * 4 + .25f), dusk = Mathf.Clamp01(1 - Mathf.Abs(up) * 4); bool moon = up < -.05f;
            float gloom = w.Current == Weather.Clear ? 0 : w.Current == Weather.Cloudy ? .35f : w.Current == Weather.Fog ? .45f : .65f;
            Sun.transform.rotation = Quaternion.Euler(moon ? 50 : Mathf.Max(4, Mathf.Asin(Mathf.Clamp01(up)) * Mathf.Rad2Deg * .8f), 60 + a * .5f, 0);
            Sun.color = moon ? new Color(.55f, .68f, .95f) : Color.Lerp(new Color(1, .95f, .86f), new Color(1, .6f, .34f), dusk);
            if (w.Current == Weather.Storm && Random.value < Time.deltaTime * .12f) flash = 1; flash = Mathf.MoveTowards(flash, 0, Time.deltaTime * 4);
            Sun.intensity = (moon ? .22f : 1.35f * day) * (1 - gloom * .75f) + flash * 2;
            var skyC = Color.Lerp(new Color(.07f, .1f, .18f), new Color(.52f, .68f, .82f), day); skyC = Color.Lerp(skyC, new Color(.9f, .58f, .4f), dusk * .35f); skyC = Color.Lerp(skyC, new Color(.42f, .46f, .5f) * (day + .12f), gloom);
            RenderSettings.ambientSkyColor = skyC * .9f + Color.white * flash * .3f; RenderSettings.ambientEquatorColor = skyC * .7f; RenderSettings.ambientGroundColor = skyC * .4f;
            RenderSettings.fogColor = skyC; RenderSettings.fogDensity = w.Current == Weather.Fog ? .011f : Mathf.Lerp(.0014f, .0045f, w.Rain);
            Art.Sky.SetFloat("_Exposure", Mathf.Lerp(.12f, 1.25f, day) * (1 - gloom * .5f)); Art.Sky.SetFloat("_AtmosphereThickness", Mathf.Lerp(.9f, 1.5f, dusk));
            Art.SetNight(Mathf.Clamp01(1.15f - day * 1.2f)); Art.SetWet(w.Wetness);
            rain.transform.position = cam + Vector3.up * 12; var em = rain.emission; em.rateOverTime = w.Rain * 1100; rainSound.volume = w.Rain * .5f; sea.volume = Mathf.Clamp01((cam.x - 1080) / 90f) * .35f;
            probe.enabled = reflections; probe.transform.position = cam + Vector3.up * 2; if (reflections && Time.time > probeAt) { probeAt = Time.time + 1.5f; probe.RenderProbe(); }
        }
    }

    /// <summary>Quatre niveaux de graphismes et résolution dynamique.</summary>
    public sealed class Quality
    {
        public static readonly string[] Names = { "Low", "Medium", "High", "Ultra" };
        public int Level { get; private set; }
        public int MaxPeople, MaxCars; public bool Reflections; float scale = 1, smooth = 1 / 30f, next;
        public static int Suggest()
        {
            int m = SystemInfo.systemMemorySize, g = SystemInfo.graphicsMemorySize, c = SystemInfo.processorCount;
            return m > 7500 && c >= 8 && g > 2000 ? 2 : m > 3800 ? 1 : 0; // Ultra reste un choix du joueur
        }
        public void Apply(int level, bool fps60, World3D w, Camera cam)
        {
            Level = Mathf.Clamp(level, 0, 3); QualitySettings.SetQualityLevel(Mathf.Min(Level, QualitySettings.names.Length - 1), true);
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = fps60 ? 60 : 30;
            w.Radius = new[] { 150f, 210f, 280f, 380f }[Level]; MaxPeople = new[] { 10, 16, 24, 34 }[Level]; MaxCars = new[] { 6, 10, 14, 20 }[Level]; Reflections = Level == 3;
            cam.farClipPlane = new[] { 700f, 1000f, 1400f, 1900f }[Level]; cam.allowDynamicResolution = true;
            var cull = new float[32]; cull[U.People] = 130; cull[U.Vehicles] = 260; cam.layerCullDistances = cull;
        }
        /// <summary>Baisse la résolution interne quand une image dépasse son budget, la remonte lentement sinon.</summary>
        public void Tick()
        {
            smooth = Mathf.Lerp(smooth, Time.unscaledDeltaTime, .08f); if (Time.unscaledTime < next) return; next = Time.unscaledTime + .5f;
            float budget = 1f / Mathf.Max(30, Application.targetFrameRate), s = scale; if (smooth > budget * 1.12f) s -= .06f; else if (smooth < budget * 1.03f) s += .02f; s = Mathf.Clamp(s, .6f, 1f);
            if (Mathf.Abs(s - scale) > .001f) { scale = s; ScalableBufferManager.ResizeBuffers(s, s); }
        }
        public float Fps => 1f / Mathf.Max(.001f, smooth); public float Scale => scale;
    }

    /// <summary>Sons synthétisés : aucun fichier audio.</summary>
    public static class Sfx
    {
        const int Rate = 22050; static AudioClip hit, coin, engine, siren;
        static AudioClip Make(string n, float sec, System.Func<float, float> f) { int c = (int)(sec * Rate); var d = new float[c]; for (int i = 0; i < c; i++) d[i] = Mathf.Clamp(f(i / (float)Rate), -1, 1); var a = AudioClip.Create(n, c, 1, Rate, false); a.SetData(d, 0); return a; }
        public static AudioClip Noise(float cut)
        {
            var r = new Rng(3); float y = 0; int c = Rate * 3; var d = new float[c]; for (int i = 0; i < c; i++) { y += (r.Range(-1f, 1f) - y) * cut; d[i] = y * Mathf.Min(1.5f / Mathf.Sqrt(cut), 5f) * .4f; }
            int fade = Rate / 4; for (int i = 0; i < fade; i++) { float t = i / (float)fade; d[c - fade + i] = d[c - fade + i] * (1 - t) + d[i] * t; } // boucle sans clic
            var a = AudioClip.Create("Noise", c - fade, 1, Rate, false); var e = new float[c - fade]; System.Array.Copy(d, fade, e, 0, c - fade); a.SetData(e, 0); return a;
        }
        public static AudioClip Engine => engine != null ? engine : engine = Make("Engine", .5f, t => { float p = t * 60 * Mathf.PI * 2; return .35f * Mathf.Sin(p) + .25f * Mathf.Sin(p * 2 + .4f) + .15f * Mathf.Sin(p * 3) + .1f * Mathf.Sin(p * .5f) + .06f * Mathf.Sign(Mathf.Sin(p * 1.5f)); });
        public static AudioClip Siren => siren != null ? siren : siren = Make("Siren", 1.2f, t => { bool hi = t < .6f; float s = hi ? t : t - .6f; return .3f * Mathf.Sin(2 * Mathf.PI * (hi ? 700 : 520) * s) * Mathf.Clamp01(s * 80) * Mathf.Clamp01((.6f - s) * 80); });
        static AudioClip Hit => hit != null ? hit : hit = Make("Hit", .35f, t => { float n = Mathf.Repeat(Mathf.Sin(Mathf.Floor(t * 9000) * 12.9898f) * 43758.55f, 2) - 1; return n * Mathf.Exp(-t * 16) * .8f + Mathf.Sin(t * 420) * Mathf.Exp(-t * 11) * .6f; });
        static AudioClip Coin => coin != null ? coin : coin = Make("Coin", .3f, t => Mathf.Sin(2 * Mathf.PI * (t < .08f ? 784 : 1175) * t) * Mathf.Exp(-t * 9) * .4f);
        public static AudioSource Loop(GameObject g, AudioClip c) { var s = g.AddComponent<AudioSource>(); s.clip = c; s.loop = true; s.volume = 0; s.spatialBlend = 0; s.Play(); return s; }
        public static void Crash(Vector3 at, float v) => AudioSource.PlayClipAtPoint(Hit, at, Mathf.Clamp01(v));
        public static void Chime() { var c = Camera.main; if (c != null) AudioSource.PlayClipAtPoint(Coin, c.transform.position, .7f); }
    }
}
