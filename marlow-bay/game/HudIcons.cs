using Godot;

namespace MarlowBay
{
    /// <summary>Pictogrammes de l'interface, tracés en vectoriel : nets à toute taille d'écran, aucune image à charger.</summary>
    public static class Icon
    {
        static Vector2 at; static float size, thick; static Color ink;
        static Vector2 P(float x, float y) => at + new Vector2(x, y) * size;
        static void Line(params float[] q) { var v = new Vector2[q.Length / 2]; for (int i = 0; i < v.Length; i++) v[i] = P(q[2 * i], q[2 * i + 1]); Pen.Path(v, ink, thick); Dot(q[0], q[1], thick / size * .5f); Dot(q[^2], q[^1], thick / size * .5f); }
        static void Fill(params float[] q) { var v = new Vector2[q.Length / 2]; for (int i = 0; i < v.Length; i++) v[i] = P(q[2 * i], q[2 * i + 1]); Pen.Poly(v, ink); }
        static void Dot(float x, float y, float r) => Pen.Circle(P(x, y), r * size, ink);
        static void Ring(float x, float y, float r, float a = 0, float b = 360) => Pen.Arc(P(x, y), r * size, Mathf.DegToRad(a), Mathf.DegToRad(b), ink, thick);
        static void Box(float x0, float y0, float x1, float y1) => Line(x0, y0, x1, y0, x1, y1, x0, y1, x0, y0);
        /// <summary>Ajoute au dessin en cours (Pen) un pictogramme centré en p, de demi-taille s. Rend faux si le nom est inconnu.</summary>
        public static bool Draw(string name, Vector2 p, float s, Color k, float weight = .17f)
        {
            at = p; size = s; ink = k; thick = Mathf.Max(1.5f, s * weight);
            switch (name)
            {
                case "up": Line(-.55f, 0, 0, -.6f, .55f, 0); Line(0, -.55f, 0, .7f); break;
                case "down": Line(-.55f, 0, 0, .6f, .55f, 0); Line(0, .55f, 0, -.7f); break;
                case "fly": Fill(-.12f, -.85f, .12f, -.85f, .15f, .75f, -.15f, .75f); Fill(-.9f, .12f, 0, -.35f, .9f, .12f, .9f, .28f, 0, .08f, -.9f, .28f); Fill(-.38f, .8f, 0, .5f, .38f, .8f); break;
                case "bail": Ring(0, -.1f, .75f, 180, 360); Line(-.75f, -.1f, .75f, -.1f); Line(-.75f, -.1f, 0, .75f, .75f, -.1f); Dot(0, .75f, .16f); break;
                case "take": Box(-.7f, -.1f, .7f, .7f); Line(0, -.85f, 0, .3f); Line(-.3f, 0, 0, .32f, .3f, 0); break;
                case "jump": Line(-.7f, .05f, 0, -.65f, .7f, .05f); Line(-.7f, .7f, 0, 0, .7f, .7f); break;
                case "run": Line(-.75f, -.6f, -.15f, 0, -.75f, .6f); Line(-.05f, -.6f, .55f, 0, -.05f, .6f); break;
                case "gas": Line(-.35f, -.85f, .35f, -.85f, .5f, .85f, -.5f, .85f, -.35f, -.85f); Line(-.16f, -.42f, .16f, -.42f); Line(-.2f, 0, .2f, 0); Line(-.23f, .42f, .23f, .42f); break;
                case "brake": Line(-.85f, -.5f, .85f, -.5f, .75f, .5f, -.75f, .5f, -.85f, -.5f); foreach (float x in new[] { -.36f, 0, .36f }) Line(x, -.2f, x, .2f); break;
                case "drift": Ring(0, 0, .5f); Line(0, -.22f, 0, .06f); Dot(0, .26f, .08f); Ring(0, 0, .85f, 140, 220); Ring(0, 0, .85f, -40, 40); break;
                case "view": Box(-.8f, -.42f, .8f, .62f); Line(-.32f, -.42f, -.2f, -.72f, .2f, -.72f, .32f, -.42f); Ring(0, .1f, .28f); break;
                case "drive": Ring(0, 0, .8f); Dot(0, 0, .2f); Line(-.75f, -.1f, -.1f, 0); Line(.75f, -.1f, .1f, 0); Line(0, .1f, 0, .75f); break;
                case "ride": Ring(-.4f, -.3f, .28f); Ring(.4f, -.3f, .28f); Line(-.85f, .65f, -.75f, .25f, -.05f, .25f, 0, .65f); Line(0, .65f, .1f, .25f, .75f, .25f, .85f, .65f); break;
                case "say": Line(-.35f, .4f, -.8f, .4f, -.8f, -.65f, .8f, -.65f, .8f, .4f, .05f, .4f, -.35f, .8f, -.35f, .4f); foreach (float x in new[] { -.38f, 0, .38f }) Dot(x, -.12f, .09f); break;
                case "exit": Line(.1f, -.8f, -.7f, -.8f, -.7f, .8f, .1f, .8f); Line(-.2f, 0, .8f, 0); Line(.45f, -.35f, .8f, 0, .45f, .35f); break;
                case "enter": Line(-.1f, -.8f, .7f, -.8f, .7f, .8f, -.1f, .8f); Line(-.8f, 0, .2f, 0); Line(-.15f, -.35f, .2f, 0, -.15f, .35f); break;
                case "talk": Line(-.35f, .4f, -.8f, .4f, -.8f, -.65f, .8f, -.65f, .8f, .4f, .05f, .4f, -.35f, .8f, -.35f, .4f); foreach (float x in new[] { -.38f, 0, .38f }) Dot(x, -.12f, .09f); break;
                case "start": Line(-.55f, -.8f, -.55f, .85f); Fill(-.5f, -.75f, .7f, -.4f, -.5f, .05f); break;
                case "garage": Ring(-.38f, -.38f, .36f, 20, 250); Line(-.1f, -.1f, .65f, .65f); break;
                case "menu": foreach (float y in new[] { -.5f, 0, .5f }) Line(-.65f, y, .65f, y); break;
                case "coin": Ring(0, 0, .78f); Line(.25f, -.3f, -.05f, -.42f, -.27f, -.22f, .27f, .2f, .05f, .42f, -.27f, .3f); Line(0, -.55f, 0, .55f); break;
                case "sun": Dot(0, 0, .38f); for (int i = 0; i < 8; i++) { float a = i * Mathf.Pi / 4, x = Mathf.Cos(a), y = Mathf.Sin(a); Line(x * .62f, y * .62f, x * .85f, y * .85f); } break;
                case "moon": { var v = new float[44]; for (int i = 0; i < 11; i++) { float a = Mathf.DegToRad(-60 - i * 24); v[2 * i] = Mathf.Cos(a) * .75f; v[2 * i + 1] = Mathf.Sin(a) * .75f; } Vector2 p0 = new(v[0], v[1]), p1 = new(v[20], v[21]), mid = (p0 + p1) * .5f, side = new Vector2(-(p1 - p0).Y, (p1 - p0).X).Normalized() * .42f; if ((mid + side).Length() > (mid - side).Length()) side = -side; for (int i = 0; i < 11; i++) { float t = (i + .5f) / 11; var q = p1.Lerp(p0, t) + side * 4 * t * (1 - t); v[22 + 2 * i] = q.X; v[23 + 2 * i] = q.Y; } Fill(v); break; }
                case "cloud": Dot(-.38f, .16f, .34f); Dot(.05f, -.12f, .42f); Dot(.45f, .18f, .32f); Fill(-.38f, .1f, .45f, .1f, .45f, .5f, -.38f, .5f); break;
                case "rain": Dot(-.38f, -.2f, .3f); Dot(.05f, -.42f, .36f); Dot(.45f, -.18f, .28f); Fill(-.38f, -.3f, .45f, -.3f, .45f, .1f, -.38f, .1f); foreach (float x in new[] { -.35f, .05f, .45f }) Line(x, .35f, x - .15f, .75f); break;
                case "pin": Ring(0, -.25f, .5f, 150, 390); Line(-.43f, 0, 0, .85f, .43f, 0); Dot(0, -.25f, .17f); break;
                case "clock": Ring(0, 0, .78f); Line(0, -.42f, 0, 0, .32f, .2f); break;
                case "heart": Dot(-.36f, -.22f, .4f); Dot(.36f, -.22f, .4f); Fill(-.72f, -.04f, 0, -.3f, .72f, -.04f, 0, .8f); break;
                case "bolt": Fill(.2f, -.9f, -.55f, .12f, -.08f, .12f, -.2f, .9f, .55f, -.18f, .08f, -.18f); break;
                case "shield": Fill(0, -.85f, .7f, -.55f, .62f, .2f, 0, .9f, -.62f, .2f, -.7f, -.55f); break;
                case "star": { var v = new float[20]; for (int i = 0; i < 10; i++) { float a = -Mathf.Pi / 2 + i * Mathf.Pi / 5, r = i % 2 == 0 ? .92f : .42f; v[2 * i] = Mathf.Cos(a) * r; v[2 * i + 1] = Mathf.Sin(a) * r; } Fill(v); break; }
                case "eye": Line(-.85f, 0, -.45f, -.38f, 0, -.5f, .45f, -.38f, .85f, 0, .45f, .38f, 0, .5f, -.45f, .38f, -.85f, 0); Dot(0, 0, .22f); break;
                case "diamond": Fill(0, -.9f, .6f, 0, 0, .9f, -.6f, 0); break;
                case "race": Line(-.7f, -.8f, -.7f, .85f); Line(-.7f, -.75f, .75f, -.75f, .75f, .2f, -.7f, .2f); for (int i = 0; i < 4; i++) for (int j = 0; j < 2; j++) if ((i + j) % 2 == 0) { float x = -.7f + i * .3625f, y = -.75f + j * .475f; Fill(x, y, x + .3625f, y, x + .3625f, y + .475f, x, y + .475f); } break;
                case "give up": Dot(0, -.38f, .22f); Line(-.75f, -.8f, -.62f, -.2f, -.28f, .1f, .28f, .1f, .62f, -.2f, .75f, -.8f); Line(-.28f, .1f, -.28f, .85f); Line(.28f, .1f, .28f, .85f); break;
                case "play": Fill(-.45f, -.7f, .7f, 0, -.45f, .7f); break;
                case "save": Line(-.7f, -.7f, .4f, -.7f, .7f, -.4f, .7f, .7f, -.7f, .7f, -.7f, -.7f); Line(-.35f, -.65f, -.35f, -.2f, .25f, -.2f, .25f, -.65f); Line(-.4f, .65f, -.4f, .2f, .4f, .2f, .4f, .65f); break;
                case "map": Line(-.8f, -.5f, -.27f, -.72f, .27f, -.5f, .8f, -.72f, .8f, .5f, .27f, .72f, -.27f, .5f, -.8f, .72f, -.8f, -.5f); Line(-.27f, -.72f, -.27f, .5f); Line(.27f, -.5f, .27f, .72f); break;
                case "cab": Line(-.85f, .45f, -.85f, 0, -.5f, -.1f, -.3f, -.45f, .35f, -.45f, .55f, -.1f, .85f, 0, .85f, .45f, -.85f, .45f); Line(-.12f, -.7f, .16f, -.7f); Dot(-.45f, .5f, .2f); Dot(.45f, .5f, .2f); break;
                case "people": Ring(-.25f, -.38f, .3f); Line(-.8f, .7f, -.72f, .25f, -.25f, .1f, .22f, .25f, .3f, .7f); Ring(.42f, -.3f, .24f, -110, 110); Line(.5f, .12f, .78f, .28f, .85f, .7f); break;
                case "news": Box(-.75f, -.7f, .75f, .7f); Line(-.45f, -.35f, .45f, -.35f); Line(-.45f, 0, .45f, 0); Line(-.45f, .35f, .1f, .35f); break;
                case "gear": Ring(0, 0, .26f); Ring(0, 0, .56f); for (int i = 0; i < 8; i++) { float a = i * Mathf.Pi / 4, x = Mathf.Cos(a), y = Mathf.Sin(a); Line(x * .6f, y * .6f, x * .82f, y * .82f); } break;
                case "cross": Line(-.55f, -.55f, .55f, .55f); Line(.55f, -.55f, -.55f, .55f); break;
                case "check": Line(-.65f, .05f, -.18f, .5f, .7f, -.5f); break;
                case "back": Line(.7f, 0, -.65f, 0); Line(-.15f, -.5f, -.65f, 0, -.15f, .5f); break;
                case "restart": Ring(0, 0, .65f, -40, 250); Fill(.2f, -.62f, .85f, -.68f, .62f, -.08f); break;
                case "info": Ring(0, 0, .78f); Dot(0, -.38f, .1f); Line(0, -.08f, 0, .42f); break;
                case "alert": Line(0, -.75f, .85f, .65f, -.85f, .65f, 0, -.75f); Line(0, -.25f, 0, .2f); Dot(0, .42f, .08f); break;
                case "fork": Line(-.45f, -.85f, -.45f, .85f); Line(-.75f, -.85f, -.75f, -.25f, -.45f, -.05f, -.15f, -.25f, -.15f, -.85f); Line(.4f, .85f, .4f, -.85f, .72f, -.6f, .72f, .1f, .4f, .1f); break;
                case "cart": Line(-.85f, -.6f, -.55f, -.6f, -.3f, .3f, .55f, .3f, .75f, -.3f, -.45f, -.3f); Dot(-.2f, .62f, .13f); Dot(.45f, .62f, .13f); break;
                case "phone": Line(-.45f, -.85f, .45f, -.85f, .45f, .85f, -.45f, .85f, -.45f, -.85f); Line(-.12f, .62f, .12f, .62f); break;
                case "home": Line(-.8f, .05f, 0, -.7f, .8f, .05f); Line(-.55f, -.1f, -.55f, .7f, .55f, .7f, .55f, -.1f); break;
                case "sound": Fill(-.75f, -.25f, -.4f, -.25f, 0, -.6f, 0, .6f, -.4f, .25f, -.75f, .25f); Ring(.05f, 0, .4f, -50, 50); Ring(.05f, 0, .72f, -50, 50); break;
                case "drink": Line(-.5f, -.55f, -.36f, .75f, .36f, .75f, .5f, -.55f, -.5f, -.55f); Line(-.44f, -.1f, .44f, -.1f); Line(.1f, -.55f, .3f, -.95f); break;
                case "eat": Line(-.45f, -.8f, -.45f, .85f); Line(-.72f, -.8f, -.72f, -.3f, -.18f, -.3f, -.18f, -.8f); Line(.45f, .85f, .45f, -.8f, .22f, -.5f, .22f, .05f, .45f, .1f); break;
                case "put down": Line(-.8f, .75f, .8f, .75f); Line(0, -.8f, 0, .4f); Line(-.38f, .05f, 0, .42f, .38f, .05f); break;
                case "stop": Fill(-.55f, -.55f, .55f, -.55f, .55f, .55f, -.55f, .55f); break;
                case "music": Dot(-.45f, .5f, .28f); Dot(.45f, .35f, .28f); Line(-.2f, .5f, -.2f, -.65f, .7f, -.8f, .7f, .35f); break;
                case "radio": Box(-.8f, -.3f, .8f, .7f); Line(-.5f, -.3f, .55f, -.85f); Ring(-.35f, .2f, .27f); Line(.15f, 0, .6f, 0); Line(.15f, .38f, .6f, .38f); break;
                case "shirt": Line(-.3f, -.7f, -.85f, -.35f, -.65f, .05f, -.45f, -.05f, -.45f, .75f, .45f, .75f, .45f, -.05f, .65f, .05f, .85f, -.35f, .3f, -.7f, 0, -.45f, -.3f, -.7f); break;
                case "gun": Fill(-.85f, -.45f, .85f, -.45f, .85f, -.08f, -.85f, -.08f); Fill(-.8f, -.1f, -.3f, -.1f, -.48f, .72f, -.92f, .72f); Ring(-.12f, -.02f, .26f, 0, 150); break;
                case "fire": Fill(-.32f, -.2f, .32f, -.2f, .32f, .8f, -.32f, .8f); Fill(-.32f, -.3f, -.22f, -.66f, 0, -.9f, .22f, -.66f, .32f, -.3f); break;
                case "aim": Ring(0, 0, .58f); foreach (var (x, y) in new[] { (0f, -1f), (0f, 1f), (-1f, 0f), (1f, 0f) }) Line(x * .35f, y * .35f, x * .88f, y * .88f); Dot(0, 0, .08f); break;
                case "reload": Ring(0, 0, .62f, -200, 60); Fill(.02f, .42f, .52f, .3f, .5f, .84f); Fill(-.13f, -.22f, .13f, -.22f, .13f, .3f, -.13f, .3f); break;
                case "gift": Box(-.7f, -.2f, .7f, .7f); Line(-.8f, -.2f, .8f, -.2f); Line(0, -.2f, 0, .7f); Line(0, -.25f, -.4f, -.7f, -.5f, -.3f, 0, -.25f, .5f, -.3f, .4f, -.7f, 0, -.25f); break;
                default: return false;
            }
            return true;
        }
        /// <summary>Pictogramme d'une ligne de menu, d'après son texte.</summary>
        public static string For(string t)
        {
            bool B(string s) => t.StartsWith(s, System.StringComparison.Ordinal);
            return t == "Phone" ? "phone" : t == "Main menu" ? "home" : t is "Heists" or "Heist plan" ? "star" : t == "Controls" ? "drive" : B("Resume") || B("Take the job") ? "play" : B("Save") ? "save" : t == "Map" ? "map" : B("Call a cab") ? "cab" : B("People") || B("Play online") || B("Online game") || B("Join") || B("Go to ") ? "people" : B("Town news") || B("Heard") ? "news" : B("Settings") || B("Graphics") ? "gear" : B("Abandon") || B("Not now") || B("Be rude") ? "cross" : B("New game") || B("Erase") ? "restart" : B("Back") || B("Leave") || B("Keep playing") ? "back"
                : B("Say ") || B("Name") || B("What are") ? "talk" : B("How's") ? "heart" : B("Give") ? "gift" : B("Repair") || B("New paint") || B("Tune") || B("Engine") ? "garage" : B("Harrow") || B("Tanaro Hornet") || B("Holt Breakwater") || B("Orlan Sentinel") ? t.Contains("ammo") ? "fire" : "gun" : B("Bring out") ? "drive" : B("Buy") ? "home" : B("Sleep") || B("Rent a room") ? "moon" : B("Frame rate") ? "clock" : B("Camera") ? "view" : B("Steering") ? "drive" : B("Volume") ? "sound" : B("Host") ? "home" : B("Create") ? "play" : B("Look") ? "eye" : B("Players can") ? "aim" : B("Server") ? "gear" : B("Train") ? "bolt" : B("Treatment") ? "heart" : B("Eat") ? "heart" : "";
        }
    }
}
