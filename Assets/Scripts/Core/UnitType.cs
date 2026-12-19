using System.Collections.Generic;

namespace Qvar.Core
{
    public enum DamageType { Blade, Pierce, Impact }   // sečné, bodné, drtivé
    public enum AttackRange { Melee, Ranged }

    public class AttackDef
    {
        public string Name;
        public int Damage;
        public int Strikes;
        public AttackRange Range;
        public DamageType Type;

        public AttackDef(string name, int damage, int strikes, AttackRange range, DamageType type)
        {
            Name = name;
            Damage = damage;
            Strikes = strikes;
            Range = range;
            Type = type;
        }

        public override string ToString()
        {
            string r = Range == AttackRange.Melee ? "na blízko" : "na dálku";
            return $"{Name} {Damage}–{Strikes} ({r}, {DamageTypeName(Type)})";
        }

        public static string DamageTypeName(DamageType t)
        {
            switch (t)
            {
                case DamageType.Blade: return "sečné";
                case DamageType.Pierce: return "bodné";
                default: return "drtivé";
            }
        }
    }

    public class UnitType
    {
        public string Id;
        public string ArtId;       // složka spritů: Resources/Art/Units/<ArtId>/
        public string Name;
        public int Level;
        public int Cost;
        public int MaxHp;
        public int Moves;
        public int MaxXp;
        public MoveType MoveType;
        public List<AttackDef> Attacks = new List<AttackDef>();
        /// <summary>Odolnost v procentech (kladná = menší zranění).</summary>
        public Dictionary<DamageType, int> Resistances = new Dictionary<DamageType, int>
        {
            { DamageType.Blade, 0 }, { DamageType.Pierce, 0 }, { DamageType.Impact, 0 }
        };

        public int Resistance(DamageType t) => Resistances.TryGetValue(t, out int r) ? r : 0;
    }

    /// <summary>Definice jednotek pro prototyp. Později se přesune do datových souborů.</summary>
    public static class UnitDatabase
    {
        public static readonly Dictionary<string, UnitType> Types = new Dictionary<string, UnitType>();

        static UnitDatabase()
        {
            Add(new UnitType
            {
                Id = "pikenyr", ArtId = "pikenyr", Name = "Kopiník", Level = 1, Cost = 14, MaxHp = 36, Moves = 5, MaxXp = 40,
                MoveType = MoveType.Foot,
                Attacks = { new AttackDef("píka", 7, 3, AttackRange.Melee, DamageType.Pierce) },
                Resistances = { [DamageType.Blade] = 10, [DamageType.Pierce] = 20, [DamageType.Impact] = 0 }
            });
            Add(new UnitType
            {
                Id = "kusisnik", ArtId = "kusisnik", Name = "Kušiník", Level = 1, Cost = 16, MaxHp = 32, Moves = 5, MaxXp = 39,
                MoveType = MoveType.Foot,
                Attacks =
                {
                    new AttackDef("dýka", 4, 2, AttackRange.Melee, DamageType.Blade),
                    new AttackDef("kuše", 10, 2, AttackRange.Ranged, DamageType.Pierce)
                }
            });
            Add(new UnitType
            {
                Id = "captain", ArtId = "kapitan", Name = "Kapitán", Level = 2, Cost = 40, MaxHp = 52, Moves = 5, MaxXp = 80,
                MoveType = MoveType.Foot,
                Attacks = { new AttackDef("meč", 10, 3, AttackRange.Melee, DamageType.Blade) },
                Resistances = { [DamageType.Blade] = 20, [DamageType.Pierce] = 20, [DamageType.Impact] = 10 }
            });
            Add(new UnitType
            {
                Id = "lapka", ArtId = "lapka", Name = "Lapka", Level = 1, Cost = 13, MaxHp = 34, Moves = 6, MaxXp = 36,
                MoveType = MoveType.Light,
                Attacks =
                {
                    new AttackDef("sekera", 7, 3, AttackRange.Melee, DamageType.Blade),
                    new AttackDef("vrhací sekera", 6, 1, AttackRange.Ranged, DamageType.Blade)
                },
                Resistances = { [DamageType.Blade] = 0, [DamageType.Pierce] = -10, [DamageType.Impact] = -10 }
            });
            Add(new UnitType
            {
                Id = "bandit_chief", ArtId = "nacelnik", Name = "Náčelník lapků", Level = 2, Cost = 36, MaxHp = 50, Moves = 6, MaxXp = 80,
                MoveType = MoveType.Light,
                Attacks =
                {
                    new AttackDef("bradatice", 11, 3, AttackRange.Melee, DamageType.Blade),
                    new AttackDef("vrhací sekera", 8, 1, AttackRange.Ranged, DamageType.Blade)
                },
                Resistances = { [DamageType.Blade] = 10, [DamageType.Pierce] = 0, [DamageType.Impact] = 0 }
            });
            Add(new UnitType
            {
                Id = "rider", ArtId = "rider", Name = "Jezdec", Level = 1, Cost = 22, MaxHp = 42, Moves = 8, MaxXp = 40,
                MoveType = MoveType.Mounted,
                Attacks = { new AttackDef("kopí", 9, 2, AttackRange.Melee, DamageType.Pierce) },
                Resistances = { [DamageType.Blade] = 20, [DamageType.Pierce] = -20, [DamageType.Impact] = 30 }
            });
        }

        private static void Add(UnitType t) => Types[t.Id] = t;

        public static UnitType Get(string id) => Types[id];
    }
}
