using Godot;

namespace MarlowBay
{
    /// <summary>Écran de chargement : nom de la ville, barre d'avancement et un conseil. La baie se construit derrière.</summary>
    public sealed partial class Splash : CanvasLayer
    {
        static readonly string[] Tips = { "People here remember what you do. So do their friends.", "Constables only chase what they see, or what someone reports.", "Too far to walk? Call a cab from the menu.", "Swim across the river if the bridge is too far.", "Beacon Ridge has the best view of the bay.", "Nightlife wakes up after dark. Old Town after breakfast.", "A stranger waving at you may need a ride." };
        ColorRect bar; Label step; float shown, goal;
        public static Splash Create(Node parent) { var s = new Splash { Layer = 50, ProcessMode = ProcessModeEnum.Always, Name = "Splash" }; parent.AddChild(s); s.Build(); return s; }
        void Build()
        {
            var back = new TextureRect { Texture = new GradientTexture2D { Gradient = new Gradient { Offsets = new[] { 0f, .55f, .56f, 1f }, Colors = new[] { new Color(.07f, .13f, .24f), new Color(.86f, .47f, .32f), new Color(.10f, .22f, .27f), new Color(.03f, .07f, .10f) } }, FillFrom = Vector2.Zero, FillTo = new Vector2(0, 1), Width = 8, Height = 512 }, StretchMode = TextureRect.StretchModeEnum.Scale, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize }; back.SetAnchorsPreset(Control.LayoutPreset.FullRect); AddChild(back);
            Label L(string t, int size, float y, Color c, Font f = null) { var l = new Label { Text = t, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, AnchorLeft = .1f, AnchorRight = .9f, AnchorTop = y, AnchorBottom = y }; l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", c); if (f != null) l.AddThemeFontOverride("font", f); AddChild(l); return l; }
            L("MARLOW BAY", 128, .22f, Hud.Ink, Hud.Bold); step = L("Drawing the coastline", 30, .73f, Hud.Ink); L(Tips[GD.Randi() % (uint)Tips.Length], 28, .84f, new Color(Hud.Ink, .72f));
            AddChild(new ColorRect { Color = new Color(1, 1, 1, .18f), AnchorLeft = .3f, AnchorRight = .7f, AnchorTop = .8f, AnchorBottom = .8f, OffsetBottom = 8 }); bar = new ColorRect { Color = Hud.Amber, AnchorLeft = .3f, AnchorRight = .3f, AnchorTop = .8f, AnchorBottom = .8f, OffsetBottom = 8 }; AddChild(bar);
        }
        /// <summary>Avancement de 0 à 1, avec ce qui se construit.</summary>
        public void Show(float part, string text) { goal = Mathf.Max(goal, part); step.Text = text; }
        public override void _Process(double d) { shown = Mathf.Lerp(shown, goal, Mathf.Min(1, (float)d * 5)); bar.AnchorRight = .3f + .4f * shown; }
    }
}
