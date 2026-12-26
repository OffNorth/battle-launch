using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Créateur de personnage : première partie, miroir de chez soi, boutique de vêtements ou fauteuil du barbier. Le personnage est celui du jeu,
    /// là où il se tient ; chaque choix se voit tout de suite et n'est payé qu'à la fin.
    /// </summary>
    public sealed partial class Dresser : Control
    {
        public enum Place { New, Home, Shop, Barber }
        Game g; Place place; List<int> was, now; string tab; Trait row; float yaw, pitch = 4, near = 1, spinT = 3; bool drag; Vector3 eye; Control panel; OmniLight3D key; public static Dresser Now { get; private set; } public List<int> Plan => now; public int Bill => place == Place.New ? 0 : Self.Cost(was, now, g.Save.Wardrobe);
        string[] Tabs => place switch { Place.Shop => new[] { "Skins", "Species", "Clothes", "Extras" }, Place.Barber => new[] { "Hair", "Extras" }, _ => new[] { "Skins", "Species", "Body", "Face", "Hair", "Clothes", "Extras" } }; string group = "Army";
        /// <summary>Met une allure complète.</summary>
        public void Try(Self.Costume c) { if (Self.Guest(now) && !c.Set.Any(s => s.Id == Trait.Sex)) now[0] = was[0]; /* essayer un personnage invité ne change pas le corps du joueur */ now = Self.Suit(now, c); g.Player.Look.WearMe(now); Sfx.Chip(); Lay(); }
        bool Has(Self.Costume c) { var m = Self.Suit(now, c); if (place is Place.New or Place.Shop) return true; foreach (var r in Self.Rows) if (r.Tones == null && !(m[(int)r.Id] == was[(int)r.Id] || r.Items[m[(int)r.Id]].Price == 0 || Self.Owns(g.Save.Wardrobe, r.Id, m[(int)r.Id]))) return false; return true; }
        public static Dresser Open(Game g, string tab)
        {
            var k = g.Inn.Lot?.Kind; return Open(g, !g.Inn.Active ? Place.Home : k == LotKind.Clothes ? Place.Shop : k == LotKind.Barber ? Place.Barber : Place.Home, tab);
        }
        public static Dresser Open(Game g, Place place, string tab)
        {
            Now?.Leave(); if (g.Player.Car != null) { g.Hud.Toast("Get out of the car first."); return null; } var d = new Dresser { g = g, place = place, Name = "Dresser", MouseFilter = MouseFilterEnum.Stop }; d.was = Self.Clean(g.Save.Me); d.now = new List<int>(d.was); d.tab = d.Tabs.Contains(tab) ? tab : d.Tabs[^1]; g.Hud.AddChild(d); d.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); Now = d; g.Hud.Cover(true); g.Cam.Held = true; g.Guns.PutAway(); g.Player.Script(true); g.Player.Look.Speed = 0; g.Player.Look.Pose = Pose.Move; g.Player.Look.Act = null; g.Player.Look.Visible = true; d.yaw = g.Player.Heading + 180;
            d.key = new OmniLight3D { OmniRange = 5, LightEnergy = .9f, LightColor = new Color(1, .96f, .9f), LightSpecular = .3f }; g.AddChild(d.key); d.Show(d.tab); return d;
        }
        /// <summary>Quitte sans garder les essais.</summary>
        public void Leave()
        {
            if (Now != this) return; Now = null; if (IsInstanceValid(key)) key.QueueFree(); g.Player.Look.WearMe(g.Save.Me); g.Player.Script(g.Police.Cuffing || g.Boarding.Active || g.Inn.Seated != null); g.Cam.Held = false; g.Cam.Snap(g.Player); g.Hud.Cover(false); QueueFree();
        }
        public bool Offered(Self.Row r, int v)
        {
            if (!Self.Fits(now, r.Id, v)) return false; if (r.Tones != null || v == was[(int)r.Id]) return true; return place switch { Place.New => r.Items[v].Price <= 120 || r.Tab == "Species" || r.Tab == "Hair" || r.Id == Trait.Tattoo || r.Id == Trait.Wear && v == 4, Place.Home => r.Items[v].Price == 0 || Self.Owns(g.Save.Wardrobe, r.Id, v), _ => true };
        }
        bool Listed(Self.Row r) => r.Tab == tab && Self.Fits(now, r.Id, now[(int)r.Id]) && (place != Place.Barber || tab != "Extras" || r.Id == Trait.Tattoo) && (place != Place.Shop || r.Id != Trait.Tattoo) && (place != Place.Home || tab != "Hair") && (r.Tones != null || Enumerable.Range(0, r.Count).Count(v => Offered(r, v)) > 1);
        public void Show(string t) { tab = t; if (t == "Skins" && !Self.Costumes.Any(k => k.Group == group && Has(k))) group = Self.Costumes.FirstOrDefault(Has)?.Group ?? group; var r = Self.Rows.FirstOrDefault(Listed); if (r != null) row = r.Id; Lay(); }
        public void Look(Trait t) { row = t; Lay(); }
        public void Try(Trait t, int v) { now[(int)t] = v; now = Self.Clean(now); g.Player.Look.WearMe(now); row = t; Sfx.Chip(); Lay(); }
        /// <summary>Une allure au hasard, dans ce qui est proposé.</summary>
        public void Random() { foreach (var r in Self.Rows) { var ok = Enumerable.Range(0, r.Count).Where(v => Offered(r, v)).ToArray(); if (ok.Length > 0 && r.Id != Trait.Age) now[(int)r.Id] = r.Id is Trait.Hat or Trait.Glasses or Trait.Bag or Trait.Tattoo or Trait.Print && GD.Randf() < .6f || r.Id is Trait.Breed or Trait.Mask && GD.Randf() < .85f ? 0 : ok[GD.Randi() % ok.Length]; } now = Self.Clean(now); g.Player.Look.WearMe(now); Lay(); }
        public bool Keep()
        {
            if (place == Place.New) { foreach (var r in Self.Rows) if (Self.Keeps(r.Id) && !Self.Owns(g.Save.Wardrobe, r.Id, now[(int)r.Id])) g.Save.Wardrobe.Add((int)r.Id * 100 + now[(int)r.Id]); g.Save.Me = new List<int>(now); g.Save.Made = true; }
            else { int bill = Bill; if (!Self.Pay(g.Economy, now)) { g.Hud.Toast($"You need ${bill:N0}."); return false; } g.Law.ChangeOfLook(); }
            Sfx.Chime(); g.SaveNow(false); Leave(); g.Hud.Toast(place == Place.New ? "Welcome to Marlow Bay." : "Looking good."); return true;
        }

        static VBoxContainer Column(Node on, int gap = 10) { var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", gap); on.AddChild(v); return v; }
        VBoxContainer Card(float x, float w, string title, string note) { var p = new PanelContainer { Position = new Vector2(x, 32), CustomMinimumSize = new Vector2(w, 0) }; var s = Ui.Box(new Color(.055f, .11f, .14f, .93f), 24, new Color(1, 1, 1, .12f), 2, 14); s.SetContentMarginAll(22); p.AddThemeStyleboxOverride("panel", s); panel.AddChild(p); var v = Column(p, 12); foreach (var (t, size, c) in new[] { (title, 40, Hud.Ink), (note, 27, Hud.Amber) }) if (t != "") { var l = new Label { Text = t }; l.AddThemeFontOverride("font", Ui.Bold); l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", c); v.AddChild(l); } return v; }
        void Lay()
        {
            panel?.QueueFree(); panel = new Control { MouseFilter = MouseFilterEnum.Ignore }; AddChild(panel); panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); float W = Mathf.Max(1920, Size.X);
            var v = Card(36, 600, place switch { Place.New => "Create your character", Place.Home => "Mirror", _ => g.Inn.Lot?.Name ?? "Mirror" }, place is Place.New or Place.Home ? "" : $"${g.Save.Money:N0}"); var both = new HBoxContainer(); both.AddThemeConstantOverride("separation", 14); v.AddChild(both); var a = Column(both); a.CustomMinimumSize = new Vector2(190, 0); var b = Column(both); b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            foreach (string t in Tabs) { string q = t; string old = tab; tab = q; bool any = q == "Skins" ? Self.Costumes.Any(Has) : Self.Rows.Any(Listed); tab = old; if (any) a.AddChild(Workshop.Btn(q, "", q == tab, () => Show(q), 82, 28)); } foreach (var r in Self.Rows.Where(Listed)) { var q = r.Id; b.AddChild(Workshop.Btn(r.Name, "", q == row, () => Look(q), 82, 28)); }
            if (tab == "Skins") { foreach (string s in Self.Costumes.Where(Has).Select(k => k.Group).Distinct()) { string q = s; b.AddChild(Workshop.Btn(q, "", q == group, () => { group = q; Lay(); }, 82, 28)); } }
            var on = Self.Of(row); var c = Card(W - 556, 520, tab == "Skins" ? group : on.Name, ""); if (tab == "Skins") { foreach (var k in Self.Costumes.Where(k => k.Group == group && Has(k))) { var x = k; var m = Self.Suit(now, x); int price = place is Place.New or Place.Home ? 0 : Self.Cost(was, m, g.Save.Wardrobe); c.AddChild(Workshop.Btn(x.Name, price > 0 ? $"${price:N0}" : "", m.SequenceEqual(now), () => Try(x), 66)); } }
            else if (on.Tones != null) { var grid = new GridContainer { Columns = 6 }; grid.AddThemeConstantOverride("h_separation", 11); grid.AddThemeConstantOverride("v_separation", 11); c.AddChild(grid); for (int i = 0; i < on.Tones.Length; i++) { int n = i; bool sel = now[(int)row] == i; var s = new Button { CustomMinimumSize = new Vector2(69, 69), FocusMode = FocusModeEnum.None, Name = "tone" + i }; foreach (string st in new[] { "normal", "hover", "pressed" }) s.AddThemeStyleboxOverride(st, Ui.Box(Art.Rgb(on.Tones[i]), 14, sel ? Hud.Amber : new Color(1, 1, 1, .25f), sel ? 6 : 2)); s.Pressed += () => Try(row, n); grid.AddChild(s); } }
            else for (int i = 0; i < on.Count; i++) { if (!Offered(on, i)) continue; int n = i; bool mine = place is Place.New or Place.Home || i == was[(int)row] || Self.Owns(g.Save.Wardrobe, row, i); c.AddChild(Workshop.Btn(on.Items[i].Name, place is Place.New or Place.Home || on.Items[i].Price == 0 ? "" : mine ? i == was[(int)row] ? "Worn" : "Owned" : $"${on.Items[i].Price:N0}", now[(int)row] == i, () => Try(row, n), on.Count > 9 ? 66 : 74)); }
            bool change = !now.SequenceEqual(was); var f = new HBoxContainer { Position = new Vector2(W * .5f - 430, 1080 - 118), CustomMinimumSize = new Vector2(860, 0) }; f.AddThemeConstantOverride("separation", 16); panel.AddChild(f); if (place == Place.New) f.AddChild(Workshop.Btn("Surprise me", "", false, Random, 86)); else f.AddChild(Workshop.Btn("Leave", "", false, Leave, 86)); f.AddChild(Workshop.Btn("Undo", "", false, () => { now = new List<int>(was); g.Player.Look.WearMe(now); Lay(); }, 86)); var ok = Workshop.Btn(place == Place.New ? "Start playing" : "Keep this look", Bill > 0 ? $"${Bill:N0}" : "", change || place == Place.New, () => Keep(), 86); ok.CustomMinimumSize = new Vector2(360, 86); ok.Disabled = !change && place != Place.New; f.AddChild(ok);
        }
        public override void _GuiInput(InputEvent e) { if (e is InputEventScreenDrag d) { Turn(d.Relative); drag = true; } else if (e is InputEventMouseMotion m && (m.ButtonMask & MouseButtonMask.Left) != 0 && !drag) Turn(m.Relative); if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wz) near = Mathf.Clamp(near * (wz.ButtonIndex == MouseButton.WheelUp ? .92f : 1.08f), .6f, 1.4f); if (e is InputEventMagnifyGesture z) near = Mathf.Clamp(near / z.Factor, .6f, 1.4f); }
        void Turn(Vector2 r) { yaw += r.X * .3f; pitch = Mathf.Clamp(pitch + r.Y * .1f, -8, 40); spinT = 5; }
        public override void _Process(double dd)
        {
            float dt = (float)dd; if (!g.Player.Scripted) g.Player.Script(true); if (spinT > 0) spinT -= dt; else yaw += Mathf.Sin(Time.GetTicksMsec() * .0005f) * dt * 9; bool head = tab is "Face" or "Hair" || row is Trait.Glasses or Trait.Hat or Trait.HatTone or Trait.Mask or Trait.Breed or Trait.Hide; if (tab == "Skins") head = false; float tall = g.Player.Look.Scale.Y, y = (head ? 1.62f : row is Trait.Watch or Trait.Tattoo ? 1.15f : .93f) * tall, far = (head ? .95f : row is Trait.Watch or Trait.Tattoo ? 1.5f : 2.75f) * near; var want = new Vector3(0, y, far); eye = eye == Vector3.Zero ? want : eye.Lerp(want, U.Exp(6, dt)); var c = g.Player.GlobalPosition + Vector3.Up * eye.Y; var at = c + U.Eul(pitch, yaw).Z * eye.Z;
            var hit = g.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(c, at, U.World)); if (hit.Count > 0) at = c.Lerp((Vector3)hit["position"], .93f); g.Cam.GlobalTransform = new Transform3D(Basis.LookingAt(c - at, Vector3.Up), at); g.Cam.Fov = 45; key.GlobalPosition = at + Vector3.Up * .5f + g.Cam.GlobalBasis.X * .6f; key.LightEnergy = g.Inn.Active ? .7f : .3f + 1.6f * Art.Night;
        }
    }
}
