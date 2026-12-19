using System;
using System.Collections.Generic;
using System.Text;

namespace Qvar.Core
{
    public struct Strike
    {
        public bool ByAttacker;
        public bool Hit;
        public int Damage;
        public bool Killed;
    }

    public class CombatResult
    {
        public Unit Attacker;
        public Unit Defender;
        public AttackDef AttackerWeapon;
        public AttackDef DefenderWeapon;   // null = obránce nemůže odpovědět
        public readonly List<Strike> Strikes = new List<Strike>();

        public string Describe()
        {
            var sb = new StringBuilder();
            sb.Append($"{Attacker.Name} útočí ({AttackerWeapon.Name}) na {Defender.Name}");
            int dealt = 0, taken = 0;
            foreach (var s in Strikes)
            {
                if (!s.Hit) continue;
                if (s.ByAttacker) dealt += s.Damage; else taken += s.Damage;
            }
            sb.Append($": způsobil {dealt}, utržil {taken}.");
            return sb.ToString();
        }
    }

    /// <summary>Náhled souboje pro UI a AI (Monte Carlo odhad).</summary>
    public struct CombatPreview
    {
        public AttackDef AttackerWeapon;
        public AttackDef DefenderWeapon;
        public int AttackerDamagePerHit;
        public int DefenderDamagePerHit;
        public int AttackerHitChance;   // % šance, že útočník zasáhne
        public int DefenderHitChance;
        public float ExpectedAttackerHp;
        public float ExpectedDefenderHp;
        public float AttackerDeathChance;
        public float DefenderDeathChance;
    }

    public static class Combat
    {
        public static int HitChance(GameState state, Unit target)
        {
            int def = TerrainRules.Get(target.Type.MoveType, state.Map[target.Position]).Defense;
            return 100 - def;
        }

        public static int DamagePerHit(AttackDef weapon, Unit target)
        {
            int res = target.Type.Resistance(weapon.Type);
            int dmg = (int)Math.Round(weapon.Damage * (100 - res) / 100.0, MidpointRounding.AwayFromZero);
            return Math.Max(1, dmg);
        }

        /// <summary>Obránce odpoví zbraní stejného dosahu s největším očekávaným zraněním.</summary>
        public static AttackDef ChooseDefenderWeapon(GameState state, Unit defender, Unit attacker, AttackDef attackerWeapon)
        {
            AttackDef best = null;
            float bestValue = -1;
            foreach (var w in defender.Type.Attacks)
            {
                if (w.Range != attackerWeapon.Range) continue;
                float value = DamagePerHit(w, attacker) * w.Strikes * HitChance(state, attacker) / 100f;
                if (value > bestValue) { bestValue = value; best = w; }
            }
            return best;
        }

        public static CombatResult Resolve(GameState state, Unit attacker, Unit defender, int attackIndex, Random rng)
        {
            var aw = attacker.Type.Attacks[attackIndex];
            var dw = ChooseDefenderWeapon(state, defender, attacker, aw);
            var result = new CombatResult { Attacker = attacker, Defender = defender, AttackerWeapon = aw, DefenderWeapon = dw };

            int aHit = HitChance(state, defender), dHit = HitChance(state, attacker);
            int aDmg = DamagePerHit(aw, defender), dDmg = dw != null ? DamagePerHit(dw, attacker) : 0;
            int aLeft = aw.Strikes, dLeft = dw?.Strikes ?? 0;

            while ((aLeft > 0 || dLeft > 0) && attacker.IsAlive && defender.IsAlive)
            {
                if (aLeft > 0)
                {
                    aLeft--;
                    bool hit = rng.Next(100) < aHit;
                    int dmg = hit ? Math.Min(aDmg, defender.Hp) : 0;
                    defender.Hp -= dmg;
                    result.Strikes.Add(new Strike { ByAttacker = true, Hit = hit, Damage = dmg, Killed = !defender.IsAlive });
                    if (!defender.IsAlive) break;
                }
                if (dLeft > 0)
                {
                    dLeft--;
                    bool hit = rng.Next(100) < dHit;
                    int dmg = hit ? Math.Min(dDmg, attacker.Hp) : 0;
                    attacker.Hp -= dmg;
                    result.Strikes.Add(new Strike { ByAttacker = false, Hit = hit, Damage = dmg, Killed = !attacker.IsAlive });
                }
            }

            AwardXp(attacker, defender);
            AwardXp(defender, attacker);
            return result;
        }

        private static void AwardXp(Unit u, Unit enemy)
        {
            if (!u.IsAlive) return;
            if (!enemy.IsAlive) u.Xp += enemy.Type.Level == 0 ? 4 : 8 * enemy.Type.Level;
            else u.Xp += enemy.Type.Level;
            // Postup na vyšší úroveň přijde v další verzi; zatím jen vyléčení při plném XP.
            if (u.Xp >= u.Type.MaxXp)
            {
                u.Xp -= u.Type.MaxXp;
                u.Hp = u.Type.MaxHp;
            }
        }

        /// <summary>Odhad výsledku bez změny stavu (simuluje boj na kopiích HP).</summary>
        public static CombatPreview Preview(GameState state, Unit attacker, Unit defender, int attackIndex,
                                           HexCoord? attackerPos = null, int samples = 400)
        {
            var aw = attacker.Type.Attacks[attackIndex];
            var originalPos = attacker.Position;
            if (attackerPos.HasValue) attacker.Position = attackerPos.Value;
            try
            {
                var dw = ChooseDefenderWeapon(state, defender, attacker, aw);
                var p = new CombatPreview
                {
                    AttackerWeapon = aw,
                    DefenderWeapon = dw,
                    AttackerDamagePerHit = DamagePerHit(aw, defender),
                    DefenderDamagePerHit = dw != null ? DamagePerHit(dw, attacker) : 0,
                    AttackerHitChance = HitChance(state, defender),
                    DefenderHitChance = HitChance(state, attacker),
                };

                var rng = new Random(attacker.Id * 7919 + defender.Id * 104729 + attackIndex);
                long aHpSum = 0, dHpSum = 0;
                int aDeaths = 0, dDeaths = 0;
                for (int s = 0; s < samples; s++)
                {
                    int aHp = attacker.Hp, dHp = defender.Hp;
                    int aLeft = aw.Strikes, dLeft = dw?.Strikes ?? 0;
                    while ((aLeft > 0 || dLeft > 0) && aHp > 0 && dHp > 0)
                    {
                        if (aLeft > 0)
                        {
                            aLeft--;
                            if (rng.Next(100) < p.AttackerHitChance) dHp -= p.AttackerDamagePerHit;
                            if (dHp <= 0) break;
                        }
                        if (dLeft > 0)
                        {
                            dLeft--;
                            if (rng.Next(100) < p.DefenderHitChance) aHp -= p.DefenderDamagePerHit;
                        }
                    }
                    aHp = Math.Max(0, aHp); dHp = Math.Max(0, dHp);
                    aHpSum += aHp; dHpSum += dHp;
                    if (aHp == 0) aDeaths++;
                    if (dHp == 0) dDeaths++;
                }
                p.ExpectedAttackerHp = aHpSum / (float)samples;
                p.ExpectedDefenderHp = dHpSum / (float)samples;
                p.AttackerDeathChance = aDeaths / (float)samples;
                p.DefenderDeathChance = dDeaths / (float)samples;
                return p;
            }
            finally
            {
                attacker.Position = originalPos;
            }
        }

        /// <summary>Index zbraně s nejlepším očekávaným výsledkem (pro AI a výchozí volbu v UI).</summary>
        public static int BestWeapon(GameState state, Unit attacker, Unit defender, HexCoord? fromPos = null)
        {
            int best = 0;
            float bestScore = float.MinValue;
            for (int i = 0; i < attacker.Type.Attacks.Count; i++)
            {
                var p = Preview(state, attacker, defender, i, fromPos, 150);
                float score = (defender.Hp - p.ExpectedDefenderHp) - (attacker.Hp - p.ExpectedAttackerHp) * 0.8f
                              + p.DefenderDeathChance * 20f;
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }
    }
}
