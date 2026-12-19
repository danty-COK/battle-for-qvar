using System.Collections.Generic;

namespace Qvar.Core
{
    public enum Terrain
    {
        Grass,
        Road,
        Forest,
        Hills,
        Mountains,
        Swamp,
        ShallowWater,
        DeepWater,
        Village,
        Castle,
        Keep
    }

    public enum MoveType
    {
        Foot,      // běžná pěchota
        Mounted,   // jezdectvo
        Light,     // zvědové a lehká pěchota
        Beast,     // zmutovaná zvířata: doma v lese a kopcích
        Flyer,     // letci: všude pohyb 1
        Large,     // velké bytosti (troll): dobře v kopcích, špatná obrana
        Spectral   // přízračný pohyb (polednice, morana): všude 1, obrana 50 %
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

        static TerrainRules()
        {
            const int X = TerrainStats.Impassable;

            // Pěchota
            Set(MoveType.Foot, Terrain.Grass, 1, 40);
            Set(MoveType.Foot, Terrain.Road, 1, 40);
            Set(MoveType.Foot, Terrain.Forest, 2, 50);
            Set(MoveType.Foot, Terrain.Hills, 2, 50);
            Set(MoveType.Foot, Terrain.Mountains, 3, 60);
            Set(MoveType.Foot, Terrain.Swamp, 3, 20);
            Set(MoveType.Foot, Terrain.ShallowWater, 3, 20);
            Set(MoveType.Foot, Terrain.DeepWater, X, 0);
            Set(MoveType.Foot, Terrain.Village, 1, 60);
            Set(MoveType.Foot, Terrain.Castle, 1, 60);
            Set(MoveType.Foot, Terrain.Keep, 1, 60);

            // Jezdectvo: rychlé na rovině, špatné v lese, hory neprojde
            Set(MoveType.Mounted, Terrain.Grass, 1, 40);
            Set(MoveType.Mounted, Terrain.Road, 1, 40);
            Set(MoveType.Mounted, Terrain.Forest, 3, 30);
            Set(MoveType.Mounted, Terrain.Hills, 2, 40);
            Set(MoveType.Mounted, Terrain.Mountains, X, 0);
            Set(MoveType.Mounted, Terrain.Swamp, 4, 20);
            Set(MoveType.Mounted, Terrain.ShallowWater, 4, 20);
            Set(MoveType.Mounted, Terrain.DeepWater, X, 0);
            Set(MoveType.Mounted, Terrain.Village, 1, 40);
            Set(MoveType.Mounted, Terrain.Castle, 1, 40);
            Set(MoveType.Mounted, Terrain.Keep, 1, 40);

            // Lehcí: lepší obrana v nerovném terénu
            Set(MoveType.Light, Terrain.Grass, 1, 40);
            Set(MoveType.Light, Terrain.Road, 1, 40);
            Set(MoveType.Light, Terrain.Forest, 2, 60);
            Set(MoveType.Light, Terrain.Hills, 2, 60);
            Set(MoveType.Light, Terrain.Mountains, 3, 70);
            Set(MoveType.Light, Terrain.Swamp, 2, 30);
            Set(MoveType.Light, Terrain.ShallowWater, 3, 20);
            Set(MoveType.Light, Terrain.DeepWater, X, 0);
            Set(MoveType.Light, Terrain.Village, 1, 60);
            Set(MoveType.Light, Terrain.Castle, 1, 60);
            Set(MoveType.Light, Terrain.Keep, 1, 60);
            // Zvířata
            Set(MoveType.Beast, Terrain.Grass, 1, 40);
            Set(MoveType.Beast, Terrain.Road, 1, 40);
            Set(MoveType.Beast, Terrain.Forest, 1, 60);
            Set(MoveType.Beast, Terrain.Hills, 1, 50);
            Set(MoveType.Beast, Terrain.Mountains, 2, 60);
            Set(MoveType.Beast, Terrain.Swamp, 2, 30);
            Set(MoveType.Beast, Terrain.ShallowWater, 3, 20);
            Set(MoveType.Beast, Terrain.DeepWater, X, 0);
            Set(MoveType.Beast, Terrain.Village, 1, 50);
            Set(MoveType.Beast, Terrain.Castle, 1, 50);
            Set(MoveType.Beast, Terrain.Keep, 1, 50);

            // Letci
            foreach (Terrain t in System.Enum.GetValues(typeof(Terrain)))
                Set(MoveType.Flyer, t, 1, 50);
            Set(MoveType.Flyer, Terrain.Mountains, 1, 60);
            Set(MoveType.Flyer, Terrain.Forest, 1, 40);

            // Velké bytosti
            Set(MoveType.Large, Terrain.Grass, 1, 30);
            Set(MoveType.Large, Terrain.Road, 1, 30);
            Set(MoveType.Large, Terrain.Forest, 2, 40);
            Set(MoveType.Large, Terrain.Hills, 1, 50);
            Set(MoveType.Large, Terrain.Mountains, 2, 60);
            Set(MoveType.Large, Terrain.Swamp, 2, 20);
            Set(MoveType.Large, Terrain.ShallowWater, 2, 20);
            Set(MoveType.Large, Terrain.DeepWater, X, 0);
            Set(MoveType.Large, Terrain.Village, 1, 40);
            Set(MoveType.Large, Terrain.Castle, 1, 40);
            Set(MoveType.Large, Terrain.Keep, 1, 40);

            // Přízraky
            foreach (Terrain t in System.Enum.GetValues(typeof(Terrain)))
                Set(MoveType.Spectral, t, 1, 50);
            Set(MoveType.Spectral, Terrain.DeepWater, 2, 50);
        }

        private static void Set(MoveType m, Terrain t, int cost, int def) =>
            Table[(m, t)] = new TerrainStats(cost, def);

        public static TerrainStats Get(MoveType m, Terrain t) => Table[(m, t)];

        public static bool IsVillage(Terrain t) => t == Terrain.Village;

        public static string DisplayName(Terrain t)
        {
            switch (t)
            {
                case Terrain.Grass: return "Louka";
                case Terrain.Road: return "Cesta";
                case Terrain.Forest: return "Les";
                case Terrain.Hills: return "Kopce";
                case Terrain.Mountains: return "Hory";
                case Terrain.Swamp: return "Bažina";
                case Terrain.ShallowWater: return "Brod";
                case Terrain.DeepWater: return "Hluboká voda";
                case Terrain.Village: return "Vesnice";
                case Terrain.Castle: return "Hrad";
                case Terrain.Keep: return "Pevnost";
                default: return t.ToString();
            }
        }
    }
}
