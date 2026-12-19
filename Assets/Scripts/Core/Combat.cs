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

    /// <summary>Spočítané parametry souboje (zbraně, zásahy, zranění, pořadí).</summary>
    public struct CombatSetup
    {
        public AttackDef AttackerWeapon, DefenderWeapon;
        public int AttackerDamage, DefenderDamage;   // zranění za zásah
        public int AttackerHit, DefenderHit;         // šance zásahu v %
        public bool DefenderFirst;                   // obránce má první úder
    }

    public static class Combat
    {
        public static int HitChance(GameState state, Unit target)
        {
            int def = TerrainRules.Get(target.Type.MoveType, state.Map[target.Position]).Defense;
            return 100 - def;
        }

        /// <summary>+25 % zranění, když u jednotky stojí spojenecký vůdce vyšší úrovně.</summary>
        public static bool HasLeadershipBonus(GameState state, Unit u)
        {
            foreach (var n in u.Position.Neighbors())
            {
                var ally = state.UnitAt(n);
                if (ally != null && ally != u && ally.Side == u.Side && ally.Type.Has(Ability.Leadership) &&
                    ally.Type.Level > u.Type.Level) return true;
            }
            return false;
        }

        public static int DamagePerHit(GameState state, AttackDef weapon, Unit striker, Unit target, bool charge)
        {
            double dmg = weapon.Damage;
            if (state != null && HasLeadershipBonus(state, striker)) dmg *= 1.25;
            if (charge) dmg *= 2;
            int res = target.Type.Resistance(weapon.Type);
            dmg = dmg * (100 - res) / 100.0;
            return Math.Max(1, (int)Math.Round(dmg, MidpointRounding.AwayFromZero));
        }

        /// <summary>Obránce odpoví zbraní stejného dosahu s největším očekávaným zraněním.</summary>
        public static AttackDef ChooseDefenderWeapon(GameState state, Unit defender, Unit attacker, AttackDef attackerWeapon)
        {
            AttackDef best = null;
            float bestValue = -1;
            bool charge = attackerWeapon.Has(WeaponSpecial.Charge);
            foreach (var w in defender.Type.Attacks)
            {
                if (w.Range != attackerWeapon.Range) continue;
                float value = DamagePerHit(state, w, defender, attacker, charge) * w.Strikes * HitChance(state, attacker) / 100f;
                if (value > bestValue) { bestValue = value; best = w; }
            }
            return best;
        }

        public static CombatSetup Setup(GameState state, Unit attacker, Unit defender, int attackIndex)
        {
            var aw = attacker.Type.Attacks[attackIndex];
            var dw = ChooseDefenderWeapon(state, defender, attacker, aw);
            bool charge = aw.Has(WeaponSpecial.Charge);
            var s = new CombatSetup
            {
                AttackerWeapon = aw,
                DefenderWeapon = dw,
                AttackerDamage = DamagePerHit(state, aw, attacker, defender, charge),
                DefenderDamage = dw != null ? DamagePerHit(state, dw, defender, attacker, charge) : 0,
                AttackerHit = HitChance(state, defender),
                DefenderHit = HitChance(state, attacker),
                DefenderFirst = dw != null && dw.Has(WeaponSpecial.FirstStrike) && !aw.Has(WeaponSpecial.FirstStrike)
            };
            if (aw.Has(WeaponSpecial.Marksman)) s.AttackerHit = Math.Max(s.AttackerHit, 60);
            return s;
        }

        /// <summary>
        /// Odehraje údery. Vrací seznam úderů; HP se mění přes předané reference.
        /// Sdílí to skutečný souboj i simulace pro náhled a AI.
        /// </summary>
        private static void Simulate(CombatSetup s, ref int aHp, ref int dHp, Random rng, List<Strike> log)
        {
            int aLeft = s.AttackerWeapon.Strikes, dLeft = s.DefenderWeapon?.Strikes ?? 0;
            while ((aLeft > 0 || dLeft > 0) && aHp > 0 && dHp > 0)
            {
                for (int turn = 0; turn < 2 && aHp > 0 && dHp > 0; turn++)
                {
                    bool attackerTurn = (turn == 0) != s.DefenderFirst;
                    if (attackerTurn && aLeft > 0)
                    {
                        aLeft--;
                        bool hit = rng.Next(100) < s.AttackerHit;
                        int dmg = hit ? Math.Min(s.AttackerDamage, dHp) : 0;
                        dHp -= dmg;
                        log?.Add(new Strike { ByAttacker = true, Hit = hit, Damage = dmg, Killed = dHp <= 0 });
                    }
                    else if (!attackerTurn && dLeft > 0)
                    {
                        dLeft--;
                        bool hit = rng.Next(100) < s.DefenderHit;
                        int dmg = hit ? Math.Min(s.DefenderDamage, aHp) : 0;
                        aHp -= dmg;
                        log?.Add(new Strike { ByAttacker = false, Hit = hit, Damage = dmg, Killed = aHp <= 0 });
                    }
                }
            }
        }

        public static CombatResult Resolve(GameState state, Unit attacker, Unit defender, int attackIndex, Random rng)
        {
            var s = Setup(state, attacker, defender, attackIndex);
            var result = new CombatResult
            {
                Attacker = attacker, Defender = defender, AttackerWeapon = s.AttackerWeapon, DefenderWeapon = s.DefenderWeapon
            };
            int aHp = attacker.Hp, dHp = defender.Hp;
            Simulate(s, ref aHp, ref dHp, rng, result.Strikes);
            attacker.Hp = aHp;
            defender.Hp = dHp;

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

        /// <summary>Odhad výsledku bez změny stavu (Monte Carlo na kopiích HP).</summary>
        public static CombatPreview Preview(GameState state, Unit attacker, Unit defender, int attackIndex,
                                           HexCoord? attackerPos = null, int samples = 400)
        {
            var originalPos = attacker.Position;
            if (attackerPos.HasValue) attacker.Position = attackerPos.Value;
            try
            {
                var s = Setup(state, attacker, defender, attackIndex);
                var p = new CombatPreview
                {
                    AttackerWeapon = s.AttackerWeapon,
                    DefenderWeapon = s.DefenderWeapon,
                    AttackerDamagePerHit = s.AttackerDamage,
                    DefenderDamagePerHit = s.DefenderDamage,
                    AttackerHitChance = s.AttackerHit,
                    DefenderHitChance = s.DefenderHit,
                };

                var rng = new Random(attacker.Id * 7919 + defender.Id * 104729 + attackIndex);
                long aHpSum = 0, dHpSum = 0;
                int aDeaths = 0, dDeaths = 0;
                for (int i = 0; i < samples; i++)
                {
                    int aHp = attacker.Hp, dHp = defender.Hp;
                    Simulate(s, ref aHp, ref dHp, rng, null);
                    aHpSum += aHp; dHpSum += dHp;
                    if (aHp <= 0) aDeaths++;
                    if (dHp <= 0) dDeaths++;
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
