using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Formes de la ville, dessinées en repère « x = est, z = nord » ; MeshKit convertit vers Godot.</summary>
    public sealed partial class World3D
    {
        void BuildRoads()
        {
            const int Asphalt = 0x3E4246, Paint = 0xE6E2D3, Yellow = 0xD9A93A;
            // Une maille par rue, pour que la caméra écarte celles qu'elle ne voit pas.
            for (int j = 0; j <= City.BlocksZ; j++)
            {
                var k = new MeshKit(); float z = j * 100;
                for (int i = 0; i <= City.BlocksX; i++)
                {
                    float x = i * 100; k.Flat(x - 5, z - 5, x + 5, z + 5, 0, 0x43474B);
                    if (i == City.BlocksX) break;
                    k.Flat(x + 5, z - 5, x + 95, z + 5, 0, Asphalt);
                    for (float d = 12; d < 88; d += 8) k.Flat(x + d, z - .08f, x + d + 4, z + .08f, .015f, Yellow);
                    for (int s = 0; s < 5; s++) { float o = z - 4.2f + s * 1.9f; k.Flat(x + 6, o, x + 8.4f, o + .9f, .015f, Paint); k.Flat(x + 91.6f, o, x + 94, o + .9f, .015f, Paint); }
                }
                k.Spawn("Street" + j, this, false);
            }
            for (int i = 0; i <= City.BlocksX; i++)
            {
                var k = new MeshKit(); float x = i * 100; bool hw = i == City.HighwayAvenue;
                for (int j = 0; j < City.BlocksZ; j++)
                {
                    float z = j * 100; k.Flat(x - 5, z + 5, x + 5, z + 95, 0, hw ? 0x34383C : Asphalt);
                    if (hw) { k.Flat(x - .3f, z + 10, x - .12f, z + 90, .015f, Yellow); k.Flat(x + .12f, z + 10, x + .3f, z + 90, .015f, Yellow); k.Flat(x - 4.7f, z + 10, x - 4.5f, z + 90, .015f, Paint); k.Flat(x + 4.5f, z + 10, x + 4.7f, z + 90, .015f, Paint); }
                    else for (float d = 12; d < 88; d += 8) k.Flat(x - .08f, z + d, x + .08f, z + d + 4, .015f, Yellow);
                    for (int s = 0; s < 5; s++) { float o = x - 4.2f + s * 1.9f; k.Flat(o, z + 6, o + .9f, z + 8.4f, .015f, Paint); k.Flat(o, z + 91.6f, o + .9f, z + 94, .015f, Paint); }
                }
                k.Spawn("Avenue" + i, this, false);
            }
        }


        static int PlateColor(District d) => d == District.Countryside ? 0x7FA05A : d == District.Residential || d == District.Villas ? 0x86A866 : 0xB4B0A6;


        static Node3D Near(Block b, Node3D parent)
        {
            var k = new MeshKit(); var r = new Rng(b.Id * 31 + 9); float x = b.I * 100, z = b.J * 100; bool green = b.District == District.Countryside || b.District == District.Residential || b.District == District.Villas;
            var solids = new List<(Vector3 c, Vector3 s)> { (new Vector3(x + 50, Plate - .5f, z + 50), new Vector3(90, 1, 90)) };
            void S(float cx, float cy, float cz, float sx, float sy, float sz) => solids.Add((new Vector3(cx, cy, cz), new Vector3(sx, sy, sz)));
            // Bordure, trottoir, intérieur.
            k.Box(new Vector3(x + 50, Plate * .5f - .01f, z + 50), new Vector3(90, Plate, 90), 0xC4C0B4);
            k.Flat(x + 8.4f, z + 8.4f, x + 91.6f, z + 91.6f, Plate + .012f, PlateColor(b.District));

            // Lampadaires et arbres de rue.
            for (int c = 0; c < 4; c++)
            {
                float sx = c % 2 == 0 ? 1 : -1, sz = c < 2 ? 1 : -1; var p = new Vector3(x + 50 - sx * 22, Plate, z + 50 - sz * 44.4f);
                k.Tube(p, p + Vector3.Up * 6, .09f, .06f, 0x3A4147, 5, false); k.Box(p + new Vector3(0, 6, -sz * .7f), new Vector3(.18f, .1f, 1.5f), 0x3A4147); k.Box(p + new Vector3(0, 5.92f, -sz * 1.2f), new Vector3(.3f, .08f, .55f), 0xFFE2B0, true);
                S(p.X, 3, p.Z, .25f, 6, .25f);
                for (int t = 0; t < 2; t++) k.Tree(new Vector3(x + 50 - sx * 44.2f, Plate, z + 50 - sz * (12 + t * 18)), b.I >= 8 || b.District == District.Downtown, r);
            }

            foreach (var l in b.Lots)
            {
                var c = new Vector3(l.Center.X, Plate, l.Center.Z); float f = l.Facing, front = l.Center.Z + f * l.D * .5f; int trim = new[] { 0xE8E1D0, 0x2F6F73, 0xD9552B, 0xE0A030, 0x33475B }[l.Style % 5];
                void Door(int col) { k.Box(new Vector3(c.X, Plate + 1.2f, front + f * .05f), new Vector3(1.6f, 2.4f, .16f), 0x2A3238); k.Box(new Vector3(c.X, Plate + 2.6f, front + f * .7f), new Vector3(3, .14f, 1.5f), col); }
                void Sign(int col, float y) { k.Box(new Vector3(c.X, y, front + f * .2f), new Vector3(Mathf.Min(9, l.W * .5f), 1.1f, .3f), col, true); }
                if (l.Kind != LotKind.Park && l.Kind != LotKind.Gas) S(c.X, l.H * .5f, c.Z, l.W, l.H, l.D);
                switch (l.Kind)
                {
                    case LotKind.Tower:
                        float h1 = l.H * .62f; k.Building(c, l.W, l.D, h1, l.Style, 0x8A8F92); k.Building(c + Vector3.Up * h1, l.W * .74f, l.D * .74f, l.H - h1, l.Style, 0x7C8388);
                        k.Box(c + Vector3.Up * (l.H + 1), new Vector3(5, 2, 5), 0x5D666C); k.Tube(c + Vector3.Up * l.H, c + Vector3.Up * (l.H + 10), .15f, .05f, 0xCDD3D6, 5); k.Ball(c + Vector3.Up * (l.H + 10), Vector3.One * .4f, 0xFF4433, 6, true); Door(trim);
                        k.Box(new Vector3(c.X, 5, c.Z), new Vector3(l.W + .6f, .5f, l.D + .6f), trim); break;
                    case LotKind.House: case LotKind.Farm:
                        int wall = new[] { 0xE9DCC3, 0xBFD3CF, 0xE3B99A, 0xD8D4C8, 0xA9BFA0 }[l.Style % 5]; k.Box(c + Vector3.Up * l.H * .5f, new Vector3(l.W, l.H, l.D), l.Kind == LotKind.Farm ? 0xA4473A : wall);
                        k.Loft(c + Vector3.Up * l.H, new Vector2(l.W + 1, l.D + 1), new Vector2(l.W * .7f, .4f), 2.6f, Vector2.Zero, 0x7B4B3A);
                        for (int w = -1; w <= 1; w += 2) k.Box(new Vector3(c.X + w * l.W * .3f, Plate + 1.7f, front + f * .03f), new Vector3(1.8f, 1.3f, .1f), 0xFFD9A0, true); Door(trim);
                        if (l.Kind == LotKind.Farm)
                        {
                            k.Tube(c + new Vector3(14, 0, 0), c + new Vector3(14, 9, 0), 2.4f, 2.4f, 0xC9CED1, 10); k.Ball(c + new Vector3(14, 9, 0), new Vector3(2.4f, 1.6f, 2.4f), 0xB6BCC0, 10); S(c.X + 14, 4.5f, c.Z, 4.5f, 9, 4.5f);
                            for (int q = 0; q < 14; q++) k.Box(new Vector3(x + 14 + q * 5.2f, Plate + .2f, l.Center.Z - f * 16), new Vector3(1.6f, .5f, 12), q % 2 == 0 ? 0x4F7D35 : 0xB59B4A);
                        }
                        else k.Tree(new Vector3(c.X + l.W * .5f + 2.5f, Plate, front + f * 1.5f), false, r);
                        break;
                    case LotKind.Villa:
                        k.Box(c + Vector3.Up * 2.2f, new Vector3(l.W, 4.4f, l.D), 0xF1ECE0); k.Box(c + new Vector3(-4, 6.2f, 0), new Vector3(l.W * .6f, 3.6f, l.D * .8f), 0xF6F2E8); k.Box(c + new Vector3(0, 4.5f, 0), new Vector3(l.W + 2, .3f, l.D + 2), 0x3D4A50);
                        for (int w = -2; w <= 2; w++) if (w != 0) k.Box(new Vector3(c.X + w * 5.5f, Plate + 2, front + f * .03f), new Vector3(3.6f, 2.8f, .1f), 0xFFE0AA, true);
                        k.Box(c + new Vector3(0, .03f, -f * 17), new Vector3(16, .1f, 8), 0x2FA7B8, true); k.Tree(c + new Vector3(18, 0, f * 8), true, r); k.Tree(c + new Vector3(-18, 0, f * 8), true, r); Door(0x3D4A50); break;
                    case LotKind.Gas:
                        k.Box(c + Vector3.Up * 4.6f, new Vector3(l.W, .6f, l.D), trim); k.Box(c + Vector3.Up * 4.25f, new Vector3(l.W - 2, .08f, l.D - 2), 0xFFF3D8, true);
                        for (int w = -1; w <= 1; w += 2) { k.Tube(c + new Vector3(w * 5, 0, 0), c + new Vector3(w * 5, 4.4f, 0), .2f, .2f, 0xE6E6E0, 6); k.Box(c + new Vector3(w * 5, .9f, 1.2f), new Vector3(.9f, 1.8f, .6f), 0xD9552B); S(c.X + w * 5, 2, c.Z + .6f, 1, 4, 1.8f); }
                        k.Building(c + new Vector3(0, 0, -f * 12), 14, 7, 4, 1, 0x8A8F92); S(c.X, 2, c.Z - f * 12, 14, 4, 7); break;
                    case LotKind.Park:
                        k.Flat(c.X - l.W * .5f, c.Z - l.D * .5f, c.X + l.W * .5f, c.Z + l.D * .5f, Plate + .03f, 0x6FA04F); k.Tube(c, c + Vector3.Up * .7f, 3, 3.2f, 0xCFC8B8, 14); k.Tube(c + Vector3.Up * .6f, c + Vector3.Up * .74f, 2.7f, 2.7f, 0x3FA6B5, 14); k.Ball(c + Vector3.Up * 1.4f, Vector3.One * .6f, 0xCFC8B8); S(c.X, .6f, c.Z, 5, 1.2f, 5);
                        for (int q = 0; q < 6; q++) k.Tree(c + new Vector3((q % 3 - 1) * l.W * .4f, 0, (q < 3 ? 1 : -1) * l.D * .38f), q % 2 == 0, r); break;
                    case LotKind.Warehouse:
                        k.Box(c + Vector3.Up * l.H * .5f, new Vector3(l.W, l.H, l.D), new[] { 0x7E8F96, 0xA88B6A, 0x5F7F86 }[l.Style % 3]); k.Loft(c + Vector3.Up * l.H, new Vector2(l.W, l.D), new Vector2(l.W, 2), 2.4f, Vector2.Zero, 0x596268); k.Box(new Vector3(c.X + 8, 3, front + f * .05f), new Vector3(7, 6, .2f), 0xC5CBCD); Door(trim); Sign(0xFFB454, 7.5f);
                        for (int q = 0; q < 4; q++) { var p = new Vector3(c.X - 14 + q * 8, Plate + 1.3f + (q == 1 ? 2.6f : 0), c.Z - f * 16.5f); if (q == 1) p.X -= 8; k.Box(p, new Vector3(6.6f, 2.6f, 2.5f), new[] { 0xC8372D, 0x1F6FA8, 0xE0A030, 0x2E8B57 }[q]); S(p.X, p.Y, p.Z, 6.6f, 2.6f, 2.5f); } break;
                    default:
                        k.Building(c, l.W, l.D, l.H, l.Style, 0x8E9294); k.Box(new Vector3(c.X, l.H + .3f, c.Z), new Vector3(l.W + .5f, .6f, l.D + .5f), trim); Door(trim);
                        int sign = l.Kind switch { LotKind.Police => 0x3C7BFF, LotKind.Hospital => 0xFF5A4F, LotKind.Garage => 0xFFB020, LotKind.Clothes => 0xF4F0E0, LotKind.Dealership => 0x35D0BA, LotKind.Nightclub => 0xFF9A3C, LotKind.Restaurant => 0xFFC861, _ => 0xBFEFE4 };
                        Sign(sign, Mathf.Min(l.H - .7f, 4.2f));
                        if (l.Kind == LotKind.Nightclub) for (int w = 0; w < 6; w++) k.Box(new Vector3(c.X - l.W * .5f + .5f + w * (l.W - 1) / 5, l.H * .5f, front + f * .08f), new Vector3(.18f, l.H * .9f, .18f), w % 2 == 0 ? 0x35D0BA : 0xFF9A3C, true);
                        if (l.Kind == LotKind.Restaurant) for (int w = -1; w <= 1; w += 2) { var p = new Vector3(c.X + w * 7, Plate, front + f * 2.6f); k.Tube(p, p + Vector3.Up * .8f, .08f, .5f, 0xEDE6D6, 8); k.Tube(p + Vector3.Up * .8f, p + Vector3.Up * 2.4f, .04f, .04f, 0x8A6B4A, 5); k.Tube(p + Vector3.Up * 2.2f, p + Vector3.Up * 2.8f, 1.6f, .05f, trim, 8); }
                        break;
                }
            }
            if (b.District == District.Port && b.J == 0)
            {   // Portique de quai.
                var p = new Vector3(x + 50, 0, z + 50); foreach (int a in new[] { -1, 1 }) foreach (int d in new[] { -1, 1 }) { k.Tube(p + new Vector3(a * 6, 0, d * 3), p + new Vector3(a * 6, 24, d * 3), .4f, .4f, 0xD9552B, 5); S(p.X + a * 6, 12, p.Z + d * 3, .9f, 24, .9f); }
                k.Box(p + new Vector3(10, 24.5f, 0), new Vector3(48, 1.2f, 7), 0xD9552B); k.Box(p + new Vector3(22, 22, 0), new Vector3(3, 2.4f, 3), 0x33475B);
            }
            if (green) for (int q = 0; q < 5; q++) k.Tree(new Vector3(x + r.Range(12f, 88f), Plate, z + 50 + r.Range(-1.5f, 1.5f)), b.District == District.Villas, r);
            if (b.I == City.BlocksX - 1) for (int q = 0; q < 4; q++)
            {   // Plage : palmiers, parasols, serviettes.
                float px = x + r.Range(115f, 160f), pz = z + r.Range(5f, 95f); k.Tree(new Vector3(x + 112, 0, z + 12 + q * 24), true, r); int col = r.Pick(new[] { 0xD9552B, 0xE0A030, 0x2F6F73, 0xF1ECE0 });
                k.Tube(new Vector3(px, 0, pz), new Vector3(px, 2.3f, pz), .04f, .04f, 0xF1ECE0, 5); k.Tube(new Vector3(px, 2, pz), new Vector3(px, 2.6f, pz), 1.5f, .05f, col, 8); k.Flat(px + 1, pz - .5f, px + 3, pz + .5f, .02f, col);
            }
            var go = k.Spawn("Near" + b.Id, parent); Solids(go, solids);
            return go;
        }


        void BuildSignals()
        {
            for (int s = 0; s < 3; s++)
            {   // 0 : nord-sud vert, 1 : est-ouest vert, 2 : tout rouge
                var k = new MeshKit();
                for (int c = 0; c < 4; c++)
                {
                    float sx = c % 2 == 0 ? 1 : -1, sz = c < 2 ? 1 : -1; bool ns = sx * sz > 0; var p = new Vector3(sx * 5.6f, Plate, sz * 5.6f); k.Tube(p, p + Vector3.Up * 4, .08f, .08f, 0x2D3338, 5); k.Box(p + Vector3.Up * 4.3f, new Vector3(.4f, 1, .4f), 0x20262A);
                    bool go = ns ? s == 0 : s == 1; var face = ns ? new Vector3(0, 0, sz) : new Vector3(sx, 0, 0);
                    foreach (int d in new[] { -1, 1 }) k.Ball(p + new Vector3(0, go ? 4.05f : 4.55f, 0) + face * d * .2f, Vector3.One * .15f, go ? 0x30E070 : 0xFF3B2F, 6, true);
                }
                signalMeshes[s] = k.Build();
            }
            for (int i = 0; i < 4; i++) { signals[i] = new MeshInstance3D { Mesh = signalMeshes[2] }; AddChild(signals[i]); }
        }
    }
}
