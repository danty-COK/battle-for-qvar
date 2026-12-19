using System;
using System.Collections.Generic;
using System.Linq;

namespace Qvar.Core
{
    /// <summary>Jedna akce AI: přesun (může být nulový) a volitelně útok.</summary>
    public class AiAction
    {
        public Unit Unit;
        public HexCoord MoveTo;
        public Unit Target;       // null = jen přesun
        public Unit Recruited;    // AI právě najala tuto jednotku (žádný přesun ani útok)
        public int WeaponIndex;
        public float Score;
    }

    /// <summary>
    /// Jednoduchá AI pro prototyp. Pro každou jednotku zváží všechny útoky ze všech
    /// dosažitelných hexů; když se žádný nevyplatí, jde zabírat vesnice nebo k nepříteli.
    /// Vůdce zůstává v pevnosti, dokud ho někdo neohrožuje.
    /// </summary>
    public class SimpleAI
    {
        private readonly GameState _state;
        private readonly int _side;

        public SimpleAI(GameState state, int side)
        {
            _state = state;
            _side = side;
        }

        /// <summary>Vrátí další akci, nebo null, když už nemá co dělat (pak se ukončí tah).</summary>
        public AiAction NextAction()
        {
            if (_state.Outcome != GameOutcome.InProgress || _state.CurrentSide != _side) return null;

            var recruited = TryRecruit();
            if (recruited != null) return new AiAction { Unit = recruited, MoveTo = recruited.Position, Recruited = recruited };

            AiAction best = null;
            foreach (var u in _state.UnitsOf(_side).ToList())
            {
                if (u.HasAttacked) continue;
                var a = BestAttack(u);
                if (a != null && (best == null || a.Score > best.Score)) best = a;
            }
            if (best != null && best.Score > 0f) return best;

            // žádný výhodný útok: posun jednotky, která se ještě může hýbat
            foreach (var u in _state.UnitsOf(_side).Where(u => u.MovesLeft > 0).OrderBy(u => u.IsLeader ? 1 : 0))
            {
                var move = BestMove(u);
                if (move != null) return move;
                u.MovesLeft = 0; // nemá kam smysluplně jít
            }
            return null;
        }

        /// <summary>Provede akci na stavu hry (pro testy a automatickou hru bez animací).</summary>
        public CombatResult Execute(AiAction a)
        {
            if (a.Recruited != null) return null;
            if (a.MoveTo != a.Unit.Position) _state.MoveUnit(a.Unit, a.MoveTo);
            if (a.Target != null && a.Target.IsAlive && a.Unit.IsAlive) return _state.Attack(a.Unit, a.Target, a.WeaponIndex);
            return null;
        }

        /// <summary>Najme jednotku, které má nejméně (aby armáda byla pestrá), dokud je zlato a místo v hradu.</summary>
        private Unit TryRecruit()
        {
            var side = _state.Sides[_side];
            if (side.FactionId == null) return null;
            var affordable = side.Faction.Recruits.Where(id => _state.CanRecruit(_side, id)).ToList();
            if (affordable.Count == 0) return null;
            var counts = affordable.ToDictionary(id => id, id => _state.UnitsOf(_side).Count(u => u.Type.Id == id));
            int min = counts.Values.Min();
            var pick = affordable.Where(id => counts[id] == min).ToList();
            var choice = pick[_state.Rng.Next(pick.Count)];
            // hex hradu nejblíž k nepříteli
            var enemy = _state.Units.Where(e => e.IsAlive && e.Side != _side).Select(e => e.Position).ToList();
            var hex = _state.FreeRecruitHexes(_side)
                .OrderBy(h => enemy.Count == 0 ? 0 : enemy.Min(e => e.DistanceTo(h))).First();
            return _state.Recruit(_side, choice, hex);
        }

        private AiAction BestAttack(Unit u)
        {
            var reach = _state.Reachable(u);
            var enemies = _state.Units.Where(e => e.IsAlive && e.Side != _side).ToList();
            AiAction best = null;

            foreach (var enemy in enemies)
            {
                foreach (var hex in enemy.Position.Neighbors())
                {
                    if (!reach.ContainsKey(hex)) continue;
                    var occupant = _state.UnitAt(hex);
                    if (occupant != null && occupant != u) continue;
                    if (u.IsLeader && !IsSafeForLeader(u, hex)) continue;

                    int weapon = Combat.BestWeapon(_state, u, enemy, hex);
                    var p = Combat.Preview(_state, u, enemy, weapon, hex, 200);

                    float dealt = enemy.Hp - p.ExpectedDefenderHp;
                    float taken = u.Hp - p.ExpectedAttackerHp;
                    float score = dealt * (enemy.Type.Cost / 15f)
                                  - taken * (u.Type.Cost / 15f) * (u.IsLeader ? 2.5f : 0.8f)
                                  + p.DefenderDeathChance * (enemy.IsLeader ? 80f : 25f)
                                  - p.AttackerDeathChance * (u.IsLeader ? 200f : 30f);
                    score += TerrainRules.Get(u.Type.MoveType, _state.Map[hex]).Defense * 0.1f;

                    if (best == null || score > best.Score)
                        best = new AiAction { Unit = u, MoveTo = hex, Target = enemy, WeaponIndex = weapon, Score = score };
                }
            }
            return best;
        }

        private bool IsSafeForLeader(Unit leader, HexCoord hex)
        {
            // vůdce útočí jen kolem své pevnosti a jen když je zdravý
            return leader.Hp > leader.Type.MaxHp / 2 && hex.DistanceTo(leader.Position) <= 2;
        }

        private AiAction BestMove(Unit u)
        {
            var reach = _state.Reachable(u);
            var goal = ChooseGoal(u);
            if (goal == null) return null;

            HexCoord bestHex = u.Position;
            float bestScore = Score(u, u.Position, goal.Value);
            foreach (var kv in reach)
            {
                if (_state.UnitAt(kv.Key) != null) continue;
                float s = Score(u, kv.Key, goal.Value);
                if (s > bestScore) { bestScore = s; bestHex = kv.Key; }
            }
            if (bestHex == u.Position) return null;
            return new AiAction { Unit = u, MoveTo = bestHex, Score = 0 };
        }

        private float Score(Unit u, HexCoord hex, HexCoord goal)
        {
            float s = -hex.DistanceTo(goal) * 10f;
            s += TerrainRules.Get(u.Type.MoveType, _state.Map[hex]).Defense * 0.05f;
            if (TerrainRules.IsVillage(_state.Map[hex]) && _state.Map.VillageOwner(hex) != _side) s += 15f;
            return s;
        }

        private HexCoord? ChooseGoal(Unit u)
        {
            if (u.IsLeader)
            {
                // vůdce se drží u pevnosti
                var keep = _state.Map.AllHexes().Where(h => _state.Map[h] == Terrain.Keep)
                    .OrderBy(h => h.DistanceTo(u.Position)).Cast<HexCoord?>().FirstOrDefault();
                return keep;
            }

            // zraněné jednotky se jdou léčit do vlastní vesnice
            if (u.Hp < u.Type.MaxHp * 0.4f)
            {
                var safe = _state.Map.Villages.Where(v => _state.UnitAt(v) == null || _state.UnitAt(v) == u)
                    .OrderBy(v => v.DistanceTo(u.Position)).Cast<HexCoord?>().FirstOrDefault();
                if (safe != null) return safe;
            }

            var candidates = new List<(HexCoord hex, float weight)>();
            foreach (var v in _state.Map.Villages)
                if (_state.Map.VillageOwner(v) != _side && _state.UnitAt(v) == null)
                    candidates.Add((v, v.DistanceTo(u.Position) * 1.0f));
            foreach (var e in _state.Units.Where(e => e.IsAlive && e.Side != _side))
                candidates.Add((e.Position, e.Position.DistanceTo(u.Position) * (e.IsLeader ? 0.9f : 1.3f)));

            if (candidates.Count == 0) return null;
            return candidates.OrderBy(c => c.weight).First().hex;
        }
    }
}
