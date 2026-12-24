namespace MarlowBay
{
    /// <summary>Matières scannées. Fichier produit par tools/assets/surfaces.py : ne pas modifier à la main.</summary>
    public enum Surf : byte { Plain, Asphalt, Tar, Slabs, Concrete, Plaster, Brick, BrickPainted, Stone, RoofTiles, Shingles, Gravel, Corrugated, PaintMetal, Steel, Planks, Siding, Bark, Grass, Dirt, Rock, Sand, Cotton, Rust, Leather, Rubber, Cobbles, Plaza, Soil, Lawn, Forest, WoodPainted }
    public static class SurfTable
    {
        /// <summary>Côté du carreau, en mètres.</summary>
        public static readonly float[] Size = { 1.5f, 2f, 3f, 3f, 3f, 2f, 2.4f, 1.2f, 2.4f, 2.9f, 2.4f, 1.6f, 2f, 1.6f, 1f, 1.2f, 1.2f, 0.9f, 1.4f, 2f, 3f, 3.5f, 0.4f, 1.6f, 0.35f, 0.75f, 1.15f, 2.4f, 1.4f, 1.4f, 2f, 1.2f };
        /// <summary>Couleur moyenne d'origine de chaque matière.</summary>
        public static readonly int[] Natural = { 0xBCBCBC, 0x787878, 0x3D3C3A, 0x7B7C77, 0x605C58, 0xBEBFBB, 0x927665, 0xD5CFCC, 0x828282, 0x7D5440, 0x373937, 0x696A66, 0xB8B8B6, 0xD1D0CF, 0xF5F7F6, 0x574D44, 0xC9C09F, 0x867751, 0x5E6831, 0x796044, 0x4F4D46, 0x98876B, 0x87827B, 0x874A27, 0x633829, 0x2B2C32, 0x7F7D6E, 0xC0AE9B, 0x594235, 0x556F25, 0x6B5D4C, 0xAFA394 };
    }
}
