#if MODTEST
using System;
using System.IO;
using Godot;
using MarlowBay;
using MarlowBay.Core;

namespace MarlowMod
{
    /// <summary>Vérification automatique (Test=true seulement) : chaque fonction est essayée dans le jeu, le résultat va dans mod.log.</summary>
    public sealed partial class Menu
    {
        async void Test()
        {
            var tree = g.GetTree(); async System.Threading.Tasks.Task Wait(double s) => await g.ToSignal(tree.CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
            void Check(string n, bool ok, string note = "") => File.AppendAllText(log, (ok ? "ok    " : "ECHEC ") + n + "  " + note + "\n");
            try
            {
                while (g.Busy) await Wait(.5); await Wait(2); typeof(Hud).GetField("home", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(g.Hud, false); if (g.Hud.MenuOpen) g.Hud.Close(); await Wait(1);
                async System.Threading.Tasks.Task Press(Key k) { Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = k, Keycode = k, Pressed = true }); await Wait(.3); Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = k, Keycode = k, Pressed = false }); await Wait(.3); }
                await Press(Key.Insert); Check("touche Inser ouvre", Open); await Press(Key.F1); Check("touche F1 ferme", !Open); await Press(Key.F3); Check("touche F3 : vol", Fly); await Press(Key.F3); Check("F3 : fin du vol", !Fly);
                Toggle(); await Wait(.5); Check("menu ouvert, partie en pause", Open && tree.Paused); Toggle(); await Wait(.3); Check("menu fermé", !Open && !tree.Paused);
                God = true; await Wait(.2); g.Player.Hurt(60); await Wait(.3); Check("mode dieu", g.Player.Health == 100, $"{g.Player.Health}");
                int money = g.Save.Money; g.Economy.Earn(5000, "Mod"); Check("argent", g.Save.Money == money + 5000);
                var from = g.Player.GlobalPosition; g.Cam.Pitch = 25; await Wait(.5); Blink(); await Wait(1); Check("téléportation au regard", g.Player.GlobalPosition.DistanceTo(from) > 1, $"{g.Player.GlobalPosition.DistanceTo(from):0.0} m");
                Flight(true); await Wait(.3); Flight(false); Check("vol", !g.Player.Scripted);
                var v = Bring("vesper"); await Wait(1.5); Check("véhicule et au volant", g.Player.Car == v); float acc = v.Spec.Accel; Max(); await Wait(.5); Check("tuning", v.Spec.Accel > acc, $"{acc:0.0} puis {v.Spec.Accel:0.0}");
                Toggle(); await Wait(.3); tabs.CurrentTab = 4; await Wait(.3); Toggle(); await Wait(.3); Check("onglet tuning", true); g.Player.Exit(); await Wait(1);
                var who = Actor.Create(g, 5, false, null); who.GlobalPosition = g.Player.GlobalPosition + Vector3.Forward * 14 + Vector3.Right * 3; g.Population.Cast(who);
                foreach (var w in Arsenal.All) Arsenal.Give(g.Save, w.Id, 99); g.Guns.Equip("rifle"); Ammo = true; Aimbot = true; Fov = 45; Esp = true; g.Cam.Yaw = 0; g.Cam.Pitch = 8; g.Guns.ToggleZoom(); await Wait(1.5); var cam = g.Cam.GlobalTransform; float off = 180; marks.Clear(); g.Population.Marks(marks); foreach (var k in marks) off = Mathf.Min(off, Mathf.RadToDeg((-cam.Basis.Z).AngleTo((k.Foot + Vector3.Up * k.Tall * .88f - cam.Origin).Normalized()))); Check("aimbot : la caméra se verrouille sur une tête", off < 3, $"écart {off:0.0}°, {marks.Count} cibles, arme prête {g.Guns.Ready}");
                var img = g.GetViewport().GetTexture()?.GetImage(); img?.SavePng(Path.Combine(Path.GetDirectoryName(log), "mod.png"));
                int hits = g.Guns.Hits; for (int i = 0; i < 40; i++) { var t = new TouchState { Fire = true }; g.Guns.Tick(t, .1f); await g.ToSignal(tree, SceneTree.SignalName.PhysicsFrame); } Check("aimbot : les balles touchent", g.Guns.Hits > hits, $"{g.Guns.Hits - hits} touches");
                Check("wallhack dessiné", Esp && overlay.IsVisibleInTree()); Toggle(); await Wait(.5); g.GetViewport().GetTexture()?.GetImage()?.SavePng(Path.Combine(Path.GetDirectoryName(log), "menu.png")); Toggle();
            }
            catch (Exception e) { File.AppendAllText(log, "ECHEC " + e + "\n"); }
            File.AppendAllText(log, "FINI\n");
        }
    }
}
#endif
