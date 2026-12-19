using System;
using System.Collections.Generic;
using System.Linq;

namespace Qvar.Core
{
    public class GameMap
    {
        public readonly int Width;
        public readonly int Height;
        private readonly Terrain[,] _terrain;
        /// <summary>Majitel vesnice: -1 = nikdo, jinak index strany.</summary>
        private readonly Dictionary<HexCoord, int> _villageOwner = new Dictionary<HexCoord, int>();
        /// <summary>Vybraná kresba (varianta 0–3); -1 = podle pozice.</summary>
        private readonly Dictionary<HexCoord, int> _variant = new Dictionary<HexCoord, int>();
        /// <summary>Zvláštní kresba pole, např. "LA_keep_0" (budovy základen).</summary>
        private readonly Dictionary<HexCoord, string> _art = new Dictionary<HexCoord, string>();
        /// <summary>Pole hradu, na která nelze najímat (zdi, brány). Bez záznamu = lze.</summary>
        private readonly HashSet<HexCoord> _noRecruit = new HashSet<HexCoord>();

        public string Name = "";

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

        public int Variant(HexCoord h) => _variant.TryGetValue(h, out int v) ? v : -1;
        public string Art(HexCoord h) => _art.TryGetValue(h, out var a) ? a : null;
        public bool AllowsRecruit(HexCoord h) => TerrainRules.IsCastle(this[h]) && !_noRecruit.Contains(h);

        public void SetCellInfo(HexCoord h, int variant, string art, bool recruit)
        {
            if (variant >= 0) _variant[h] = variant;
            if (!string.IsNullOrEmpty(art)) _art[h] = art;
            if (recruit) _noRecruit.Remove(h); else _noRecruit.Add(h);
        }

        /// <summary>
        /// Načte mapu z textu. Každý řádek = řádek hexů, znaky:
        /// . louka, _ step, = cesta, t listnatý les, p jehličnatý les, f hluboký les, h kopce, m hory,
        /// s bažina, w mělká řeka, o brod, W hluboká řeka, # most, v vesnice, c hrad, K velitelské pole,
        /// r ruiny, C jeskyně.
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
                case '.': return Terrain.Meadow;
                case '_': return Terrain.Steppe;
                case '=': return Terrain.Road;
                case 't': return Terrain.Woods;
                case 'p': return Terrain.Pine;
                case 'f': return Terrain.Forest;
                case 'h': return Terrain.Hills;
                case 'm': return Terrain.Mountains;
                case 's': return Terrain.Swamp;
                case 'w': return Terrain.Shallow;
                case 'o': return Terrain.Ford;
                case 'W': return Terrain.Deep;
                case '#': return Terrain.Bridge;
                case 'v': return Terrain.Village;
                case 'c': return Terrain.Castle;
                case 'K': return Terrain.Keep;
                case 'r': return Terrain.Ruins;
                case 'C': return Terrain.Cave;
                default: throw new ArgumentException($"Neznámý znak terénu '{ch}'.");
            }
        }

        /// <summary>
        /// Načte mapu ve formátu qvar.json (Qvar-v6): width, height, cells[] s col, row, terrainId, variant
        /// a u základen base, role (keep/yard/gate/wall), art a recruit. Vrací i pozice velitelů (commanders).
        /// </summary>
        public static GameMap FromQvarJson(string json, out Dictionary<string, HexCoord> commanders)
        {
            var root = MiniJson.Obj(MiniJson.Parse(json));
            var map = new GameMap(MiniJson.Int(root, "width"), MiniJson.Int(root, "height"));
            foreach (var o in MiniJson.Arr(root["cells"]))
            {
                var c = MiniJson.Obj(o);
                var h = new HexCoord(MiniJson.Int(c, "col"), MiniJson.Int(c, "row"));
                string id = MiniJson.Str(c, "terrainId", "meadow");
                string role = MiniJson.Str(c, "role");
                if (!TerrainRules.ById.TryGetValue(id, out var t))
                    throw new ArgumentException($"Neznámý terén '{id}' na {h}.");
                if (t == Terrain.Castle && role == "keep") t = Terrain.Keep;
                map[h] = t;
                bool recruit = role == null || MiniJson.Bool(c, "recruit") || role == "keep";
                map.SetCellInfo(h, MiniJson.Int(c, "variant", -1), MiniJson.Str(c, "art"), recruit);
            }

            commanders = new Dictionary<string, HexCoord>();
            if (root.TryGetValue("commanders", out var cmd) && MiniJson.Obj(cmd) != null)
                foreach (var kv in MiniJson.Obj(cmd))
                {
                    var arr = MiniJson.Arr(kv.Value);
                    if (arr.Count == 2) commanders[kv.Key] = new HexCoord((int)(double)arr[0], (int)(double)arr[1]);
                }
            return map;
        }
    }

    /// <summary>Popis scénáře: mapa a startovní pozice obou stran (první = vůdce).</summary>
    public class ScenarioDef
    {
        public string Id;
        public string Name;
        public string Description;
        public GameMap Map;
        public HexCoord[][] StartPositions;
        /// <summary>Volitelně: vlastní armády (id jednotek) místo startovní armády frakce; první = vůdce.</summary>
        public string[][] Armies;
    }

    public static class Scenarios
    {
        public static readonly string[] ValleyMap =
        {
            // 0123456789012345
              "mmhh__p..tf.hhmm",
              "mhcK.v.tt..p.Chm",
              "h.cc..=====...hh",
              "..t..=.ff..v..p.",
              ".v..=..hh.r...v.",
              "tt..=.WWow.==...",
              "...==.w##..t=.ff",
              ".v....hh..=..v..",
              "..p.v..tf=..t._.",
              "hh...===...v.ccc",
              "mh..s..ff..t..Kh",
              "mmhh__s..f..hhmm",
        };

        public static ScenarioDef Valley() => new ScenarioDef
        {
            Id = "udoli",
            Name = "Zkušební údolí",
            Description = "Malá mapa 16×12 s pevnostmi v protilehlých rozích.",
            Map = GameMap.Parse(ValleyMap),
            StartPositions = new[]
            {
                new[] { new HexCoord(3, 1), new HexCoord(4, 2), new HexCoord(4, 3), new HexCoord(3, 3), new HexCoord(1, 3) },
                new[] { new HexCoord(14, 10), new HexCoord(13, 10), new HexCoord(12, 9), new HexCoord(13, 8), new HexCoord(15, 8) },
            }
        };

        /// <summary>
        /// Černá voda (Qvar-v6): řeka uprostřed s brodem, mostem a mělčinou, základny LA vlevo a KC vpravo.
        /// Rozestavení podle Zadani.md, kap. 6.
        /// </summary>
        public static ScenarioDef BlackWater(string qvarJson)
        {
            var map = GameMap.FromQvarJson(qvarJson, out var cmd);
            var la = cmd.TryGetValue("LA", out var l) ? l : new HexCoord(1, 5);
            var kc = cmd.TryGetValue("KC", out var k) ? k : new HexCoord(13, 5);
            return new ScenarioDef
            {
                Id = "cerna_voda",
                Name = "Černá voda",
                Description = "Řeka s brodem, mostem a jižní mělčinou. Dvě základny po sedmi polích, nábor jen na nádvořích.",
                Map = map,
                StartPositions = new[]
                {
                    new[] { la, new HexCoord(2, 4), new HexCoord(1, 6), new HexCoord(2, 5), new HexCoord(3, 4) },
                    new[] { kc, new HexCoord(12, 4), new HexCoord(13, 6), new HexCoord(12, 5), new HexCoord(11, 4) },
                }
            };
        }
    }

    /// <summary>Sestaví hru ze scénáře a zvolených frakcí.</summary>
    public static class PrototypeScenario
    {
        public static GameState Create(int seed, string playerFaction = "koruna", string aiFaction = "les",
                                       ScenarioDef scenario = null)
        {
            scenario = scenario ?? Scenarios.Valley();
            var state = new GameState(scenario.Map, seed) { ScenarioName = scenario.Name };
            var factions = new[] { UnitDatabase.GetFaction(playerFaction), UnitDatabase.GetFaction(aiFaction) };
            for (int side = 0; side < 2; side++)
            {
                var f = factions[side];
                state.AddSide(f.Name, isAi: side == 1, factionId: f.Id);
                var pos = scenario.StartPositions[side];
                var army = scenario.Armies?[side] ?? new[] { f.LeaderId }.Concat(f.StartingUnits).ToArray();
                for (int i = 0; i < army.Length && i < pos.Length; i++)
                {
                    if (state.UnitAt(pos[i]) != null || !scenario.Map.InBounds(pos[i])) continue;
                    state.AddUnit(new Unit(UnitDatabase.Get(army[i]), side, pos[i]) { IsLeader = i == 0 });
                }
            }
            state.StartGame();
            return state;
        }
    }
}
