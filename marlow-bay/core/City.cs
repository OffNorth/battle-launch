using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    public enum District { Countryside, Residential, Downtown, Shopping, Nightlife, Port, Villas, River, Industrial, OldTown, Campus, Greens, Cay, Rust, Brick, Halo }
    public enum LotKind { House, Villa, Tower, Office, Shop, Mall, Restaurant, Gas, Nightclub, Warehouse, Farm, Park, Police, Hospital, Garage, Clothes, Dealership, Apartment, Factory, School, Library, Gym, Cinema, Stadium, Market, Cafe, Hotel, Museum, Beach, Armory, Airfield, Bank, Casino, Barber, Metro }

    /// <summary>Terrain bâti ou aménagé : un rectangle plat, posé le long d'une rue et tourné vers elle.</summary>
    public sealed class Lot
    {
        public int Id, Block;
        public LotKind Kind;
        public District District;
        public string Name = "";
        /// <summary>Centre du bâtiment ; largeur le long de la rue, profondeur, hauteur.</summary>
        public P2 Center; public float W, D, H;
        /// <summary>Direction de la façade, et la droite de qui regarde dans cette direction.</summary>
        public P2 Front = new P2(0, 1); public P2 Right => new P2(Front.Z, -Front.X);
        /// <summary>Niveau du terrain aplani, et recul entre la façade et le trottoir.</summary>
        public float Y, Setback;
        /// <summary>Terrain aplani en plus du bâtiment : cour à l'arrière, et bande de chaque côté.</summary>
        public float Yard, Flank;
        /// <summary>Rue de la façade : tronçon, abscisse, côté (+1 à droite en allant de A vers B).</summary>
        public Road Road; public float S; public int Side;
        public int Style;
        /// <summary>Murs, enseigne et volumes durs déjà dans un modèle : le décor ne dessine rien ici.</summary>
        public bool Built;
        /// <summary>Lieu à ciel ouvert, sans bâtiment.</summary>
        public bool Open => Kind == LotKind.Park || Kind == LotKind.Beach;
        /// <summary>Porte, point du trottoir devant elle, et point de la file la plus proche où s'arrête une voiture.</summary>
        public P2 Door, Curb, Stop;
        /// <summary>Rayon d'arrivée en voiture : couvre aussi la file d'en face.</summary>
        public float Reach => Math.Max(10, Road.Lane(0) * 2 + 2);
        /// <summary>Immeuble avec un hall ouvert à tous et un ascenseur jusqu'au toit.</summary>
        public bool Hall => Kind == LotKind.Tower || Kind == LotKind.Office || Kind == LotKind.Apartment;
        /// <summary>Toit où l'on marche : niveau au-dessus du terrain, largeur, profondeur. Une tour finit par un étage en retrait.</summary>
        public float Top => Kind == LotKind.Tower ? H + .1f : Kind == LotKind.Office ? H + .75f : H + .85f; public float TopW => Kind == LotKind.Tower ? W * .74f : W; public float TopD => Kind == LotKind.Tower ? D * .74f : D;
        /// <summary>Place pour un hélicoptère. `Hut` : sortie de l'ascenseur, `Spot` : centre de l'aire, dans le repère du terrain ; `Exit` : devant la porte du toit.</summary>
        public bool Pad => Hall && TopW >= 14.5f && TopD >= 12.5f; public P2 Hut => new P2(-TopW * .5f + 2.3f, -TopD * .5f + 1.9f); public P2 Spot => new P2(Math.Max(0, Math.Min(TopW * .5f - 6, 2.5f)), Math.Max(0, Math.Min(TopD * .5f - 5, 3))); public P2 Exit => At(Hut.X, Hut.Z + 2.1f);
        /// <summary>Niveau du toit ou de la terrasse sous un point, à condition d'être au-dessus.</summary>
        public float Roof(P2 p, float y) { if (y < Y + (Kind == LotKind.Tower ? H * .62f : Top) - 1.2f) return float.MinValue; var q = Local(p); float x = Math.Abs(q.X), z = Math.Abs(q.Z); if (x <= TopW * .5f && z <= TopD * .5f && y > Y + Top - 1.2f) return Y + Top; return Kind == LotKind.Tower && x <= W * .5f && z <= D * .5f ? Y + H * .62f : float.MinValue; }
        /// <summary>Repère du terrain : x vers sa droite, z vers la rue.</summary>
        public P2 At(float x, float z) => Center + Right * x + Front * z;
        public P2 Local(P2 p) { var d = p - Center; var r = Right; return new P2(d.X * r.X + d.Z * r.Z, d.X * Front.X + d.Z * Front.Z); }
        public bool Contains(P2 p, float margin = 0) { var q = Local(p); return Math.Abs(q.X) < W * .5f + margin && Math.Abs(q.Z) < D * .5f + margin; }
    }

    /// <summary>Carreau du monde : l'unité de chargement du décor.</summary>
    public sealed class Block { public int Id, I, J; public District District; public P2 Center; public bool Land; public readonly List<Lot> Lots = new List<Lot>(); public readonly List<Berth> Berths = new List<Berth>(); }
    /// <summary>Place de stationnement le long d'un trottoir.</summary>
    public struct Berth { public P2 Pos, Dir; public District District; }
    /// <summary>Ponton de bois qui part de la plage.</summary>
    public sealed class Dock { public P2 Root, Dir; public float Length = 46; public const float Half = 1.6f, Deck = .225f; public bool On(P2 p) { var d = p - Root; float a = d.X * Dir.X + d.Z * Dir.Z, b = d.X * Dir.Z - d.Z * Dir.X; return a > 0 && a < Length && Math.Abs(b) < Half; } }

    /// <summary>
    /// Marlow Bay habitée : quartiers, bâtiments posés le long du réseau de `Map`, pontons, balises et stationnement.
    /// Le plan est fixe ; la graine décide du bâti.
    /// </summary>
    public sealed partial class City
    {
        public const float SeaLevel = Map.Sea, Size = 120, DoorStep = 1.2f; public const int BlocksX = 35, BlocksZ = 27;
        public readonly List<Block> Blocks = new List<Block>();
        public readonly List<Lot> Lots = new List<Lot>();
        public readonly List<P2> TideMarkers = new List<P2>();
        public readonly List<Dock> Docks = new List<Dock>();
        /// <summary>Mouillages, contre les pontons.</summary>
        public readonly P2[] BoatDocks;
        /// <summary>Bureau de l'aérodrome : on y achète des appareils. Il n'est pas dans la liste des terrains, qui sert à la vie des habitants.</summary>
        public Lot Terminal;
        /// <summary>Points d'accès des lieux hors de la ville : on peut y repartir à pied.</summary>
        public readonly List<P2> Havens = new List<P2>();
        /// <summary>Véhicules laissés sur les lieux de loisirs et au port.</summary>
        public static readonly (P2 At, float Yaw, string Id)[] Left =
        {
            (new P2(-150, -122), 180, "kestrel"), (new P2(-157, -122), 180, "vesper"), (new P2(-164, -122), 180, "minnow"), (new P2(-171, -122), 180, "regent"), (new P2(-300, -98), 0, "drover"), (new P2(-306, -98), 0, "porter"),
            (new P2(-640, -226), 180, "burr"), (new P2(-644, -226), 180, "burr"), (new P2(-648, -226), 180, "burr"), (new P2(-652, -226), 180, "flea"), (new P2(-735, -222), 90, "drover"),
            (new P2(2160, -196), 180, "mule"), (new P2(2168, -196), 180, "mule"), (new P2(2176, -196), 180, "porter"), (new P2(2110, -192), 180, "drover"),
            (new P2(2222, 1800), 90, "ridgeback"), (new P2(2222, 1806), 90, "kestrel"), (new P2(1905, 1896), 0, "minnow"), (new P2(1911, 1896), 0, "porter")
        };
        /// <summary>Bateaux prêts à partir de la marina : bout de ponton, cap, modèle.</summary>
        public static readonly (P2 At, float Yaw, string Id)[] Berths = { (new P2(2409, 1794.5f), 90, "skimmer"), (new P2(2409, 1836), 90, "dart"), (new P2(2409, 1848.5f), 90, "skimmer"), (new P2(2409, 1902.5f), 90, "dart") };
        /// <summary>Places de stationnement des appareils : terrain, lieu, cap (degrés), modèle garé d'office.</summary>
        /// <summary>Véhicules terrestres de la base.</summary>
        public static readonly (P2 At, float Yaw, string Id)[] Motors = { (new P2(402, 1938), 180, "sentry"), (new P2(407, 1938), 180, "sentry"), (new P2(412, 1938), 180, "sentry"), (new P2(421, 1936), 180, "quarter"), (new P2(427, 1936), 180, "quarter") };
        public static readonly (Field F, P2 At, float Yaw, string Id)[] Stands =
        {
            (Map.Airfield, new P2(772, -322), 270, "skylark"), (Map.Airfield, new P2(800, -322), 270, "skylark"), (Map.Airfield, new P2(832, -300), 180, "heron"),
            (Map.Base, new P2(110, 1922), 180, "vandal"), (Map.Base, new P2(136, 1922), 180, "vandal"), (Map.Base, new P2(162, 1922), 180, "vandal"), (Map.Base, new P2(330, 1912), 180, "bulwark"), (Map.Base, new P2(362, 1912), 180, "bulwark"),
        };
        /// <summary>Point de départ du joueur : un trottoir d'Orchard Rows.</summary>
        public static P2 Start { get { if (start == null) { var r = Map.Nearest(Map.At(4.75, 1.62), out float s, out _); s = Math.Max(r.TrimA + 8, Math.Min(r.Length - r.TrimB - 8, s)); start = r.At(s, r.Half + 1.7f); } return start.Value; } }
        static P2? start;
        /// <summary>Bout de la route de montagne, au pied du relais radio de Beacon Ridge.</summary>
        public static P2 Summit { get { Map.Ready(); foreach (var n in Map.Nodes) if (n.Kind == NodeKind.End && n.Arms[0].R.Name == "Ridge Road") return n.Pos; throw new InvalidOperationException("Pas de sommet"); } }

        public City(int seed = 7321)
        {
            Map.Ready();
            for (int j = 0; j < BlocksZ; j++) for (int i = 0; i < BlocksX; i++) { var c = new P2(Map.MinX + (i + .5f) * Size, Map.MinZ + (j + .5f) * Size); Blocks.Add(new Block { Id = Blocks.Count, I = i, J = j, Center = c, District = DistrictAt(c) }); }
            for (int k = 0; k < 3; k++) { float a = k == 0 ? -.565f : k == 1 ? -.54f : .1f; var d = new P2((float)Math.Cos(a), -(float)Math.Sin(a)); var o = new P2(Map.BayX, Map.BayZ) - d * (Map.BayR - Map.Beach + 19.5f); Docks.Add(new Dock { Root = o, Dir = d }); }
            BoatDocks = Docks.ConvertAll(d => d.Root + d.Dir * 34 + new P2(-d.Dir.Z, d.Dir.X) * 4.6f).ToArray();
            Landmarks(new Rng(seed + 11)); for (int wave = 0; wave < 3; wave++) foreach (var c in new[] { RoadClass.Boulevard, RoadClass.Avenue, RoadClass.Street, RoadClass.Lane }) foreach (var r in Map.Roads) if (r.Class == c && r.Wave == wave) for (int side = -1; side <= 1; side += 2) Row(r, side, new Rng(seed + r.Seed * 97 + side));
            // Le pont sud de Pearl Cay a élargi un carrefour : le restaurant qui remplace un club, à deux pas, reprend son numéro.
            int near = Lots.FindIndex(1000, l => P2.Distance(l.Center, new P2(1913, 586)) < 6); if (near > 0) { var l = Lots[near]; Lots.RemoveAt(near); Lots.Insert(247, l); }
            // Le raccordement du circuit a pris la place d'une ferme : une ferme de la nouvelle avenue reprend son numéro, et tous les autres lieux
            // gardent le leur. Les vies déjà enregistrées, qui désignent les maisons par numéro, restent justes.
            const int Gone = 557; int added = Lots.FindIndex(l => l.Road.Fresh); if (added > Gone) { var l = Lots[added]; Lots.RemoveAt(added); Lots.Insert(Gone, l); }
            for (int i = 0; i < Lots.Count; i++) Lots[i].Id = i;
            Assign(LotKind.Police, District.Downtown, "Bay Constabulary", 0); Assign(LotKind.Police, District.Shopping, "Market Mile Station", 3); Assign(LotKind.Police, District.OldTown, "Old Quay Station", 7);
            Assign(LotKind.Hospital, District.Campus, "Campus Infirmary", 4); Assign(LotKind.Hospital, District.Nightlife, "Lantern Night Clinic", 2); Assign(LotKind.Garage, District.OldTown, "Cobble Lane Garage", 14); Assign(LotKind.Dealership, District.Industrial, "Foundry Motors", 5); Assign(LotKind.Clothes, District.OldTown, "Quayside Vintage", 20);
            Assign(LotKind.Hospital, District.Downtown, "Heron Street Clinic", 5); Assign(LotKind.Dealership, District.Shopping, "Tidewater Motors", 1); Assign(LotKind.Clothes, District.Shopping, "Salt & Thread", 6); Assign(LotKind.Clothes, District.Downtown, "Ledger Tailors", 12); Assign(LotKind.Garage, District.Port, "Rusty Gull Garage", 1); Assign(LotKind.Garage, District.Residential, "Corner Pit Garage", 9); Assign(LotKind.Armory, District.OldTown, "Harrow & Daughters Arms", 24); Assign(LotKind.Armory, District.Industrial, "Foundry Gun Works", 9); Assign(LotKind.Armory, District.Shopping, "Market Mile Outfitters", 11);
            // Lieux ajoutés après tous les autres : les précédents gardent leur place et leur numéro.
            Lot big = null; foreach (var l in Lots) if (l.District == District.Nightlife && l.Kind is LotKind.Nightclub or LotKind.Hotel && l.W < 50 && (big == null || l.W * l.D > big.W * big.D)) big = l; big.Kind = LotKind.Casino; big.Name = "The Gilded Tern Casino"; big.H = 15;
            Assign(LotKind.Bank, District.Downtown, "Marlow Mutual Bank", 9); Assign(LotKind.Bank, District.Shopping, "Harbor & Vale Bank", 15); Assign(LotKind.Bank, District.OldTown, "Old Quay Savings", 33); foreach (var l in Lots) if (l.Kind == LotKind.Bank) l.H = Math.Clamp(l.H, 9, 13);
            Assign(LotKind.Barber, District.OldTown, "Quill & Sons Barbers", 28); Assign(LotKind.Barber, District.Shopping, "Clipper's Corner", 18); Assign(LotKind.Barber, District.Nightlife, "Midnight Cuts", 9); Assign(LotKind.Barber, District.Downtown, "Heron Street Barbers", 16);
            Assign(LotKind.Armory, District.Downtown, "Heron Street Firearms", 22); Assign(LotKind.Armory, District.Residential, "Corner Oak Sporting Arms", 60); Assign(LotKind.Armory, District.Residential, "Three Creeks Guns", 210); Assign(LotKind.Armory, District.Port, "Dockside Arms", 12); Assign(LotKind.Armory, District.Nightlife, "Lantern Row Arms", 20); Assign(LotKind.Armory, District.Campus, "Copperfield Gunsmiths", 18); Armory2(); Assign(LotKind.Garage, District.Rust, "Rustwater Auto & Scrap", 3); Assign(LotKind.Dealership, District.Cay, "Pearl Prestige Motors", 4); Assign(LotKind.Clothes, District.Cay, "Maison Perle", 6);
            foreach (var b in Blocks) { for (int k = 0; k < 9 && !b.Land; k++) b.Land = Map.Relief(b.Center + new P2((k % 3 - 1) * Size * .5f, (k / 3 - 1) * Size * .5f)) > Map.Sea - 2.5f; }
            foreach (var k in Map.Decks) for (float x = k.X0; x <= k.X1 + 59; x += 60) for (float z = k.Z0; z <= k.Z1 + 59; z += 60) { var b = BlockAt(new P2(Math.Min(x, k.X1), Math.Min(z, k.Z1))); if (b != null) b.Land = true; }
            foreach (var r in Map.Roads) { for (float s = 0; s <= r.Length; s += 20) { var b = BlockAt(r.At(s)); if (b != null) b.Land = true; } if (!r.Inner && (r.Class == RoadClass.Street || r.Class == RoadClass.Boulevard)) Parking(r); }
            Markers(new Rng(seed + 5)); Lockups(); Metro(); Verona(); Halo(seed); var at = Map.Airfield; Terminal = new Lot { Id = -1, Kind = LotKind.Airfield, Name = "Gannet Flying Club", Center = new P2(800, -281), W = 22, D = 11, H = 5.2f, Front = new P2(0, -1), Y = at.Y, District = District.Countryside, Road = Map.Nearest(at.Road, out float ts, out _), S = ts, Side = 1 }; Terminal.Door = Terminal.At(0, 6.6f); Terminal.Curb = Terminal.At(0, 9); Terminal.Stop = Terminal.At(0, 12); foreach (var f in Map.Fields) if (!f.Restricted) Havens.Add(f.Gate); Roofs();
        }

        public Block BlockAt(P2 p) { int i = (int)Math.Floor((p.X - Map.MinX) / Size), j = (int)Math.Floor((p.Z - Map.MinZ) / Size); return i < 0 || j < 0 || i >= BlocksX || j >= BlocksZ ? null : Blocks[i + j * BlocksX]; }

        // ---- Quartiers --------------------------------------------------------------------
        public static District DistrictOf(int i, int j)
        {
            if (j == 6) return District.River;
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
        /// <summary>Quartier d'un point ; tout ce qui entoure la ville est de la campagne.</summary>
        public static District DistrictAt(P2 p) { if (Map.OnCay(p)) return District.Cay; if (Map.InRust(p)) return District.Rust; if (Map.InVerona(p)) return District.Brick; if (Map.InHalo(p)) return District.Halo; Map.Plan(p, out float u, out float v); int i = (int)Math.Floor(u), j = (int)Math.Floor(v); return i < 0 || j < 0 || i >= Map.U || j >= Map.V ? District.Countryside : DistrictOf(i, j); }
        public static string DistrictName(District d) => d switch
        {
            District.Countryside => "Fennel Flats", District.Residential => "Orchard Rows", District.Downtown => "Ledger Hill",
            District.Shopping => "Market Mile", District.Nightlife => "Lantern Strip", District.Port => "Gull Harbor", District.River => "Silverrun", District.Industrial => "The Foundry", District.OldTown => "Old Quay", District.Campus => "Marlow Campus", District.Greens => "Heron Gardens", District.Cay => "Pearl Cay", District.Rust => "Rustwater", District.Brick => "Little Verona", District.Halo => "Halo Heights", _ => "Heron Point"
        };
        /// <summary>Nom du lieu, y compris hors de la ville.</summary>
        public static string PlaceName(P2 p)
        {
            if (Map.FieldAt(p, 6) is { } site) return site.Name; foreach (var l in Map.Lakes) if (l.Rho(p) < 1.15f) return l.Name; double shore = Map.Shore(p.X, p.Z); if (shore < 0) return "Marlow Bay"; if (Map.OnCay(p)) return "Pearl Cay"; if (Map.InRust(p)) return "Rustwater"; if (Map.InVerona(p)) return "Little Verona"; if (Map.InHalo(p)) return "Halo Heights"; if (OnBeach(p)) return "Tide Beach"; Map.Plan(p, out float u, out float v); if (u > 0 && v > 0 && u < Map.U && v < Map.V) return DistrictName(DistrictAt(p));
            return p.X < -430 ? "Beacon Ridge" : p.X < 150 ? "Silver Valley" : p.Z < 100 ? p.X > 1850 ? "Lighthouse Head" : "South Cape" : p.X > 1850 ? "Seacliff" : "Northcape";
        }
        public static bool OnLand(P2 p) => Map.Look(p).Y > Map.WaterLevel(p);
        public static bool OnBeach(P2 p) { double s = Map.Shore(p.X, p.Z), dx = p.X - Map.BayX, dz = p.Z - Map.BayZ; return s > 0 && s < 72 && !Map.OnCay(p) && dx * dx + dz * dz < (Map.BayR - 8) * (Map.BayR - 8); }
        /// <summary>Terrain sans trottoirs ni bâtiments.</summary>
        public static float GroundHeight(P2 p) => Map.Look(p).Y;

        /// <summary>
        /// Hauteur du sol, bâtiments compris : chaque terrain est plat, et se raccorde au relief autour de lui.
        /// `y` précise l'étage quand un pont passe au-dessus.
        /// </summary>
        public float Height(P2 p, float y = float.NaN) => Height(p, y, out _);
        public float Height(P2 p, float y, out Spot k)
        {
            k = Map.Look(p, y); if (k.Zone != Zone.Ground) return k.Y; foreach (var d in Docks) if (d.On(p)) return Math.Max(k.Y, Dock.Deck); if (Map.OnDeck(p, out float deck)) return Math.Max(k.Y, deck); float g = Pads(p, k) + Map.Bump(p); return y > g + 5 ? Math.Max(g, Roof(p, y)) : g;
        }
        /// <summary>Immeubles par carreau, pour se poser et marcher sur leurs toits.</summary>
        List<Lot>[] halls;
        void Roofs() { var h = new List<Lot>[Blocks.Count]; foreach (var b in Blocks) foreach (var l in Lots) if (l.Hall && Math.Abs(l.Center.X - b.Center.X) < Size * .5f + 30 && Math.Abs(l.Center.Z - b.Center.Z) < Size * .5f + 30) (h[b.Id] ??= new List<Lot>()).Add(l); halls = h; }
        public IReadOnlyList<Lot> Halls(P2 p) { var b = BlockAt(p); return (b == null ? null : halls?[b.Id]) ?? None; } static readonly List<Lot> None = new List<Lot>();
        float Roof(P2 p, float y) { float top = float.MinValue; var h = Halls(p); for (int i = 0; i < h.Count; i++) top = Math.Max(top, h[i].Roof(p, y)); return top; }
        /// <summary>Terrain et terrasses des bâtiments, sous les ponts et les pontons : ce que dessine le maillage du sol.</summary>
        public float Bed(P2 p, out Spot k) { k = Map.Bed(p); return k.Zone == Zone.Ground ? Pads(p, k) : k.Y; }
        float Pads(P2 p, Spot k)
        {
            var b = BlockAt(p); if (b == null) return k.Y;
            float sum = 0, own = 0, top = 0; foreach (var l in near[b.Id] ??= Around(b)) { float w = Hold(l, p, k.Y, out float e); if (w <= 0) continue; top = Math.Max(top, w); w /= .02f + e * e * .2f; sum += w; own += w * l.Y; }
            if (top <= 0) return k.Y; float edge = Math.Min(1, k.Edge / 1.3f); return k.Y + (own / sum - k.Y) * top * edge;
        }
        readonly List<Lot>[] near = new List<Lot>[BlocksX * BlocksZ];
        /// <summary>Terrains dont l'emprise peut toucher un carreau.</summary>
        public IReadOnlyList<Lot> Close(Block b) => near[b.Id] ??= Around(b);
        List<Lot> Around(Block b) { var l = new List<Lot>(); foreach (var x in Lots) if (Math.Abs(x.Center.X - b.Center.X) < Size * .5f + 55 && Math.Abs(x.Center.Z - b.Center.Z) < Size * .5f + 55) l.Add(x); return l; }
        /// <summary>Emprise du terrain plat : 1 dedans, puis un talus plus ou moins long selon la hauteur à rattraper.</summary>
        public static float Hold(Lot l, P2 p, float y, out float far) { far = 9; if (l.Kind == LotKind.Beach) return 0; var q = l.Local(p); float x = Math.Max(0, Math.Abs(q.X) - l.W * .5f - l.Flank - DoorStep), z = Math.Max(0, Math.Abs(q.Z + l.Yard * .5f) - (l.D + l.Yard) * .5f - DoorStep); if (x > 9 || z > 9) return 0; far = (float)Math.Sqrt(x * x + z * z); return Math.Max(0, 1 - far / Reach(l, y)); }
        public static float Reach(Lot l, float y) => Math.Max(3, Math.Min(8.5f, 2 + Math.Abs(l.Y - y) * 1.9f));

        // ---- Bâti --------------------------------------------------------------------------
        public Lot Nearest(LotKind kind, P2 from)
        {
            Lot best = null; float bd = float.MaxValue;
            foreach (var l in Lots) if (l.Kind == kind) { float d = P2.Distance(l.Door, from); if (d < bd) { bd = d; best = l; } }
            return best;
        }
        /// <summary>Une armurerie à la campagne : la maison la plus proche de la route d'Ebisu, au bord d'une rue.</summary>
        void Armory2() { Lot best = null; float bd = float.MaxValue; foreach (var l in Lots) if (l.District == District.Countryside && !l.Open && l.W < 50 && l.Kind == LotKind.Farm) { float d = P2.Distance(l.Door, Map.Ebisu); if (d < bd) { bd = d; best = l; } } if (best == null) return; best.Kind = LotKind.Armory; best.Name = "Ridge Road Hunting & Arms"; best.H = Math.Min(best.H, 8); }
        void Assign(LotKind kind, District d, string name, int skip)
        {
            foreach (var l in Lots)
                if (l.District == d && !l.Open && l.W < 50 && l.Kind != LotKind.Gas && l.Kind != LotKind.Clothes && l.Kind != LotKind.Garage && l.Kind != LotKind.Dealership && l.Kind != LotKind.Police && l.Kind != LotKind.Hospital && l.Kind != LotKind.Armory && l.Kind < LotKind.Bank && skip-- <= 0)
                {
                    l.Kind = kind; l.Name = name; l.H = Math.Min(l.H, kind == LotKind.Hospital || kind == LotKind.Police ? 16f : kind == LotKind.Casino ? 15f : kind == LotKind.Bank ? 10f : 8f);
                    return;
                }
            throw new InvalidOperationException("Aucun terrain pour " + kind);
        }

        static readonly string[] A = { "Amber", "Pelican", "Copper", "Driftwood", "Juniper", "Harbor", "Sundial", "Mango", "Sable", "Cedar", "Coral", "Willow" };
        static readonly string[] Food = { "Kitchen", "Grill", "Noodle Bar", "Diner", "Oyster Shack", "Bakery" };
        static readonly string[] Club = { "Room", "Lounge", "Echo", "Ballroom" };

        /// <summary>Place un terrain le long d'une route, si rien ne le gêne.</summary>
        bool Put(Lot l, Road r, float s, int side, float setback)
        {
            var n = r.Along(s); var right = new P2(n.Z, -n.X); float rim = r.Half + r.Walk; l.Road = r; l.S = s; l.Side = side; l.Front = right * -side; l.Setback = setback; l.Center = r.At(s, side * (rim + setback)) - l.Front * (l.D * .5f);
            // Rue courbe : on recule tant qu'un angle de la façade mordrait sur le trottoir.
            float lack = 0; for (int k = -2; k <= 2; k++) { var c = l.At(k * l.W * .25f, l.D * .5f); float best = float.MaxValue; for (float q = Math.Max(0, s - l.W); q <= Math.Min(r.Length, s + l.W); q += r.Step) best = Math.Min(best, P2.Distance(r.At(q), c)); lack = Math.Max(lack, rim + Math.Min(setback, 1.6f + setback * .5f) - best); } if (lack > 7) return false; if (lack > 0) { l.Center = l.Center - l.Front * lack; l.Setback += lack; }
            l.Curb = r.At(s, side * (r.Half + r.Walk * .5f)); l.Door = l.Center + l.Front * (l.D * .5f + 1); l.Stop = r.At(s, side * r.Lane(0)); l.Y = Map.Look(l.Curb).Y; for (int i = -1; i < 2; i++) if (Map.Look(r.At(s + i * 7, side * r.Lane(0)), r.Y == null ? float.NaN : r.Level(s) + .4f).Zone != Zone.Road) return false; if (!Fits(l)) return false; Add(l); return true;
        }
        void Add(Lot l) { l.Id = Lots.Count; var b = BlockAt(l.Center); l.Block = b.Id; l.District = l.Kind == LotKind.Beach ? DistrictAt(l.Curb) : DistrictAt(l.Center); if (l.District == District.River) l.District = DistrictAt(l.Curb); b.Lots.Add(l); Lots.Add(l); }
        /// <summary>Deux terrains se gênent-ils ? Le recul devant chaque façade compte : personne ne bouche l'accès d'un voisin.</summary>
        static bool Overlap(Lot a, Lot b, float m)
        {
            float ea = a.Kind == LotKind.Beach ? 0 : a.Setback, eb = b.Kind == LotKind.Beach ? 0 : b.Setback; var d = b.Center + b.Front * ((eb - b.Yard) * .5f) - a.Center - a.Front * ((ea - a.Yard) * .5f); float far = (a.W + a.D + ea + b.W + b.D + eb + a.Yard + b.Yard) * .5f + a.Flank + b.Flank + m; if (Math.Abs(d.X) > far || Math.Abs(d.Z) > far) return false;
            foreach (var x in new[] { a.Front, a.Right, b.Front, b.Right }) { float R(Lot l, float e) => (l.W * .5f + l.Flank) * Math.Abs(l.Right.X * x.X + l.Right.Z * x.Z) + (l.D + e + l.Yard) * .5f * Math.Abs(l.Front.X * x.X + l.Front.Z * x.Z); if (Math.Abs(d.X * x.X + d.Z * x.Z) > R(a, ea) + R(b, eb) + m) return false; } return true;
        }
        bool Fits(Lot l)
        {
            float m = l.District == District.OldTown ? 1.6f : 3; foreach (var o in Lots) if (Overlap(l, o, m)) return false; float w = l.W + l.Flank * 2, deep = l.D + l.Yard; int nx = Math.Max(2, (int)Math.Ceiling(w / 6)), nz = Math.Max(2, (int)Math.Ceiling(deep / 6));
            for (int i = 0; i <= nx; i++) for (int j = 0; j <= nz; j++) { if (i > 0 && j > 0 && i < nx && j < nz && (i + j) % 2 == 1) continue; var p = l.At(w * ((float)i / nx - .5f), l.D * .5f - deep * (1 - (float)j / nz)); if (Map.Clear(p, 2.2f) < 1.4f || Map.FieldAt(p, 12) != null) return false; foreach (var f in Map.Fields) if (f.Track(p) < 9) return false; var k = Map.Look(p); if (k.Zone != Zone.Ground || k.Y < Map.WaterLevel(p) + 1.3f || Math.Abs(k.Y - l.Y) > 4.2f) return false; } return true;
        }

        /// <summary>Remplit un côté de rue, de carrefour à carrefour.</summary>
        void Row(Road r, int side, Rng g)
        {
            float s = r.TrimA + 1.5f, end = r.Length - r.TrimB - 1.5f; int miss = 0;
            while (s < end - 12 && miss < 60)
            {
                var d = DistrictAt(r.At(Math.Min(end, s + 10), side * (r.Half + r.Walk + 13))); Map.Plan(r.At(Math.Min(end, s + 10), side * (r.Half + r.Walk + 13)), out float u, out float v); bool cay = d is District.Cay or District.Rust or District.Halo, town = cay || u > 0 && v > 0 && u < Map.U && v < Map.V; if (d == District.River) { s += 8; continue; }
                if (u >= Map.U && v < 11.2f && !cay) { if (Shoreline(r, s, side, g)) s += 150; else s += 20; continue; } if (!town && !g.Chance(.35f)) { s += 40; continue; }
                var l = new Lot { District = d, Style = g.Range(0, 1000), Road = r }; Plan(l, d, g); float back = Recess(d, l.Kind), gap = Spread(d); if (s + l.W > end) { if (end - s < 14 || l.W > 26 && end - s < 18) break; l.W = Math.Min(l.W, end - s); if (l.Kind == LotKind.Tower || l.Kind == LotKind.Mall) { Set(l, LotKind.Cafe, "Cafe " + g.Pick(A), l.W, 14, 5); } }
                Court(l); bool ok = Put(l, r, s + l.W * .5f + l.Flank, side, back); if (!ok && l.Yard > 0) { l.Yard = l.Flank = 0; ok = Put(l, r, s + l.W * .5f, side, back); } if (!ok) { l.D *= .78f; ok = l.D > 9 && Put(l, r, s + l.W * .5f, side, Math.Min(back, 4)); } if (!ok && l.W > 17) { l.W = 16; l.D = Math.Min(l.D, 13); if (l.H > 24) l.H = 24; if (l.Kind is LotKind.Tower or LotKind.Mall or LotKind.Stadium) l.Kind = LotKind.Office; ok = Put(l, r, s + 8, side, Math.Min(back, 4)); }
                if (ok) { s = l.S + l.W * .5f + l.Flank + gap * g.Range(.7f, 1.4f); miss = 0; } else { s += 5; miss++; }
            }
        }
        /// <summary>Place derrière et autour des lieux qui ont une cour : piscine, champ, conteneurs, boutique de la station.</summary>
        static void Court(Lot l) { (l.Yard, l.Flank) = l.Kind switch { LotKind.Gas => (11f, 0f), LotKind.Warehouse => (5.5f, 0), LotKind.Villa => l.District == District.Cay ? (19, 6) : (14.5f, 6), LotKind.Farm => (17, 9), LotKind.House => (l.District == District.Rust ? 4 : 7, 0), _ => (0, 0) }; }
        static float Recess(District d, LotKind k) => k == LotKind.Park ? 1.6f : k == LotKind.Gas ? 6 : d switch { District.OldTown => 2.2f, District.Downtown => 3.6f, District.Shopping => 4.5f, District.Nightlife => 3.8f, District.Residential => 6, District.Villas => 9, District.Industrial => 8, District.Port => 8, District.Campus => 8, District.Greens => 4, District.Cay => k == LotKind.Villa ? 10 : 5, District.Rust => 2.6f, District.Halo => 3.4f, _ => 13 };
        static float Spread(District d) => d switch { District.OldTown => 4, District.Downtown => 11, District.Shopping => 10, District.Nightlife => 8, District.Residential => 9, District.Villas => 20, District.Industrial => 16, District.Port => 16, District.Campus => 15, District.Greens => 14, District.Cay => 9, District.Rust => 4.5f, District.Halo => 7, _ => 52 };

        static void Plan(Lot l, District d, Rng r)
        {
            float v = r.Value(); string n = r.Pick(A);
            switch (d)
            {
                case District.Downtown:
                    if (v < .1f) Set(l, LotKind.Apartment, n + " Lofts", 28, 24, r.Range(22f, 45f)); else if (v < .14f) Set(l, LotKind.Gym, n + " Fitness", 24, 20, 8); else if (v < .18f) Set(l, LotKind.Cafe, "Cafe " + n, 20, 16, 5);
                    else if (v < 0.5f) Set(l, LotKind.Tower, n + " Tower", 26, 26, r.Range(45f, 130f)); else if (v < 0.75f) Set(l, LotKind.Office, n + " Offices", 30, 26, r.Range(18f, 40f)); else if (v < 0.9f) Set(l, LotKind.Restaurant, n + " " + r.Pick(Food), 22, 18, 6); else Set(l, LotKind.Park, n + " Square", 34, 30, 0); break;
                case District.Residential:
                    if (v < 0.88f) Set(l, LotKind.House, n + " House", r.Range(12f, 17f), r.Range(10f, 14f), r.Chance(0.5f) ? 4 : 7); else if (v < 0.95f) Set(l, LotKind.Shop, n + " Corner Store", 18, 14, 5); else Set(l, LotKind.Park, n + " Green", 24, 28, 0); break;
                case District.Shopping:
                    if (v < 0.2f) Set(l, LotKind.Mall, n + " Galleria", 36, 30, 14); else if (v < .34f) Set(l, LotKind.Market, n + " Market", 34, 24, 7); else if (v < 0.66f) Set(l, LotKind.Shop, n + " Goods", 28, 20, 7); else if (v < 0.9f) Set(l, LotKind.Restaurant, n + " " + r.Pick(Food), 24, 18, 6); else Set(l, LotKind.Gas, n + " Fuel", 16, 10, 4.5f); break;
                case District.Nightlife:
                    if (v < 0.36f) Set(l, LotKind.Nightclub, "The " + n + " " + r.Pick(Club), 28, 24, 9); else if (v < 0.7f) Set(l, LotKind.Restaurant, n + " " + r.Pick(Food), 24, 18, 6); else if (v < .8f) Set(l, LotKind.Cinema, "The " + n + " Picture House", 32, 26, 13); else Set(l, LotKind.Hotel, n + " Hotel", 28, 22, r.Range(18f, 34f)); break;
                case District.OldTown:
                    if (v < .55f) Set(l, LotKind.Apartment, n + " Row", r.Range(18f, 23f), r.Range(14f, 18f), r.Range(9f, 17f)); else if (v < .66f) Set(l, LotKind.Cafe, "Cafe " + n, 17, 13, 5); else if (v < .76f) Set(l, LotKind.Shop, n + " Antiques", 18, 14, 6); else if (v < .82f) Set(l, LotKind.Restaurant, n + " " + r.Pick(Food), 20, 16, 6); else if (v < .88f) Set(l, LotKind.Hotel, n + " Inn", 22, 18, 14); else if (v < .93f) Set(l, LotKind.Gym, n + " Boxing Club", 20, 18, 7); else Set(l, LotKind.Park, n + " Square", 24, 26, 0); break;
                case District.Campus:
                    if (v < .3f) Set(l, LotKind.School, n + " Hall", 34, 24, 14); else if (v < .42f) Set(l, LotKind.Library, n + " Library", 30, 22, 11); else if (v < .68f) Set(l, LotKind.Apartment, n + " Dorms", 30, 18, r.Range(12f, 22f)); else if (v < .8f) Set(l, LotKind.Cafe, "Cafe " + n, 18, 14, 5); else if (v < .88f) Set(l, LotKind.Gym, n + " Gym", 28, 22, 8); else Set(l, LotKind.Park, n + " Lawn", 34, 28, 0); break;
                case District.Industrial: if (v < .6f) Set(l, LotKind.Factory, n + " Works", 35, 27, r.Range(9f, 15f)); else if (v < .9f) Set(l, LotKind.Warehouse, n + " Storage", 34, 26, 10); else Set(l, LotKind.Cafe, n + " Canteen", 18, 14, 5); break;
                case District.Greens: if (v < .2f) Set(l, LotKind.Cafe, "Garden Cafe " + n, 18, 14, 5); else Set(l, LotKind.Park, n + " Garden", 38, 30, 0); break;
                case District.Port: Set(l, LotKind.Warehouse, n + " Freight", 34, 26, 11); break;
                case District.Rust:
                    if (v < .84f || l.Road?.Class == RoadClass.Lane && v < .95f) Set(l, LotKind.House, n + " Shack", r.Range(8f, 11f), r.Range(6f, 7.6f), r.Range(2.7f, 3.1f)); else if (v < .9f) Set(l, LotKind.Shop, n + " Pawn & Goods", 13, 10, 4); else if (v < .97f) Set(l, LotKind.Cafe, n + " Canteen", 14, 10, 4); else Set(l, LotKind.Park, n + " Yard", 20, 18, 0); break;
                case District.Halo: PlanHalo(l, r, v, n); break;
                case District.Cay:
                    if (l.Road?.Name == "Pearl Avenue") { if (v < .24f) Set(l, LotKind.Shop, "Maison " + n, 20, 15, 7); else if (v < .46f) Set(l, LotKind.Restaurant, n + " " + r.Pick(new[] { "Terrace", "Oyster Bar", "Supper Club" }), 24, 17, 7); else if (v < .62f) Set(l, LotKind.Cafe, "Cafe " + n, 18, 14, 5); else if (v < .74f) Set(l, LotKind.Hotel, "Hotel " + n, 30, 20, 20); else if (v < .86f) Set(l, LotKind.Park, n + " Garden", 26, 24, 0); else Set(l, LotKind.Gym, n + " Spa", 22, 17, 7); }
                    else Set(l, LotKind.Villa, n + " Estate", r.Range(33f, 40f), 20, 8); break;
                case District.Villas: Set(l, LotKind.Villa, n + " Villa", 30, 18, 8); break;
                default: if (v < 0.85f) Set(l, LotKind.Farm, n + " Farm", 16, 12, 6); else Set(l, LotKind.Gas, n + " Fuel", 16, 10, 4.5f); break;
            }
        }
        static void Set(Lot l, LotKind k, string name, float w, float d, float h) { l.Kind = k; l.Name = name; l.W = w; l.D = d; l.H = h; }

        /// <summary>Grands lieux uniques, posés en premier dans les plus grands îlots.</summary>
        void Landmarks(Rng r)
        {
            void Site(LotKind k, string name, double u, double v, float w, float d, float h)
            {
                var goal = Map.At(u, v); for (float scale = 1; scale > .7f; scale -= .08f)
                {
                    Lot best = null; float bd = 130; foreach (var road in Map.Roads) { if (!road.Paved || !road.Box(goal, 190)) continue; for (float s = road.TrimA + w * scale * .3f; s < road.Length - road.TrimB - w * scale * .3f; s += 5) for (int side = -1; side <= 1; side += 2) for (float back = 5; back < 24; back += 5) { var n = road.Along(s); var f = new P2(n.Z, -n.X) * -side; var c = road.At(s, side * (road.Half + road.Walk + back)) - f * (d * scale * .5f); float far = P2.Distance(c, goal); if (far >= bd) continue; var l = new Lot { District = DistrictAt(goal), Style = 500 }; Set(l, k, name, w * scale, d * scale, h); if (!Put(l, road, s, side, back)) continue; Lots.RemoveAt(Lots.Count - 1); Blocks[l.Block].Lots.Remove(l); bd = far; best = l; } }
                    if (best == null) continue; best.Style = r.Range(0, 1000); Add(best); return;
                }
                throw new InvalidOperationException("Aucune place pour " + name);
            }
            Site(LotKind.Stadium, "Marlow Arena", 10.5, 10.5, 72, 60, 15); Site(LotKind.Museum, "Museum of the Bay", 3.7, 7.8, 60, 40, 16); Site(LotKind.Market, "Old Quay Market Hall", 8.5, 1.5, 58, 40, 11); Site(LotKind.Mall, "Market Mile Grand Mall", 12.5, 9.4, 74, 56, 17); Site(LotKind.Hospital, "Marlow General", 10.2, 8.1, 56, 40, 34); Site(LotKind.Stadium, "Orchard Field", 2.3, 10.9, 70, 56, 9);
        }
        /// <summary>Coin de plage aménagé, entre le boulevard du front de mer et l'eau.</summary>
        bool Shoreline(Road r, float s, int side, Rng g)
        {
            if (r.Name != "Bayfront Drive" || s + 34 > r.Length - r.TrimB) return false; s += 32; var l = new Lot { Style = g.Range(0, 1000) }; Set(l, LotKind.Beach, g.Pick(A) + " Beach", 24, 60, 0); var n = r.Along(s); var sea = new P2(n.Z, -n.X) * side; l.Front = new P2(-sea.Z, sea.X); l.Road = r; l.S = s; l.Side = side; l.Center = r.At(s, side * (r.Half + r.Walk + 24)); foreach (var o in Lots) if (Overlap(l, o, 3)) return false;
            foreach (var d in Docks) if (P2.Distance(d.Root, l.Center) < 42) return false; if (River(l.Center) < 62) return false; l.Curb = r.At(s, side * (r.Half + r.Walk * .5f)); l.Door = l.Center - sea * 13; l.Stop = r.At(s, side * r.Lane(0)); l.Y = Map.Look(l.Center).Y; Add(l); return true;
        }
        static float River(P2 p) => Map.River.Project(p, out _, out _);

        /// <summary>Places de stationnement le long des trottoirs, loin des carrefours et des passages piétons.</summary>
        void Parking(Road r)
        {
            float off = r.Class == RoadClass.Street ? 4.15f : 10.2f; for (int side = -1; side <= 1; side += 2) for (float s = r.TrimA + 13; s < r.Length - r.TrimB - 13; s += 6.4f) { if (r.Bridge(s) || r.Bridge(s + 4) || r.Bridge(Math.Max(0, s - 4))) continue; var p = r.At(s, side * off); var b = BlockAt(p); b?.Berths.Add(new Berth { Pos = p, Dir = r.Along(s) * side, District = DistrictAt(r.At(s, side * (r.Half + 12))) }); }
        }
        void Markers(Rng r)
        {
            for (int k = 0; k < 8; k++) { double a = -.6 + k * .165; TideMarkers.Add(new P2(Map.BayX, Map.BayZ) - new P2((float)Math.Cos(a), -(float)Math.Sin(a)) * (Map.BayR - Map.Beach + 22 + k % 3 * 12)); }
            foreach (var p in new[] { Map.Tarn.Shore(.6f, 1.25f), Map.Silver.Shore(2.6f, 1.18f), Map.Silver.Shore(4.4f, 1.18f), Map.Heron.Shore(1.2f, 1.3f) }) TideMarkers.Add(p); foreach (var n in Map.Nodes) if (n.Kind == NodeKind.End && n.Arms[0].R.Class == RoadClass.Track) TideMarkers.Add(n.Pos + n.Arms[0].Dir(0) * -5);
            while (TideMarkers.Count < 30) { var q = Map.Roads[r.Range(0, Map.Before)]; if (!q.Paved || q.Length < 60) continue; float s = r.Range(q.TrimA + 6, q.Length - q.TrimB - 6); if (q.Bridge(s)) continue; var p = q.At(s, (r.Chance(.5f) ? 1 : -1) * (q.Half + q.Walk * .5f)); if (!TideMarkers.Exists(t => P2.Distance(t, p) < 130)) TideMarkers.Add(p); }
        }
        internal static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
    }
}
