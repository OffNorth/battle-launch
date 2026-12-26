using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Jeux du casino, vus de la table : cartes, rouleaux et cylindre dessinés, mise réglée par jetons. Argent fictif de la partie uniquement.
    /// Les règles sont dans core/Casino.cs ; ici, l'affichage et le rythme.
    /// </summary>
    public sealed partial class Tables : Control
    {
        Game g; string id; bool vip; int stake = 50; Control panel; Felt felt; Blackjack jack; Baccarat bac; Holdem poker; readonly Rng rng = new((int)(Time.GetTicksUsec() & 0xFFFFF)); string note = ""; int won; float shake; static readonly string[] Titles = { "slots", "Harbor Lights slots", "blackjack", "Blackjack", "baccarat", "Baccarat", "roulette", "Roulette", "holdem", "Poker against the house", "wheel", "Daily prize wheel" };
        Baccarat.On side; Roulette.Bet bet = Roulette.Bet.Red; int number = 7, landed = -1, prize = -1; readonly int[] reels = { 5, 5, 5 }; float spinT; Action done; public static Tables Now { get; private set; } public string Note => note; public int Stake => stake; public int Won => won; public bool Spinning => spinT > 0; Tables() { }
        int Max => vip ? Limits.VipMax : Limits.TableMax;
        public static Tables Open(Game g, string id, bool vip = false)
        {
            Now?.Leave(); var shoe = new Shoe(new Rng((int)(Time.GetTicksUsec() & 0xFFFFFF) + 7), 6); var t = new Tables { g = g, id = id, vip = vip, Name = "Tables", MouseFilter = MouseFilterEnum.Stop, jack = new Blackjack(shoe), bac = new Baccarat(shoe), poker = new Holdem(new Shoe(new Rng((int)(Time.GetTicksUsec() & 0xFFFFF) + 3), 1)) }; if (vip) t.stake = 500; g.Hud.AddChild(t); t.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); Now = t; g.Hud.Cover(true); t.Lay(); return t;
        }
        public void Leave() { if (Now != this) return; if (jack.State == Hand.Playing) jack.Stand(); Settle(); Now = null; g.Hud.Cover(false); QueueFree(); g.SaveNow(false); }
        int owed; void Settle() { if (owed <= 0) return; g.Economy.Win(owed); won = owed; owed = 0; }
        bool Bet(int amount) { won = 0; if (g.Economy.Bet(amount)) { Sfx.Chip(); return true; } note = g.Save.LossLimit > 0 && g.Save.LostToday + amount > g.Save.LossLimit ? "You reached the daily limit you set at the cashier." : "You don't have that much on you."; Lay(); return false; }
        void Chips(int way) { int i = 0; while (i < Limits.Chips.Length - 1 && Limits.Chips[i] < stake) i++; stake = Limits.Chips[Mathf.Clamp(i + way, 0, Limits.Chips.Length - 1)]; if (stake > Max) stake = Max; Sfx.Chip(); Lay(); }

        // ---- Une manche ---------------------------------------------------------------------------------
        public void Deal()
        {
            if (spinT > 0 || !Bet(stake)) return; note = ""; switch (id)
            {
                case "blackjack": jack.Deal(stake); Sfx.Flick(); Jack(); break; case "baccarat": bac.Play(side, stake); Sfx.Flick(); note = bac.Result; owed = bac.Paid; Settle(); break; case "holdem": poker.Deal(stake); Sfx.Flick(); note = "Follow for " + Cash(stake * 2) + ", or fold."; break;
                case "slots": { int a = Slots.Reel(rng), b = Slots.Reel(rng), c = Slots.Reel(rng); owed = Slots.Pay(a, b, c, stake); Spin(1.9f, () => { reels[0] = a; reels[1] = b; reels[2] = c; note = owed > 0 ? "" : "No luck this time."; }); break; }
                case "roulette": landed = -1; { int n = rng.Range(0, 37); owed = Roulette.Pay(bet, number, stake, n); to = n; Spin(3.6f, () => { landed = n; note = $"{n} {(n == 0 ? "green" : Roulette.Red(n) ? "red" : "black")}"; }); } break;
            } Lay();
        }
        int to; void Spin(float t, Action end) { spinT = t; felt.Long = t; done = end; }
        void Jack() { if (jack.State == Hand.Done) { note = jack.Result; owed = jack.Paid; Settle(); } }
        public void Act(string what)
        {
            if (spinT > 0 || what != "wheel" && (id == "holdem" ? poker.State : jack.State) != Hand.Playing) return; switch (what) { case "hit": jack.Hit(); Sfx.Flick(); Jack(); break; case "stand": jack.Stand(); Sfx.Flick(); Jack(); break; case "double": if (Bet(stake)) { jack.Double(); Sfx.Flick(); Jack(); } break; case "call": if (Bet(stake * 2)) { poker.Call(); Sfx.Flick(); note = poker.Result; owed = poker.Paid; Settle(); } break; case "fold": poker.Fold(); note = poker.Result; break;
                case "wheel": if (!DailyWheel.Ready(g.Save)) { note = "One spin a day. Come back tomorrow."; break; } prize = DailyWheel.Spin(g.Save, rng); to = prize; Spin(4, () => { var (name, money) = DailyWheel.Slices[prize]; note = "You win " + name + "!"; if (money > 0) g.Economy.Earn(money, "Prize wheel"); else { g.Save.Food = 100; } Sfx.Chime(); }); break; } Lay();
        }
        public override void _Process(double d)
        {
            if (spinT > 0) { float was = spinT; spinT -= (float)d; if ((int)(was * 9) != (int)(spinT * 9)) Sfx.Tick(); if (spinT <= 0) { spinT = 0; done?.Invoke(); done = null; Settle(); if (won > 0) Sfx.Chime(); Lay(); } } felt.Time2 += (float)d; felt.QueueRedraw();
        }
        static string Cash(int v) => $"${v:N0}";

        // ---- Écran --------------------------------------------------------------------------------------
        void Lay()
        {
            if (felt == null) { felt = new Felt { T = this, MouseFilter = MouseFilterEnum.Ignore }; AddChild(felt); felt.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); } panel?.QueueFree(); panel = new Control { MouseFilter = MouseFilterEnum.Ignore }; AddChild(panel); panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); float W = Mathf.Max(1920, Size.X), Y = 1080 - 128; bool free = spinT <= 0, playing = id == "blackjack" && jack.State == Hand.Playing || id == "holdem" && poker.State == Hand.Playing;
            var row = new HBoxContainer { Position = new Vector2(W * .5f - 700, Y), CustomMinimumSize = new Vector2(1400, 0) }; row.AddThemeConstantOverride("separation", 16); panel.AddChild(row); void Key(string s, string v, bool on, Action a) { var b = Workshop.Btn(s, v, on, a, 92, 31); b.Disabled = !free; row.AddChild(b); }
            if (id == "wheel") { if (DailyWheel.Ready(g.Save)) Key("Spin", "", true, () => Act("wheel")); } else if (playing) { if (id == "blackjack") { Key("Hit", "", true, () => Act("hit")); Key("Stand", "", false, () => Act("stand")); if (jack.CanDouble) Key("Double", Cash(stake), false, () => Act("double")); } else { Key("Call", Cash(stake * 2), true, () => Act("call")); Key("Fold", "", false, () => Act("fold")); } }
            else { Key("Less", "", false, () => Chips(-1)); Key("More", "", false, () => Chips(1)); Key(id is "slots" or "roulette" ? "Spin" : "Deal", Cash(stake), true, Deal); } if (!playing) Key("Leave", "", false, Leave);
            if (id == "baccarat" && !playing) { var r = new HBoxContainer { Position = new Vector2(W * .5f - 480, Y - 108), CustomMinimumSize = new Vector2(960, 0) }; r.AddThemeConstantOverride("separation", 16); panel.AddChild(r); foreach (var (s, pay) in new[] { (Baccarat.On.Player, "1 to 1"), (Baccarat.On.Banker, "0.95 to 1"), (Baccarat.On.Tie, "8 to 1") }) { var q = s; r.AddChild(Workshop.Btn(s.ToString(), pay, side == s, () => { side = q; Lay(); }, 84, 29)); } }
            if (id == "roulette")
            {
                var grid = new GridContainer { Columns = 12, Position = new Vector2(W * .5f - 90, 210) }; grid.AddThemeConstantOverride("h_separation", 6); grid.AddThemeConstantOverride("v_separation", 6); panel.AddChild(grid); for (int r = 2; r >= 0; r--) for (int c = 0; c < 12; c++) { int n = c * 3 + r + 1; bool on = bet == Roulette.Bet.Number && number == n; grid.AddChild(Num(n, on, () => { bet = Roulette.Bet.Number; number = n; Lay(); })); }
                var out1 = new GridContainer { Columns = 3, Position = new Vector2(W * .5f - 90, 480), CustomMinimumSize = new Vector2(840, 0) }; out1.AddThemeConstantOverride("h_separation", 12); out1.AddThemeConstantOverride("v_separation", 12); panel.AddChild(out1); foreach (var (b, s) in new[] { (Roulette.Bet.Red, "Red"), (Roulette.Bet.Black, "Black"), (Roulette.Bet.Number, "Zero"), (Roulette.Bet.Even, "Even"), (Roulette.Bet.Odd, "Odd"), (Roulette.Bet.Low, "1 to 18"), (Roulette.Bet.High, "19 to 36"), (Roulette.Bet.Dozen1, "1st dozen"), (Roulette.Bet.Dozen2, "2nd dozen"), (Roulette.Bet.Dozen3, "3rd dozen") }) { var q = b; bool zero = b == Roulette.Bet.Number; out1.AddChild(Workshop.Btn(s, zero ? "35 to 1" : b >= Roulette.Bet.Dozen1 ? "2 to 1" : "1 to 1", bet == b && (!zero || number == 0), () => { bet = q; if (zero) number = 0; Lay(); }, 74, 27)); }
            }
        }
        static Button Num(int n, bool on, Action act) { var b = new Button { Text = n.ToString(), FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(64, 78) }; b.AddThemeFontOverride("font", Ui.Bold); b.AddThemeFontSizeOverride("font_size", 27); b.AddThemeColorOverride("font_color", on ? new Color(.09f, .12f, .14f) : Hud.Ink); foreach (string s in new[] { "normal", "hover", "pressed" }) b.AddThemeStyleboxOverride(s, Ui.Box(on ? Hud.Amber : Roulette.Red(n) ? new Color(.66f, .16f, .15f) : new Color(.11f, .12f, .13f), 10, new Color(1, 1, 1, .12f))); b.Pressed += act; return b; }

        /// <summary>Le tapis : tout ce qui n'est pas un bouton.</summary>
        sealed partial class Felt : Control
        {
            public Tables T; public float Time2, Long = 1; static readonly Color Paper = new(.97f, .96f, .92f), Red = new(.76f, .14f, .13f), Black = new(.1f, .11f, .12f), Gold = new(.92f, .74f, .36f);
            void Say(string s, float x, float y, int size, Color c, bool mid = true) { float w = Ui.Wide(Ui.Bold, s, size); DrawString(Ui.Bold, new Vector2(mid ? x - w * .5f : x, y), s, HorizontalAlignment.Left, -1, size, c); }
            void Suit(int s, Vector2 c, float r, Color k) { switch (s) { case 0: case 3: { DrawCircle(c + new Vector2(-r * .42f, r * .12f), r * .46f, k); DrawCircle(c + new Vector2(r * .42f, r * .12f), r * .46f, k); if (s == 0) DrawColoredPolygon(new[] { c + new Vector2(0, -r), c + new Vector2(r * .84f, r * .1f), c + new Vector2(-r * .84f, r * .1f) }, k); else DrawCircle(c + new Vector2(0, -r * .5f), r * .46f, k); DrawColoredPolygon(new[] { c, c + new Vector2(r * .34f, r), c + new Vector2(-r * .34f, r) }, k); break; } case 1: DrawCircle(c + new Vector2(-r * .4f, -r * .34f), r * .47f, k); DrawCircle(c + new Vector2(r * .4f, -r * .34f), r * .47f, k); DrawColoredPolygon(new[] { c + new Vector2(-r * .82f, -r * .12f), c + new Vector2(r * .82f, -r * .12f), c + new Vector2(0, r) }, k); break; default: DrawColoredPolygon(new[] { c + new Vector2(0, -r), c + new Vector2(r * .72f, 0), c + new Vector2(0, r), c + new Vector2(-r * .72f, 0) }, k); break; } }
            void Card1(Vector2 at, int c, bool hidden = false, float s = 1) { var r = new Rect2(at, new Vector2(124, 176) * s); DrawStyleBox(Ui.Box(hidden ? new Color(.16f, .26f, .4f) : Paper, 12, new Color(0, 0, 0, .35f), 2, 6), r); if (hidden) { DrawRect(r.Grow(-12), new Color(.92f, .74f, .36f, .8f), false, 3); return; } var k = Card.Red(c) ? Red : Black; DrawString(Ui.Bold, at + new Vector2(12, 44) * s, Card.Name(c), HorizontalAlignment.Left, -1, (int)(40 * s), k); Suit(Card.Suit(c), at + new Vector2(80, 112) * s, 30 * s, k); }
            void Row(List<int> h, float cx, float y, int hide = -1) { float step = Mathf.Min(140, 700f / Mathf.Max(1, h.Count)), x = cx - (h.Count - 1) * step * .5f - 62; for (int i = 0; i < h.Count; i++) Card1(new Vector2(x + i * step, y), h[i], i == hide); }
            public override void _Draw()
            {
                float W = Size.X, cx = W * .5f; string title = Titles[Array.IndexOf(Titles, T.id) + 1]; DrawRect(new Rect2(0, 0, W, Size.Y), new Color(.02f, .04f, .05f, .55f)); DrawStyleBox(Ui.Box(new Color(.045f, .1f, .12f, .93f), 28, new Color(1, 1, 1, .1f), 2, 12), new Rect2(cx - 880, 24, 1760, 906)); Say((T.vip ? "VIP  " : "") + title, cx - 850, 86, 44, Hud.Ink, false); string cash = Cash(T.g.Save.Money); Say(cash, cx + 850 - Ui.Wide(Ui.Bold, cash, 40), 84, 40, Hud.Amber, false); Say("Play money only", cx + 850 - Ui.Wide(Ui.Bold, "Play money only", 22), 116, 22, Ui.Dim, false);
                switch (T.id)
                {
                    case "blackjack": { var j = T.jack; bool done = j.State == Hand.Done; if (j.Mine.Count == 0) { Say("Dealer draws to 16 and stands on 17. Blackjack pays 3 to 2.", cx, 470, 32, Ui.Dim); break; } Say(done ? $"Dealer  {Blackjack.Points(j.House)}" : "Dealer", cx, 176, 32, Ui.Dim); Row(j.House, cx, 200, done ? -1 : 1); Row(j.Mine, cx, 520); Say($"You  {Blackjack.Points(j.Mine)}", cx, 740, 34, Hud.Ink); break; }
                    case "baccarat": { var b = T.bac; if (b.P.Count == 0) { Say("Bet on the hand closest to nine.", cx, 420, 32, Ui.Dim); break; } Say($"Player  {Baccarat.Points(b.P)}", cx - 400, 230, 34, Hud.Ink); Row(b.P, cx - 400, 260); Say($"Banker  {Baccarat.Points(b.B)}", cx + 400, 230, 34, Hud.Ink); Row(b.B, cx + 400, 260); break; }
                    case "holdem": { var p = T.poker; if (p.Mine.Count == 0) { Say("Ante, see three cards, then follow for double or fold. The house needs a pair of fours.", cx, 470, 30, Ui.Dim); break; } bool done = p.State == Hand.Done; Say("House", cx - 560, 176, 30, Ui.Dim); Row(p.House, cx - 560, 200, -1); if (!done) { Card1(new Vector2(cx - 560 - 132, 200), 0, true); Card1(new Vector2(cx - 560 + 8, 200), 0, true); } Row(p.Board, cx + 120, 330); Say("You", cx - 560, 500, 30, Ui.Dim); Row(p.Mine, cx - 560, 524); break; }
                    case "slots": { bool on = T.spinT > 0; float t = Long - T.spinT; DrawStyleBox(Ui.Box(new Color(.36f, .08f, .11f), 30, Gold, 6), new Rect2(cx - 480, 170, 960, 470)); for (int i = 0; i < 3; i++) { var r = new Rect2(cx - 430 + i * 295, 220, 270, 370); DrawStyleBox(Ui.Box(Paper, 16), r); bool still = !on || T.spinT < (2 - i) * .45f; int s = still && !on ? T.reels[i] : (int)(Time2 * 17 + i * 2) % 6; Symbol(s, r.GetCenter() + new Vector2(0, still ? 0 : Mathf.PosMod(Time2 * 900 + i * 90, 160) - 80), 92); } if (!on) for (int i = 0; i < 6; i++) { float x = cx - 750 + i * 250; Symbol(i, new Vector2(x + 66, 716), 26); Say("x" + Slots.Pay(i, i, i, 1), x + 104, 728, 30, Ui.Dim, false); } break; }
                    case "roulette": { float a = T.spinT > 0 ? Ease(1 - T.spinT / Long) : 1; int idx = Array.IndexOf(Roulette.Wheel, T.spinT > 0 || T.landed >= 0 ? T.to : 0); var o = new Vector2(cx - 500, 480); DrawCircle(o, 318, new Color(.3f, .17f, .1f)); DrawCircle(o, 292, Gold); float turn = -idx * Mathf.Tau / 37 - Mathf.Pi * .5f + (1 - a) * 14; for (int i = 0; i < 37; i++) { float q = turn + i * Mathf.Tau / 37, w = Mathf.Pi / 37; int n = Roulette.Wheel[i]; var pts = new Vector2[6]; for (int s = 0; s < 3; s++) { float z = q - w + s * w; pts[s] = o + Vector2.FromAngle(z) * 286; pts[5 - s] = o + Vector2.FromAngle(z) * 190; } DrawColoredPolygon(pts, n == 0 ? new Color(.16f, .55f, .3f) : Roulette.Red(n) ? Red : Black); DrawSetTransform(o + Vector2.FromAngle(q) * 262, q + Mathf.Pi * .5f); Say(n.ToString(), 0, 10, 24, Paper); DrawSetTransform(Vector2.Zero); } DrawCircle(o, 188, new Color(.3f, .17f, .1f)); DrawCircle(o, 60, Gold); float br = T.spinT > 0 ? Mathf.Lerp(300, 212, a) : 212; DrawCircle(o + Vector2.FromAngle(-Mathf.Pi * .5f - (1 - a) * 30) * br, 13, Colors.White); break; }
                    default: { float a = T.spinT > 0 ? Ease(1 - T.spinT / Long) : 1; int k = T.prize < 0 ? 0 : T.to; var o = new Vector2(cx, 500); float turn = -Mathf.Pi * .5f - (k + .5f) * Mathf.Tau / 10 + (1 - a) * 26; Color[] tone = { Red, Gold, new(.16f, .45f, .54f), Paper, new(.44f, .24f, .48f) }; DrawCircle(o, 332, Gold); for (int i = 0; i < 10; i++) { var pts = new Vector2[10]; pts[0] = o; for (int s = 0; s < 9; s++) pts[s + 1] = o + Vector2.FromAngle(turn + (i + s / 8f) * Mathf.Tau / 10) * 314; DrawColoredPolygon(pts, tone[i % 5]); float q = turn + (i + .5f) * Mathf.Tau / 10; DrawSetTransform(o + Vector2.FromAngle(q) * 206, q); Say(DailyWheel.Slices[i].name, 0, 10, 28, i % 5 is 1 or 3 ? Black : Paper); DrawSetTransform(Vector2.Zero); } DrawCircle(o, 46, Black); DrawColoredPolygon(new[] { o + new Vector2(-26, -352), o + new Vector2(26, -352), o + new Vector2(0, -296) }, Hud.Ink); if (T.prize < 0) Say(DailyWheel.Ready(T.g.Save) ? "One free spin every day" : "One spin a day. Come back tomorrow.", cx, 890, 30, Ui.Dim); break; }
                }
                float y = T.id == "roulette" ? 880 : T.id == "wheel" ? 890 : T.id == "slots" ? 800 : T.id == "baccarat" ? 560 : 800; if (T.spinT <= 0) { float x = T.id == "roulette" ? cx - 500 : cx; if (T.id == "roulette") y = 850; if (T.note != "") Say(T.note, x, y, 40, Hud.Ink); if (T.won > 0 && T.id != "wheel") Say("+" + Cash(T.won), x, y + 54, 46, Ui.Green); }
            }
            static float Ease(float t) => 1 - Mathf.Pow(1 - Mathf.Clamp(t, 0, 1), 3);
            void Symbol(int s, Vector2 c, float r)
            {
                switch (s) { case 0: foreach (int a in new[] { -1, 1 }) { DrawLine(c + new Vector2(a * r * .4f, r * .2f), c + new Vector2(r * .1f, -r * .8f), new Color(.3f, .5f, .2f), r * .08f); DrawCircle(c + new Vector2(a * r * .42f, r * .4f), r * .4f, Red); } break; case 1: DrawSetTransform(c, -.4f, new Vector2(1, .72f)); DrawCircle(Vector2.Zero, r * .82f, new Color(.95f, .82f, .22f)); DrawSetTransform(Vector2.Zero); break; case 2: DrawCircle(c + new Vector2(0, -r * .15f), r * .52f, Gold); DrawRect(new Rect2(c + new Vector2(-r * .52f, -r * .15f), new Vector2(r * 1.04f, r * .55f)), Gold); DrawRect(new Rect2(c + new Vector2(-r * .76f, r * .36f), new Vector2(r * 1.52f, r * .16f)), Gold.Darkened(.2f)); DrawCircle(c + new Vector2(0, r * .66f), r * .16f, Black); break;
                    case 3: { var k = new Color(.18f, .37f, .6f); DrawArc(c + new Vector2(0, -r * .62f), r * .18f, 0, Mathf.Tau, 20, k, r * .1f); DrawLine(c + new Vector2(0, -r * .44f), c + new Vector2(0, r * .72f), k, r * .15f); DrawLine(c + new Vector2(-r * .38f, -r * .2f), c + new Vector2(r * .38f, -r * .2f), k, r * .13f); DrawArc(c + new Vector2(0, r * .06f), r * .66f, .2f, Mathf.Pi - .2f, 24, k, r * .15f); break; } case 4: { var k = new Color(.42f, .5f, .56f); DrawArc(c + new Vector2(-r * .42f, r * .22f), r * .46f, -Mathf.Pi + .3f, -.25f, 18, k, r * .16f); DrawArc(c + new Vector2(r * .42f, r * .22f), r * .46f, -Mathf.Pi + .25f, -.3f, 18, k, r * .16f); DrawCircle(c + new Vector2(0, r * .08f), r * .16f, k); break; }
                    default: DrawColoredPolygon(new[] { c + new Vector2(-r * .6f, -r * .8f), c + new Vector2(r * .6f, -r * .8f), c + new Vector2(r * .6f, -r * .5f), c + new Vector2(r * .05f, r * .85f), c + new Vector2(-r * .32f, r * .85f), c + new Vector2(r * .2f, -r * .46f), c + new Vector2(-r * .6f, -r * .46f) }, Red); break; }
            }
        }
    }
}
