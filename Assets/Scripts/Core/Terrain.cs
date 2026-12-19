using System.Collections.Generic;

namespace Qvar.Core
{
    /// <summary>17 terénů z katalogu Qvar-v6 (qvar.json) + velitelské pole hradu.</summary>
    public enum Terrain
    {
        Meadow, // meadow: Louka
        Steppe, // steppe: Step
        Road, // road: Cesta
        Woods, // woods: Listnatý les
        Pine, // pine: Jehličnatý les
        Forest, // forest: Hluboký les
        Hills, // hills: Kopce
        Mountains, // mountains: Hory
        Swamp, // swamp: Bažina
        Shallow, // shallow: Mělká řeka
        Ford, // ford: Brod
        Deep, // deep: Hluboká řeka
        Bridge, // bridge: Most
        Village, // village: Vesnice
        Castle, // castle: Hrad
        Ruins, // ruins: Ruiny
        Cave, // cave: Jeskyně
        Keep    // velitelské pole hradu (statistiky jako castle)
    }

    public enum MoveType
    {
        Foot,      // P: pěchota
        Mounted,   // J: jízda
        Light,     // L: lehké jednotky
        Flyer,     // F: létající
        Large,     // O: obrovské bytosti
        Beast,     // zmutovaná zvířata
        Spectral   // přízraky
    }

    /// <summary>Cena pohybu a obrana pro dvojici (typ pohybu, terén).</summary>
    public struct TerrainStats
    {
        public int MoveCost;   // Impassable = nelze vstoupit
        public int Defense;    // šance uhnout v procentech

        public const int Impassable = 99;

        public TerrainStats(int moveCost, int defense)
        {
            MoveCost = moveCost;
            Defense = defense;
        }
    }

    public static class TerrainRules
    {
        private static readonly Dictionary<(MoveType, Terrain), TerrainStats> Table =
            new Dictionary<(MoveType, Terrain), TerrainStats>();

        /// <summary>Identifikátory terénů z qvar.json → enum.</summary>
        public static readonly Dictionary<string, Terrain> ById = new Dictionary<string, Terrain>
        {
            { "meadow", Terrain.Meadow },
            { "steppe", Terrain.Steppe },
            { "road", Terrain.Road },
            { "woods", Terrain.Woods },
            { "pine", Terrain.Pine },
            { "forest", Terrain.Forest },
            { "hills", Terrain.Hills },
            { "mountains", Terrain.Mountains },
            { "swamp", Terrain.Swamp },
            { "shallow", Terrain.Shallow },
            { "ford", Terrain.Ford },
            { "deep", Terrain.Deep },
            { "bridge", Terrain.Bridge },
            { "village", Terrain.Village },
            { "castle", Terrain.Castle },
            { "ruins", Terrain.Ruins },
            { "cave", Terrain.Cave },
            { "keep", Terrain.Keep },
        };

        static TerrainRules()
        {
            const int X = TerrainStats.Impassable;

            // Hodnoty P, J, L, F, O odpovídají katalogu Qvar-v6 (qvar.json, Zadani.md kap. 2).
            // Foot: profil P z qvar.json
            Set(MoveType.Foot, Terrain.Meadow, 1, 40);
            Set(MoveType.Foot, Terrain.Steppe, 1, 30);
            Set(MoveType.Foot, Terrain.Road, 1, 30);
            Set(MoveType.Foot, Terrain.Woods, 2, 50);
            Set(MoveType.Foot, Terrain.Pine, 2, 60);
            Set(MoveType.Foot, Terrain.Forest, 3, 60);
            Set(MoveType.Foot, Terrain.Hills, 2, 60);
            Set(MoveType.Foot, Terrain.Mountains, 3, 60);
            Set(MoveType.Foot, Terrain.Swamp, 3, 30);
            Set(MoveType.Foot, Terrain.Shallow, 3, 20);
            Set(MoveType.Foot, Terrain.Ford, 2, 30);
            Set(MoveType.Foot, Terrain.Deep, X, 0);
            Set(MoveType.Foot, Terrain.Bridge, 1, 30);
            Set(MoveType.Foot, Terrain.Village, 1, 60);
            Set(MoveType.Foot, Terrain.Castle, 1, 70);
            Set(MoveType.Foot, Terrain.Ruins, 2, 60);
            Set(MoveType.Foot, Terrain.Cave, 2, 50);
            Set(MoveType.Foot, Terrain.Keep, Get(MoveType.Foot, Terrain.Castle).MoveCost, Get(MoveType.Foot, Terrain.Castle).Defense);

            // Mounted: profil J z qvar.json
            Set(MoveType.Mounted, Terrain.Meadow, 1, 40);
            Set(MoveType.Mounted, Terrain.Steppe, 1, 40);
            Set(MoveType.Mounted, Terrain.Road, 1, 40);
            Set(MoveType.Mounted, Terrain.Woods, 3, 30);
            Set(MoveType.Mounted, Terrain.Pine, 4, 20);
            Set(MoveType.Mounted, Terrain.Forest, 4, 20);
            Set(MoveType.Mounted, Terrain.Hills, 2, 40);
            Set(MoveType.Mounted, Terrain.Mountains, X, 0);
            Set(MoveType.Mounted, Terrain.Swamp, X, 0);
            Set(MoveType.Mounted, Terrain.Shallow, 3, 20);
            Set(MoveType.Mounted, Terrain.Ford, 2, 30);
            Set(MoveType.Mounted, Terrain.Deep, X, 0);
            Set(MoveType.Mounted, Terrain.Bridge, 1, 30);
            Set(MoveType.Mounted, Terrain.Village, 2, 40);
            Set(MoveType.Mounted, Terrain.Castle, 2, 50);
            Set(MoveType.Mounted, Terrain.Ruins, 3, 30);
            Set(MoveType.Mounted, Terrain.Cave, X, 0);
            Set(MoveType.Mounted, Terrain.Keep, Get(MoveType.Mounted, Terrain.Castle).MoveCost, Get(MoveType.Mounted, Terrain.Castle).Defense);

            // Light: profil L z qvar.json
            Set(MoveType.Light, Terrain.Meadow, 1, 40);
            Set(MoveType.Light, Terrain.Steppe, 1, 40);
            Set(MoveType.Light, Terrain.Road, 1, 40);
            Set(MoveType.Light, Terrain.Woods, 1, 60);
            Set(MoveType.Light, Terrain.Pine, 1, 60);
            Set(MoveType.Light, Terrain.Forest, 1, 70);
            Set(MoveType.Light, Terrain.Hills, 1, 60);
            Set(MoveType.Light, Terrain.Mountains, 2, 70);
            Set(MoveType.Light, Terrain.Swamp, 2, 50);
            Set(MoveType.Light, Terrain.Shallow, 2, 30);
            Set(MoveType.Light, Terrain.Ford, 1, 40);
            Set(MoveType.Light, Terrain.Deep, X, 0);
            Set(MoveType.Light, Terrain.Bridge, 1, 40);
            Set(MoveType.Light, Terrain.Village, 1, 60);
            Set(MoveType.Light, Terrain.Castle, 1, 60);
            Set(MoveType.Light, Terrain.Ruins, 1, 70);
            Set(MoveType.Light, Terrain.Cave, 1, 60);
            Set(MoveType.Light, Terrain.Keep, Get(MoveType.Light, Terrain.Castle).MoveCost, Get(MoveType.Light, Terrain.Castle).Defense);

            // Flyer: profil F z qvar.json
            Set(MoveType.Flyer, Terrain.Meadow, 1, 40);
            Set(MoveType.Flyer, Terrain.Steppe, 1, 40);
            Set(MoveType.Flyer, Terrain.Road, 1, 40);
            Set(MoveType.Flyer, Terrain.Woods, 1, 40);
            Set(MoveType.Flyer, Terrain.Pine, 1, 40);
            Set(MoveType.Flyer, Terrain.Forest, 1, 30);
            Set(MoveType.Flyer, Terrain.Hills, 1, 40);
            Set(MoveType.Flyer, Terrain.Mountains, 1, 40);
            Set(MoveType.Flyer, Terrain.Swamp, 1, 40);
            Set(MoveType.Flyer, Terrain.Shallow, 1, 40);
            Set(MoveType.Flyer, Terrain.Ford, 1, 40);
            Set(MoveType.Flyer, Terrain.Deep, 1, 40);
            Set(MoveType.Flyer, Terrain.Bridge, 1, 40);
            Set(MoveType.Flyer, Terrain.Village, 1, 40);
            Set(MoveType.Flyer, Terrain.Castle, 1, 40);
            Set(MoveType.Flyer, Terrain.Ruins, 1, 40);
            Set(MoveType.Flyer, Terrain.Cave, X, 0);
            Set(MoveType.Flyer, Terrain.Keep, Get(MoveType.Flyer, Terrain.Castle).MoveCost, Get(MoveType.Flyer, Terrain.Castle).Defense);

            // Large: profil O z qvar.json
            Set(MoveType.Large, Terrain.Meadow, 1, 30);
            Set(MoveType.Large, Terrain.Steppe, 1, 30);
            Set(MoveType.Large, Terrain.Road, 1, 30);
            Set(MoveType.Large, Terrain.Woods, 2, 40);
            Set(MoveType.Large, Terrain.Pine, 2, 40);
            Set(MoveType.Large, Terrain.Forest, 3, 40);
            Set(MoveType.Large, Terrain.Hills, 1, 40);
            Set(MoveType.Large, Terrain.Mountains, 2, 50);
            Set(MoveType.Large, Terrain.Swamp, 2, 40);
            Set(MoveType.Large, Terrain.Shallow, 2, 40);
            Set(MoveType.Large, Terrain.Ford, 1, 40);
            Set(MoveType.Large, Terrain.Deep, X, 0);
            Set(MoveType.Large, Terrain.Bridge, 2, 20);
            Set(MoveType.Large, Terrain.Village, 2, 40);
            Set(MoveType.Large, Terrain.Castle, 2, 40);
            Set(MoveType.Large, Terrain.Ruins, 2, 40);
            Set(MoveType.Large, Terrain.Cave, 1, 50);
            Set(MoveType.Large, Terrain.Keep, Get(MoveType.Large, Terrain.Castle).MoveCost, Get(MoveType.Large, Terrain.Castle).Defense);

            // Beast: zvířata, odvozeno od lehkých (není v qvar.json)
            Set(MoveType.Beast, Terrain.Meadow, 1, 40);
            Set(MoveType.Beast, Terrain.Steppe, 1, 40);
            Set(MoveType.Beast, Terrain.Road, 1, 40);
            Set(MoveType.Beast, Terrain.Woods, 1, 60);
            Set(MoveType.Beast, Terrain.Pine, 1, 60);
            Set(MoveType.Beast, Terrain.Forest, 1, 60);
            Set(MoveType.Beast, Terrain.Hills, 1, 50);
            Set(MoveType.Beast, Terrain.Mountains, 2, 60);
            Set(MoveType.Beast, Terrain.Swamp, 2, 40);
            Set(MoveType.Beast, Terrain.Shallow, 3, 20);
            Set(MoveType.Beast, Terrain.Ford, 2, 30);
            Set(MoveType.Beast, Terrain.Deep, X, 0);
            Set(MoveType.Beast, Terrain.Bridge, 1, 30);
            Set(MoveType.Beast, Terrain.Village, 1, 50);
            Set(MoveType.Beast, Terrain.Castle, 1, 50);
            Set(MoveType.Beast, Terrain.Ruins, 1, 60);
            Set(MoveType.Beast, Terrain.Cave, 1, 50);
            Set(MoveType.Beast, Terrain.Keep, Get(MoveType.Beast, Terrain.Castle).MoveCost, Get(MoveType.Beast, Terrain.Castle).Defense);

            // Spectral: přízraky, všude 1 a obrana 50 % (není v qvar.json)
            Set(MoveType.Spectral, Terrain.Meadow, 1, 50);
            Set(MoveType.Spectral, Terrain.Steppe, 1, 50);
            Set(MoveType.Spectral, Terrain.Road, 1, 50);
            Set(MoveType.Spectral, Terrain.Woods, 1, 50);
            Set(MoveType.Spectral, Terrain.Pine, 1, 50);
            Set(MoveType.Spectral, Terrain.Forest, 1, 50);
            Set(MoveType.Spectral, Terrain.Hills, 1, 50);
            Set(MoveType.Spectral, Terrain.Mountains, 1, 50);
            Set(MoveType.Spectral, Terrain.Swamp, 1, 50);
            Set(MoveType.Spectral, Terrain.Shallow, 1, 50);
            Set(MoveType.Spectral, Terrain.Ford, 1, 50);
            Set(MoveType.Spectral, Terrain.Deep, 2, 50);
            Set(MoveType.Spectral, Terrain.Bridge, 1, 50);
            Set(MoveType.Spectral, Terrain.Village, 1, 50);
            Set(MoveType.Spectral, Terrain.Castle, 1, 50);
            Set(MoveType.Spectral, Terrain.Ruins, 1, 50);
            Set(MoveType.Spectral, Terrain.Cave, 1, 60);
            Set(MoveType.Spectral, Terrain.Keep, Get(MoveType.Spectral, Terrain.Castle).MoveCost, Get(MoveType.Spectral, Terrain.Castle).Defense);
        }

        private static void Set(MoveType m, Terrain t, int cost, int def) =>
            Table[(m, t)] = new TerrainStats(cost, def);

        public static TerrainStats Get(MoveType m, Terrain t) => Table[(m, t)];

        public static bool IsVillage(Terrain t) => t == Terrain.Village;
        public static bool IsCastle(Terrain t) => t == Terrain.Castle || t == Terrain.Keep;

        /// <summary>Úprava dohledu (zatím jen informace v rozhraní).</summary>
        public static int Vision(Terrain t)
        {
            switch (t)
            {
                case Terrain.Pine: return -1;
                case Terrain.Forest: return -1;
                case Terrain.Hills: return 1;
                case Terrain.Mountains: return 2;
                case Terrain.Cave: return -1;
                default: return 0;
            }
        }

        /// <summary>Pole, kde se jednotka může skrýt (hluboký les, ruiny). Zatím jen informace.</summary>
        public static bool Conceals(Terrain t) => t == Terrain.Forest || t == Terrain.Ruins;

        public static string DisplayName(Terrain t)
        {
            switch (t)
            {
                case Terrain.Meadow: return "Louka";
                case Terrain.Steppe: return "Step";
                case Terrain.Road: return "Cesta";
                case Terrain.Woods: return "Listnatý les";
                case Terrain.Pine: return "Jehličnatý les";
                case Terrain.Forest: return "Hluboký les";
                case Terrain.Hills: return "Kopce";
                case Terrain.Mountains: return "Hory";
                case Terrain.Swamp: return "Bažina";
                case Terrain.Shallow: return "Mělká řeka";
                case Terrain.Ford: return "Brod";
                case Terrain.Deep: return "Hluboká řeka";
                case Terrain.Bridge: return "Most";
                case Terrain.Village: return "Vesnice";
                case Terrain.Castle: return "Hrad";
                case Terrain.Ruins: return "Ruiny";
                case Terrain.Cave: return "Jeskyně";
                case Terrain.Keep: return "Velitelské pole";
                default: return t.ToString();
            }
        }
    }
}
