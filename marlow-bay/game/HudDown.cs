using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Écran de fin de course : ce qui s'est passé, et de gros boutons pour repartir. La ville continue de vivre derrière.</summary>
    public sealed partial class Hud
    {
        Control over; Label overTitle, overText; VBoxContainer overList; Game.Fate shown; float overA;
        /// <summary>L'écran « à terre » est affiché, ses boutons sont prêts.</summary>
        public bool DownShown => over is { Visible: true } && overList.Visible;
        /// <summary>Place du premier bouton à l'écran.</summary>
        public Rect2 DownRect => over is { Visible: true } && overList.GetChildCount() > 0 && overList.GetChild(0) is Control c ? c.GetGlobalRect() : default;
        void BuildDown()
        {
            over = new Control { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore }; AddChild(over); over.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var shade = new TextureRect { Texture = new GradientTexture2D { Gradient = new Gradient { Offsets = new[] { 0f, 1f }, Colors = new[] { new Color(.02f, .04f, .05f, .42f), new Color(.02f, .03f, .04f, .9f) } }, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(.5f, .5f), FillTo = new Vector2(1.05f, .5f), Width = 128, Height = 128 }, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore }; over.AddChild(shade); shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            Label L(Font f, int size, Color c, float y) { var l = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore }; l.AddThemeFontOverride("font", f); l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", c); l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, .6f)); l.AddThemeConstantOverride("shadow_offset_y", 3); over.AddChild(l); l.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide); l.OffsetTop = y; l.OffsetBottom = y + size * 1.5f; return l; }
            overTitle = L(Ui.Bold, 108, Ink, 150); overText = L(Ui.Regular, 36, Ui.Dim, 318); overList = new VBoxContainer(); overList.AddThemeConstantOverride("separation", 18); over.AddChild(overList); overList.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom); overList.OffsetLeft = overList.OffsetRight = 0; overList.GrowHorizontal = Control.GrowDirection.Both; overList.GrowVertical = Control.GrowDirection.Begin; overList.OffsetBottom = -96; overList.OffsetTop = -96;
        }
        void TickDown(float dt)
        {
            if (g.Ending != shown)
            {
                shown = g.Ending; overA = 0; over.Visible = shown != Game.Fate.None; root.Visible = !over.Visible && menu == null; Pad.Reset(); if (!over.Visible) return; overTitle.Text = g.EndTitle; overText.Text = g.EndText; overTitle.AddThemeColorOverride("font_color", shown == Game.Fate.Down ? new Color(1, .62f, .55f) : new Color(.62f, .8f, 1)); foreach (var c in overList.GetChildren()) { overList.RemoveChild(c); c.QueueFree(); }
                for (int i = 0; i < g.Exits.Count; i++) { int n = i; var e = g.Exits[i]; var b = Row(e.Label + "  " + (e.Price > 0 ? $"${e.Price:N0}" : "Free"), () => g.Leave(n), e.Icon, i == 0); b.CustomMinimumSize = new Vector2(i == 0 ? 760 : 680, i == 0 ? 116 : 84); b.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter; if (i == 0) b.AddThemeFontSizeOverride("font_size", 42); overList.AddChild(b); }
            }
            if (!over.Visible) return; overA = Mathf.Min(1, overA + dt * 1.6f); over.Modulate = new Color(1, 1, 1, menu == null ? overA : 0); overList.Visible = g.CanLeave && menu == null; root.Visible = false;
        }
    }
}
