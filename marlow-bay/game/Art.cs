using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Teinte + matière d'une surface.</summary>
    public readonly struct Ink
    {
        public readonly int Rgb; public readonly bool Lit; public readonly Surf S; public readonly float Rough, Metal;
        public Ink(int rgb, Surf s = Surf.Plain, float rough = 1, float metal = 0, bool lit = false) { Rgb = rgb; S = s; Rough = rough; Metal = metal; Lit = lit; }
    }

    /// <summary>
    /// Matériaux partagés. Deux jeux :
    /// - réaliste (Medium et plus) : 32 matières scannées dans une seule planche, façades en relief, un matériau pour presque tout ;
    /// - d'origine (Low) : couleurs unies dans une texture-palette, pour les téléphones modestes. Les modèles d'origine restent intacts.
    /// </summary>
    public static class Art
    {
        const int Size = 32;
        static Image albedo, glow; static ImageTexture albedoTex, glowTex;
        static readonly Dictionary<long, Vector2> cells = new(); static int used; static bool dirty;
        public static StandardMaterial3D Palette; static ShaderMaterial pond, sea; public static ShaderMaterial Water => Rich ? sea : pond; public static readonly StandardMaterial3D[] Facades = new StandardMaterial3D[4];
        /// <summary>Vrai : rendu réaliste. Choisi par le niveau de qualité ; les maillages construits ensuite suivent.</summary>
        public static bool Rich { get; private set; }
        /// <summary>Objets mobiles, relief ; décor posé sur le sol de la ville ; façades ; feuillages ; ombres de contact ; vitres ; véhicules et leurs vitrages.</summary>
        public static ShaderMaterial Surface, City, Walls, Leaves, Shade, Glass, Car, CarGlass, Land;

        public static void Init()
        {
            if (Palette != null) return;
            albedo = Image.CreateEmpty(Size, Size, false, Image.Format.Rgb8); glow = Image.CreateEmpty(Size, Size, false, Image.Format.Rgb8); albedoTex = ImageTexture.CreateFromImage(albedo); glowTex = ImageTexture.CreateFromImage(glow);
            Palette = Mat(albedoTex, glowTex); Palette.TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest; Palette.Roughness = .62f;
            int[] walls = { 0xC9D3D6, 0xD8C7AE, 0x7F95A3, 0xB7674A }; for (int i = 0; i < 4; i++) Facades[i] = Facade(walls[i], i);
            pond = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/water.gdshader") };
        }
        /// <summary>Change de jeu de matériaux. Rend vrai s'il faut reconstruire les maillages.</summary>
        public static bool SetRich(bool on)
        {
            if (on && Surface == null)
            {
                var color = GD.Load<TextureLayered>("res://assets/surf_color.jpg"); var relief = GD.Load<TextureLayered>("res://assets/surf_relief.jpg");
                ShaderMaterial M(string file) { var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/shaders/" + file + ".gdshader") }; m.SetShaderParameter("tex_color", color); m.SetShaderParameter("tex_relief", relief); return m; }
                Surface = M("surface"); City = M("surface"); City.SetShaderParameter("ground", 1f); Walls = M("facade"); Walls.SetShaderParameter("tile", SurfTable.Size); Shade = M("shade"); Shade.RenderPriority = 1; Glass = M("glass"); Land = M("ground"); Land.SetShaderParameter("tile", SurfTable.Size); sea = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/shaders/sea.gdshader") }; sea.SetShaderParameter("tex_wave", GD.Load<Texture2D>("res://assets/waves.png")); Car = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/shaders/vehicle.gdshader") }; Car.SetShaderParameter("tex_skin", GD.Load<TextureLayered>("res://assets/cars.jpg")); CarGlass = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/shaders/carglass.gdshader") }; Leaves = M("leaves"); Leaves.SetShaderParameter("atlas", GD.Load<Texture2D>("res://assets/leaves.png"));
            }
            if (on == Rich) return false; Rich = on; return true;
        }
        static StandardMaterial3D Mat(Texture2D a, Texture2D e) => new() { AlbedoTexture = a, EmissionEnabled = true, Emission = Colors.White, EmissionTexture = e, EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply, MetallicSpecular = .2f };
        public static Color Rgb(int c) => Color.Color8((byte)(c >> 16), (byte)(c >> 8), (byte)c);
        /// <summary>Mélange deux couleurs 0xRRGGBB.</summary>
        public static int Mix(int a, int b, float t) { int C(int s) => Mathf.RoundToInt(Mathf.Lerp(a >> s & 255, b >> s & 255, t)); return C(16) << 16 | C(8) << 8 | C(0); }

        /// <summary>Teinte d'origine ; en réaliste, la matière est déduite de la couleur. `lit` = la surface brille la nuit.</summary>
        public static Ink Uv(int rgb, bool lit = false) => Rich ? Materials.Auto(rgb, lit) : new Ink(rgb, Surf.Plain, 1, 0, lit);
        /// <summary>Coordonnée de la couleur dans la palette d'origine.</summary>
        public static Vector2 Cell(Ink k)
        {
            lock (cells) {
            long key = (uint)k.Rgb | (k.Lit ? 1L << 32 : 0L); if (cells.TryGetValue(key, out var uv)) return uv;
            int i = Mathf.Min(used++, Size * Size - 1), x = i % Size, y = i / Size; albedo.SetPixel(x, y, Rgb(k.Rgb)); glow.SetPixel(x, y, k.Lit ? Rgb(k.Rgb) : Colors.Black); dirty = true;
            return cells[key] = new Vector2((x + .5f) / Size, (y + .5f) / Size);
            }
        }
        public static void Flush() { lock (cells) { if (!dirty) return; dirty = false; albedoTex.Update(albedo); glowTex.Update(glow); } }
        /// <summary>Cartes des lampadaires et du sol, partagées par tous les matériaux qui reçoivent la lumière de la rue.</summary>
        public static void Light(Texture2D lamp, Texture2D head, Texture2D land) { maps = new[] { lamp, head, land }; foreach (var m in new[] { Surface, City, Walls, Leaves, Land, Car, CarGlass, sea }) Lamps(m); People.Lit(); }
        static Texture2D[] maps;
        /// <summary>Branche un matériau sur ces cartes.</summary>
        public static void Lamps(ShaderMaterial m) { if (maps == null) return; m.SetShaderParameter("tex_lamp", maps[0]); m.SetShaderParameter("tex_head", maps[1]); m.SetShaderParameter("tex_land", maps[2]); }
        /// <summary>Obscurité actuelle, de 0 (jour) à 1 (nuit noire).</summary>
        public static float Night { get; private set; }
        public static void SetNight(float n) { Night = n; Palette.EmissionEnergyMultiplier = Mathf.Lerp(.35f, 2.6f, n); foreach (var f in Facades) f.EmissionEnergyMultiplier = n * 1.5f; RenderingServer.GlobalShaderParameterSet("night", n); }
        public static void SetWet(float w) { Palette.Roughness = .62f - .3f * w; foreach (var f in Facades) f.Roughness = .5f - .25f * w; RenderingServer.GlobalShaderParameterSet("wet", w); }

        /// <summary>Façade d'origine, répétée : 4 x 4 fenêtres, une tuile = 14 m. Certaines s'allument la nuit.</summary>
        static StandardMaterial3D Facade(int wall, int seed)
        {
            const int S = 128, C = 32; var pa = new byte[S * S * 3]; var pe = new byte[S * S * 3]; var r = new Rng(seed + 40); Color w = Rgb(wall), lamp = Rgb(0xFFD28C);
            for (int cy = 0; cy < 4; cy++) for (int cx = 0; cx < 4; cx++)
            {
                bool on = r.Chance(.42f); var pane = Rgb(0x223642).Lerp(Rgb(0x4E7383), r.Value());
                for (int y = 0; y < C; y++) for (int x = 0; x < C; x++)
                {
                    bool win = (seed == 2 ? x > 1 && y > 4 : x > 6 && x < 26 && y > 7 && y < 26) && x != 16; int p = ((cy * C + y) * S + cx * C + x) * 3; var c = win ? pane : w * (.94f + .06f * r.Value()); var e = win && on ? lamp : Colors.Black;
                    pa[p] = (byte)c.R8; pa[p + 1] = (byte)c.G8; pa[p + 2] = (byte)c.B8; pe[p] = (byte)e.R8; pe[p + 1] = (byte)e.G8; pe[p + 2] = (byte)e.B8;
                }
            }
            ImageTexture T(byte[] d) { var i = Image.CreateFromData(S, S, false, Image.Format.Rgb8, d); i.GenerateMipmaps(); return ImageTexture.CreateFromImage(i); }
            var m = Mat(T(pa), T(pe)); m.Roughness = .5f; m.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic; return m;
        }
    }
}
