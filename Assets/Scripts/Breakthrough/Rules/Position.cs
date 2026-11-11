using System;
using System.Text;

namespace BreakthroughGame
{
    /// <summary>The side to move, or the winner. Values match the engine's VictorEnum.</summary>
    public enum Side { None = 0, White = 1, Black = -1 }

    /// <summary>Square contents. The character values match the engine's board files.</summary>
    public enum Cell : byte { Empty = (byte)'.', White = (byte)'W', Black = (byte)'B' }

    /// <summary>
    /// A move as (source square, destination column). The destination row is implied
    /// by the mover (one row forward) and stored in Dy for convenience.
    /// Port of GuiMove in gui/gui_engine.h of the engine repo.
    /// </summary>
    public readonly struct Move : IEquatable<Move>
    {
        public readonly int Sx, Sy, Dx, Dy;

        public Move(int sx, int sy, int dx, int dy)
        {
            Sx = sx; Sy = sy; Dx = dx; Dy = dy;
        }

        /// <summary>Engine notation: source file letter, source row digit (0-based), destination file letter. Example "a1b".</summary>
        public override string ToString()
        {
            return $"{(char)('a' + Sx)}{Sy}{(char)('a' + Dx)}";
        }

        /// <summary>Parses engine notation such as "a1b". The mover is needed to derive the destination row.</summary>
        public static bool TryParse(string text, Side mover, out Move move)
        {
            move = default;
            if (text == null || text.Length != 3) return false;
            int sx = text[0] - 'a', sy = text[1] - '0', dx = text[2] - 'a';
            if (sx < 0 || sx >= Position.Size || dx < 0 || dx >= Position.Size) return false;
            if (sy < 0 || sy >= Position.Size) return false;
            int dy = sy + (mover == Side.White ? 1 : -1);
            move = new Move(sx, sy, dx, dy);
            return true;
        }

        // Equality ignores Dy, as the engine's GuiMove does (Dy is derived from Sy and the mover).
        public bool Equals(Move o) => Sx == o.Sx && Sy == o.Sy && Dx == o.Dx;
        public override bool Equals(object obj) => obj is Move m && Equals(m);
        public override int GetHashCode() => (Sx * 8 + Sy) * 8 + Dx;
    }

    /// <summary>
    /// A Breakthrough position. Cells are indexed [col, row], the same layout as the engine board.
    /// White starts on rows 0 and 1 and moves toward row 7. Black starts on rows 6 and 7 and moves toward row 0.
    /// Port of GuiPos in gui/gui_engine.h of the engine repo.
    /// </summary>
    public sealed class Position
    {
        public const int Size = 8;

        public readonly Cell[,] Cells = new Cell[Size, Size];
        public Side SideToMove = Side.White;
        public int HalfMove;

        public Cell this[int col, int row]
        {
            get => Cells[col, row];
            set => Cells[col, row] = value;
        }

        public Position()
        {
            for (int x = 0; x < Size; x++)
                for (int y = 0; y < Size; y++)
                    Cells[x, y] = Cell.Empty;
        }

        public Position Clone()
        {
            var p = new Position { SideToMove = SideToMove, HalfMove = HalfMove };
            Array.Copy(Cells, p.Cells, Cells.Length);
            return p;
        }

        /// <summary>The standard opening: 16 pieces per side filling two home rows, White to move. Same as boards/board1.txt.</summary>
        public static Position Start()
        {
            var p = new Position();
            for (int x = 0; x < Size; x++)
            {
                p.Cells[x, 0] = Cell.White;
                p.Cells[x, 1] = Cell.White;
                p.Cells[x, 6] = Cell.Black;
                p.Cells[x, 7] = Cell.Black;
            }
            return p;
        }

        /// <summary>
        /// Parses the engine's board file format: 64 whitespace-separated cells of '.', 'W' or 'B',
        /// the top row (row 7) first, each row left to right. White is to move.
        /// Port of guiLoadBoardFile.
        /// </summary>
        public static bool TryParse(string text, out Position position, out string error)
        {
            position = null;
            error = null;
            var p = new Position();
            int n = 0;
            foreach (char c in text)
            {
                if (char.IsWhiteSpace(c)) continue;
                if (c != '.' && c != 'W' && c != 'B')
                {
                    error = $"invalid cell '{c}' at cell index {n}";
                    return false;
                }
                if (n >= Size * Size)
                {
                    error = "more than 64 cells";
                    return false;
                }
                int row = Size - 1 - n / Size;
                int col = n % Size;
                p.Cells[col, row] = (Cell)c;
                n++;
            }
            if (n != Size * Size)
            {
                error = $"expected 64 cells, found {n}";
                return false;
            }
            position = p;
            return true;
        }

        /// <summary>Inverse of TryParse: top row first, one row per line.</summary>
        public string ToBoardText()
        {
            var sb = new StringBuilder();
            for (int y = Size - 1; y >= 0; y--)
            {
                for (int x = 0; x < Size; x++) sb.Append((char)Cells[x, y]);
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
