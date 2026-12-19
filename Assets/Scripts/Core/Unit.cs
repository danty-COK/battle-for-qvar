namespace Qvar.Core
{
    public class Unit
    {
        private static int _nextId = 1;

        public readonly int Id;
        public readonly UnitType Type;
        public readonly int Side;
        public string Name;
        public HexCoord Position;
        public int Hp;
        public int Xp;
        public int MovesLeft;
        public bool HasAttacked;
        public bool IsLeader;
        /// <summary>Jednotka se v minulém tahu nehnula ani nebojovala (léčí se odpočinkem).</summary>
        public bool Rested = true;

        public Unit(UnitType type, int side, HexCoord pos, string name = null)
        {
            Id = _nextId++;
            Type = type;
            Side = side;
            Position = pos;
            Hp = type.MaxHp;
            MovesLeft = type.Moves;
            Name = name ?? type.Name;
        }

        public bool IsAlive => Hp > 0;
        public bool CanAct => IsAlive && (MovesLeft > 0 || !HasAttacked);
    }
}
