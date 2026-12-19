using System;
using System.Collections.Generic;

namespace Qvar.Core
{
    /// <summary>
    /// Souřadnice hexu v "odd-q" offset systému: hexy s plochým vrškem (flat-top),
    /// liché sloupce jsou posunuté o půl hexu dolů (stejně jako Battle for Wesnoth).
    /// </summary>
    [Serializable]
    public struct HexCoord : IEquatable<HexCoord>
    {
        public readonly int Col;
        public readonly int Row;

        public HexCoord(int col, int row)
        {
            Col = col;
            Row = row;
        }

        // --- převod na kubické souřadnice (pro vzdálenost a sousedy) ---
        private void ToCube(out int x, out int y, out int z)
        {
            x = Col;
            z = Row - (Col - (Col & 1)) / 2;
            y = -x - z;
        }

        private static HexCoord FromCube(int x, int z)
        {
            int col = x;
            int row = z + (x - (x & 1)) / 2;
            return new HexCoord(col, row);
        }

        private static readonly int[,] CubeDirs =
        {
            { +1, -1, 0 }, { +1, 0, -1 }, { 0, +1, -1 },
            { -1, +1, 0 }, { -1, 0, +1 }, { 0, -1, +1 }
        };

        /// <summary>Šest sousedních hexů (mohou ležet mimo mapu).</summary>
        public IEnumerable<HexCoord> Neighbors()
        {
            ToCube(out int x, out int y, out int z);
            for (int i = 0; i < 6; i++)
            {
                int nx = x + CubeDirs[i, 0];
                int nz = z + CubeDirs[i, 2];
                yield return FromCube(nx, nz);
            }
        }

        public int DistanceTo(HexCoord other)
        {
            ToCube(out int ax, out int ay, out int az);
            other.ToCube(out int bx, out int by, out int bz);
            return Math.Max(Math.Abs(ax - bx), Math.Max(Math.Abs(ay - by), Math.Abs(az - bz)));
        }

        public bool IsAdjacentTo(HexCoord other) => DistanceTo(other) == 1;

        public bool Equals(HexCoord other) => Col == other.Col && Row == other.Row;
        public override bool Equals(object obj) => obj is HexCoord h && Equals(h);
        public override int GetHashCode() => (Col * 397) ^ Row;
        public static bool operator ==(HexCoord a, HexCoord b) => a.Equals(b);
        public static bool operator !=(HexCoord a, HexCoord b) => !a.Equals(b);
        public override string ToString() => $"({Col},{Row})";
    }
}
