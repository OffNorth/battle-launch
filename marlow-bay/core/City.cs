using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    public enum District { Countryside, Residential, Downtown, Shopping, Nightlife, Port, Villas, River, Industrial, OldTown, Campus, Greens }
    public enum LotKind { House, Villa, Tower, Office, Shop, Mall, Restaurant, Gas, Nightclub, Warehouse, Farm, Park, Police, Hospital, Garage, Clothes, Dealership, Apartment, Factory, School, Library, Gym, Cinema, Stadium, Market, Cafe, Hotel, Museum, Beach }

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
        /// <summary>Lieu à ciel ouvert, sans bâtiment.</summary>
        public bool Open => Kind == LotKind.Park || Kind == LotKind.Beach;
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
        public const int BlocksX = 16, BlocksZ = 14, HighwayAvenue = 2, RiverRow = 6;
        public const float LandMinX = -760f, LandMaxX = 1675f, LandMinZ = -160f, LandMaxZ = 1560f, SeaLevel = -1.2f;
        public static float EastEdge => BlocksX * Pitch;
        public static float NorthEdge => BlocksZ * Pitch;

        public readonly List<Block> Blocks = new List<Block>();
        public readonly List<Lot> Lots = new List<Lot>();
        public readonly List<P2> TideMarkers = new List<P2>();
        public readonly P2[] BoatDocks = { new P2(1707, 60), new P2(1707, 85), new P2(1707, 820) };

        /// <summary>Bloc du plan contenant un point, ou -1 hors de la grille.</summary>
        public static bool InGrid(P2 p) => p.X > 0 && p.X < EastEdge && p.Z > 0 && p.Z < NorthEdge;
        public static bool IsRiver(P2 p) { if (!InGrid(p) || (int)(p.Z / Pitch) != RiverRow) return false; float x = p.X % Pitch, z = p.Z % Pitch; return x > BlockInset && x < Pitch - BlockInset && z > BlockInset && z < Pitch - BlockInset; }

        public City(int seed = 7321)
        {
            for (int j = 0; j < BlocksZ; j++)
                for (int i = 0; i < BlocksX; i++)
                {
                    var b = new Block { Id = Blocks.Count, I = i, J = j, District = DistrictOf(i, j), Center = new P2((i + 0.5f) * Pitch, (j + 0.5f) * Pitch) };
                    Fill(b, new Rng(seed + b.Id * 97));
                    Blocks.Add(b);
                }
            Assign(LotKind.Police, District.Downtown, "Bay Constabulary", 0); Assign(LotKind.Police, District.Shopping, "Market Mile Station", 3); Assign(LotKind.Police, District.OldTown, "Old Quay Station", 7);
            Assign(LotKind.Hospital, District.Campus, "Campus Infirmary", 4); Assign(LotKind.Hospital, District.Nightlife, "Lantern Night Clinic", 2); Assign(LotKind.Garage, District.OldTown, "Cobble Lane Garage", 14); Assign(LotKind.Dealership, District.Industrial, "Foundry Motors", 5); Assign(LotKind.Clothes, District.OldTown, "Quayside Vintage", 20);
            Assign(LotKind.Hospital, District.Downtown, "Heron Street Clinic", 5);
            Assign(LotKind.Dealership, District.Shopping, "Tidewater Motors", 1);
            Assign(LotKind.Clothes, District.Shopping, "Salt & Thread", 6);
            Assign(LotKind.Clothes, District.Downtown, "Ledger Tailors", 12);
            Assign(LotKind.Garage, District.Port, "Rusty Gull Garage", 1);
            Assign(LotKind.Garage, District.Residential, "Corner Pit Garage", 9);
            var r = new Rng(seed + 5);
            for (int k = 0; k < 30; k++)
                TideMarkers.Add(k < 8 ? new P2(r.Range(EastEdge + 25, EastEdge + 60), 40 + k * 180f) : k < 14 ? new P2(-120 - (k - 8) * 95f, 180 + (k - 8) * 210f)
                    : new P2(r.Range(0, BlocksX + 1) * Pitch + SidewalkOffset, r.Range(0, BlocksZ + 1) * Pitch + SidewalkOffset));
        }

        public static District DistrictOf(int i, int j)
        {
            if (j == RiverRow) return District.River;
            if (i < 2) return District.Countryside;
            if (i >= 13 && j < 3) return District.Port;
            if (i >= 9 && j < 3) return District.Industrial;
            if (i >= 12 && j >= 11) return District.Villas;
            if (i < 6) return j < 6 ? District.Residential : j < 10 ? District.Campus : District.Residential;
            if (j < 3) return District.OldTown;
            if (j < 6) return i < 12 ? District.Downtown : District.Nightlife;
            if (j < 10) return i < 11 ? District.Downtown : District.Shopping;
            return i >= 7 && i < 9 && j < 12 ? District.Greens : i >= 11 && j < 11 ? District.Shopping : District.OldTown;
        }

        public District DistrictAt(P2 p)
        {
            int i = Clamp((int)Math.Floor(p.X / Pitch), 0, BlocksX - 1), j = Clamp((int)Math.Floor(p.Z / Pitch), 0, BlocksZ - 1);
            return DistrictOf(i, j);
        }

        public static string DistrictName(District d) => d switch
        {
            District.Countryside => "Fennel Flats", District.Residential => "Orchard Rows", District.Downtown => "Ledger Hill",
            District.Shopping => "Market Mile", District.Nightlife => "Lantern Strip", District.Port => "Gull Harbor", District.River => "Silverrun", District.Industrial => "The Foundry", District.OldTown => "Old Quay", District.Campus => "Marlow Campus", District.Greens => "Heron Gardens", _ => "Heron Point"
        };

        public static bool OnLand(P2 p) => p.X > LandMinX && p.X < LandMaxX && p.Z > LandMinZ && p.Z < LandMaxZ;
        public static bool OnBeach(P2 p) => p.X > EastEdge + 8 && p.X < LandMaxX;

        // ---- Relief -----------------------------------------------------------------
        public const float Cell = 20f, X0 = -800f, Z0 = -200f; const int Nx = 41, Nz = 91; static float[] heights;
        /// <summary>Hauteur d'un nœud du relief à l'ouest de la ville : collines, sommet et vallée, qui retombent vers la ville et la mer.</summary>
        public static float Node(int i, int j)
        {
            if (heights == null) { var h = new float[Nx * Nz]; for (int a = 0; a < Nx; a++) for (int b = 0; b < Nz; b++) h[a + b * Nx] = Shape(X0 + a * Cell, Z0 + b * Cell); heights = h; } return heights[Clamp(i, 0, Nx - 1) + Clamp(j, 0, Nz - 1) * Nx];
        }
        static float Smooth(float a, float b, float v) { float t = Math.Max(0, Math.Min(1, (v - a) / (b - a))); return t * t * (3 - 2 * t); }
        static float Shape(float x, float z)
        {
            float coast = Coast(new P2(x, z)); if (coast < 0) return coast; float mask = Smooth(-30, -190, x) * Smooth(LandMinX, LandMinX + 130, x) * Smooth(LandMinZ, LandMinZ + 130, z) * Smooth(LandMaxZ, LandMaxZ - 130, z);
            float hills = 9 + 7 * (float)Math.Sin(x * .013f + z * .006f) + 6 * (float)Math.Sin(z * .0145f - x * .004f), dx = (x + 430) / 230, dz = (z - 900) / 300, peak = 62 * (float)Math.Exp(-(dx * dx + dz * dz) * 1.6f); return Math.Max(0, mask * (hills + peak));
        }
        static float Coast(P2 p) { float d = Math.Max(Math.Max(LandMinX - p.X, p.X - LandMaxX), Math.Max(LandMinZ - p.Z, p.Z - LandMaxZ)); return d <= 0 ? 0f : Math.Max(-12f, -d * .12f); }
        /// <summary>Hauteur du terrain : ville plate, rivière creusée, collines à l'ouest, plages en pente.</summary>
        public static float GroundHeight(P2 p)
        {
            if (IsRiver(p)) { float z = p.Z % Pitch, edge = Math.Min(z, Pitch - z) - BlockInset; return Math.Max(-4.5f, .12f - edge * .3f); } if (p.X > -5 || p.X <= X0 || p.X >= X0 + (Nx - 1) * Cell || p.Z <= Z0 || p.Z >= Z0 + (Nz - 1) * Cell) return Coast(p);
            // Mêmes triangles que le maillage affiché : les roues touchent exactement le sol dessiné.
            float gx = (p.X - X0) / Cell, gz = (p.Z - Z0) / Cell; int i = (int)gx, j = (int)gz; gx -= i; gz -= j; float a = Node(i, j), b = Node(i, j + 1), c = Node(i + 1, j + 1), d = Node(i + 1, j); return gz > gx ? a + (b - a) * gz + (c - b) * gx : a + (d - a) * gx + (c - d) * gz;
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
                if (l.District == d && !l.Open && l.Kind != LotKind.Gas && l.Kind != LotKind.Clothes && l.Kind != LotKind.Garage && l.Kind != LotKind.Dealership && l.Kind != LotKind.Police && l.Kind != LotKind.Hospital && skip-- <= 0)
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
            if (b.I == BlocksX - 1) Beach(b, r); if (b.District == District.River) return; if (Special(b, r)) return;
            int perRow = b.District == District.Residential || b.District == District.OldTown ? 3 : b.District == District.Countryside || b.District == District.Villas ? 1 : 2;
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
                            if (v < .1f) Set(l, LotKind.Apartment, n + " Lofts", 28, 24, r.Range(22f, 45f)); else if (v < .14f) Set(l, LotKind.Gym, n + " Fitness", 24, 20, 8); else if (v < .18f) Set(l, LotKind.Cafe, "Cafe " + n, 20, 16, 5);
                            else if (v < 0.5f) Set(l, LotKind.Tower, n + " Tower", 26, 26, r.Range(45f, 130f));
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
                            else if (v < .37f) Set(l, LotKind.Market, n + " Market", 34, 24, 7);
                            else if (v < 0.65f) Set(l, LotKind.Shop, n + " Goods", 28, 20, 7);
                            else if (v < 0.85f) Set(l, LotKind.Restaurant, n + " " + r.Pick(Food), 24, 18, 6);
                            else Set(l, LotKind.Gas, n + " Fuel", 16, 10, 4.5f);
                            break;
                        case District.Nightlife:
                            if (v < 0.4f) Set(l, LotKind.Nightclub, "The " + n + " " + r.Pick(Club), 28, 24, 9);
                            else if (v < 0.75f) Set(l, LotKind.Restaurant, n + " " + r.Pick(Food), 24, 18, 6);
                            else if (v < .85f) Set(l, LotKind.Cinema, "The " + n + " Picture House", 32, 26, 13);
                            else Set(l, LotKind.Hotel, n + " Hotel", 28, 22, r.Range(18f, 34f));
                            break;
                        case District.OldTown:
                            if (v < .5f) Set(l, LotKind.Apartment, n + " Row", r.Range(18f, 23f), r.Range(14f, 20f), r.Range(9f, 17f));
                            else if (v < .62f) Set(l, LotKind.Cafe, "Cafe " + n, 17, 13, 5); else if (v < .72f) Set(l, LotKind.Shop, n + " Antiques", 18, 14, 6); else if (v < .78f) Set(l, LotKind.Restaurant, n + " " + r.Pick(Food), 20, 16, 6); else if (v < .84f) Set(l, LotKind.Hotel, n + " Inn", 22, 18, 14); else if (v < .9f) Set(l, LotKind.Gym, n + " Boxing Club", 20, 18, 7);
                            else Set(l, LotKind.Park, n + " Square", 22, 26, 0);
                            break;
                        case District.Campus:
                            if (v < .3f) Set(l, LotKind.School, n + " Hall", 34, 24, 14); else if (v < .42f) Set(l, LotKind.Library, n + " Library", 30, 22, 11); else if (v < .68f) Set(l, LotKind.Apartment, n + " Dorms", 30, 18, r.Range(12f, 22f)); else if (v < .8f) Set(l, LotKind.Cafe, "Cafe " + n, 18, 14, 5); else if (v < .88f) Set(l, LotKind.Gym, n + " Gym", 28, 22, 8);
                            else Set(l, LotKind.Park, n + " Lawn", 34, 28, 0);
                            break;
                        case District.Industrial:
                            if (v < .6f) Set(l, LotKind.Factory, n + " Works", 35, 27, r.Range(9f, 15f)); else if (v < .9f) Set(l, LotKind.Warehouse, n + " Storage", 34, 26, 10); else Set(l, LotKind.Cafe, n + " Canteen", 18, 14, 5);
                            break;
                        case District.Greens:
                            if (v < .25f) Set(l, LotKind.Cafe, "Garden Cafe " + n, 18, 14, 5); else Set(l, LotKind.Park, n + " Garden", 38, 32, 0);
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

        /// <summary>Grands lieux uniques qui occupent un bloc entier.</summary>
        bool Special(Block b, Rng r)
        {
            (LotKind kind, string name, float w, float d, float h) = (b.I, b.J) switch { (10, 10) => (LotKind.Stadium, "Marlow Arena", 72f, 60f, 15f), (4, 8) => (LotKind.Museum, "Museum of the Bay", 60f, 40f, 16f), (8, 1) => (LotKind.Market, "Old Quay Market Hall", 58f, 40f, 11f), (12, 9) => (LotKind.Mall, "Market Mile Grand Mall", 74f, 56f, 17f), (9, 7) => (LotKind.Hospital, "Marlow General", 56f, 40f, 34f), (2, 12) => (LotKind.Stadium, "Orchard Field", 70f, 56f, 9f), _ => (LotKind.House, null, 0f, 0f, 0f) };
            if (name == null) return false; Put(b, new Lot { Facing = -1, Street = b.J, Style = r.Range(0, 1000) }, kind, name, w, d, h, b.Center.X); return true;
        }
        void Beach(Block b, Rng r) => Put(b, new Lot { Facing = -1, Street = b.J, Style = r.Range(0, 1000) }, LotKind.Beach, r.Pick(A) + " Beach", 24, 60, 0, EastEdge + 38);
        void Put(Block b, Lot l, LotKind k, string name, float w, float d, float h, float x) { l.Id = Lots.Count; l.Block = b.Id; l.District = b.District; Set(l, k, name, w, d, h); l.Center = new P2(x, l.Street * Pitch - l.Facing * (BlockInset + 4f + d * .5f)); b.Lots.Add(l); Lots.Add(l); }

        static void Set(Lot l, LotKind k, string name, float w, float d, float h) { l.Kind = k; l.Name = name; l.W = w; l.D = d; l.H = h; }
        internal static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
    }
}
