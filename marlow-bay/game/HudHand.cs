using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class Interior
    {
        /// <summary>Ce qu'on peut faire de ce qu'on a en main. Assis, manger ou boire est l'action principale ; debout, elle a sa propre touche pour laisser « SIT » ou « TALK » disponible.</summary>
        public string Bite => Held == null || run != null || Seated != null ? "" : Held.Drink ? "DRINK" : "EAT";
        public string Lay => Held == null ? "" : eating ? "STOP" : run != null ? "" : "PUT DOWN"; bool eating;
        public void Taste() { if (Bite == "") return; run = Eat(); }
        /// <summary>Pose le plat, ou s'arrête de manger et garde le reste.</summary>
        public void Shelve()
        {
            if (Held == null) return; if (eating) { eating = false; run = null; Look.Hands = null; if (Seated != null) Show(Now.GlobalTransform * lap); return; } if (run != null) return; string n = Held.Name; bool part = Left < .99f; Drop(); g.Hud.Toast(part ? $"You leave the rest of the {n}." : $"You put the {n} down.");
        }
    }

    /// <summary>En bas à droite : ce qu'on a en main, ce qu'il en reste, et les touches qui servent.</summary>
    public sealed partial class HandView : HudView
    {
        readonly List<(string cap, string act)> rows = new(); string title = ""; float left;
        protected override string State(float dt)
        {
            rows.Clear(); title = ""; var n = G.Inn; if (n?.Held is not { } d) { Visible = false; return ""; } Visible = true; title = d.Name; left = n.Left; string seen = title + Mathf.CeilToInt(left * 4);
            if (Pc.On && G.Pc is { } pc) { if (n.Bite != "") rows.Add((pc.Cap(Act.Bite), d.Drink ? "Drink" : "Eat")); else if (n.Seated != null && !n.Busy) rows.Add((pc.Cap(Act.Use), d.Drink ? "Drink" : "Eat")); if (n.Seated == null && G.Hud.Doing == "SIT") rows.Add((pc.Cap(Act.Use), "Sit down")); if (n.Lay != "") rows.Add((pc.Cap(Act.Lay), n.Lay == "STOP" ? "Stop" : "Put down")); if (n.Seated != null && !n.Busy) rows.Add(("Move", "Stand up")); }
            foreach (var (c, a) in rows) seen += c + a; return seen;
        }
        protected override void Paint()
        {
            if (title == "") return; float h = 74 + rows.Count * 54, y = Size.Y - h; DrawStyleBox(Ui.Box(new Color(.04f, .085f, .11f, .74f), 20), new Rect2(0, y, Size.X, h)); bool drink = G.Inn.Held?.Drink ?? false; Icon.Draw(drink ? "drink" : "eat", new Vector2(34, y + 32), 17, Hud.Amber); Ui.Write(Ui.Bold, new Vector2(62, y + 38), title, 27, Hud.Ink, HorizontalAlignment.Left, Size.X - 76);
            for (int i = 0; i < 4; i++) DrawStyleBox(Ui.Box(i < Mathf.CeilToInt(left * 4) ? Hud.Amber : new Color(1, 1, 1, .16f), 4), new Rect2(20 + i * (Size.X - 40) / 4, y + 54, (Size.X - 40) / 4 - 6, 8));
            for (int i = 0; i < rows.Count; i++) { float at = y + 72 + i * 54, key = Mathf.Max(44, Ui.Wide(Ui.Bold, rows[i].cap, 26) + 22); DrawStyleBox(Ui.Box(Hud.Amber, 10), new Rect2(20, at + 4, key, 42)); Ui.Write(Ui.Bold, new Vector2(20, at + 34), rows[i].cap, 26, new Color(.09f, .12f, .14f), HorizontalAlignment.Center, key); Ui.Write(Ui.Bold, new Vector2(34 + key, at + 35), rows[i].act, 28, Hud.Ink, HorizontalAlignment.Left, Size.X); }
        }
    }
}
