using System;
using System.Collections.Generic;
using System.Linq;

namespace Qvar.Core
{
    public enum DamageType { Blade, Pierce, Impact }   // sečné, bodné, drtivé
    public enum AttackRange { Melee, Ranged }

    /// <summary>Zvláštnosti zbraní.</summary>
    [Flags]
    public enum WeaponSpecial
    {
        None = 0,
        Charge = 1,       // útok s rozběhem: při útoku obě strany dvojnásobné zranění
        FirstStrike = 2,  // první úder: při obraně touto zbraní udeří první
        Marksman = 4      // přesnost: při útoku šance zásahu aspoň 60 %
    }

    /// <summary>Schopnosti jednotek.</summary>
    [Flags]
    public enum Ability
    {
        None = 0,
        Leadership = 1,   // sousední spojenci nižší úrovně +25 % zranění
        Regenerates = 2,  // +8 HP na začátku tahu kdekoli
        Skirmisher = 4    // ignoruje zóny kontroly
    }

    public class AttackDef
    {
        public string Name;
        public int Damage;
        public int Strikes;
        public AttackRange Range;
        public DamageType Type;
        public WeaponSpecial Specials;

        public AttackDef(string name, int damage, int strikes, AttackRange range, DamageType type,
                         WeaponSpecial specials = WeaponSpecial.None)
        {
            Name = name;
            Damage = damage;
            Strikes = strikes;
            Range = range;
            Type = type;
            Specials = specials;
        }

        public bool Has(WeaponSpecial s) => (Specials & s) != 0;

        public override string ToString()
        {
            string r = Range == AttackRange.Melee ? "na blízko" : "na dálku";
            string sp = SpecialNames(Specials);
            return $"{Name} {Damage}–{Strikes} ({r}, {DamageTypeName(Type)}{(sp.Length > 0 ? ", " + sp : "")})";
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

        public static string SpecialNames(WeaponSpecial s)
        {
            var parts = new List<string>();
            if ((s & WeaponSpecial.Charge) != 0) parts.Add("rozběh");
            if ((s & WeaponSpecial.FirstStrike) != 0) parts.Add("první úder");
            if ((s & WeaponSpecial.Marksman) != 0) parts.Add("přesnost");
            return string.Join(", ", parts);
        }
    }

    public class UnitType
    {
        public string Id;          // zároveň složka spritů: Resources/Art/Units/<ArtId>/
        public string ArtId;
        public string Name;
        public string FactionId;
        public int Level;
        public int Cost;
        public int MaxHp;
        public int Moves;
        public int MaxXp;
        public MoveType MoveType;
        public Ability Abilities;
        /// <summary>Měřítko spritu (troll je větší, skřítek menší).</summary>
        public float Scale = 1f;
        public List<AttackDef> Attacks = new List<AttackDef>();
        /// <summary>Odolnost v procentech (kladná = menší zranění).</summary>
        public Dictionary<DamageType, int> Resistances = new Dictionary<DamageType, int>
        {
            { DamageType.Blade, 0 }, { DamageType.Pierce, 0 }, { DamageType.Impact, 0 }
        };

        public int Resistance(DamageType t) => Resistances.TryGetValue(t, out int r) ? r : 0;
        public bool Has(Ability a) => (Abilities & a) != 0;

        public static string AbilityNames(Ability a)
        {
            var parts = new List<string>();
            if ((a & Ability.Leadership) != 0) parts.Add("vůdcovství");
            if ((a & Ability.Regenerates) != 0) parts.Add("regenerace");
            if ((a & Ability.Skirmisher) != 0) parts.Add("uhýbání");
            return string.Join(", ", parts);
        }
    }

    public class Faction
    {
        public string Id;
        public string Name;
        public string Description;
        public string LeaderId;
        public List<string> Recruits = new List<string>();
        /// <summary>Startovní armáda kromě vůdce.</summary>
        public List<string> StartingUnits = new List<string>();
    }

    /// <summary>Definice jednotek a frakcí. Později se přesune do datových souborů.</summary>
    public static class UnitDatabase
    {
        public static readonly Dictionary<string, UnitType> Types = new Dictionary<string, UnitType>();
        public static readonly List<Faction> Factions = new List<Faction>();

        private const AttackRange M = AttackRange.Melee, R = AttackRange.Ranged;
        private const DamageType Bl = DamageType.Blade, Pi = DamageType.Pierce, Im = DamageType.Impact;

        static UnitDatabase()
        {
            // ---------------------------------------------------- Lesní aliance
            AddFaction("les", "Lesní aliance",
                "Banditi, pytláci a vyvrhelové z hvozdů. Levní, rychlí a početní. Velí Dara.",
                "dara", new[] { "stopar", "lucistnik", "sekernik", "lapka", "vyvrhel" },
                new[] { "stopar", "lucistnik", "sekernik", "lapka" });
            // jednotky z Qvar-Units v6 (Zadani.md, kap. 5); schopnosti maskování a bonus proti štítonoši zatím nejsou
            Add(new UnitType
            {
                Id = "dara", Name = "Dara", FactionId = "les", Level = 2, Cost = 36, MaxHp = 38, Moves = 5, MaxXp = 80,
                MoveType = MoveType.Light, Abilities = Ability.Leadership,
                Attacks = { new AttackDef("šavle", 7, 3, M, Bl) },
                Resistances = { [Bl] = 10, [Pi] = 0, [Im] = 0 }
            });
            Add(new UnitType
            {
                Id = "stopar", Name = "Stopař", FactionId = "les", Level = 1, Cost = 12, MaxHp = 22, Moves = 7, MaxXp = 32,
                MoveType = MoveType.Light, Abilities = Ability.Skirmisher,
                Attacks = { new AttackDef("nůž", 5, 3, M, Bl) },
                Resistances = { [Bl] = -10, [Pi] = 0, [Im] = -10 }
            });
            Add(new UnitType
            {
                Id = "lucistnik", Name = "Lučištník", FactionId = "les", Level = 1, Cost = 15, MaxHp = 24, Moves = 5, MaxXp = 36,
                MoveType = MoveType.Light,
                Attacks = { new AttackDef("nůž", 3, 2, M, Bl), new AttackDef("luk", 6, 3, R, Pi) },
                Resistances = { [Bl] = 0, [Pi] = -10, [Im] = -10 }
            });
            Add(new UnitType
            {
                Id = "sekernik", Name = "Sekerník", FactionId = "les", Level = 1, Cost = 16, MaxHp = 36, Moves = 5, MaxXp = 40,
                MoveType = MoveType.Foot,
                Attacks = { new AttackDef("sekera", 10, 2, M, Bl) },
                Resistances = { [Bl] = 0, [Pi] = -10, [Im] = 0 }
            });
            Add(new UnitType
            {
                Id = "nacelnik", Name = "Náčelník lapků", FactionId = "les", Level = 2, Cost = 36, MaxHp = 50, Moves = 6, MaxXp = 80,
                MoveType = MoveType.Light, Abilities = Ability.Leadership,
                Attacks = { new AttackDef("bradatice", 11, 3, M, Bl), new AttackDef("vrhací sekera", 8, 1, R, Bl) },
                Resistances = { [Bl] = 10, [Pi] = 0, [Im] = 0 }
            });
            Add(new UnitType
            {
                Id = "lapka", Name = "Lapka", FactionId = "les", Level = 1, Cost = 13, MaxHp = 34, Moves = 6, MaxXp = 36,
                MoveType = MoveType.Light,
                Attacks = { new AttackDef("sekera", 7, 3, M, Bl), new AttackDef("vrhací sekera", 6, 1, R, Bl) },
                Resistances = { [Bl] = 0, [Pi] = -10, [Im] = -10 }
            });
            Add(new UnitType
            {
                Id = "pytlak", Name = "Pytlák", FactionId = "les", Level = 1, Cost = 14, MaxHp = 28, Moves = 6, MaxXp = 36,
                MoveType = MoveType.Light,
                Attacks = { new AttackDef("nůž", 3, 2, M, Bl), new AttackDef("luk", 5, 4, R, Pi, WeaponSpecial.Marksman) },
                Resistances = { [Bl] = 0, [Pi] = -10, [Im] = -10 }
            });
            Add(new UnitType
            {
                Id = "vyvrhel", Name = "Vyvrhel", FactionId = "les", Level = 0, Cost = 8, MaxHp = 26, Moves = 5, MaxXp = 20,
                MoveType = MoveType.Foot,
                Attacks = { new AttackDef("kyj", 6, 2, M, Im) },
                Resistances = { [Bl] = 0, [Pi] = 0, [Im] = 0 }
            });

            // ---------------------------------------------------- Královská čistka
            AddFaction("koruna", "Královská čistka",
                "Korunní hrdlořezové v rezavé zbroji. Odolní a silní, ale pomalí a drazí. Velí hejtman Vran.",
                "vran", new[] { "stitonos", "kusnik", "jezdec", "pikenyr" },
                new[] { "stitonos", "jezdec", "kusnik", "stitonos" });
            // jednotky z Qvar-Units v6 (Zadani.md, kap. 5); štítová ochrana a střelba po přesunu zatím nejsou
            Add(new UnitType
            {
                Id = "vran", Name = "Hejtman Vran", FactionId = "koruna", Level = 2, Cost = 40, MaxHp = 44, Moves = 5, MaxXp = 80,
                MoveType = MoveType.Foot, Abilities = Ability.Leadership,
                Attacks = { new AttackDef("meč", 8, 3, M, Bl) },
                Resistances = { [Bl] = 20, [Pi] = 20, [Im] = 10 }
            });
            Add(new UnitType
            {
                Id = "stitonos", Name = "Štítonoš", FactionId = "koruna", Level = 1, Cost = 14, MaxHp = 38, Moves = 4, MaxXp = 40,
                MoveType = MoveType.Foot,
                Attacks = { new AttackDef("kopí", 6, 3, M, Pi, WeaponSpecial.FirstStrike) },
                Resistances = { [Bl] = 20, [Pi] = 30, [Im] = 0 }
            });
            Add(new UnitType
            {
                Id = "kusnik", Name = "Kušník", FactionId = "koruna", Level = 1, Cost = 15, MaxHp = 26, Moves = 4, MaxXp = 36,
                MoveType = MoveType.Foot,
                Attacks = { new AttackDef("dýka", 3, 2, M, Bl), new AttackDef("kuše", 10, 2, R, Pi) },
                Resistances = { [Bl] = 10, [Pi] = 0, [Im] = 0 }
            });
            Add(new UnitType
            {
                Id = "jezdec", Name = "Jezdec", FactionId = "koruna", Level = 1, Cost = 19, MaxHp = 32, Moves = 8, MaxXp = 40,
                MoveType = MoveType.Mounted,
                Attacks = { new AttackDef("kopí", 9, 2, M, Pi, WeaponSpecial.Charge) },
                Resistances = { [Bl] = 20, [Pi] = -20, [Im] = 20 }
            });
            Add(new UnitType
            {
                Id = "kapitan", Name = "Kapitán čistky", FactionId = "koruna", Level = 2, Cost = 40, MaxHp = 52, Moves = 5, MaxXp = 80,
                MoveType = MoveType.Foot, Abilities = Ability.Leadership,
                Attacks = { new AttackDef("meč", 10, 3, M, Bl) },
                Resistances = { [Bl] = 20, [Pi] = 20, [Im] = 10 }
            });
            Add(new UnitType
            {
                Id = "pikenyr", Name = "Kopiník", FactionId = "koruna", Level = 1, Cost = 14, MaxHp = 36, Moves = 5, MaxXp = 40,
                MoveType = MoveType.Foot,
                Attacks = { new AttackDef("píka", 7, 3, M, Pi, WeaponSpecial.FirstStrike) },
                Resistances = { [Bl] = 10, [Pi] = 20, [Im] = 0 }
            });
            Add(new UnitType
            {
                Id = "kusisnik", Name = "Kušiník", FactionId = "koruna", Level = 1, Cost = 16, MaxHp = 32, Moves = 5, MaxXp = 39,
                MoveType = MoveType.Foot,
                Attacks = { new AttackDef("dýka", 4, 2, M, Bl), new AttackDef("kuše", 10, 2, R, Pi) },
                Resistances = { [Bl] = 10, [Pi] = 0, [Im] = 0 }
            });
            Add(new UnitType
            {
                Id = "rytir", Name = "Rytíř čistky", FactionId = "koruna", Level = 1, Cost = 23, MaxHp = 40, Moves = 7, MaxXp = 40,
                MoveType = MoveType.Mounted,
                Attacks = { new AttackDef("kopí", 9, 2, M, Pi, WeaponSpecial.Charge), new AttackDef("meč", 6, 3, M, Bl) },
                Resistances = { [Bl] = 30, [Pi] = -20, [Im] = 30 }
            });

            // ---------------------------------------------------- Odboj zvířat
            AddFaction("zvirata", "Odboj zvířat",
                "Zmutovaná zvířata na dvou nohách. Silná v lese a kopcích, bez zbroje.",
                "jelen", new[] { "kanec", "sova", "liska" }, new[] { "kanec", "kanec", "sova", "liska" });
            Add(new UnitType
            {
                Id = "jelen", Name = "Jelení kníže", FactionId = "zvirata", Level = 2, Cost = 40, MaxHp = 54, Moves = 6, MaxXp = 80,
                MoveType = MoveType.Beast, Abilities = Ability.Leadership,
                Attacks = { new AttackDef("parohy", 12, 2, M, Pi, WeaponSpecial.Charge) },
                Resistances = { [Bl] = 0, [Pi] = 0, [Im] = 10 }
            });
            Add(new UnitType
            {
                Id = "kanec", Name = "Kančí válečník", FactionId = "zvirata", Level = 1, Cost = 17, MaxHp = 44, Moves = 5, MaxXp = 42,
                MoveType = MoveType.Beast,
                Attacks = { new AttackDef("kly", 8, 3, M, Pi, WeaponSpecial.Charge) },
                Resistances = { [Bl] = 10, [Pi] = -10, [Im] = 10 }
            });
            Add(new UnitType
            {
                Id = "sova", Name = "Sovák", FactionId = "zvirata", Level = 1, Cost = 16, MaxHp = 28, Moves = 6, MaxXp = 36,
                MoveType = MoveType.Flyer, Abilities = Ability.Skirmisher,
                Attacks = { new AttackDef("drápy", 5, 3, M, Bl), new AttackDef("kameny", 4, 3, R, Im) },
                Resistances = { [Bl] = 0, [Pi] = -20, [Im] = -10 }
            });
            Add(new UnitType
            {
                Id = "liska", Name = "Liščí zabiják", FactionId = "zvirata", Level = 1, Cost = 14, MaxHp = 30, Moves = 7, MaxXp = 36,
                MoveType = MoveType.Beast, Abilities = Ability.Skirmisher,
                Attacks = { new AttackDef("dýky", 4, 4, M, Bl) },
                Resistances = { [Bl] = -10, [Pi] = 0, [Im] = -10 }
            });

            // ---------------------------------------------------- Entity slovanského folkloru
            AddFaction("folklor", "Entity folkloru",
                "Bytosti z bažin, polí a hvozdů. Odolné čepelím a hrotům, zranitelné drtivými údery.",
                "morana", new[] { "skritek", "troll", "polednice" }, new[] { "skritek", "skritek", "troll", "polednice" });
            Add(new UnitType
            {
                Id = "morana", Name = "Morana", FactionId = "folklor", Level = 2, Cost = 40, MaxHp = 46, Moves = 6, MaxXp = 80,
                MoveType = MoveType.Spectral, Abilities = Ability.Leadership,
                Attacks = { new AttackDef("kosa", 12, 3, M, Bl) },
                Resistances = { [Bl] = 30, [Pi] = 30, [Im] = -10 }
            });
            Add(new UnitType
            {
                Id = "skritek", Name = "Skřítek", FactionId = "folklor", Level = 0, Cost = 9, MaxHp = 22, Moves = 6, MaxXp = 20,
                MoveType = MoveType.Light, Abilities = Ability.Skirmisher,
                Attacks = { new AttackDef("kousnutí", 3, 3, M, Bl), new AttackDef("prak", 3, 3, R, Im) },
                Resistances = { [Bl] = 0, [Pi] = 0, [Im] = -10 }
            });
            Add(new UnitType
            {
                Id = "troll", Name = "Troll", FactionId = "folklor", Level = 1, Cost = 21, MaxHp = 52, Moves = 4, MaxXp = 45,
                MoveType = MoveType.Large, Abilities = Ability.Regenerates,
                Attacks = { new AttackDef("pěsti", 10, 2, M, Im) },
                Resistances = { [Bl] = 20, [Pi] = 20, [Im] = 0 }
            });
            Add(new UnitType
            {
                Id = "polednice", Name = "Polednice", FactionId = "folklor", Level = 1, Cost = 18, MaxHp = 30, Moves = 6, MaxXp = 38,
                MoveType = MoveType.Spectral,
                Attacks = { new AttackDef("srp", 7, 3, M, Bl) },
                Resistances = { [Bl] = 30, [Pi] = 30, [Im] = -20 }
            });
        }

        private static void AddFaction(string id, string name, string desc, string leader, string[] recruits, string[] start)
        {
            Factions.Add(new Faction
            {
                Id = id, Name = name, Description = desc, LeaderId = leader,
                Recruits = recruits.ToList(), StartingUnits = start.ToList()
            });
        }

        private static void Add(UnitType t)
        {
            if (string.IsNullOrEmpty(t.ArtId)) t.ArtId = t.Id;
            Types[t.Id] = t;
        }

        public static UnitType Get(string id) => Types[id];
        public static Faction GetFaction(string id) => Factions.First(f => f.Id == id);
    }
}
