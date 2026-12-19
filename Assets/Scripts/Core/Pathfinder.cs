using System.Collections.Generic;

namespace Qvar.Core
{
    public static class Pathfinder
    {
        public struct Node
        {
            public int Cost;          // spotřebované body pohybu
            public HexCoord From;     // předchozí hex na cestě
            public bool Stops;        // pohyb tu musí skončit (zóna kontroly)
        }

        /// <summary>
        /// Dijkstra přes hexy dosažitelné v tomto tahu. Vrací i hexy obsazené spojenci
        /// (lze jimi projít, ale ne na nich skončit); volajícímu stačí ověřit UnitAt.
        /// </summary>
        public static Dictionary<HexCoord, Node> Reachable(GameState state, Unit unit)
        {
            var result = new Dictionary<HexCoord, Node>();
            var start = unit.Position;
            result[start] = new Node { Cost = 0, From = start, Stops = false };
            if (unit.MovesLeft <= 0) return result;

            var open = new List<HexCoord> { start };
            while (open.Count > 0)
            {
                // malé mapy: lineární výběr minima stačí
                int best = 0;
                for (int i = 1; i < open.Count; i++)
                    if (result[open[i]].Cost < result[open[best]].Cost) best = i;
                var cur = open[best];
                open.RemoveAt(best);
                var curNode = result[cur];
                if (curNode.Stops) continue;

                foreach (var n in cur.Neighbors())
                {
                    if (!state.Map.InBounds(n)) continue;
                    var occupant = state.UnitAt(n);
                    if (occupant != null && occupant.Side != unit.Side) continue;

                    int step = TerrainRules.Get(unit.Type.MoveType, state.Map[n]).MoveCost;
                    if (step >= TerrainStats.Impassable) continue;
                    int cost = curNode.Cost + step;
                    if (cost > unit.MovesLeft) continue;

                    bool stops = !unit.Type.Has(Ability.Skirmisher) && state.IsInEnemyZoc(n, unit.Side);
                    if (result.TryGetValue(n, out var existing) && existing.Cost <= cost) continue;

                    result[n] = new Node { Cost = cost, From = cur, Stops = stops };
                    if (!open.Contains(n)) open.Add(n);
                }
            }
            return result;
        }

        public static List<HexCoord> BuildPath(Dictionary<HexCoord, Node> reach, HexCoord target)
        {
            var path = new List<HexCoord>();
            var cur = target;
            while (true)
            {
                path.Add(cur);
                var node = reach[cur];
                if (node.From == cur) break;
                cur = node.From;
            }
            path.Reverse();
            return path;
        }
    }
}
