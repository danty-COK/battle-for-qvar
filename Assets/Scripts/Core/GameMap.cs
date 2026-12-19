using System;
using System.Collections.Generic;

namespace Qvar.Core
{
    public class GameMap
    {
        public readonly int Width;
        public readonly int Height;
        private readonly Terrain[,] _terrain;
        /// <summary>Majitel vesnice: -1 = nikdo, jinak index strany.</summary>
        private readonly Dictionary<HexCoord, int> _villageOwner = new Dictionary<HexCoord, int>();

        public GameMap(int width, int height)
        {
            Width = width;
            Height = height;
            _terrain = new Terrain[width, height];
        }

        public bool InBounds(HexCoord h) => h.Col >= 0 && h.Row >= 0 && h.Col < Width && h.Row < Height;

        public Terrain this[HexCoord h]
        {
            get => _terrain[h.Col, h.Row];
            set
            {
                _terrain[h.Col, h.Row] = value;
                if (TerrainRules.IsVillage(value)) { if (!_villageOwner.ContainsKey(h)) _villageOwner[h] = -1; }
                else _villageOwner.Remove(h);
            }
        }

        public IEnumerable<HexCoord> AllHexes()
        {
            for (int r = 0; r < Height; r++)
                for (int c = 0; c < Width; c++)
                    yield return new HexCoord(c, r);
        }

        public IEnumerable<HexCoord> Villages => _villageOwner.Keys;

        public int VillageOwner(HexCoord h) => _villageOwner.TryGetValue(h, out int o) ? o : -1;

        public void SetVillageOwner(HexCoord h, int side)
        {
            if (_villageOwner.ContainsKey(h)) _villageOwner[h] = side;
        }

        public int VillageCount(int side)
        {
            int n = 0;
            foreach (var kv in _villageOwner) if (kv.Value == side) n++;
            return n;
        }

        /// <summary>
        /// Načte mapu z textu. Každý řádek = řádek hexů, znaky:
        /// . louka, = cesta, f les, h kopce, m hory, s bažina, w brod, W hluboká voda,
        /// v vesnice, c hrad, K pevnost.
        /// </summary>
        public static GameMap Parse(string[] rows)
        {
            int height = rows.Length;
            int width = rows[0].Length;
            var map = new GameMap(width, height);
            for (int r = 0; r < height; r++)
            {
                if (rows[r].Length != width) throw new ArgumentException($"Řádek {r} má jinou délku.");
                for (int c = 0; c < width; c++)
                    map[new HexCoord(c, r)] = FromChar(rows[r][c]);
            }
            return map;
        }

        private static Terrain FromChar(char ch)
        {
            switch (ch)
            {
                case '.': return Terrain.Grass;
                case '=': return Terrain.Road;
                case 'f': return Terrain.Forest;
                case 'h': return Terrain.Hills;
                case 'm': return Terrain.Mountains;
                case 's': return Terrain.Swamp;
                case 'w': return Terrain.ShallowWater;
                case 'W': return Terrain.DeepWater;
                case 'v': return Terrain.Village;
                case 'c': return Terrain.Castle;
                case 'K': return Terrain.Keep;
                default: throw new ArgumentException($"Neznámý znak terénu '{ch}'.");
            }
        }
    }

    /// <summary>Testovací scénář prototypu: hráč vlevo nahoře, AI vpravo dole.</summary>
    public static class PrototypeScenario
    {
        public static readonly string[] Map =
        {
            // 0123456789012345
              "mmhh..f..ff.hhmm",
              "mhcK.v.ff..f..hm",
              "h.cc..=====...hh",
              "..f..=.ff..v..f.",
              ".v..=..hh.f...v.",
              "ff..=.WWww.==...",
              "...==.wWW..f=.ff",
              ".v....hh..=..v..",
              "..f.v..ff=..f...",
              "hh...===...v.ccc",
              "mh..f..ff..f..Kh",
              "mmhh..f..f..hhmm",
        };

        private static readonly HexCoord[][] StartPositions =
        {
            new[] { new HexCoord(3, 1), new HexCoord(4, 2), new HexCoord(4, 3), new HexCoord(3, 3), new HexCoord(2, 3) },
            new[] { new HexCoord(14, 10), new HexCoord(13, 10), new HexCoord(12, 9), new HexCoord(13, 8), new HexCoord(15, 8) },
        };

        public static GameState Create(int seed, string playerFaction = "koruna", string aiFaction = "les")
        {
            var state = new GameState(GameMap.Parse(Map), seed);
            var factions = new[] { UnitDatabase.GetFaction(playerFaction), UnitDatabase.GetFaction(aiFaction) };
            for (int side = 0; side < 2; side++)
            {
                var f = factions[side];
                state.AddSide(f.Name, isAi: side == 1, factionId: f.Id);
                var pos = StartPositions[side];
                state.AddUnit(new Unit(UnitDatabase.Get(f.LeaderId), side, pos[0]) { IsLeader = true });
                for (int i = 0; i < f.StartingUnits.Count && i + 1 < pos.Length; i++)
                    state.AddUnit(new Unit(UnitDatabase.Get(f.StartingUnits[i]), side, pos[i + 1]));
            }
            state.StartGame();
            return state;
        }
    }
}
