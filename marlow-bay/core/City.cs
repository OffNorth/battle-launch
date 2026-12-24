using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    public enum District { Countryside, Residential, Downtown, Shopping, Nightlife, Port, Villas }
    public enum LotKind { House, Villa, Tower, Office, Shop, Mall, Restaurant, Gas, Nightclub, Warehouse, Farm, Park, Police, Hospital, Garage, Clothes, Dealership }

    public sealed class Lot
    {
        public int Id, Block;
        public LotKind Kind;
        public District District;
        public string Name = "";
        /// <summary>Centre du bâtiment, largeur (x), profondeur (z), hauteur.</summary>
        public P2 Center;
        public float W, D, H;
        /// <summary>+1 : façade vers la rue du nord, -1 : vers la rue du sud.</summary>
        public int Facing;
        public int Street;      // indice de la rue (z = Street * Pitch) qui longe la façade
        public int Style;
        public P2 Door => new P2(Center.X, Center.Z + Facing * (D * 0.5f + 1f));
        public float SidewalkZ => Street * City.Pitch - Facing * City.SidewalkOffset;
        public P2 Curb => new P2(Center.X, SidewalkZ);
    }

    public sealed class Block { public int Id, I, J; public District District; public P2 Center; public readonly List<Lot> Lots = new List<Lot>(); }

    /// <summary>
    /// Plan de Marlow Bay. Avenues : x = i * Pitch ; rues : z = j * Pitch. L'avenue 2 est la voie rapide.
    /// À l'est de la dernière avenue : la plage puis l'océan.
    /// </summary>
    public sealed class City
    {
        public const float Pitch = 100f, RoadHalf = 5f, SidewalkOffset = 6.7f, BlockInset = 8.5f, Lane = 2.5f;
        public const int BlocksX = 11, BlocksZ = 10, HighwayAvenue = 2;
        public const float LandMinX = -220f, LandMaxX = 1175f, LandMinZ = -160f, LandMaxZ = 1160f, SeaLevel = -1.2f;
        public static float EastEdge => BlocksX * Pitch;

        public readonly List<Block> Blocks = new List<Block>();
        public readonly List<Lot> Lots = new List<Lot>();
        public readonly List<P2> TideMarkers = new List<P2>();
        public readonly P2[] BoatDocks = { new P2(1207, 60), new P2(1207, 85), new P2(1207, 620) };

        public City(int seed = 7321)
        {
            for (int j = 0; j < BlocksZ; j++)
                for (int i = 0; i < BlocksX; i++)
                {
                    var b = new Block { Id = Blocks.Count, I = i, J = j, District = DistrictOf(i, j), Center = new P2((i + 0.5f) * Pitch, (j + 0.5f) * Pitch) };
                    Fill(b, new Rng(seed + b.Id * 97));
                    Blocks.Add(b);
                }
            Assign(LotKind.Police, District.Downtown, "Bay Constabulary", 0);
            Assign(LotKind.Hospital, District.Downtown, "Heron Street Clinic", 5);
            Assign(LotKind.Dealership, District.Shopping, "Tidewater Motors", 1);
            Assign(LotKind.Clothes, District.Shopping, "Salt & Thread", 6);
            Assign(LotKind.Clothes, District.Downtown, "Ledger Tailors", 12);
            Assign(LotKind.Garage, District.Port, "Rusty Gull Garage", 1);
            Assign(LotKind.Garage, District.Residential, "Corner Pit Garage", 9);
            var r = new Rng(seed + 5);
            for (int k = 0; k < 20; k++)
                TideMarkers.Add(k < 8 ? new P2(r.Range(1125f, 1160f), 40 + k * 125f)
                    : new P2(r.Range(0, BlocksX + 1) * Pitch + SidewalkOffset, r.Range(0, BlocksZ + 1) * Pitch + SidewalkOffset));
        }

        public static District DistrictOf(int i, int j)
        {
            if (i < 2) return District.Countryside;
            if (i >= 8 && j < 2) return District.Port;
            if (i >= 8 && j >= 8) return District.Villas;
            if (i < 5) return District.Residential;
            if (i < 8) return District.Downtown;
            return j < 5 ? District.Nightlife : District.Shopping;
        }

        public District DistrictAt(P2 p)
        {
            int i = Clamp((int)Math.Floor(p.X / Pitch), 0, BlocksX - 1), j = Clamp((int)Math.Floor(p.Z / Pitch), 0, BlocksZ - 1);
            return DistrictOf(i, j);
        }

        public static string DistrictName(District d) => d switch
        {
            District.Countryside => "Fennel Flats", District.Residential => "Orchard Rows", District.Downtown => "Ledger Hill",
            District.Shopping => "Market Mile", District.Nightlife => "Lantern Strip", District.Port => "Gull Harbor", _ => "Heron Point"
        };

        public static bool OnLand(P2 p) => p.X > LandMinX && p.X < LandMaxX && p.Z > LandMinZ && p.Z < LandMaxZ;
        public static bool OnBeach(P2 p) => p.X > EastEdge + 8 && p.X < LandMaxX;

        /// <summary>Hauteur du terrain : ville plate, plages en pente vers la mer.</summary>
        public static float GroundHeight(P2 p)
        {
            float outX = Math.Max(LandMinX - p.X, p.X - LandMaxX), outZ = Math.Max(LandMinZ - p.Z, p.Z - LandMaxZ);
            float d = Math.Max(outX, outZ);
            return d <= 0 ? 0f : Math.Max(-12f, -d * 0.12f);
        }

        public Lot Nearest(LotKind kind, P2 from)
        {
            Lot best = null; float bd = float.MaxValue;
            foreach (var l in Lots) if (l.Kind == kind) { float d = P2.Distance(l.Door, from); if (d < bd) { bd = d; best = l; } }
            return best;
        }

        void Assign(LotKind kind, District d, string name, int skip)
        {
            foreach (var l in Lots)
                if (l.District == d && l.Kind != LotKind.Park && l.Kind != LotKind.Gas && l.Kind != LotKind.Police && l.Kind != LotKind.Hospital && skip-- <= 0)
                {
                    l.Kind = kind; l.Name = name; l.H = Math.Min(l.H, kind == LotKind.Hospital || kind == LotKind.Police ? 16f : 8f);
                    return;
                }
            throw new InvalidOperationException("Aucun terrain pour " + kind);
        }

        static readonly string[] A = { "Amber", "Pelican", "Copper", "Driftwood", "Juniper", "Harbor", "Sundial", "Mango", "Sable", "Cedar", "Coral", "Willow" };
        static readonly string[] Food = { "Kitchen", "Grill", "Noodle Bar", "Diner", "Oyster Shack", "Bakery" };
        static readonly string[] Club = { "Room", "Lounge", "Echo", "Ballroom" };

        void Fill(Block b, Rng r)
        {
            int perRow = b.District == District.Residential ? 3 : b.District == District.Countryside || b.District == District.Villas ? 1 : 2;
            float x0 = b.I * Pitch + BlockInset, usable = Pitch - 2 * BlockInset, cell = usable / perRow;
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < perRow; k++)
                {
                    var l = new Lot { Id = Lots.Count, Block = b.Id, District = b.District, Facing = side, Street = side > 0 ? b.J + 1 : b.J, Style = r.Range(0, 1000) };
                    float v = r.Value();
                    string n = r.Pick(A);
                    switch (b.District)
                    {
                        case District.Downtown:
                            if (v < 0.5f) Set(l, LotKind.Tower, n + " Tower", 26, 26, r.Range(45f, 130f));
                            else if (v < 0.75f) Set(l, LotKind.Office, n + " Offices", 30, 26, r.Range(18f, 40f));
                            else if (v < 0.87f) Set(l, LotKind.Restaurant, n + " " + r.Pick(Food), 22, 18, 6);
                            else Set(l, LotKind.Park, n + " Square", 34, 30, 0);
                            break;
                        case District.Residential:
                            if (v < 0.86f) Set(l, LotKind.House, n + " House", r.Range(12f, 17f), r.Range(10f, 14f), r.Chance(0.5f) ? 4 : 7);
                            else if (v < 0.93f) Set(l, LotKind.Shop, n + " Corner Store", 18, 14, 5);
                            else Set(l, LotKind.Park, n + " Green", 22, 28, 0);
                            break;
                        case District.Shopping:
                            if (v < 0.25f) Set(l, LotKind.Mall, n + " Galleria", 36, 30, 14);
                            else if (v < 0.65f) Set(l, LotKind.Shop, n + " Goods", 28, 20, 7);
                            else if (v < 0.85f) Set(l, LotKind.Restaurant, n + " " + r.Pick(Food), 24, 18, 6);
                            else Set(l, LotKind.Gas, n + " Fuel", 16, 10, 4.5f);
                            break;
                        case District.Nightlife:
                            if (v < 0.4f) Set(l, LotKind.Nightclub, "The " + n + " " + r.Pick(Club), 28, 24, 9);
                            else if (v < 0.75f) Set(l, LotKind.Restaurant, n + " " + r.Pick(Food), 24, 18, 6);
                            else Set(l, LotKind.Office, n + " Hotel", 28, 22, r.Range(18f, 34f));
                            break;
                        case District.Port: Set(l, LotKind.Warehouse, n + " Freight", 34, 26, 11); break;
                        case District.Villas: Set(l, LotKind.Villa, n + " Villa", 30, 18, 8); break;
                        default:
                            if (v < 0.75f) Set(l, LotKind.Farm, n + " Farm", 16, 12, 6);
                            else Set(l, LotKind.Gas, n + " Fuel", 16, 10, 4.5f);
                            break;
                    }
                    l.Center = new P2(x0 + cell * (k + 0.5f), l.Street * Pitch - side * (BlockInset + 4f + l.D * 0.5f));
                    b.Lots.Add(l); Lots.Add(l);
                }
        }

        static void Set(Lot l, LotKind k, string name, float w, float d, float h) { l.Kind = k; l.Name = name; l.W = w; l.D = d; l.H = h; }
        internal static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
    }
}
