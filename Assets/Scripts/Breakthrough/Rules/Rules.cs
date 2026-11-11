using System.Collections.Generic;

namespace BreakthroughGame
{
    /// <summary>
    /// Pure Breakthrough rules over a Position, with no Unity dependency.
    /// Port of guiIsLegal, guiLegalMoves, guiApplyMove, guiWinner and guiCountPieces
    /// from gui/gui_engine.cpp of the engine repo. Keep the semantics identical.
    /// </summary>
    public static class Rules
    {
        /// <summary>Whether the side to move may play (sx, sy) -> column dx, one row forward.</summary>
        public static bool IsLegal(Position p, int sx, int sy, int dx)
        {
            Cell me = p.SideToMove == Side.White ? Cell.White : Cell.Black;
            int dir = p.SideToMove == Side.White ? 1 : -1;
            int dy = sy + dir;
            if (sx < 0 || sx >= Position.Size || sy < 0 || sy >= Position.Size) return false;
            if (dx < 0 || dx >= Position.Size || dy < 0 || dy >= Position.Size) return false;
            if (dx < sx - 1 || dx > sx + 1) return false;
            if (p.Cells[sx, sy] != me) return false;
            Cell dest = p.Cells[dx, dy];
            if (dest == me) return false;                      // blocked by own piece
            if (dx == sx && dest != Cell.Empty) return false;  // straight moves never capture
            return true;
        }

        static readonly int[] Tries = { -1, 1, 0 };

        /// <summary>
        /// Fills <paramref name="output"/> with every legal move for the side to move and returns the count.
        /// Order matches the engine: pieces scanned row by row from row 0 and column 0 up,
        /// and per piece, captures first, then empty diagonals, then the straight move.
        /// </summary>
        public static int LegalMoves(Position p, List<Move> output)
        {
            output.Clear();
            int dir = p.SideToMove == Side.White ? 1 : -1;
            Cell opp = p.SideToMove == Side.White ? Cell.Black : Cell.White;
            for (int y = 0; y < Position.Size; y++)
                for (int x = 0; x < Position.Size; x++)
                {
                    int ny = y + dir;
                    if (ny < 0 || ny >= Position.Size) continue;
                    for (int pass = 0; pass < 3; pass++)
                        for (int t = 0; t < 3; t++)
                        {
                            int dx = x + Tries[t];
                            if (!IsLegal(p, x, y, dx)) continue;
                            bool cap = p.Cells[dx, ny] == opp;
                            bool straight = dx == x;
                            int want = cap ? 0 : (straight ? 2 : 1);
                            if (want != pass) continue;
                            output.Add(new Move(x, y, dx, ny));
                        }
                }
            return output.Count;
        }

        public static void CountPieces(Position p, out int white, out int black)
        {
            white = black = 0;
            for (int x = 0; x < Position.Size; x++)
                for (int y = 0; y < Position.Size; y++)
                {
                    if (p.Cells[x, y] == Cell.White) white++;
                    else if (p.Cells[x, y] == Cell.Black) black++;
                }
        }

        /// <summary>
        /// A side wins by reaching the far row or by capturing every opposing piece.
        /// A side left to move with no legal move loses, which is the engine's convention.
        /// Returns Side.None while the game continues.
        /// </summary>
        public static Side Winner(Position p)
        {
            CountPieces(p, out int w, out int b);
            for (int x = 0; x < Position.Size; x++)
            {
                if (p.Cells[x, Position.Size - 1] == Cell.White) return Side.White;
                if (p.Cells[x, 0] == Cell.Black) return Side.Black;
            }
            if (b == 0) return Side.White;
            if (w == 0) return Side.Black;
            var moves = new List<Move>(48);
            if (LegalMoves(p, moves) == 0)
                return p.SideToMove == Side.White ? Side.Black : Side.White;
            return Side.None;
        }

        /// <summary>
        /// Applies a move in place, flips the side to move, and returns the winner after it.
        /// Does not check legality. Call IsLegal first.
        /// </summary>
        public static Side Apply(Position p, Move m)
        {
            Cell me = p.SideToMove == Side.White ? Cell.White : Cell.Black;
            int dy = m.Sy + (p.SideToMove == Side.White ? 1 : -1);
            p.Cells[m.Sx, m.Sy] = Cell.Empty;
            p.Cells[m.Dx, dy] = me;
            p.SideToMove = p.SideToMove == Side.White ? Side.Black : Side.White;
            p.HalfMove++;
            return Winner(p);
        }

        /// <summary>Whether the move captures, judged against the position before it is applied.</summary>
        public static bool IsCapture(Position p, Move m)
        {
            Cell opp = p.SideToMove == Side.White ? Cell.Black : Cell.White;
            int dy = m.Sy + (p.SideToMove == Side.White ? 1 : -1);
            return p.Cells[m.Dx, dy] == opp;
        }
    }
}
