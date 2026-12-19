using Qvar.Core;
using Terrain = Qvar.Core.Terrain;
using UnityEngine;

namespace Qvar.Game
{
    /// <summary>
    /// Převod mezi hexy a světovými souřadnicemi. Odpovídá assetům (art/README.md):
    /// hex 96×84 px, rozteč sloupců 72 px, řádků 84 px, liché sloupce o 42 px níž, 64 px = 1 jednotka.
    /// </summary>
    public static class HexLayout
    {
        public const float PixelsPerUnit = 64f;
        public const float ColStep = 72f / PixelsPerUnit;        // 1.125
        public const float RowStep = 84f / PixelsPerUnit;        // 1.3125
        public const float OddColOffset = 42f / PixelsPerUnit;   // 0.65625
        public const float UnitFootOffset = 10f / PixelsPerUnit; // jednotka stojí 10 px pod středem

        public static Vector3 HexToWorld(HexCoord h)
        {
            float x = h.Col * ColStep;
            float y = -(h.Row * RowStep + ((h.Col & 1) == 1 ? OddColOffset : 0f));
            return new Vector3(x, y, 0f);
        }

        public static Vector3 UnitPosition(HexCoord h) => HexToWorld(h) + new Vector3(0f, -UnitFootOffset, 0f);

        /// <summary>Najde hex, jehož střed je nejblíž bodu (mapy jsou malé, stačí projít všechny).</summary>
        public static bool WorldToHex(GameMap map, Vector3 world, out HexCoord result)
        {
            result = default;
            float best = float.MaxValue;
            foreach (var h in map.AllHexes())
            {
                float d = (HexToWorld(h) - world).sqrMagnitude;
                if (d < best) { best = d; result = h; }
            }
            // mimo mapu: dál než poloměr hexu
            return best <= (48f / PixelsPerUnit) * (48f / PixelsPerUnit);
        }

        public static Bounds MapBounds(GameMap map)
        {
            var min = HexToWorld(new HexCoord(0, 0));
            var max = HexToWorld(new HexCoord(map.Width - 1, map.Height - 1));
            var b = new Bounds((min + max) / 2f, Vector3.zero);
            b.Encapsulate(new Vector3(min.x - 0.75f, min.y + 0.66f));
            b.Encapsulate(new Vector3(max.x + 0.75f, max.y - 1.4f));
            return b;
        }

        /// <summary>Pořadí vykreslení jednotek: níž na obrazovce = vepředu.</summary>
        public static int SortingOrderForY(float y) => 100 + Mathf.RoundToInt(-y * 20f);
    }
}
