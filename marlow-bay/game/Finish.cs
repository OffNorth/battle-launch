using Godot;

namespace MarlowBay
{
    /// <summary>
    /// Dernière couche de l'image, sous l'interface : bords lissés, netteté, halo des lumières. Remplace l'anticrénelage et la lueur du moteur,
    /// qui recréent les tampons 3D et finissent par épuiser la mémoire de certains téléphones.
    /// </summary>
    public sealed partial class Finish : CanvasLayer
    {
        ColorRect sheet; ShaderMaterial plain, halo; int mode;
        public static Finish Create(Node parent)
        {
            var f = new Finish { Name = "Finish", Layer = -5, Visible = false }; parent.AddChild(f); f.sheet = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore }; f.AddChild(f.sheet); f.sheet.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); return f;
        }
        static ShaderMaterial Load(string file) => new() { Shader = GD.Load<Shader>("res://game/shaders/" + file + ".gdshader") };
        /// <summary>0 : rien ; 1 : bords et netteté ; 2 : avec le halo des lumières ; 3 : rendu de film (coins assombris, contraste).</summary>
        public void Set(int kind, float scale)
        {
            mode = kind; Visible = kind > 0; if (kind == 0) return; var m = kind >= 2 ? halo ??= Load("finish_halo") : plain ??= Load("finish"); sheet.Material = m; if (kind >= 2) m.SetShaderParameter("film", kind == 3 ? 1f : 0f);
            // Une 3D calculée en plus petit est étirée à l'écran : ses marches d'escalier sont plus larges, et l'image plus molle.
            m.SetShaderParameter("grain", Vector2.One * Mathf.Clamp(1 / scale, 1, 1.6f)); m.SetShaderParameter("sharp", Mathf.Lerp(.9f, .35f, Mathf.Clamp((scale - .5f) * 2, 0, 1)));
        }
        public void Scale(float scale) => Set(mode, scale);
    }
}
