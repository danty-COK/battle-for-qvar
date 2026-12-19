using System;
using System.Collections.Generic;
using System.Linq;

namespace Qvar.Core
{
    public class Side
    {
        public int Index;
        public string Name;
        public bool IsAi;
        public string FactionId;
        public int Gold = 60;
        public Faction Faction => UnitDatabase.GetFaction(FactionId);
        public bool Defeated;
    }

    public enum GameOutcome { InProgress, Victory, Defeat }

    /// <summary>
    /// Celý stav hry bez závislosti na Unity: mapa, strany, jednotky, tahy.
    /// Unity vrstva jen čte stav a volá akce (MoveUnit, Attack, EndTurn).
    /// </summary>
    public class GameState
    {
        public const int BaseIncome = 2;
        public const int VillageIncome = 2;
        public const int VillageHeal = 8;
        public const int RestHeal = 2;
        public const int TurnLimit = 30;

        public readonly GameMap Map;
        public readonly List<Side> Sides = new List<Side>();
        public readonly List<Unit> Units = new List<Unit>();
        public readonly Random Rng;

        public string ScenarioName = "";
        public int Turn { get; private set; } = 1;
        public int CurrentSide { get; private set; }
        public GameOutcome Outcome { get; private set; } = GameOutcome.InProgress;

        public event Action<string> Log;

        public GameState(GameMap map, int seed)
        {
            Map = map;
            Rng = new Random(seed);
        }

        public Side AddSide(string name, bool isAi, string factionId = null)
        {
            var s = new Side { Index = Sides.Count, Name = name, IsAi = isAi, FactionId = factionId };
            Sides.Add(s);
            return s;
        }

        public void AddUnit(Unit u) => Units.Add(u);

        public void StartGame()
        {
            CurrentSide = 0;
            BeginSideTurn(healAndIncome: false);
        }

        public Side Current => Sides[CurrentSide];

        public Unit UnitAt(HexCoord h) => Units.FirstOrDefault(u => u.IsAlive && u.Position == h);

        public IEnumerable<Unit> UnitsOf(int side) => Units.Where(u => u.IsAlive && u.Side == side);

        public int Income(int side) => BaseIncome + VillageIncome * Map.VillageCount(side) - Upkeep(side);

        /// <summary>Údržba: součet úrovní (vůdce neplatí), každá vesnice pokryje 1.</summary>
        public int Upkeep(int side)
        {
            int levels = UnitsOf(side).Where(u => !u.IsLeader).Sum(u => u.Type.Level);
            return Math.Max(0, levels - Map.VillageCount(side));
        }

        public bool IsEnemy(Unit a, Unit b) => a.Side != b.Side;

        // ------------------------------------------------------------------ pohyb

        public bool IsInEnemyZoc(HexCoord h, int side)
        {
            foreach (var n in h.Neighbors())
            {
                var u = UnitAt(n);
                if (u != null && u.Side != side && u.Type.Level > 0) return true;
            }
            return false;
        }

        public Dictionary<HexCoord, Pathfinder.Node> Reachable(Unit u) => Pathfinder.Reachable(this, u);

        public void Emit(string msg) => Log?.Invoke(msg);

        /// <summary>Přesune jednotku. Vrací cestu (včetně startu), nebo null, když tah není možný.</summary>
        public List<HexCoord> MoveUnit(Unit u, HexCoord target)
        {
            if (Outcome != GameOutcome.InProgress || u.Side != CurrentSide || !u.IsAlive) return null;
            if (target == u.Position) return null;
            var reach = Reachable(u);
            if (!reach.TryGetValue(target, out var node) || UnitAt(target) != null) return null;

            var path = Pathfinder.BuildPath(reach, target);
            u.Position = target;
            u.MovesLeft = Math.Max(0, u.MovesLeft - node.Cost);
            u.Rested = false;
            if (!u.Type.Has(Ability.Skirmisher) && IsInEnemyZoc(target, u.Side)) u.MovesLeft = 0;

            if (TerrainRules.IsVillage(Map[target]) && Map.VillageOwner(target) != u.Side)
            {
                Map.SetVillageOwner(target, u.Side);
                u.MovesLeft = 0; // zabrání vesnice ukončí pohyb
                Emit($"{u.Name} zabral vesnici.");
            }
            return path;
        }


        // ------------------------------------------------------------------ najímání

        public Unit Leader(int side) => UnitsOf(side).FirstOrDefault(u => u.IsLeader);

        /// <summary>Hrad propojený s pevností, na které stojí vůdce (prázdný seznam = nelze najímat).</summary>
        public List<HexCoord> CastleArea(int side)
        {
            var area = new List<HexCoord>();
            var leader = Leader(side);
            if (leader == null || Map[leader.Position] != Terrain.Keep) return area;
            // na Černé vodě patří každá základna jen k sobě: pole jiné základny (jiný prefix art) nepřidávej
            string baseId = BaseOf(leader.Position);
            var open = new Queue<HexCoord>();
            open.Enqueue(leader.Position);
            area.Add(leader.Position);
            while (open.Count > 0)
            {
                var cur = open.Dequeue();
                foreach (var n in cur.Neighbors())
                {
                    if (!Map.InBounds(n) || area.Contains(n)) continue;
                    var t = Map[n];
                    if (!TerrainRules.IsCastle(t) || BaseOf(n) != baseId) continue;
                    area.Add(n);
                    open.Enqueue(n);
                }
            }
            return area;
        }

        private string BaseOf(HexCoord h)
        {
            var art = Map.Art(h);
            int i = art?.IndexOf('_') ?? -1;
            return i > 0 ? art.Substring(0, i) : null;
        }

        public List<HexCoord> FreeRecruitHexes(int side) =>
            CastleArea(side).Where(h => UnitAt(h) == null && Map[h] != Terrain.Keep && Map.AllowsRecruit(h)).ToList();

        public bool CanRecruit(int side, string typeId)
        {
            if (Outcome != GameOutcome.InProgress || side != CurrentSide) return false;
            var s = Sides[side];
            if (s.FactionId == null || !s.Faction.Recruits.Contains(typeId)) return false;
            return s.Gold >= UnitDatabase.Get(typeId).Cost && FreeRecruitHexes(side).Count > 0;
        }

        /// <summary>Najme jednotku na zadaný (nebo první volný) hex hradu. Najatá jednotka táhne až příští kolo.</summary>
        public Unit Recruit(int side, string typeId, HexCoord? hex = null)
        {
            if (!CanRecruit(side, typeId)) return null;
            var free = FreeRecruitHexes(side);
            var target = hex.HasValue && free.Contains(hex.Value) ? hex.Value : free[0];
            var type = UnitDatabase.Get(typeId);
            Sides[side].Gold -= type.Cost;
            var u = new Unit(type, side, target) { MovesLeft = 0, HasAttacked = true, Rested = false };
            AddUnit(u);
            Emit($"{Sides[side].Name} najímá: {type.Name}.");
            return u;
        }

        // ------------------------------------------------------------------ souboj

        public bool CanAttack(Unit attacker, Unit defender)
        {
            return Outcome == GameOutcome.InProgress && attacker.Side == CurrentSide && attacker.IsAlive &&
                   defender.IsAlive && !attacker.HasAttacked && IsEnemy(attacker, defender) &&
                   attacker.Position.IsAdjacentTo(defender.Position);
        }

        public CombatResult Attack(Unit attacker, Unit defender, int attackIndex)
        {
            if (!CanAttack(attacker, defender)) return null;
            var result = Combat.Resolve(this, attacker, defender, attackIndex, Rng);
            attacker.HasAttacked = true;
            attacker.MovesLeft = 0;
            attacker.Rested = false;
            defender.Rested = false;

            Emit(result.Describe());
            if (!defender.IsAlive) OnUnitKilled(defender);
            if (!attacker.IsAlive) OnUnitKilled(attacker);
            CheckOutcome();
            return result;
        }

        private void OnUnitKilled(Unit u)
        {
            Emit($"{u.Name} padl.");
        }

        private void CheckOutcome()
        {
            foreach (var s in Sides)
            {
                bool hasUnits = UnitsOf(s.Index).Any();
                bool leaderAlive = !Units.Any(u => u.Side == s.Index && u.IsLeader) ||
                                   UnitsOf(s.Index).Any(u => u.IsLeader);
                s.Defeated = !hasUnits || !leaderAlive;
            }

            if (Sides[0].Defeated) Outcome = GameOutcome.Defeat;
            else if (Sides.Skip(1).All(s => s.Defeated)) Outcome = GameOutcome.Victory;
        }

        // ------------------------------------------------------------------ tahy

        public void EndTurn()
        {
            if (Outcome != GameOutcome.InProgress) return;

            // jednotky, které se tento tah nehnuly ani nebojovaly, odpočívají
            foreach (var u in UnitsOf(CurrentSide))
                if (u.MovesLeft == u.Type.Moves && !u.HasAttacked) u.Rested = true;

            do
            {
                CurrentSide++;
                if (CurrentSide >= Sides.Count)
                {
                    CurrentSide = 0;
                    Turn++;
                    if (Turn > TurnLimit)
                    {
                        Outcome = GameOutcome.Defeat;
                        Emit("Došel čas. Prohra.");
                        return;
                    }
                }
            } while (Sides[CurrentSide].Defeated);

            BeginSideTurn(healAndIncome: true);
        }

        private void BeginSideTurn(bool healAndIncome)
        {
            var side = Current;
            if (healAndIncome)
            {
                side.Gold += Income(side.Index);
                foreach (var u in UnitsOf(side.Index))
                {
                    int heal = 0;
                    if (TerrainRules.IsVillage(Map[u.Position]) || u.Type.Has(Ability.Regenerates)) heal = VillageHeal;
                    if (u.Rested) heal += RestHeal;
                    if (heal > 0 && u.Hp < u.Type.MaxHp)
                    {
                        int before = u.Hp;
                        u.Hp = Math.Min(u.Type.MaxHp, u.Hp + heal);
                        Emit($"{u.Name} se vyléčil o {u.Hp - before} HP.");
                    }
                }
            }

            foreach (var u in UnitsOf(side.Index))
            {
                u.MovesLeft = u.Type.Moves;
                u.HasAttacked = false;
            }
            Emit($"Kolo {Turn}: na tahu {side.Name}.");
        }
    }
}
