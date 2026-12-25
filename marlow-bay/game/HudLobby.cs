using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Écrans du mode en ligne : salon et rôles, choix du contrat, salons publics, profil, défis, classements, équipe, messages, résultats.</summary>
    public sealed partial class Hud
    {
        int pickGig = Wire.Any, pickLevel = Wire.Any, board; readonly List<P2> route = new(); Action<byte[]> shownBoard; public bool Chatting => MenuOpen && page == "chat"; static readonly Role[] AllRoles = { Role.Leader, Role.Driver, Role.Tech, Role.Support, Role.Escape };
        /// <summary>Le salon a changé : la page qui le montre se redessine.</summary>
        public void RoomChanged() { if (!MenuOpen) return; if (page == "lobby") Lobby(); else if (page == "chat") Writing(); else if (page == "split") Split(); else if (page == "room") Room(); }

        // ---- Salon ----------------------------------------------------------------------------------------
        public void Lobby()
        {
            var o = g.Online; var s = o.Room; if (s == null || o.Card == null) { OnlineMenu(); return; } var k = o.Card; var me = o.MySeat; bool host = o.Hosting; int here = s.Seats.Count(x => !x.Away); var l = new List<(string, Action)>();
            if (s.Playing) { if (host) l.Add(("Stop the job", () => { o.Abort(); Close(); })); if (g.Duty == null) l.Add(("Watch", () => { Close(); o.NextSeen(); })); }
            else
            {
                if (host) { l.Add(("Job  " + k.Info.Name, () => Jobs(k.Info.Group))); l.Add(("Difficulty  " + Contract.Levels[s.Level], () => o.Propose(s.Gig, (s.Level + 1) % 4, s.Way, s.Limit))); if (k.Info.Id is Gig.Bank or Gig.Casino) l.Add(("Approach  " + Contract.Ways[s.Way], () => o.Propose(s.Gig, s.Level, (s.Way + 1) % 3, s.Limit))); if (!k.Info.Crew) l.Add(("Cars  " + Umpire.LimitNames[s.Limit], () => o.Propose(s.Gig, s.Level, s.Way, (s.Limit + 1) % 6))); if (k.Info.Id == Gig.Custom) l.Add(("Draw the route  " + (s.Path?.Length ?? 0) + " gates", Drawing)); if (k.Info.Crew) l.Add(("Split the money", Split)); }
                if (k.Info.Crew) l.Add(("My role  " + Contract.RoleNames[me?.Role ?? 0], () => o.Take(AllRoles[((me?.Role ?? 0) + 1) % 5]))); if (k.Teams) l.Add(("My team  " + (me?.Team == 1 ? "Red" : "Blue"), o.SwapTeam)); if (host) l.Add(("Start the job", o.Begin)); else l.Add((me is { Ready: true } ? "Ready  yes" : "Ready  no", () => o.Ready(me is not { Ready: true })));
            }
            l.Add(("Players", Room)); l.Add(("Back", Close)); string who = string.Join("\n", s.Seats.Select(x => $"{(x.Id == o.Me ? "You" : Nick.Of(x.Nick))}   {(k.Info.Crew ? Contract.RoleNames[x.Role] : k.Teams ? x.Team == 1 ? "Red team" : "Blue team" : x.Rating > 0 ? "class " + Tuning.Class(x.Rating) : "")}   {(x.Away ? "disconnected" : x.Id == o.HostId ? "host" : x.Ready ? "ready" : "")}"));
            var info = k.Info; badge = info.Group == "Heists" ? "star" : "start"; string goals = $"Personal goals: {Match.Extras[Wish(k, 0)]}; {Match.Extras[Wish(k, 1)]}."; Open(k.Title, $"{k.Brief}{(info.Crew && info.Id is Gig.Bank or Gig.Casino ? " " + Contract.WayNotes[s.Way] : "")}\n{info.Min} to {info.Max} players, best with {info.Best}. {(info.Crew ? $"Pays about ${(int)(k.Pay * (.6f + .2f * here)):N0} to share" : $"Winner gets ${k.Pay:N0}")}. {(Ranks.Featured(Game.Today) == info.Id ? "Job of the week: +50% experience. " : "")}{goals}\nLost if: {info.Fail}\n\n{who}", l.ToArray()); Keep("lobby");
        }
        static int Wish(Contract k, int slot) { var m = new Match(k, new List<Member>()); return m.Wish(slot); }
        void Jobs(string group)
        {
            var o = g.Online; var s = o.Room; if (s == null) { OnlineMenu(); return; } var l = new List<(string, Action)>(); foreach (var x in Contract.All.Where(i => i.Group == group)) { var i = x; l.Add(($"{i.Name}  {i.Min}-{i.Max}" + (Ranks.Featured(Game.Today) == i.Id ? ", +50% XP" : ""), () => { o.Propose((int)i.Id, s.Level, s.Way, s.Limit); Lobby(); })); } foreach (var other in Contract.All.Select(i => i.Group).Distinct().Where(q => q != group)) { var q = other; l.Add(("More: " + q, () => Jobs(q))); } l.Add(("Back", Lobby)); badge = "start"; Open(group, "Pick what you play next. Everyone sees it in the lobby.", l.ToArray());
        }
        void Split() { var o = g.Online; var s = o.Room; if (s == null) { OnlineMenu(); return; } int sum = Math.Max(1, s.Seats.Sum(x => x.Share)); var l = new List<(string, Action)>(); foreach (var x in s.Seats) { var q = x; l.Add(($"{(q.Id == o.Me ? "You" : Nick.Of(q.Nick))}  {q.Share * 100 / sum}%", () => o.Share(q.Id, q.Share >= 200 ? 0 : q.Share + 50))); } l.Add(("Back", Lobby)); badge = "gift"; Open("Split the money", "Tap a name to give that person a bigger or smaller part. Everyone sees the split before saying they are ready.", l.ToArray()); Keep("split"); }
        /// <summary>Tracé d'une course : on roule, on pose des portes.</summary>
        void Drawing() { var o = g.Online; badge = "map"; Open("Draw a route", $"{route.Count} gates so far. Drive to a place, open this page and add a gate. The first one is the start, 24 at most.", ("Add a gate here", () => { var p = g.Player.Pos; if (route.Count >= 24) Toast("That's the longest route possible."); else if (route.Count > 0 && P2.Distance(route[^1], p) < 40) Toast("Go a little further first."); else { route.Add(p); Toast("Gate " + route.Count + " placed."); } Drawing(); }), ("Remove the last gate", () => { if (route.Count > 0) route.RemoveAt(route.Count - 1); Drawing(); }), ("Use this route", () => { if (route.Count < 3) { Toast("Place at least three gates."); return; } o.Draw(route); Lobby(); }), ("Back", Lobby)); }

        // ---- Trouver une partie ----------------------------------------------------------------------------
        public void Finding()
        {
            string G() => pickGig == Wire.Any ? "Any job" : Contract.All[pickGig].Name; badge = "people"; Open("Public games", "Play with anyone. In public games only ready-made phrases can be sent.", ("Quick join", () => { if (g.Online.OpenTo(Wire.Quick, pickGig, pickLevel)) Linking(); }), ("Open a public game", () => { if (g.Online.OpenTo(Wire.Open, pickGig, pickLevel)) Linking(); }), ("Job  " + G(), () => { pickGig = pickGig == Wire.Any ? 0 : pickGig + 1 >= (int)Gig.Custom ? Wire.Any : pickGig + 1; Finding(); }), ("Difficulty  " + (pickLevel == Wire.Any ? "Any" : Contract.Levels[pickLevel]), () => { pickLevel = pickLevel == Wire.Any ? 0 : pickLevel == 3 ? Wire.Any : pickLevel + 1; Finding(); }), ("See the list", Listing), ("Friends playing now", Buddies), ("Back", OnlineMenu));
        }
        void Listing()
        {
            badge = "people"; Open("Public games", "Asking the server...", ("Back", Finding)); Keep("list"); g.Online.Browse(pickGig, pickLevel, d =>
            {
                if (!MenuOpen || page != "list") return; var l = new List<(string, Action)>(); if (d != null) { var u = new Unpacker(d); u.U8(); int n = u.U8(); for (int i = 0; i < n && !u.Bad; i++) { string code = u.Code(); int gig = u.U8(), level = u.U8(), people = u.U8(); bool busy = u.U8() != 0; int nick = u.U16(); if (u.Bad || gig >= Contract.All.Length || level > 3) break; l.Add(($"{Contract.All[gig].Name}, {Contract.Levels[level].ToLowerInvariant()}  {people}/8{(busy ? " playing" : "")}", () => { if (g.Online.Join(code)) Linking(); })); } }
                bool none = l.Count == 0; l.Add(("Refresh", Listing)); l.Add(("Back", Finding)); badge = "people"; Open("Public games", d == null ? "The server does not answer." : none ? "Nobody is waiting right now. Open a public game and others will find it." : "Tap a game to join it.", l.ToArray()); Keep("list");
            });
        }
        void Buddies()
        {
            var c = g.Profile.Career; badge = "people"; Open("Friends", c.Friends.Count == 0 ? "No friends saved yet. When you play with someone, open Players and add them." : "Asking the server...", ("Back", Finding)); Keep("pals"); if (c.Friends.Count == 0) return; g.Online.SeekFriends(d =>
            {
                if (!MenuOpen || page != "pals") return; var on = new Dictionary<uint, string>(); if (d != null) { var u = new Unpacker(d); u.U8(); int n = u.U8(); for (int i = 0; i < n && !u.Bad; i++) { uint t = u.U32(); u.U16(); string code = u.Code(); if (!u.Bad) on[t] = code; } } var l = new List<(string, Action)>(); for (int i = 0; i + 1 < c.Friends.Count && l.Count < 12; i += 2) { uint t = c.Friends[i]; int nick = (int)c.Friends[i + 1]; bool here = on.TryGetValue(t, out string code); l.Add(($"{Nick.Of(nick)}  {(!here ? "offline" : code == "" ? "private game" : "join")}", () => { if (here && code != "" && g.Online.Join(code)) Linking(); else Toast(here ? "Ask your friend for the code." : "Not playing right now."); })); } l.Add(("Back", Finding)); badge = "people"; Open("Friends", d == null ? "The server does not answer." : "Friends in a public game can be joined from here.", l.ToArray()); Keep("pals");
            });
        }

        // ---- Profil, défis, classements -----------------------------------------------------------------------
        public void ProfilePage()
        {
            var s = g.Profile; var c = s.Career; Ranks.Turn(s, Game.Today); int level = c.Level, from = Ranks.At(level), to = level >= Ranks.Top ? from : Ranks.At(level + 1); string Todo(Ranks.Goal[] a, List<int> n) => string.Join("\n", a.Select((x, i) => $"   {x.Text}: {(n[i] < 0 ? "done" : $"{n[i]:N0} of {x.Need:N0}, ${x.Cash:N0}")}")); var next = Ranks.Prizes.FirstOrDefault(p => p.Level > level);
            badge = "star"; var v = Open(g.Online.MyName, $"{Ranks.Fame(c.Rep)}{(c.Crew != 0 ? ", " + Tags.Crew(c.Crew) : "")}. ${s.Money:N0} online. {(level < Ranks.Top ? $"{to - c.Xp:N0} XP to level {level + 1}. " : "")}{(next.Name != null ? $"Level {next.Level}: {next.Name}, ${next.Cash:N0}." : "")}\nToday\n{Todo(Ranks.Dailies(c.Day), c.Daily)}\nThis week\n{Todo(Ranks.Weeklies(c.Day), c.Weekly)}\nJob of the week: {Contract.Of(Ranks.Featured(c.Day)).Name}, +50% XP", ("Leaderboards", () => Ladder(board)), ("Crew  " + (c.Crew == 0 ? "none" : Tags.Crew(c.Crew)), CrewPage), ("Back", OnlineMenu)); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 14); foreach (var t in new[] { Tile("Level", level, Ranks.Top), Tile("Season points", c.SeasonCups, 0), Tile("Heists", c.HeistsWon, 0), Tile("Wins", c.Wins, c.Played) }) row.AddChild(t); v.AddChild(row); v.MoveChild(row, 2);
        }
        void CrewPage() { var c = g.Profile.Career; var l = new List<(string, Action)> { ("Start a new crew", () => { c.Crew = GD.Randi() & 0xFFFFFF | 1; g.SaveNow(false); Toast("You founded " + Tags.Crew(c.Crew) + "."); CrewPage(); }) }; foreach (var f in g.Online.Friends) if (f.Crew != 0 && f.Crew != c.Crew) { var x = f; l.Add(($"Join {Tags.Crew(x.Crew)}  {x.Title}", () => { c.Crew = x.Crew; g.SaveNow(false); CrewPage(); })); } if (c.Crew != 0) l.Add(("Quit the crew", () => { c.Crew = 0; g.SaveNow(false); CrewPage(); })); l.Add(("Back", ProfilePage)); badge = "people"; Open(c.Crew == 0 ? "No crew" : Tags.Crew(c.Crew), "A crew shares its season points. Play with someone from a crew to join it. A change counts from your next game.", l.ToArray()); }
        public void Ladder(int k)
        {
            board = k = (k + Boards.All.Length) % Boards.All.Length; badge = "star"; Open(Boards.All[k].Name, "Asking the server...", ("Back", ProfilePage)); Keep("board"); shownBoard = d =>
            {
                if (!MenuOpen || page != "board") return; string text = "The server does not answer."; if (d != null) { var u = new Unpacker(d); u.U8(); int w = u.U8(), mine = u.U16(), n = u.U8(); if (w != k) return; var b = new List<string>(); for (int i = 0; i < n && !u.Bad; i++) { u.U32(); uint crew = u.U32(); int nick = u.U16(); float x = u.F32(); if (!u.Bad) b.Add($"{i + 1}.   {(k == 6 ? Tags.Crew(crew) : Nick.Of(nick) + (crew != 0 ? ", " + Tags.Crew(crew) : ""))}   {(Boards.All[k].Low ? Racing.Stamp(x) : $"{x:N0}")}"); } text = b.Count == 0 ? "Nobody yet. The first result is yours to set." : string.Join("\n", b) + (mine > 0 ? $"\n\nYour place: {mine}" : ""); }
                badge = "star"; Open(Boards.All[k].Name, text, ("Next board", () => Ladder(k + 1)), ("Previous board", () => Ladder(k - 1)), ("Back", ProfilePage)); Keep("board");
            }; if (g.Online.On) g.Online.AskBoard(k); else g.Online.Find(new Packer().U8(Wire.Boards).U8(k).Done(), shownBoard);
        }
        public void Board(ref Unpacker u) { var d = new byte[u.Left + 1]; d[0] = Wire.Boards; u.Rest.CopyTo(d.AsSpan(1)); shownBoard?.Invoke(d); }
        /// <summary>Fin de partie : classement, gains, défis.</summary>
        public void Results(Prize p, List<string> got, Match m)
        {
            var info = Contract.All[p.Gig]; string rank = p.Crew ? p.Won ? "Job done" : "Job failed" : p.Rank == 1 && p.Money > 0 ? "You win!" : $"Finished {p.Rank}"; string order = ""; if (m != null && !p.Crew) order = "\n\n" + string.Join("\n", m.People.OrderBy(x => x.Rank).Select(x => $"{x.Rank}.   {(x.Id == g.Online.Me ? "You" : Nick.Of(x.Nick))}   {(m.Now.Goals[0].Kind == Do.Drift ? $"{x.Points:N0}" : m.Now.ByLap ? Racing.Stamp(x.Best) : x.Done >= 0 ? Racing.Stamp(x.Done) : "--")}")); else if (m != null) order = "\n\n" + string.Join("\n", Enumerable.Range(0, 2).Select(i => Match.Extras[m.Wish(i)] + ((p.Extras >> i & 1) != 0 ? ": bonus" : ": missed"))) + (m.Why != "" ? "\n" + m.Why : "");
            badge = p.Money > 0 ? "star" : "cross"; Open(rank, info.Name + order + "\n\n" + string.Join("\n", got.Select(x => x.Replace("  up", "").Replace("  ", ": "))), ("Next job", Lobby), ("Drive around", Close)); Keep("results");
        }

        // ---- Joueurs et messages ---------------------------------------------------------------------------------
        void Person(Friend f)
        {
            if (!IsInstanceValid(f)) { Room(); return; } var c = g.Profile.Career; bool pal = Ranks.Friend(c, f.Tag); var l = new List<(string, Action)> { ("Go there", () => { string no = IsInstanceValid(f) ? g.Online.Visit(f) : "Gone."; Close(); if (no != null) Toast(no); }), (pal ? "Remove from friends" : "Add to friends", () => { Ranks.Befriend(c, f.Tag, f.Nick, !pal); g.SaveNow(false); Person(f); }), (f.Muted ? "Unmute" : "Mute", () => { f.Muted = !f.Muted; Person(f); }) }; if (g.Duty == null) l.Add(("Watch", () => { Close(); if (IsInstanceValid(f)) g.Online.Stare(f); }));
            if (f.Design is { } look && g.Player.Car is { Owned: { } own } mine && mine.Stock == f.Car.Stock) l.Add(($"Copy this car's setup  ${Tuning.Cost(Tuning.Clean(mine.Stock, own.Parts), look):N0}", () => { if (g.Economy.Fit(own, look)) { mine.Fit(own.Parts); Toast("Same setup, your car."); } else Toast(g.Economy.Refusal ?? "You don't have that much."); Person(f); })); l.Add(("Back", Room)); badge = "people"; Open(f.Title, $"Level {f.Level}{(f.Crew != 0 ? ", " + Tags.Crew(f.Crew) : "")}{(f.Car != null ? $". Drives a {f.Car.Stock.Name}" : "")}.", l.ToArray());
        }
        void Meetings() { var o = g.Online; var l = new List<(string, Action)>(); void Add(Lot x) { if (x != null) l.Add((x.Name, () => { o.MeetAt(x); Close(); })); } foreach (var k in new[] { LotKind.Garage, LotKind.Gas, LotKind.Cafe, LotKind.Restaurant, LotKind.Nightclub, LotKind.Casino, LotKind.Stadium, LotKind.Beach }) Add(g.City.Nearest(k, g.Player.Pos)); l.Add(("No meeting point", () => { o.MeetAt(null); Room(); })); l.Add(("Back", Room)); badge = "map"; Open("Meet up", "Everyone gets the place on the map: a car meet, a coffee, a night out.", l.ToArray()); }
        void Writing()
        {
            var o = g.Online; if (o.Room is not { Public: false }) { SayMenu(); return; } o.Unread = 0; var old = writing != null && IsInstanceValid(writing) ? writing.Text : ""; badge = "talk"; var v = Open("Messages", o.Chat.Count == 0 ? "Only the people in this private game can read this. Nothing is kept." : string.Join("\n", o.Chat.TakeLast(9))); writing = new LineEdit { Text = old, PlaceholderText = "Write a message", MaxLength = 100, CustomMinimumSize = new Vector2(0, 86) }; writing.AddThemeFontOverride("font", Ui.Regular); writing.AddThemeFontSizeOverride("font_size", 32); v.AddChild(writing); void Post() { var t = writing.Text; writing.Text = ""; o.Write(t); Writing(); } writing.TextSubmitted += _ => Post(); var foot = new HBoxContainer(); foot.AddThemeConstantOverride("separation", 16); v.AddChild(foot); foot.AddChild(Row("Send", Post)); foot.AddChild(Row("Back", Room)); Keep("chat");
        }
        LineEdit writing;
    }
}
