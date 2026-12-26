using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    // Garage décoré : sol, murs, néons, affiches ; et la visite par un ami en ligne, qui frappe à la porte et reçoit ce qu'il doit voir.
    public sealed partial class Game
    {
        /// <summary>Garage d'ami que l'on visite.</summary>
        public Tour Visiting; public const int Mine = 4, Theirs = 5;
        /// <summary>Amis qui se trouvent en ce moment dans ce garage.</summary>
        public List<Friend> Hosts(GarageSpec x) { var l = City.GarageLot(x.Id); return !Online.On || l == null ? new List<Friend>() : Online.Friends.Where(f => f.Here && f.Now.Has(Mark3.Indoors) && f.GlobalPosition.Y > l.Y + Interior.Up - 5 && P2.Distance(U.P(f.GlobalPosition), l.Center) < 26).ToList(); }
        public void Tour(Tour t) { Visiting = t; var l = City.GarageLot(t.Spec.Id); if (Inn.Active && Inn.Lot == l && Inn.Floor == Theirs) Inn.Again(); else if (!Inn.Active) Inn.Enter(l, Theirs); }
    }

    public sealed partial class Online
    {
        readonly HashSet<int> guests = new(); int knocked = -1; double knockedAt = -99;
        public void Knock(Friend f, GarageSpec x) { knocked = f.Id; knockedAt = now; TellOne(f.Id, Core.Tour.Knock(x.Id)); }
        /// <summary>Notre garage a changé : ceux qui le visitent le voient tout de suite.</summary>
        public void Refresh(string id) { if (On) foreach (int who in guests.ToArray()) if (Find(who) == null) guests.Remove(who); else TellOne(who, Core.Tour.Pack(Save, id, true)); }
        void Answer(Friend f, int kind, ref Unpacker u)
        {
            if (kind == Talk.Knock) { if (!f.Often(ref f.KnockT, .8f)) return; int i = u.U8(); if (u.Bad || i >= Garages.All.Length) return; string id = Garages.All[i].Id; bool open = g.Inn.Active && g.Inn.Floor == Game.Mine && g.Inn.Lot == g.City.GarageLot(id) && Save.Garages.Contains(id); if (open) { guests.Add(f.Id); g.Hud.Toast(f.Title + " comes to see your garage."); } TellOne(f.Id, Core.Tour.Pack(Save, id, open)); return; }
            var t = Core.Tour.Read(ref u, f.Id, out bool yes); if (t == null) return; bool asked = knocked == f.Id && now - knockedAt < 6, inside = g.Visiting?.From == f.Id && g.Visiting.Spec == t.Spec && g.Inn.Active && g.Inn.Floor == Game.Theirs; if (!asked && !inside) return; knocked = -1; if (!yes) { if (asked) g.Hud.Toast("Nobody opens."); return; }
            if (inside || g.GarageHere() == t.Spec) g.Tour(t);
        }
    }

    public sealed partial class Hud
    {
        /// <summary>Porte d'un garage où se trouvent des amis.</summary>
        public void GarageDoor(GarageSpec x, List<Friend> hosts)
        {
            badge = "garage"; var l = new List<(string, Action)>(); if (g.Save.Garages.Contains(x.Id)) l.Add(("My garage", () => { Close(); g.Inn.Enter(g.City.GarageLot(x.Id), Game.Mine); })); foreach (var f in hosts) { var who = f; l.Add(("Visit " + f.Title, () => { Close(); g.Online.Knock(who, x); })); } if (!g.Save.Garages.Contains(x.Id)) l.Add(("Buy this garage", () => GarageSale(x))); l.Add(("Not now", Close)); Open(x.Name, "Someone you know is inside.", l.ToArray());
        }
        public void DecorMenu(GarageSpec x) { badge = "garage"; var d = Decor.Of(g.Save, x.Id); var l = new List<(string, Action)>(); for (int r = 0; r < Decor.Rows.Length; r++) { int row = r; l.Add(($"{Decor.Rows[r].Name}: {Decor.Rows[r].Options[Decor.Get(d, r)].Name}", () => DecorRow(x, row))); } l.Add(("Done", Close)); Open("Decorate", $"What would you like to change? You have ${g.Save.Money:N0}.", l.ToArray()); }
        void DecorRow(GarageSpec x, int row)
        {
            badge = "garage"; var d = Decor.Of(g.Save, x.Id); var l = new List<(string, Action)>(); for (int i = 0; i < Decor.Rows[row].Options.Length; i++) { int v = i; var (name, price) = Decor.Rows[row].Options[i]; l.Add((name + (Decor.Get(d, row) == v ? "  (now)" : Decor.Has(d, row, v) ? "" : $"  ${price:N0}"), () => { if (!Decor.Fit(g.Economy, x.Id, row, v)) { Toast("You can't afford that."); return; } g.Inn.Again(); g.Online.Refresh(x.Id); g.SaveNow(false); DecorMenu(x); })); }
            l.Add(("Back", () => DecorMenu(x))); Open(Decor.Rows[row].Name, $"What you have paid for stays yours. You have ${g.Save.Money:N0}.", l.ToArray());
        }
        /// <summary>Une voiture dans le garage d'un ami : on regarde.</summary>
        public void Admired(Vehicle v) { badge = "car"; Open(v.Stock.Name, $"Class {Tuning.Class(v.Rating)}, rating {v.Rating}, top speed {v.Spec.TopSpeed * 3.6f:0} km/h. It belongs to {g.Online.Find(g.Visiting?.From ?? -1)?.Title ?? "your friend"}.", ("Close", Close)); }
    }

    public sealed partial class Room
    {
        static Ink DecorFloor(int n, Ink own) => n switch { 1 => new Ink(0xE8E6DF, Surf.Plain, .35f), 2 => new Ink(0x8E1F1C, Surf.Plain, .22f), 3 => new Ink(0x1E4C86, Surf.Plain, .22f), 4 => Boards(0xA87B4C), 5 => new Ink(0x9FA6AA, Surf.Steel, .8f, .6f), _ => own };
        static Ink DecorWall(int n, Ink own) => n switch { 1 => Paint(0xE9E8E2), 2 => Paint(0x1C2B49), 3 => Paint(0xDEDCD5), 4 => new Ink(0x8E4A38, Surf.Brick, .9f), 5 => Boards(0x4A3424), _ => own };
        /// <summary>Damier, bande de course, néons et affiches, une fois la pièce montée.</summary>
        void Decorate(GarageLook d, GarageSpec x, float gap)
        {
            float X = W * .5f, Z = D * .5f; if (d.Floor == 1) for (int i = 0; i * 1f < W; i++) for (int j = i % 2; j < D; j += 2) k.Flat(-X + i, -Z + j, Mathf.Min(X, -X + i + 1), Mathf.Min(Z, -Z + j + 1), .004f, new Ink(0x1D1F22, Surf.Plain, .35f));
            if (d.Wall == 3) foreach (int a in new[] { -1, 1 }) { k.Box(new Vector3(a * (X - .012f), 1.25f, 0), new Vector3(.02f, .5f, D - .1f), new Ink(0xC02A22, Surf.Plain, .5f)); k.Box(new Vector3(a * (X - .012f), .93f, 0), new Vector3(.02f, .07f, D - .1f), new Ink(0x20242A, Surf.Plain, .5f)); }
            if (d.Glow > 0)
            {
                int c = Decor.Tones[d.Glow]; float y = H - .3f; foreach (int a in new[] { -1, 1 }) { k.Tube(new Vector3(a * (X - .14f), y, -Z + .3f), new Vector3(a * (X - .14f), y, Z - .3f), .028f, .028f, c, 8, true, true); k.Tube(new Vector3(a * (X - .1f), .2f, -Z + .3f), new Vector3(a * (X - .1f), .2f, Z - .3f), .02f, .02f, c, 6, true, true); } k.Tube(new Vector3(-X + .14f, y, -Z + .14f), new Vector3(X - .14f, y, -Z + .14f), .028f, .028f, c, 8, true, true); foreach (int a in new[] { -1, 1 }) Lamp(a * (X - 1), H - .7f, 0, 9, 1.1f, c); Lamp(0, 1.6f, -Z + 1.6f, 7, 1.2f, c); Dim *= .8f; Bright *= .8f;
            }
            if (d.Prints > 0) for (int i = 0; i < x.Slots; i++) { int side = i % 2 == 0 ? -1 : 1; float z = Z - 2.9f - gap * (i / 2 + .5f); Print(new Vector3(side * (X - .03f), x.Tier == 2 ? 3.05f : 2.75f, z), new Vector3(-side, 0, 0), d.Prints, i); }
        }
        static readonly string[][] Lines4 = { new[] { "RAVEN PASS", "DOWNHILL", "TWELVE HAIRPINS", "MIDNIGHT RUN" }, new[] { "CAPE SPEEDWAY", "LAP 54", "FULL THROTTLE", "PIT CREW" }, new[] { "MARLOW BAY", "PEARL CAY", "SURF CLUB", "HERON POINT" }, new[] { "NEON QUARTER", "LITTLE VERONA", "LANTERN STRIP", "LATE SHIFT" } };
        /// <summary>Affiche dessinée : ciel, soleil ou lune, relief ou tours, route, et son titre.</summary>
        void Print(Vector3 at, Vector3 dir, int set, int n)
        {
            const float w = .92f, h = 1.24f; int[] sky = { 0xE46A3A, 0xD8C79A, 0x4FB3C8, 0x1B1C46 }, sun = { 0xFFE08A, 0xC2342B, 0xFFF3C4, 0xF25FA6 }, back = { 0x5A2A3C, 0x2F4B66, 0x1F6E7C, 0x31307A }, front = { 0x2A1A2A, 0x22282E, 0xE9D3A0, 0x0E0F26 }; int s = set - 1, q = n % 4; Ink I(int c) => new(c, Surf.Plain, .7f); var rng = new Rng(set * 71 + q * 13);
            k.In(at, dir, () =>
            {
                k.Box(Vector3.Zero, new Vector3(w + .06f, h + .06f, .03f), I(0x15171A)); k.Box(new Vector3(0, 0, .012f), new Vector3(w, h, .02f), I(sky[s])); float sx = rng.Range(-.22f, .22f), sy = rng.Range(.02f, .22f); k.Tube(new Vector3(sx, sy, .02f), new Vector3(sx, sy, .026f), .17f, .17f, I(sun[s]), 28);
                if (s == 3) for (int i = 0; i < 9; i++) { float tall = rng.Range(.18f, .52f); k.Box(new Vector3(-w * .5f + (i + .5f) * w / 9, -h * .32f + tall * .5f, .027f + i % 2 * .002f), new Vector3(w / 9 + .001f, tall, .006f), I(i % 2 == 0 ? back[s] : front[s])); for (int j = 0; j < 4; j++) k.Box(new Vector3(-w * .5f + (i + .5f) * w / 9 + rng.Range(-.03f, .03f), -h * .32f + rng.Range(.03f, tall - .02f), .032f), new Vector3(.014f, .018f, .004f), I(0xFFD98A)); }
                else for (int i = 0; i < 24; i++) { float px = -w * .5f + (i + .5f) * w / 24, tall = s == 0 ? .16f + .26f * Mathf.Abs(Mathf.Sin(i * .33f + q)) : s == 1 ? .2f + (i % 6 < 3 ? .05f : 0) : .1f + .04f * Mathf.Sin(i * .5f + q); k.Box(new Vector3(px, -h * .32f + tall * .5f, .027f), new Vector3(w / 24 + .001f, tall, .006f), I(back[s])); }
                k.Box(new Vector3(0, -h * .5f + h * .1f, .027f), new Vector3(w, h * .2f, .008f), I(front[s])); for (int i = 0; i < 6; i++) { float t = i / 6f, yy = -h * .3f + t * .14f; k.Box(new Vector3(Mathf.Sin(t * 5 + q) * .16f * (1 - t), yy, .034f), new Vector3(.2f * (1 - t) + .03f, .026f, .004f), I(s == 2 ? 0xF7F4EA : 0xC9C4B8)); }
            });
            var b = Basis.LookingAt(-dir, Vector3.Up); AddChild(new Label3D { Text = Lines4[s][q], Font = Ui.Bold, FontSize = 64, PixelSize = Mathf.Min(.0021f, .82f / (Lines4[s][q].Length * 40f)), Modulate = Colors.White, OutlineSize = 0, Shaded = true, DoubleSided = false, Transform = new Transform3D(b, at + dir * .045f + Vector3.Down * (h * .4f)) });
        }
    }
}
