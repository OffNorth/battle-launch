using System;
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
                var k = Kit(); float z = j * 100;
                for (int i = 0; i <= City.BlocksX; i++)
                {
                    float x = i * 100; k.Flat(x - 5, z - 5, x + 5, z + 5, 0, 0x43474B);
                    if (i == City.BlocksX) break;
                    if (k.Rich) Lanes(k, x + 5, z, 90, false, Asphalt); else k.Flat(x + 5, z - 5, x + 95, z + 5, 0, Asphalt);
                    for (float d = 12; d < 88; d += 8) k.Flat(x + d, z - .08f, x + d + 4, z + .08f, .015f, Yellow);
                    for (int s = 0; s < 5; s++) { float o = z - 4.2f + s * 1.9f; k.Flat(x + 6, o, x + 8.4f, o + .9f, .015f, Paint); k.Flat(x + 91.6f, o, x + 94, o + .9f, .015f, Paint); }
                }
                k.Spawn("Street" + j, this, false);
            }
            for (int i = 0; i <= City.BlocksX; i++)
            {
                var k = Kit(); float x = i * 100; bool hw = i == City.HighwayAvenue;
                for (int j = 0; j < City.BlocksZ; j++)
                {
                    float z = j * 100; if (k.Rich) Lanes(k, x, z + 5, 90, true, hw ? 0x34383C : Asphalt); else k.Flat(x - 5, z + 5, x + 5, z + 95, 0, hw ? 0x34383C : Asphalt);
                    if (hw) { k.Flat(x - .3f, z + 10, x - .12f, z + 90, .015f, Yellow); k.Flat(x + .12f, z + 10, x + .3f, z + 90, .015f, Yellow); k.Flat(x - 4.7f, z + 10, x - 4.5f, z + 90, .015f, Paint); k.Flat(x + 4.5f, z + 10, x + 4.7f, z + 90, .015f, Paint); }
                    else for (float d = 12; d < 88; d += 8) k.Flat(x - .08f, z + d, x + .08f, z + d + 4, .015f, Yellow);
                    for (int s = 0; s < 5; s++) { float o = x - 4.2f + s * 1.9f; k.Flat(o, z + 6, o + .9f, z + 8.4f, .015f, Paint); k.Flat(o, z + 91.6f, o + .9f, z + 94, .015f, Paint); }
                }
                k.Spawn("Avenue" + i, this, false);
            }
        }


        static int PlateColor(District d) => d switch { District.Countryside => 0x66854A, District.Residential or District.Villas => 0x6B8C52, District.Greens => 0x608A46, District.Campus => 0x718E58, District.OldTown => 0x9E8A74, District.Industrial => 0x85837B, District.Port => 0x8E8C85, _ => 0x969289 };


        static Node3D Near(Block b, Node3D parent)
        {
            if (Art.Rich) return NearRich(b, parent);
            var k = Kit(); var r = new Rng(b.Id * 31 + 9); float x = b.I * 100, z = b.J * 100; bool green = b.District is District.Countryside or District.Residential or District.Villas or District.Greens or District.Campus, river = b.District == District.River;
            var solids = new List<(Vector3 c, Vector3 s)>(); if (!river) solids.Add((new Vector3(x + 50, Plate - .5f, z + 50), new Vector3(90, 1, 90))); else foreach (float q in new[] { 6.75f, 93.25f }) { solids.Add((new Vector3(x + 50, Plate - .5f, z + q), new Vector3(90, 1, 3.5f))); solids.Add((new Vector3(x + q, Plate - .5f, z + 50), new Vector3(3.5f, 1, 90))); }
            void S(float cx, float cy, float cz, float sx, float sy, float sz) => solids.Add((new Vector3(cx, cy, cz), new Vector3(sx, sy, sz)));
            // Bordure, trottoir, intérieur.
            if (river) { Plate4(k, x, z, 0xA8A498); foreach (float q in new[] { 5f, 95f }) { k.Box(new Vector3(x + 50, Plate * .5f - .01f, z + q), new Vector3(90, Plate, .1f), 0xA8A498); k.Box(new Vector3(x + q, Plate * .5f - .01f, z + 50), new Vector3(.1f, Plate, 90), 0xA8A498); } }
            else { k.Box(new Vector3(x + 50, Plate * .5f - .01f, z + 50), new Vector3(90, Plate, 90), 0xA8A498); k.Flat(x + 8.4f, z + 8.4f, x + 91.6f, z + 91.6f, Plate + .012f, PlateColor(b.District)); }
            StreetProps(k, b, r, S);

            // Lampadaires et arbres de rue.
            for (int c = 0; c < 4; c++)
            {
                float sx = c % 2 == 0 ? 1 : -1, sz = c < 2 ? 1 : -1; var p = new Vector3(x + 50 - sx * 22, Plate, z + 50 - sz * 44.4f);
                k.Tube(p, p + Vector3.Up * 6, .09f, .06f, 0x3A4147, 5, false); k.Box(p + new Vector3(0, 6, -sz * .7f), new Vector3(.18f, .1f, 1.5f), 0x3A4147); k.Box(p + new Vector3(0, 5.92f, -sz * 1.2f), new Vector3(.3f, .08f, .55f), 0xFFE2B0, true);
                S(p.X, 3, p.Z, .25f, 6, .25f);
                for (int t = 0; t < 2; t++) k.Tree(new Vector3(x + 50 - sx * 44.2f, Plate, z + 50 - sz * (12 + t * 18)), b.District is District.Downtown or District.Shopping or District.Nightlife or District.Port or District.Villas or District.Industrial, r);
            }

            foreach (var l in b.Lots)
            {
                var c = new Vector3(l.Center.X, Plate, l.Center.Z); float f = l.Facing, front = l.Center.Z + f * l.D * .5f; int trim = new[] { 0xE8E1D0, 0x2F6F73, 0xD9552B, 0xE0A030, 0x33475B }[l.Style % 5];
                void Door(int col) { k.Box(new Vector3(c.X, Plate + 1.2f, front + f * .05f), new Vector3(1.6f, 2.4f, .16f), 0x2A3238); k.Box(new Vector3(c.X, Plate + 2.6f, front + f * .7f), new Vector3(3, .14f, 1.5f), col); }
                void Sign(int col, float y) { k.Box(new Vector3(c.X, y, front + f * .2f), new Vector3(Mathf.Min(9, l.W * .5f), 1.1f, .3f), col, true); }
                if (!l.Open && l.Kind != LotKind.Gas) S(c.X, l.H * .5f, c.Z, l.W, l.H, l.D);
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
                        k.Flat(c.X - l.W * .5f, c.Z - l.D * .5f, c.X + l.W * .5f, c.Z + l.D * .5f, Plate + .03f, 0x5C8A42); k.Tube(c, c + Vector3.Up * .7f, 3, 3.2f, 0xCFC8B8, 14); k.Tube(c + Vector3.Up * .6f, c + Vector3.Up * .74f, 2.7f, 2.7f, l.Style % 3 == 1 ? 0x8A6B4A : 0x3FA6B5, 14); S(c.X, .6f, c.Z, 5, 1.2f, 5);
                        if (l.Style % 3 == 0) { k.Tube(c, c + Vector3.Up * 1.7f, .35f, .25f, 0xCFC8B8, 8); k.Tube(c + Vector3.Up * 1.6f, c + Vector3.Up * 1.8f, .4f, 1.1f, 0xCFC8B8, 10); k.Ball(c + Vector3.Up * 2, Vector3.One * .35f, 0xBFE4EA); } else if (l.Style % 3 == 1) { for (int q = 0; q < 9; q++) { float g = q * .7f; k.Flowers(c + new Vector3(Mathf.Cos(g) * (1 + q % 2), 1, Mathf.Sin(g) * (1 + q % 2)), Vector3.One * .45f, new[] { 0xD9552B, 0xE0A030, 0xE8E1D0, 0xB8508A }[q % 4], 6); } } else { k.Box(c + Vector3.Up * 1.4f, new Vector3(1, 1.6f, 1), 0xA59E8E); k.Loft(c + Vector3.Up * 2.2f, new Vector2(.6f, .5f), new Vector2(.75f, .4f), 1.3f, Vector2.Zero, 0x5F7F70); k.Ball(c + Vector3.Up * 3.8f, new Vector3(.25f, .3f, .25f), 0x5F7F70, 7); }
                        k.Flat(c.X - l.W * .5f, c.Z - 1, c.X + l.W * .5f, c.Z + 1, Plate + .045f, 0xD8CCB0); k.Flat(c.X - 1, c.Z - l.D * .5f, c.X + 1, c.Z + l.D * .5f, Plate + .045f, 0xD8CCB0);
                        for (int q = 0; q < 4; q++) { float g = q * Mathf.Pi / 2; Vector3 d = new(Mathf.Cos(g), 0, Mathf.Sin(g)), p = c + d * 6.4f; bool along = q % 2 == 0; k.Box(p + Vector3.Up * .44f, along ? new Vector3(.5f, .07f, 1.9f) : new Vector3(1.9f, .07f, .5f), 0x9A6B44); k.Box(p + d * .27f + Vector3.Up * .75f, along ? new Vector3(.06f, .45f, 1.9f) : new Vector3(1.9f, .45f, .06f), 0x9A6B44); foreach (int e in new[] { -1, 1 }) k.Box(p + new Vector3(along ? 0 : e * .75f, .21f, along ? e * .75f : 0), new Vector3(along ? .45f : .07f, .42f, along ? .07f : .45f), 0x3A4147); }
                        for (int q = 0; q < 6; q++) k.Tree(c + new Vector3((q % 3 - 1) * l.W * .4f, 0, (q < 3 ? 1 : -1) * l.D * .38f), q % 2 == 0, r); break;
                    case LotKind.Warehouse:
                        k.Box(c + Vector3.Up * l.H * .5f, new Vector3(l.W, l.H, l.D), new[] { 0x7E8F96, 0xA88B6A, 0x5F7F86 }[l.Style % 3]); k.Loft(c + Vector3.Up * l.H, new Vector2(l.W, l.D), new Vector2(l.W, 2), 2.4f, Vector2.Zero, 0x596268); k.Box(new Vector3(c.X + 8, 3, front + f * .05f), new Vector3(7, 6, .2f), 0xC5CBCD); Door(trim); Sign(0xFFB454, 7.5f);
                        for (int q = 0; q < 4; q++) { var p = new Vector3(c.X - 14 + q * 8, Plate + 1.3f + (q == 1 ? 2.6f : 0), c.Z - f * 16.5f); if (q == 1) p.X -= 8; k.Box(p, new Vector3(6.6f, 2.6f, 2.5f), new[] { 0xC8372D, 0x1F6FA8, 0xE0A030, 0x2E8B57 }[q]); S(p.X, p.Y, p.Z, 6.6f, 2.6f, 2.5f); } break;
                    case LotKind.Apartment:
                    {
                        int band = new[] { 0xE3B99A, 0xBFD3CF, 0xE9DCC3, 0xB9685A, 0xA9B8C4 }[l.Style / 5 % 5]; k.Building(c, l.W, l.D, l.H, l.Style, 0x8A7F78); k.Box(new Vector3(c.X, Plate + 1.6f, c.Z), new Vector3(l.W + .16f, 3.2f, l.D + .16f), band); k.Box(new Vector3(c.X, l.H + .35f, c.Z), new Vector3(l.W + .7f, .7f, l.D + .7f), band); Door(trim);
                        foreach (int w in new[] { -1, 1 }) { k.Box(new Vector3(c.X + w * l.W * .3f, Plate + 1.7f, front + f * .12f), new Vector3(2.2f, 1.4f, .12f), 0xFFD9A0, true); for (float y = 4.6f; y < l.H - 2; y += 3.5f) { var p = new Vector3(c.X + w * l.W * .27f, y, front + f * .6f); k.Box(p, new Vector3(3.2f, .14f, 1.2f), 0xCFC8B8); k.Box(p + new Vector3(0, .5f, f * .57f), new Vector3(3.2f, .9f, .06f), l.Style % 2 == 0 ? 0x3A4147 : trim); if ((l.Style + (int)y) % 3 == 0) k.Bush(p + new Vector3(1, .45f, 0), new Vector3(.35f, .4f, .3f), 0x5E8F45, 5); } }
                        if (l.Style % 3 == 0) { k.Tube(c + new Vector3(l.W * .25f, l.H, 0), c + new Vector3(l.W * .25f, l.H + 3, 0), 1.3f, 1.3f, 0x8A6B4A, 9); k.Tube(c + new Vector3(l.W * .25f, l.H + 3, 0), c + new Vector3(l.W * .25f, l.H + 4, 0), 1.4f, .1f, 0x5A4A3A, 9); } break;
                    }
                    case LotKind.Factory:
                        k.Box(c + Vector3.Up * l.H * .5f, new Vector3(l.W, l.H, l.D), new[] { 0xA5684E, 0x8E8A80, 0x7E8F96 }[l.Style % 3]); for (int q = 0; q < 4; q++) { float px = c.X - l.W * .5f + (q + .5f) * l.W / 4; k.Loft(new Vector3(px, l.H + Plate, c.Z), new Vector2(l.W / 4, l.D), new Vector2(.1f, l.D), 2.6f, new Vector2(l.W / 8 - .05f, 0), 0x596268); }
                        foreach (int w in new[] { -1, 1 }) { var p = new Vector3(c.X + w * l.W * .3f, 0, c.Z - f * l.D * .28f); k.Tube(p, p + Vector3.Up * (l.H + 13), 1.3f, .95f, 0xB9A58E, 10); k.Tube(p + Vector3.Up * (l.H + 10), p + Vector3.Up * (l.H + 11.5f), 1.06f, 1.02f, 0xD23A2E, 10); } for (int w = -2; w <= 2; w++) if (w != 0) k.Box(new Vector3(c.X + w * 6.5f, l.H * .62f, front + f * .04f), new Vector3(4, 2, .12f), 0xFFE0AA, true); k.Box(new Vector3(c.X + 10, 2.6f, front + f * .06f), new Vector3(6, 5, .2f), 0xC5CBCD); Door(trim); break;
                    case LotKind.School: case LotKind.Library: case LotKind.Museum:
                    {
                        int stone = l.Kind == LotKind.School ? 0xB56A50 : 0xE4DAC4; k.Building(c, l.W, l.D, l.H, l.Kind == LotKind.School ? 3 : l.Style, 0x8E9294); int n = Mathf.Max(4, (int)(l.W * .55f / 3.6f)); float half = l.W * .3f, hh = l.H * .72f; k.Box(new Vector3(c.X, hh * .5f, front + f * .06f), new Vector3(half * 2 + 2, hh, .3f), stone); for (int q = 0; q <= n; q++) { float px = c.X - half + q * half * 2 / n; k.Tube(new Vector3(px, Plate, front + f * 2.2f), new Vector3(px, hh, front + f * 2.2f), .42f, .36f, 0xF1ECE0, 8); }
                        k.Box(new Vector3(c.X, hh + .4f, front + f * 1.2f), new Vector3(half * 2 + 2, .9f, 3), 0xF1ECE0); k.Loft(new Vector3(c.X, hh + .85f, front + f * 1.2f), new Vector2(half * 2 + 2.4f, 3), new Vector2(.2f, 3), 2.6f, Vector2.Zero, stone); Door(trim); if (l.Kind == LotKind.Museum) { k.Tube(c + Vector3.Up * l.H, c + Vector3.Up * (l.H + 3), 9, 9, 0xF1ECE0, 16); k.Ball(c + Vector3.Up * (l.H + 3), new Vector3(9, 6.5f, 9), 0x5F9F96, 16); } if (l.Kind == LotKind.School) { k.Box(new Vector3(c.X, l.H + 2, c.Z), new Vector3(4, 4, 4), stone); k.Loft(new Vector3(c.X, l.H + 4, c.Z), new Vector2(4.6f, 4.6f), Vector2.One * .1f, 2.6f, Vector2.Zero, 0x5D666C); k.Box(new Vector3(c.X, l.H + 2.6f, c.Z + f * 2.05f), new Vector3(1.7f, 1.7f, .1f), 0xFFF3D8, true); } break;
                    }
                    case LotKind.Cinema:
                        k.Building(c, l.W, l.D, l.H, 2, 0x4A4E54); k.Box(new Vector3(c.X, l.H * .55f, front + f * .15f), new Vector3(l.W * .8f, l.H * .9f, .5f), 0x7A2E3A); k.Box(new Vector3(c.X, 4.4f, front + f * 1.6f), new Vector3(l.W * .66f, 1.6f, 3.2f), 0xF6F2E8, true); for (int q = 0; q < 12; q++) k.Ball(new Vector3(c.X + (q - 5.5f) * l.W * .056f, 3.5f, front + f * 3.25f), Vector3.One * .14f, 0xFFC861, 5, true); k.Box(new Vector3(c.X, l.H + 1.5f, front + f * .4f), new Vector3(1.6f, 9, .7f), 0xFF9A3C, true); foreach (int w in new[] { -1, 1 }) k.Box(new Vector3(c.X + w * l.W * .33f, l.H * .55f, front + f * .45f), new Vector3(.3f, l.H * .8f, .2f), 0x35D0BA, true); Door(0x7A2E3A); break;
                    case LotKind.Hotel:
                        k.Building(c, l.W, l.D, l.H, l.Style, 0x7C8388); k.Box(new Vector3(c.X, Plate + 2, c.Z), new Vector3(l.W + .3f, 4, l.D + .3f), 0xE9DCC3); for (float y = 7.5f; y < l.H; y += 7) k.Box(new Vector3(c.X, y, c.Z), new Vector3(l.W + .4f, .3f, l.D + .4f), trim); k.Box(new Vector3(c.X - l.W * .5f + 1.2f, l.H * .6f, front + f * .9f), new Vector3(1.1f, l.H * .55f, 1.6f), 0xFF8A5C, true); k.Box(new Vector3(c.X, 4.2f, front + f * 1.8f), new Vector3(8, .3f, 3.6f), trim); Door(trim); foreach (int w in new[] { -1, 1 }) { k.Tube(new Vector3(c.X + w * 3.6f, 0, front + f * 3.2f), new Vector3(c.X + w * 3.6f, 4.1f, front + f * 3.2f), .1f, .1f, 0xD9B45A, 6); k.Bush(new Vector3(c.X + w * 5, 1, front + f * .8f), new Vector3(.6f, .8f, .6f), 0x4C7F3C, 6); } break;
                    case LotKind.Stadium:
                    {
                        const int N = 28; for (int q = 0; q < N; q++) { float g = q * Mathf.Tau / N, g2 = (q + 1) * Mathf.Tau / N; Vector3 P(float a, float s, float y) => c + new Vector3(Mathf.Cos(a) * l.W * .5f * s, y, Mathf.Sin(a) * l.D * .5f * s); var shell = Art.Uv(q % 2 == 0 ? 0xD8D4C8 : 0xC4BFB2); k.Quad(P(g, .94f, 0), P(g, 1, l.H), P(g2, 1, l.H), P(g2, .94f, 0), shell); k.Quad(P(g, .55f, 1.2f), P(g2, .55f, 1.2f), P(g2, 1, l.H), P(g, 1, l.H), Art.Uv(new[] { 0x2F6F73, 0xD9552B, 0xE0A030 }[q / 2 % 3])); k.Tube(P(g, 1.02f, 0), P(g, 1.05f, l.H + 1), .3f, .2f, 0xF1ECE0, 5, false); }
                        k.Flat(c.X - l.W * .3f, c.Z - l.D * .3f, c.X + l.W * .3f, c.Z + l.D * .3f, 1.3f, 0x4F8F3F); foreach (int a in new[] { -1, 1 }) foreach (int d in new[] { -1, 1 }) { var p = c + new Vector3(a * l.W * .42f, 0, d * l.D * .42f); k.Tube(p, p + Vector3.Up * (l.H + 14), .35f, .22f, 0x8E9AA0, 6); k.Box(p + Vector3.Up * (l.H + 14), new Vector3(4.5f, 2.4f, .6f), 0xFFF6DC, true); } Door(trim); Sign(0x35D0BA, 6); break;
                    }
                    case LotKind.Market:
                        k.Box(c + Vector3.Up * l.H * .42f, new Vector3(l.W * .96f, l.H * .84f, l.D * .9f), 0xD8C7AE); k.Loft(c + Vector3.Up * l.H * .84f, new Vector2(l.W + 1, l.D + 1), new Vector2(l.W * .92f, 1), l.H * .4f, Vector2.Zero, 0x8E4A38); for (int q = -2; q <= 2; q++) if (q != 0) k.Box(new Vector3(c.X + q * l.W * .19f, l.H * .4f, front - f * l.D * .045f), new Vector3(l.W * .12f, l.H * .5f, .2f), 0xFFE0AA, true); Door(trim);
                        for (int q = 0; q < 4; q++) { var p = new Vector3(c.X + (q < 2 ? q - 2.1f : q - .9f) * 4.6f, Plate, front + f * .3f); int col = new[] { 0xD9552B, 0x2F6F73, 0xE0A030, 0x7FA05A }[q]; k.Box(p + Vector3.Up * .5f, new Vector3(2.6f, 1, 1), 0x9A7B55); k.Loft(p + Vector3.Up * 2.3f, new Vector2(3, 1.9f), new Vector2(2.8f, .3f), .5f, new Vector2(0, -f * .7f), col); for (int e = 0; e < 5; e++) k.Ball(p + new Vector3((e - 2) * .45f, 1.1f, f * .15f), Vector3.One * .2f, new[] { 0xD23A2E, 0xE0A030, 0x5E8F45 }[(e + q) % 3], 5); } break;
                    case LotKind.Beach:
                        for (int q = 0; q < 18; q++) { var t = U.Towel(l, q); int col = r.Pick(new[] { 0xD9552B, 0xE0A030, 0x2F6F73, 0xF1ECE0, 0xB8508A }); k.Flat(t.X - .5f, t.Z - 1, t.X + .5f, t.Z + 1, .02f, col); if (q % 2 == 0) { var p = new Vector3(t.X + 1.1f, 0, t.Z + .6f); k.Tube(p, p + Vector3.Up * 2.2f, .04f, .04f, 0xF1ECE0, 5); k.Tube(p + Vector3.Up * 1.95f, p + Vector3.Up * 2.5f, 1.5f, .05f, col, 8); } }
                        if (l.Block % 2 == 0) { var p = new Vector3(c.X + 17, 0, c.Z); foreach (int a in new[] { -1, 1 }) foreach (int d in new[] { -1, 1 }) k.Tube(p + new Vector3(a * 1.3f, 0, d * 1.3f), p + new Vector3(a, 2.4f, d), .1f, .1f, 0xF1ECE0, 5); k.Box(p + Vector3.Up * 2.5f, new Vector3(3, .15f, 3), 0xF1ECE0); k.Box(p + new Vector3(0, 3.4f, 0), new Vector3(2.2f, 1.7f, 2.2f), 0xD9552B); k.Loft(p + Vector3.Up * 4.25f, new Vector2(3, 3), new Vector2(.3f, .3f), .7f, Vector2.Zero, 0xF1ECE0); S(p.X, 2, p.Z, 2.8f, 4, 2.8f); }
                        else { foreach (int a in new[] { -1, 1 }) k.Tube(new Vector3(c.X + 17 + a * 4, 0, c.Z), new Vector3(c.X + 17 + a * 4, 2.5f, c.Z), .07f, .07f, 0x3A4147, 5); k.Box(new Vector3(c.X + 17, 2, c.Z), new Vector3(8, .8f, .04f), 0xF1ECE0); } break;
                    default:
                        k.Building(c, l.W, l.D, l.H, l.Style, 0x8E9294); k.Box(new Vector3(c.X, l.H + .3f, c.Z), new Vector3(l.W + .5f, .6f, l.D + .5f), trim); Door(trim);
                        int sign = l.Kind switch { LotKind.Police => 0x3C7BFF, LotKind.Hospital => 0xFF5A4F, LotKind.Garage => 0xFFB020, LotKind.Clothes => 0xF4F0E0, LotKind.Dealership => 0x35D0BA, LotKind.Nightclub => 0xFF9A3C, LotKind.Restaurant => 0xFFC861, LotKind.Cafe => 0xF2C9A0, LotKind.Gym => 0xB6F05A, _ => 0xBFEFE4 };
                        Sign(sign, Mathf.Min(l.H - .7f, 4.2f));
                        if (l.Kind == LotKind.Nightclub) for (int w = 0; w < 6; w++) k.Box(new Vector3(c.X - l.W * .5f + .5f + w * (l.W - 1) / 5, l.H * .5f, front + f * .08f), new Vector3(.18f, l.H * .9f, .18f), w % 2 == 0 ? 0x35D0BA : 0xFF9A3C, true);
                        if (l.Kind is LotKind.Restaurant or LotKind.Cafe) for (int w = -1; w <= 1; w += 2) { var p = new Vector3(c.X + w * 7, Plate, front + f * 2.6f); k.Tube(p, p + Vector3.Up * .8f, .08f, .5f, 0xEDE6D6, 8); k.Tube(p + Vector3.Up * .8f, p + Vector3.Up * 2.4f, .04f, .04f, 0x8A6B4A, 5); k.Tube(p + Vector3.Up * 2.2f, p + Vector3.Up * 2.8f, 1.6f, .05f, trim, 8); }
                        break;
                }
            }
            if (b.District == District.Port && b.J == 1 && b.I > 13)
            {   // Portique de quai.
                var p = new Vector3(x + 50, 0, z + 50); foreach (int a in new[] { -1, 1 }) foreach (int d in new[] { -1, 1 }) { k.Tube(p + new Vector3(a * 6, 0, d * 3), p + new Vector3(a * 6, 24, d * 3), .4f, .4f, 0xD9552B, 5); S(p.X + a * 6, 12, p.Z + d * 3, .9f, 24, .9f); }
                k.Box(p + new Vector3(10, 24.5f, 0), new Vector3(48, 1.2f, 7), 0xD9552B); k.Box(p + new Vector3(22, 22, 0), new Vector3(3, 2.4f, 3), 0x33475B);
            }
            if (green) for (int q = 0; q < 5; q++) k.Tree(new Vector3(x + r.Range(12f, 88f), Plate, z + 50 + r.Range(-1.5f, 1.5f)), b.District == District.Villas, r);
            if (b.I == City.BlocksX - 1) for (int q = 0; q < 4; q++) k.Tree(new Vector3(x + 112, 0, z + 12 + q * 24), true, r);
            var go = k.Spawn("Near" + b.Id, parent); Solids(go, solids); Signs(go, b); return go;
        }
        /// <summary>Enseignes lisibles de près.</summary>
        static void Signs(Node3D go, Block b)
        {
            foreach (var l in b.Lots)
            {
                if (l.Open || l.Kind is LotKind.House or LotKind.Villa or LotKind.Farm or LotKind.Apartment or LotKind.Tower or LotKind.Gas) continue; float f = l.Facing, y = l.Kind switch { LotKind.Warehouse => 7.5f, LotKind.Stadium => 6, LotKind.Cinema => 4.4f, LotKind.Hotel => 4.2f, LotKind.Factory => 6.6f, LotKind.School or LotKind.Library or LotKind.Museum => l.H * .72f + .4f, LotKind.Market => 4.4f, _ => Mathf.Min(l.H - .7f, 4.2f) }, off = l.Kind switch { LotKind.Cinema => 3.25f, LotKind.Hotel => 3.65f, LotKind.School or LotKind.Library or LotKind.Museum => 2.75f, _ => .4f }; bool dark = l.Kind is LotKind.Factory or LotKind.Hotel or LotKind.Market;
                go.AddChild(new Label3D { Text = l.Name.ToUpperInvariant(), Font = Hud.Bold, FontSize = 64, PixelSize = Mathf.Min(.011f, Mathf.Min(9, l.W * .5f) / (l.Name.Length * 44f)), Modulate = dark ? new Color(1, .95f, .82f) : new Color(.08f, .12f, .15f), OutlineSize = dark ? 12 : 0, OutlineModulate = new Color(.08f, .12f, .15f), VisibilityRangeEnd = 70, DoubleSided = false, Position = new Vector3(l.Center.X, y, -(l.Center.Z + f * (l.D * .5f + off))), RotationDegrees = new Vector3(0, f > 0 ? 180 : 0, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            }
        }


        /// <summary>Mobilier de trottoir, propre à chaque quartier.</summary>
        static void StreetProps(MeshKit k, Block b, Rng r, Action<float, float, float, float, float, float> solid)
        {
            float x = b.I * 100, z = b.J * 100; bool busy = b.District is District.Downtown or District.Shopping or District.Nightlife or District.OldTown or District.Campus;
            void Bin(float px, float pz) { k.Tube(new Vector3(px, Plate, pz), new Vector3(px, Plate + .95f, pz), .28f, .32f, 0x3F5F4F, 8); k.Tube(new Vector3(px, Plate + .95f, pz), new Vector3(px, Plate + 1.05f, pz), .35f, .2f, 0x2D3338, 8); }
            void Hydrant(float px, float pz) { k.Tube(new Vector3(px, Plate, pz), new Vector3(px, Plate + .6f, pz), .13f, .12f, 0xD23A2E, 7); k.Ball(new Vector3(px, Plate + .62f, pz), Vector3.One * .14f, 0xD23A2E, 6); k.Tube(new Vector3(px - .22f, Plate + .42f, pz), new Vector3(px + .22f, Plate + .42f, pz), .06f, .06f, 0xE0A030, 6); }
            Hydrant(x + 12, z + 5.7f); Hydrant(x + 88, z + 94.3f); if (!busy) { if (b.District is District.Residential or District.Villas) for (int q = 0; q < 3; q++) { float px = x + 24 + q * 26; k.Tube(new Vector3(px, Plate, z + 94.4f), new Vector3(px, 1.1f, z + 94.4f), .05f, .05f, 0x6B4E36, 5); k.Box(new Vector3(px, 1.25f, z + 94.4f), new Vector3(.26f, .3f, .46f), r.Pick(new[] { 0xD9552B, 0x33475B, 0xE8E1D0 })); } return; }
            Bin(x + 33, z + 5.8f); Bin(x + 67, z + 94.2f); foreach (float px in new[] { 44f, 57f }) { k.Box(new Vector3(x + px, Plate + .4f, z + 94.2f), new Vector3(1.8f, .8f, .8f), 0x9E9688); for (int q = -1; q <= 1; q++) { var at = new Vector3(x + px + q * .5f, Plate + .95f, z + 94.2f); if (q == 0) k.Flowers(at, Vector3.One * .32f, r.Pick(new[] { 0xD9552B, 0xB8508A, 0xE0A030 })); else k.Bush(at, Vector3.One * .32f, 0x4C7F3C); } }
            if (b.Id % 2 == 0)
            {   // Abribus.
                var p = new Vector3(x + 50, Plate, z + 6.1f); k.Box(p + new Vector3(0, 2.4f, 0), new Vector3(4.2f, .12f, 1.5f), 0x2F6F73); k.Box(p + new Vector3(0, 1.3f, .65f), new Vector3(4, 2, .06f), 0x9FC4CC); foreach (int s in new[] { -1, 1 }) k.Box(p + new Vector3(s * 2, 1.2f, .6f), new Vector3(.1f, 2.4f, .1f), 0x3A4147); k.Box(p + new Vector3(-1.95f, 1.4f, 0), new Vector3(.08f, 1.7f, 1.1f), r.Pick(new[] { 0xFFC861, 0xBFEFE4, 0xFF9A7C }), true); k.Box(p + new Vector3(.3f, .45f, .4f), new Vector3(2.6f, .07f, .4f), 0x9A6B44); solid(p.X, 1.2f, p.Z + .65f, 4.2f, 2.4f, .12f);
            }
            else { var p = new Vector3(x + 5.9f, Plate, z + 50); k.Box(p + Vector3.Up * 1.1f, new Vector3(1.4f, 2.2f, 2.4f), r.Pick(new[] { 0x2F6F73, 0xB8433A, 0x33475B })); k.Loft(p + Vector3.Up * 2.2f, new Vector2(1.9f, 2.9f), new Vector2(1.2f, 2f), .4f, Vector2.Zero, 0xF1ECE0); k.Box(p + new Vector3(.72f, 1.4f, 0), new Vector3(.05f, .9f, 1.8f), 0xFFE0AA, true); solid(p.X, 1.1f, p.Z, 1.4f, 2.2f, 2.4f); }
        }

        void BuildSignals()
        {
            for (int s = 0; s < 3; s++)
            {   // 0 : nord-sud vert, 1 : est-ouest vert, 2 : tout rouge
                var k = new MeshKit();
                if (k.Rich) { SignalRich(k, s); signalMeshes[s] = k.Build(); continue; }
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
