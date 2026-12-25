using System.Collections.Generic;

namespace MarlowBay
{
    /// <summary>
    /// Matière réelle associée à chaque couleur des modèles d'origine : le bois devient du bois, la tôle de la tôle.
    /// La teinte garde la couleur choisie au départ, ramenée vers celle de la matière scannée quand elle est naturelle.
    /// </summary>
    public static class Materials
    {
        static readonly Dictionary<int, Ink> known = new();
        static void Add(Surf s, float natural, float rough, float metal, params int[] colors) { foreach (int c in colors) { int t = natural > 0 ? Art.Mix(c, SurfTable.Natural[(int)s], natural) : c; if (s is Surf.Lawn or Surf.Grass) t = Art.Mix(t, 0x23260F, .34f); known[c] = new Ink(t, s, rough, metal); } }
        static Materials()
        {
            // Chaussées et sols.
            known[0x6E9151] = new Ink(0x565E3A, Surf.Grass, 1.4f, 0);
            Add(Surf.Asphalt, .55f, 1.5f, 0, 0x3E4246, 0x43474B); Add(Surf.Tar, .5f, 1.1f, 0, 0x34383C); Add(Surf.Asphalt, 0, 1, 1, 0xE6E2D3, 0xD9A93A);
            Add(Surf.Slabs, .35f, 1, 0, 0xA8A498, 0x969289); Add(Surf.Cobbles, .5f, 1, 0, 0x9E8A74); Add(Surf.Concrete, .3f, 1, 0, 0x85837B, 0x8E8C85, 0xA59E8E); Add(Surf.Plaza, .3f, 1, 0, 0xD8CCB0);
            Add(Surf.Lawn, .7f, 1, 0, 0x66854A, 0x6B8C52, 0x608A46, 0x718E58, 0x5C8A42, 0x4F8F3F); Add(Surf.Grass, .7f, 1.4f, 0, 0x6E9150, 0x688A4B, 0x749757, 0x9CA67E);
            Add(Surf.Sand, .5f, 1, 0, 0xC8B386); Add(Surf.Soil, .5f, 1, 0, 0x7A7458); Add(Surf.Dirt, .5f, 1, 0, 0xB59B6E); Add(Surf.Rock, .35f, 1, 0, 0x9A8E78, 0x8E8778);
            // Bois et écorce.
            Add(Surf.Planks, .3f, .95f, 0, 0x9A7B55, 0x9A6B44); Add(Surf.Bark, .4f, 1.2f, 0, 0x6B4E36, 0x8A6B4A, 0x5A4A3A);
            // Métaux peints ou nus.
            Add(Surf.PaintMetal, 0, 1.35f, .1f, 0x3A4147, 0x2D3338, 0x20262A, 0x3F5F4F, 0x5D666C, 0xD9552B, 0x33475B, 0x2F6F73, 0xE0A030, 0xD23A2E, 0x8E9AA0, 0xC5CBCD, 0x3D4A50, 0xD9B45A, 0x5F7F70);
            Add(Surf.Steel, .2f, 2f, .9f, 0xCDD3D6, 0xC9CED1, 0xB6BCC0, 0xAEB4B8, 0xD9DEE0); Add(Surf.Steel, 0, 2.6f, .8f, 0x6A7178);
            // Murs et toits.
            Add(Surf.Plaster, 0, 1.35f, 0, 0xE9DCC3, 0xBFD3CF, 0xE3B99A, 0xD8D4C8, 0xA9BFA0, 0xF1ECE0, 0xF6F2E8, 0xCFC8B8, 0xE8E1D0, 0xD8C7AE, 0xB9685A, 0xA9B8C4, 0xC4BFB2);
            Add(Surf.Siding, 0, 1, 0, 0xA4473A); Add(Surf.RoofTiles, .35f, 1, 0, 0x7B4B3A, 0x8E4A38); Add(Surf.Corrugated, 0, 1.2f, .25f, 0x596268, 0x7E8F96, 0xA88B6A, 0x5F7F86, 0xC8372D, 0x1F6FA8, 0x2E8B57);
            Add(Surf.Gravel, .5f, 1.2f, 0, 0x8A8F92, 0x8C8F90, 0x8E9294, 0x7C8388, 0x8A7F78); Add(Surf.Brick, .2f, 1.3f, 0, 0xB56A50, 0xA5684E, 0xB9A58E); Add(Surf.Stone, .2f, 1, 0, 0xE4DAC4, 0x9E9688); Add(Surf.Concrete, .2f, 1, 0, 0x8E8A80);
            // Lisses : vitres opaques, plastiques, caoutchouc, cuir, toile.
            Add(Surf.Plain, 0, .12f, 0, 0x1B2A33, 0x20282C, 0x9FC4CC, 0x2FA7B8, 0x3FA6B5, 0xBFE4EA); Add(Surf.Plain, 0, .85f, 0, 0x1A1D20, 0x15171A, 0x121417); Add(Surf.Rubber, .3f, 1.2f, 0, 0x17181A, 0x111111); Add(Surf.Leather, 0, 1.2f, 0, 0xE8DCC0, 0x24282C, 0x2A2E32, 0x3A3F44);
        }
        public static Ink Auto(int rgb, bool lit)
        {
            if (lit) return new Ink(rgb, Surf.Plain, .5f, 0, true); return known.TryGetValue(rgb, out var k) ? k : new Ink(rgb, Surf.Plain, .85f);
        }
    }
}
