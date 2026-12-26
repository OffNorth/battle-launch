using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Menus du jeu à plusieurs : héberger, entrer un code, voir ses amis, leur parler.</summary>
    public sealed partial class Hud
    {
        /// <summary>Page ouverte, quand elle doit suivre l'état de la connexion.</summary>
        string page = "", note = ""; bool fire;
        void Keep(string p) => page = p;
        /// <summary>La connexion vient de changer : la page qui l'attendait se met à jour.</summary>
        public void Linked(string why = null) { note = why ?? ""; if (MenuOpen && page is "link" or "room") { if (g.Online.State == Online.Phase.Off && page == "room") Close(); else OnlineMenu(); } else if (MenuOpen) GetTree().Paused = !g.Online.On; }

        public void OnlineMenu()
        {
            var o = g.Online; if (g.Save.Nick < 0) { g.Save.Nick = (int)(GD.Randi() % (uint)Nick.Count); g.SaveNow(false); } if (o.On) { Room(); return; } if (o.State == Online.Phase.Linking) { Linking(); return; } o.Lookup.Seek(_ => { if (MenuOpen && page == "online") OnlineMenu(); });
            var l = new List<(string, Action)> { ("Host on Wi-Fi", () => HostCard(true)), ("Join with a code", () => Keypad("")) }; if (o.Server != "") { l.Add(("Public games", Finding)); l.Add(("Host over the Internet", () => HostCard(false))); } l.Add(("Profile and challenges", ProfilePage));
            l.Add(("Name: " + o.MyName, () => { g.Save.Nick = (int)(GD.Randi() % (uint)Nick.Count); OnlineMenu(); })); l.Add(("Server: " + (o.Server == "" ? "none" : g.Save.Server == "" ? "public" : "yours"), ServerCard)); l.Add(("Back", () => { g.SaveNow(false); Close(); }));
            badge = "people"; string head = note == "" ? "" : note + "\n"; note = ""; Open("Play online", head + "Up to 8 players share this city: heists, races, drift. Your online life has its own money, garage and level; your story is never touched.\nAndroid, iPhone and PC play together. On the same Wi-Fi or phone hotspot, nothing else is needed." + (o.Server == "" ? " Playing over the Internet needs a server address." : ""), l.ToArray()); Keep("online");
        }
        void HostCard(bool lan) { badge = "home"; Open(lan ? "Host on Wi-Fi" : "Host over the Internet", lan ? $"Your {Pc.Device} runs the game for everyone. Keep Marlow Bay open while your friends play." : "Your friends join with a code, wherever they are.", ("Players can hurt each other: " + (fire ? "yes" : "no"), () => { fire = !fire; HostCard(lan); }), ("Create the game", () => { if (g.Online.Host(lan, fire)) Linking(); else Close(); }), ("Back", OnlineMenu)); }
        void Linking() { badge = "people"; Open("Connecting", g.Online.Lan ? "Looking for the game on this Wi-Fi..." : "Reaching the server. The first time, it can take a minute to wake up.", ("Leave", () => { g.Online.Leave(null); OnlineMenu(); })); Keep("link"); }
        /// <summary>Partie en cours : code, joueurs, retrouver quelqu'un.</summary>
        void Room()
        {
            var o = g.Online; var l = new List<(string, Action)> { ("Resume", Close), ("Jobs and races", Lobby), (o.Room is { Public: false } ? "Messages" + (o.Unread > 0 ? $"  {o.Unread} new" : "") : "Say something", Writing), ("Profile and challenges", ProfilePage) }; if (o.Hosting) l.Add(("Meet up", Meetings)); if (o.Seen != null) l.Add(("Stop watching", () => { o.Stare(null); Close(); })); foreach (var f in o.Friends) { var x = f; float d = x.Here ? x.GlobalPosition.DistanceTo(g.Player.GlobalPosition) : 0; l.Add(($"{x.Title}{(x.Device != "" ? ", " + x.Device : "")}  {(!x.Here ? "..." : d < 1000 ? $"{d:0} m" : $"{d / 1000:0.0} km")}", () => Person(x))); } l.Add(("Leave the game", () => { o.Leave("You left the online game."); if (MenuOpen) Close(); }));
            badge = "people"; var v = Open("Online game", (o.Friends.Count == 0 ? "Nobody else yet. Your friends choose Play online, Join with a code, then type:" : $"You are {o.MyName}. {o.Friends.Count + 1} players, {(o.Hosting ? "you host" : $"delay {o.Delay} ms")}{(o.Fire ? $", players can hurt each other, {o.Score} taken out" : "")}. Code to join:"), l.ToArray()); v.AddChild(Big(o.Code, 78)); v.MoveChild(v.GetChild(v.GetChildCount() - 1), 3); Keep("room");
        }
        static Label Big(string t, int size) { var c = new Label { Text = string.Join(" ", t.ToCharArray()), HorizontalAlignment = HorizontalAlignment.Center }; c.AddThemeFontOverride("font", Ui.Bold); c.AddThemeFontSizeOverride("font_size", size); c.AddThemeColorOverride("font_color", Amber); return c; }
        /// <summary>Clavier dessiné par le jeu : celui du téléphone cacherait la moitié de l'écran.</summary>
        void Keypad(string typed)
        {
            badge = "people"; var v = Open("Join with a code", "Type the code shown on your friend's screen."); var shown = Big(typed == "" ? "----" : typed, 70); v.AddChild(shown); var grid = new GridContainer { Columns = 11 }; grid.AddThemeConstantOverride("h_separation", 10); grid.AddThemeConstantOverride("v_separation", 10); v.AddChild(grid); string now = typed; void Show() => shown.Text = now == "" ? "- - - -" : string.Join(" ", now.ToCharArray()); Show();
            Button K(string t, float w, Action a) { var b = Row(t, a); b.CustomMinimumSize = new Vector2(w, 78); b.Alignment = HorizontalAlignment.Center; foreach (var s in new[] { "normal", "hover", "pressed" }) { var x = (StyleBoxFlat)b.GetThemeStylebox(s); x.ContentMarginLeft = x.ContentMarginRight = 8; } return b; }
            foreach (char c in Codes.Signs) { char k = c; grid.AddChild(K(k.ToString(), 95, () => { if (now.Length < Codes.Longest) { now += k; Show(); } })); } grid.AddChild(K("<", 95, () => { if (now != "") { now = now[..^1]; Show(); } }));
            var foot = new HBoxContainer(); foot.AddThemeConstantOverride("separation", 16); v.AddChild(foot); foot.AddChild(Row("Join", () => { if (g.Online.Join(now)) Linking(); else Close(); })); foot.AddChild(Row("Back", OnlineMenu));
        }
        void ServerCard()
        {
            badge = "gear"; var v = Open("Server address", "For Internet games, type the address of a Marlow Bay server. All players must use the same one. Leave it empty to use the public server, when there is one."); var e = new LineEdit { Text = g.Save.Server, PlaceholderText = "marlow-bay.example.com", MaxLength = 120, CustomMinimumSize = new Vector2(0, 90), VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Url }; e.AddThemeFontOverride("font", Ui.Regular); e.AddThemeFontSizeOverride("font_size", 34); v.AddChild(e);
            var foot = new HBoxContainer(); foot.AddThemeConstantOverride("separation", 16); v.AddChild(foot); foot.AddChild(Row("Save", () => { g.Save.Server = e.Text.Trim(); g.SaveNow(false); OnlineMenu(); })); foot.AddChild(Row("Back", OnlineMenu));
        }
        public void SayMenu() { if (!g.Online.On) return; var l = new List<(string, Action)>(); for (int i = 0; i < Core.Talk.Lines.Length; i++) { int k = i; l.Add((Core.Talk.Lines[i], () => { Close(); g.Online.Say(k); })); } l.Add(("Back", Close)); badge = "talk"; Open("Say something", "", l.ToArray()); }
    }

    /// <summary>Nom des autres joueurs au-dessus d'eux, et ce qu'ils viennent de dire.</summary>
    public sealed partial class NamesView : HudView
    {
        readonly List<(Vector2 at, string name, string line, Color tone, float size, float life, bool hunted)> tags = new();
        protected override string State(float dt)
        {
            bool had = tags.Count > 0; tags.Clear(); if (G.Online == null || !G.Online.On) return ""; var cam = GetViewport().GetCamera3D(); if (cam == null) return ""; foreach (var f in G.Online.Friends)
            {
                if (!f.Here) continue; var r = f.Ride; if (r != null && r == G.Player.Aboard && G.Cam.Interior) continue; var head = (r != null ? r.GetGlobalTransformInterpolated().Origin + Vector3.Up * (r.Spec.Height + .55f + (r == f.Car ? 0 : .4f)) : f.GetGlobalTransformInterpolated().Origin + Vector3.Up * 2.1f); float d = cam.GlobalPosition.DistanceTo(head); if (d > 900 || (cam.GlobalTransform.AffineInverse() * head).Z > -.5f) continue;
                var p = cam.UnprojectPosition(head) - GlobalPosition; if (p.X < -200 || p.Y < -50 || p.X > Size.X + 200 || p.Y > Size.Y + 50) continue; tags.Add((p, d > 60 ? $"{f.Title}  {(d < 1000 ? $"{d:0} m" : "")}" : f.Title, f.LineT > 0 ? f.Line : "", f.Tone, Mathf.Lerp(30, 21, Mathf.Clamp(d / 120, 0, 1)), d < 90 && G.Online.Fire ? f.Now.Health / 100 : -1, f.Now.Has(Mark3.Hunted)));
            }
            return tags.Count == 0 && !had ? "" : Engine.GetProcessFrames().ToString();
        }
        protected override void Paint()
        {
            foreach (var (at, name, line, tone, size, life, hunted) in tags)
            {
                int fs = (int)size; float w = Ui.Wide(Ui.Bold, name, fs) + 26; var o = at - new Vector2(w / 2, fs + 14); DrawStyleBox(Ui.Box(new Color(.04f, .085f, .11f, .55f), 12), new Rect2(o, w, fs + 12)); Ui.Write(Ui.Bold, o + new Vector2(13, fs + 1), name, fs, tone); if (hunted) Icon.Draw("star", o + new Vector2(-20, fs * .5f + 6), 14, Ui.Red); if (life >= 0) Ui.Bar(new Rect2(o.X + 8, o.Y + fs + 15, w - 16, 7), life, life < .3f ? Ui.Red : Ui.Green);
                if (line == "") continue; float lw = Ui.Wide(Ui.Bold, line, 32) + 36; var q = at - new Vector2(lw / 2, fs + 74); DrawStyleBox(Ui.Box(new Color(.95f, .95f, .9f, .94f), 16), new Rect2(q, lw, 50)); Ui.Write(Ui.Bold, q + new Vector2(18, 36), line, 32, new Color(.06f, .1f, .12f));
            }
        }
    }
}
