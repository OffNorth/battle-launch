using System;
using System.Collections.Generic;
using MarlowBay.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MarlowBay
{
    public sealed class Stick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public Vector2 Value; public RectTransform Knob; RectTransform r; void Awake() => r = (RectTransform)transform;
        public void OnPointerDown(PointerEventData e) => OnDrag(e);
        public void OnDrag(PointerEventData e) { RectTransformUtility.ScreenPointToLocalPointInRectangle(r, e.position, e.pressEventCamera, out var p); p -= r.rect.center; float R = r.rect.width * .5f; Value = Vector2.ClampMagnitude(p / R, 1); if (Value.magnitude < .12f) Value = Vector2.zero; Knob.anchoredPosition = Vector2.ClampMagnitude(p, R * .75f); }
        public void OnPointerUp(PointerEventData e) => Clear(); void OnDisable() => Clear(); void Clear() { Value = Vector2.zero; if (Knob != null) Knob.anchoredPosition = Vector2.zero; }
    }
    public sealed class LookPad : MonoBehaviour, IDragHandler, IPointerDownHandler { public Vector2 Delta; public void OnPointerDown(PointerEventData e) { } public void OnDrag(PointerEventData e) => Delta += e.delta * (1080f / Mathf.Max(1, Screen.height)); }
    public sealed class Hold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public bool Down; public Action Pressed; public Image Img; public void OnPointerDown(PointerEventData e) { Down = true; Pressed?.Invoke(); if (Img != null) Img.color = new Color(1, .78f, .35f, .85f); }
        public void OnPointerUp(PointerEventData e) => Up(); void OnDisable() => Up(); void Up() { Down = false; if (Img != null) Img.color = Hud.Panel; }
    }

    /// <summary>Interface complète construite par code : commandes, tableau de bord, carte, menus.</summary>
    public sealed class Hud : MonoBehaviour
    {
        public static readonly Color Panel = new Color(.06f, .12f, .15f, .62f), Amber = new Color(1, .75f, .3f), Ink = new Color(.95f, .95f, .9f);
        Game g; Font font; RectTransform root, safe, foot, drive, menu; Stick stick, wheel; LookPad pad; Hold run, gas, brake, hand; Text prompt, info, goal, toast, banner, say, speed; Image health, heat, fade; RawImage map; RectTransform mapBox, arrow; readonly List<Image> blips = new List<Image>(); GameObject useBtn; Sprite disc; string action = ""; float promptT, toastT, bannerT, sayT, fadeT; readonly Queue<string> toasts = new Queue<string>();

        public static Hud Create(Game g)
        {
            if (FindObjectOfType_() == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            var o = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); var c = o.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; var s = o.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1;
            var h = o.AddComponent<Hud>(); h.g = g; h.root = (RectTransform)o.transform; h.Build(); return h;
        }
        static EventSystem FindObjectOfType_() => EventSystem.current;

        // ---- Briques ------------------------------------------------------------
        RectTransform Rect(string n, Transform p, Vector2 anchor, Vector2 pos, Vector2 size) { var o = new GameObject(n, typeof(RectTransform)); var r = (RectTransform)o.transform; r.SetParent(p, false); r.anchorMin = r.anchorMax = r.pivot = anchor; r.anchoredPosition = pos; r.sizeDelta = size; return r; }
        static void Fill(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        Image Box(string n, Transform p, Vector2 a, Vector2 pos, Vector2 size, Color c, bool round = false) { var i = Rect(n, p, a, pos, size).gameObject.AddComponent<Image>(); i.color = c; if (round) i.sprite = disc; i.raycastTarget = false; return i; }
        Text Label(Transform p, Vector2 a, Vector2 pos, Vector2 size, int fs, TextAnchor al, string t = "") { var x = Rect("Text", p, a, pos, size).gameObject.AddComponent<Text>(); x.font = font; x.fontSize = fs; x.alignment = al; x.color = Ink; x.text = t; x.raycastTarget = false; x.horizontalOverflow = HorizontalWrapMode.Wrap; x.verticalOverflow = VerticalWrapMode.Overflow; var s = x.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, .7f); s.effectDistance = new Vector2(2, -2); return x; }
        Hold Btn(Transform p, Vector2 a, Vector2 pos, float d, string t, Action press = null) { var i = Box(t, p, a, pos, new Vector2(d, d), Panel, true); i.raycastTarget = true; var h = i.gameObject.AddComponent<Hold>(); h.Img = i; h.Pressed = press; var l = Label(i.transform, Vector2.one * .5f, Vector2.zero, new Vector2(d, d), t.Length > 5 ? 26 : 30, TextAnchor.MiddleCenter, t); l.fontStyle = FontStyle.Bold; return h; }
        Stick MakeStick(Transform p) { var i = Box("Stick", p, Vector2.zero, new Vector2(90, 80), new Vector2(320, 320), Panel, true); i.raycastTarget = true; var s = i.gameObject.AddComponent<Stick>(); s.Knob = Box("Knob", i.transform, Vector2.one * .5f, Vector2.zero, new Vector2(130, 130), new Color(1, 1, 1, .5f), true).rectTransform; return s; }

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); var t = new Texture2D(128, 128, TextureFormat.RGBA32, false); for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(63 - new Vector2(x - 63.5f, y - 63.5f).magnitude))); t.Apply(); disc = Sprite.Create(t, new Rect(0, 0, 128, 128), Vector2.one * .5f);
            safe = Rect("Safe", root, Vector2.one * .5f, Vector2.zero, Vector2.zero); Fill(safe); var sa = Screen.safeArea; safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height); safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            var look = Rect("Look", safe, Vector2.zero, Vector2.zero, Vector2.zero); Fill(look); look.anchorMin = new Vector2(.35f, 0); var li = look.gameObject.AddComponent<Image>(); li.color = Color.clear; pad = look.gameObject.AddComponent<LookPad>();
            Vector2 BR = new Vector2(1, 0), TR = Vector2.one, TL = new Vector2(0, 1), TC = new Vector2(.5f, 1), BC = new Vector2(.5f, 0);
            foot = Rect("Foot", safe, Vector2.zero, Vector2.zero, Vector2.zero); Fill(foot); stick = MakeStick(foot); Btn(foot, BR, new Vector2(-90, 90), 180, "JUMP", () => g.Input.Jump()); run = Btn(foot, BR, new Vector2(-300, 70), 150, "RUN");
            drive = Rect("Drive", safe, Vector2.zero, Vector2.zero, Vector2.zero); Fill(drive); wheel = MakeStick(drive); gas = Btn(drive, BR, new Vector2(-80, 90), 200, "GAS"); brake = Btn(drive, BR, new Vector2(-310, 70), 160, "BRAKE"); hand = Btn(drive, BR, new Vector2(-330, 260), 130, "DRIFT"); Btn(drive, BR, new Vector2(-70, 520), 110, "VIEW", () => g.Input.Cam()); speed = Label(drive, BC, new Vector2(0, 40), new Vector2(400, 90), 64, TextAnchor.LowerCenter);
            var u = Btn(safe, BR, new Vector2(-110, 325), 160, "USE", () => g.Input.Use()); useBtn = u.gameObject; prompt = u.GetComponentInChildren<Text>();
            var m = Btn(safe, TR, new Vector2(-30, -30), 110, "MENU", PauseMenu); m.name = "MenuButton";
            info = Label(safe, TR, new Vector2(-165, -30), new Vector2(700, 100), 36, TextAnchor.UpperRight);
            Box("HpBack", safe, TL, new Vector2(40, -350), new Vector2(280, 16), Panel); health = Box("Hp", safe, TL, new Vector2(40, -350), new Vector2(280, 16), new Color(.45f, .8f, .45f)); heat = Box("Heat", safe, TL, new Vector2(40, -374), new Vector2(0, 12), new Color(1, .42f, .2f));
            goal = Label(safe, TC, new Vector2(0, -36), new Vector2(900, 120), 36, TextAnchor.UpperCenter); banner = Label(safe, Vector2.one * .5f, new Vector2(0, 170), new Vector2(1300, 160), 66, TextAnchor.MiddleCenter); banner.color = Amber; banner.fontStyle = FontStyle.Bold; toast = Label(safe, TL, new Vector2(40, -410), new Vector2(560, 120), 30, TextAnchor.UpperLeft); say = Label(safe, BC, new Vector2(0, 150), new Vector2(900, 120), 36, TextAnchor.LowerCenter);
            BuildMap(TL); fade = Box("Fade", root, Vector2.zero, Vector2.zero, Vector2.zero, Color.clear); Fill(fade.rectTransform);
        }

        // ---- Carte --------------------------------------------------------------
        const float MapSpan = 1600, MapOx = -250, MapOz = -300;
        void BuildMap(Vector2 a)
        {
            const int S = 512; var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[S * S]; Color32 sea = Art.Rgb(0x2C5F70), sand = Art.Rgb(0xD8C79A), grass = Art.Rgb(0x6F8A5A), road = Art.Rgb(0xE9E6DB), plate = Art.Rgb(0x4A5A60), bld = Art.Rgb(0x7D8C90), hw = Art.Rgb(0xE0A030);
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { var p = new P2(MapOx + x * MapSpan / S, MapOz + y * MapSpan / S); bool grid = p.X > -8 && p.X < City.EastEdge + 8 && p.Z > -8 && p.Z < 1008; float rx = Mathf.Abs(p.X - Mathf.Round(p.X / 100) * 100), rz = Mathf.Abs(p.Z - Mathf.Round(p.Z / 100) * 100); px[y * S + x] = !City.OnLand(p) ? sea : !grid ? (p.X > 1100 ? sand : grass) : rx < 7 ? (Mathf.Abs(p.X - 200) < 9 ? hw : road) : rz < 7 ? road : p.X < 200 ? grass : plate; }
            foreach (var l in g.City.Lots) { if (l.Kind == LotKind.Park) continue; for (float z = -l.D / 2; z < l.D / 2; z += 2) for (float x = -l.W / 2; x < l.W / 2; x += 2) { int ix = (int)((l.Center.X + x - MapOx) / MapSpan * S), iy = (int)((l.Center.Z + z - MapOz) / MapSpan * S); px[iy * S + ix] = bld; } }
            t.SetPixels32(px); t.Apply(false, true); var frame = Box("MapFrame", safe, a, new Vector2(36, -30), new Vector2(308, 308), new Color(.06f, .12f, .15f, .9f)); mapBox = Rect("Map", frame.transform, Vector2.one * .5f, Vector2.zero, new Vector2(296, 296)); map = mapBox.gameObject.AddComponent<RawImage>(); map.texture = t; map.raycastTarget = false; mapBox.gameObject.AddComponent<RectMask2D>();
            for (int i = 0; i < 24; i++) blips.Add(Box("Blip", mapBox, Vector2.one * .5f, Vector2.zero, new Vector2(16, 16), Amber, true)); arrow = Rect("Me", mapBox, Vector2.one * .5f, Vector2.zero, new Vector2(40, 40)); Label(arrow, Vector2.one * .5f, Vector2.zero, new Vector2(60, 60), 38, TextAnchor.MiddleCenter, "^").fontStyle = FontStyle.Bold;
        }
        void UpdateMap()
        {
            float view = g.Player.Car != null ? 420 : 260; var me = g.Player.Pos; map.uvRect = new Rect((me.X - view / 2 - MapOx) / MapSpan, (me.Z - view / 2 - MapOz) / MapSpan, view / MapSpan, view / MapSpan); arrow.localRotation = Quaternion.Euler(0, 0, -(g.Player.Car != null ? g.Player.Car.transform.eulerAngles.y : g.Player.transform.eulerAngles.y)); int n = 0;
            void Blip(P2 p, Color c, float s, bool edge) { if (n >= blips.Count) return; var d = new Vector2(p.X - me.X, p.Z - me.Z) * (296 / view); if (edge) { float k = Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)) / 138; if (k > 1) d /= k; } else if (Mathf.Abs(d.x) > 148 || Mathf.Abs(d.y) > 148) return; var b = blips[n++]; b.gameObject.SetActive(true); b.color = c; b.rectTransform.sizeDelta = Vector2.one * s; b.rectTransform.anchoredPosition = d; }
            var t = g.Runner.Target; if (t != null) Blip(t.Value, new Color(.2f, .95f, .82f), 24, true); else if (g.Runner.Active == null) { var main = g.NextMain(); if (main != null) Blip(main.Start, Amber, 24, true); foreach (var m in g.Missions) if (m != main && m.Kind != MissionKind.Main && g.Available(m)) Blip(m.Start, m.Kind == MissionKind.Side ? new Color(.56f, .85f, .35f) : new Color(1, .42f, .24f), 16, false); if (g.RandomEvent != null) Blip(g.RandomEvent.Start, Color.white, 18, true); }
            if (g.Law.State != LawState.Clear) foreach (var c in g.Police.Cars) if (c.V != null) Blip(c.V.Pos, new Color(.3f, .55f, 1), 16, false); for (; n < blips.Count; n++) blips[n].gameObject.SetActive(false);
        }

        // ---- Boucle -------------------------------------------------------------
        public void ReadInput(TouchState s)
        {
            if (menu != null) { s.Clear(); pad.Delta = Vector2.zero; return; } bool car = g.Player.Car != null; if (foot.gameObject.activeSelf == car) { foot.gameObject.SetActive(!car); drive.gameObject.SetActive(car); }
            s.Look += pad.Delta; pad.Delta = Vector2.zero; s.Move = stick.Value; s.Run = run.Down; s.Steer = wheel.Value.x; s.Gas = gas.Down; s.Brake = brake.Down; s.Handbrake = hand.Down;
#if UNITY_EDITOR || UNITY_STANDALONE
            var k = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")); if (k != Vector2.zero) { s.Move = k; s.Steer = k.x; s.Gas |= k.y > 0; s.Brake |= k.y < 0; } s.Run |= Input.GetKey(KeyCode.LeftShift); s.Handbrake |= Input.GetKey(KeyCode.Space); if (Input.GetKeyDown(KeyCode.Space)) s.Jump(); if (Input.GetKeyDown(KeyCode.E)) s.Use(); if (Input.GetKeyDown(KeyCode.V)) s.Cam(); if (Input.GetMouseButton(1)) s.Look += new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 14;
#endif
            if (Input.GetKeyDown(KeyCode.Escape)) PauseMenu(); // bouton Retour d'Android
        }
        public void Refresh()
        {
            float dt = Time.unscaledDeltaTime; if ((promptT -= dt) <= 0) { promptT = .12f; action = g.Prompt(); } string p = action; if (useBtn.activeSelf != (p != "")) useBtn.SetActive(p != ""); prompt.text = p; int h = (int)g.Clock.Hour, m = (int)((g.Clock.Hour - h) * 60); info.text = $"${g.Save.Money:N0}\nDay {g.Clock.Day}  {h:00}:{m:00}  {City.DistrictName(g.City.DistrictAt(g.Player.Pos))}";
            health.rectTransform.sizeDelta = new Vector2(280 * g.Player.Health / 100, 16); heat.rectTransform.sizeDelta = new Vector2(56 * g.Law.Heat, 12); heat.color = g.Law.State == LawState.Searching && Mathf.Repeat(Time.time, .8f) < .4f ? new Color(1, .8f, .6f) : new Color(1, .42f, .2f);
            var r = g.Runner; goal.text = r.Active == null ? "" : r.Step.Text + (r.Step.Kind == StepKind.Race ? $"  ({r.GateIndex + 1}/{r.Step.Gates.Length})" : "") + (r.Step.Needs != null && (g.Player.Car == null || g.Player.Car.Spec.Class != r.Step.Needs) ? $"\nYou need a {r.Step.Needs.ToString().ToLowerInvariant()}" : "") + (r.Step.TimeLimit > 0 ? $"\n{(int)r.TimeLeft / 60}:{(int)r.TimeLeft % 60:00}" : ""); if (g.Player.Car != null) speed.text = $"{g.Player.Speed * 3.6f:0} km/h";
            if (toastT > 0) toastT -= dt; else if (toasts.Count > 0) { toast.text = toasts.Dequeue(); toastT = 2.8f; } else toast.text = ""; if ((bannerT -= dt) < 0) banner.text = ""; if ((sayT -= dt) < 0) say.text = ""; if (fadeT > 0) { fadeT -= dt; fade.color = new Color(0, 0, 0, Mathf.Clamp01(fadeT)); } UpdateMap();
        }
        public void Toast(string t) { if (toasts.Count < 5) toasts.Enqueue(t); } public void Banner(string t) { banner.text = t; bannerT = 4; } public void Say(string t) { say.text = t; sayT = 5; } public void Fade(string t) { fadeT = 2; Banner(t); }

        // ---- Menus --------------------------------------------------------------
        void Close() { if (menu != null) Destroy(menu.gameObject); menu = null; Time.timeScale = 1; }
        void Open(string title, string text, params (string label, Action act)[] items)
        {
            if (menu != null) Destroy(menu.gameObject); Time.timeScale = 0; var bg = Box("Menu", root, Vector2.zero, Vector2.zero, Vector2.zero, new Color(.02f, .06f, .08f, .78f)); bg.raycastTarget = true; Fill(bg.rectTransform); menu = bg.rectTransform; var card = Box("Card", menu, Vector2.one * .5f, Vector2.zero, new Vector2(1240, 940), new Color(.07f, .14f, .17f, .98f)); var h = Label(card.transform, new Vector2(.5f, 1), new Vector2(0, -34), new Vector2(1140, 70), 52, TextAnchor.UpperLeft, title); h.color = Amber; h.fontStyle = FontStyle.Bold; Label(card.transform, new Vector2(.5f, 1), new Vector2(0, -112), new Vector2(1140, 120), 32, TextAnchor.UpperLeft, text);
            int rows = Mathf.CeilToInt(items.Length / 2f); float bh = Mathf.Min(100, 640f / Mathf.Max(1, rows)); for (int i = 0; i < items.Length; i++)
            { var act = items[i].act; var b = Box("Item", card.transform, new Vector2(.5f, 1), new Vector2(i % 2 == 0 ? -290 : 290, -260 - i / 2 * bh), new Vector2(560, bh - 12), new Color(.14f, .27f, .31f)); b.raycastTarget = true; var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = b; btn.onClick.AddListener(() => act()); Label(b.transform, Vector2.one * .5f, Vector2.zero, new Vector2(530, bh - 12), 30, TextAnchor.MiddleCenter, items[i].label); }
        }
        public void MissionCard(Mission m, Action go) => Open(m.Title, $"{m.Brief}\nReward: ${m.Reward:N0}", ("Take the job", () => { Close(); go(); }), ("Not now", Close));
        public void PauseMenu()
        {
            if (menu != null) { Close(); return; } var l = new List<(string, Action)> { ("Resume", Close), ("Save", () => { g.SaveNow(true); Close(); }), ("Settings", Settings), ("People I know", Contacts) }; if (g.Runner.Active != null) l.Add(("Abandon job", () => { Close(); g.CancelMission(); })); l.Add(("New game", () => Open("New game", "This erases your progress on this phone.", ("Erase and restart", g.NewGame), ("Keep playing", Close)))); Open("Marlow Bay", $"Jobs done: {g.Save.MissionsDone.Count}/{g.Missions.Count}   Tide markers: {g.Save.Markers.Count}/{g.City.TideMarkers.Count}   Vehicles: {g.Save.Vehicles.Count}   Properties: {g.Save.Properties.Count}", l.ToArray());
        }
        void Settings()
        {
            var s = g.Save; void Set(Action a) { a(); g.ApplySettings(); Settings(); } static float Next(float v, float step, float min, float max) => v + step > max + .01f ? min : v + step;
            Open("Settings", $"{g.Quality.Fps:0} FPS, internal resolution {g.Quality.Scale * 100:0}%", ("Graphics: " + Quality.Names[s.Quality], () => Set(() => s.Quality = (s.Quality + 1) % 4)), ("Frame rate: " + (s.Fps60 ? "60" : "30"), () => Set(() => s.Fps60 = !s.Fps60)), ($"Camera sensitivity: {s.LookSensitivity:0.0}", () => Set(() => s.LookSensitivity = Next(s.LookSensitivity, .2f, .4f, 2.4f))), ($"Steering sensitivity: {s.SteerSensitivity:0.0}", () => Set(() => s.SteerSensitivity = Next(s.SteerSensitivity, .1f, .5f, 1.5f))), ($"Volume: {s.Volume * 100:0}%", () => Set(() => s.Volume = Next(s.Volume, .2f, 0, 1))), ("Back", () => { g.SaveNow(false); Close(); }));
        }
        void Contacts() { var t = new List<string>(); foreach (var c in g.Society.People) { float o = c.OpinionOf(Citizen.PlayerId); if (Mathf.Abs(o) > .05f && t.Count < 8) t.Add($"{c.Name}, {c.Job.ToString().ToLowerInvariant()}: {(o > .5f ? "friend" : o > 0 ? "friendly" : o > -.4f ? "wary" : "hostile")}"); } Open("People I know", "", ("Back", Close)); Label(menu.GetChild(0), new Vector2(.5f, 1), new Vector2(0, -400), new Vector2(1140, 400), 32, TextAnchor.UpperLeft, t.Count == 0 ? "Nobody yet. Go say hello." : string.Join("\n", t)); }

        public void Talk(Citizen c)
        {
            float now = g.Clock.Total; string line = c.ReplyToPlayer(now); void End(MemoryKind k, string reply) { c.Remember(k, Citizen.PlayerId, now); Close(); Say(reply); }
            Open($"{c.Name}, {c.Age}", $"{c.Job}. \"{line}\"", ("Say hello", () => End(MemoryKind.Greeted, c.Traits.Warmth > .4f ? "Nice to see a friendly face." : "Yeah. Hi.")), ("Ask about the day", () => End(MemoryKind.ChattedWith, c.Now switch { Activity.Stroll => "Just getting some air before I head back.", Activity.Socialize => "Meeting someone. They're late, as always.", Activity.Shop => "Out shopping. Prices, honestly!", Activity.Work => $"Heading to work at {c.Work.Name}.", Activity.Eat => "Starving. I'm off to eat.", Activity.Party => "Lantern Strip tonight!", _ => "Going home. Long day." })), ("Give $20", () => { if (g.Economy.Spend(20, "Gift to " + c.Name)) End(MemoryKind.Helped, "Really? Thank you!"); else { Close(); Toast("You can't afford that."); } }), ("Be rude", () => End(MemoryKind.Insulted, c.Traits.Courage > .5f ? "Say that again?" : "Wow. Okay.")), ("Leave", Close));
        }

        public void Shop(Lot l)
        {
            var e = g.Economy; var it = new List<(string, Action)>(); string text = $"You have ${g.Save.Money:N0}."; void Buy(Func<bool> f, string ok) { bool done = f(); if (done) { Toast(ok); g.SaveNow(false); } else Toast("Not possible right now."); Shop(l); }
            switch (l.Kind)
            {
                case LotKind.Dealership: foreach (var v in Catalog.Vehicles) if (v.Price > 0) { var x = v; it.Add(($"{x.Name}  ${x.Price:N0}", () => Buy(() => { if (!e.BuyVehicle(x.Id, g.Save.Vehicles.Count % 8)) return false; g.Retrieve(g.Save.Vehicles[g.Save.Vehicles.Count - 1]); return true; }, x.Name + " is yours"))); } break;
                case LotKind.Clothes: foreach (var o in Catalog.Outfits) { var x = o; bool own = g.Save.Outfits.Contains(x.Id); it.Add((x.Name + (own ? g.Save.Outfit == x.Id ? "  (worn)" : "  (owned)" : $"  ${x.Price:N0}"), () => Buy(() => { if (!e.BuyOutfit(x.Id)) return false; g.Player.Look.WearOutfit(x); g.Law.ChangeOfLook(); return true; }, "Looking good"))); } break;
                case LotKind.Garage:
                    var car = g.Player.Car; if (car != null)
                    {
                        it.Add(($"Repair  ${Catalog.RepairPrice}", () => Buy(() => { if (car.Health >= 100 || !e.Spend(Catalog.RepairPrice, "Repair")) return false; car.Repair(); return true; }, "Good as new"))); it.Add(($"New paint  ${Catalog.PaintPrice}", () => Buy(() => { if (!e.Spend(Catalog.PaintPrice, "Paint job")) return false; car.Repaint((car.Paint + 1) % 8); if (g.Law.State != LawState.Pursuit) g.Law.ChangeOfLook(); return true; }, "Fresh coat")));
                        if (car.Owned != null) it.Add((car.Owned.Engine >= Catalog.MaxEngine ? "Engine fully tuned" : $"Tune engine {car.Owned.Engine + 1}/{Catalog.MaxEngine}  ${Catalog.EnginePrice * (car.Owned.Engine + 1):N0}", () => Buy(() => e.UpgradeEngine(car.Owned), "More power"))); else text += " Stolen vehicles can be repaired and painted, not tuned.";
                    }
                    else { text += g.Save.Vehicles.Count == 0 ? " Drive in to repair or customize a vehicle. You own none yet." : " Pick a vehicle to bring out, or drive in to customize."; for (int i = Mathf.Max(0, g.Save.Vehicles.Count - 9); i < g.Save.Vehicles.Count; i++) { var o = g.Save.Vehicles[i]; it.Add(("Bring out " + Catalog.Vehicle(o.Id).Name, () => { Close(); g.Retrieve(o); })); } } break;
                case LotKind.Restaurant: case LotKind.Gas: case LotKind.Shop: case LotKind.Mall: it.Add(($"Eat something  ${Catalog.MealPrice}", () => Buy(() => { if (!e.Spend(Catalog.MealPrice, "Meal")) return false; g.Player.Health = Mathf.Min(100, g.Player.Health + 40); return true; }, "You feel better"))); break;
                case LotKind.Nightclub: it.Add(("Dance for a while  $30", () => Buy(() => { if (!e.Spend(30, "Cover charge")) return false; g.Clock.Advance(1); foreach (var c in g.Society.People) if (!c.Travelling && c.At == l) c.Remember(MemoryKind.Greeted, Citizen.PlayerId, g.Clock.Total); return true; }, "You met a few regulars"))); break;
                case LotKind.Hospital: it.Add(("Treatment  $100", () => Buy(() => { if (!e.Spend(100, "Treatment")) return false; g.Player.Health = 100; return true; }, "Patched up"))); break;
                case LotKind.Police: text = g.Law.CrimesOnRecord == 0 ? "Your record is clean." : $"Incidents on file today: {g.Law.CrimesOnRecord}."; break;
            }
            foreach (var p in Catalog.Properties)
            {
                if (g.Home(p.Id) != l) continue; var x = p; if (!g.Save.Properties.Contains(x.Id)) it.Add(($"Buy {x.Name}  ${x.Price:N0}" + (x.DailyIncome > 0 ? $" (+${x.DailyIncome:N0}/day)" : ""), () => Buy(() => e.BuyProperty(x.Id), "You own " + x.Name)));
                else if (x.Kind == LotKind.House || x.Kind == LotKind.Villa) it.Add(("Sleep until morning", () => { int d = g.Clock.Advance((31 - g.Clock.Hour) % 24); if (d > 0) e.CollectIncome(d); g.Player.Health = 100; Close(); Fade("Good morning."); g.SaveNow(true); }));
            }
            it.Add(("Leave", Close)); Open(l.Name, text, it.ToArray());
        }
    }
}
