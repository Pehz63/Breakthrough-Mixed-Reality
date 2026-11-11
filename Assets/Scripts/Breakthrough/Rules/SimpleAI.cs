using System;
using System.Collections.Generic;

namespace BreakthroughGame
{
    /// <summary>
    /// Small fixed-depth alpha-beta opponent with no Unity dependency. Used as the local fallback
    /// opponent, safe to run on a worker thread because it only touches the positions it is given.
    /// </summary>
    public static class SimpleAI
    {
        const int Win = 100000;

        /// <summary>Picks a move for the side to move. The position must have at least one legal move.</summary>
        public static Move Choose(Position root, int depth, Random rng)
        {
            var moves = new List<Move>(48);
            Rules.LegalMoves(root, moves);
            if (moves.Count == 0) throw new InvalidOperationException("No legal moves.");

            // Shuffle so equal-scoring moves vary between games.
            for (int i = moves.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (moves[i], moves[j]) = (moves[j], moves[i]);
            }

            Move best = moves[0];
            int bestScore = int.MinValue;
            int alpha = -Win * 2, beta = Win * 2;
            foreach (var m in moves)
            {
                var child = root.Clone();
                Rules.Apply(child, m);
                int score = -Negamax(child, depth - 1, -beta, -alpha);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = m;
                }
                if (score > alpha) alpha = score;
            }
            return best;
        }

        static int Negamax(Position p, int depth, int alpha, int beta)
        {
            Side w = Rules.Winner(p);
            if (w != Side.None) return w == p.SideToMove ? Win + depth : -(Win + depth);
            if (depth <= 0) return Evaluate(p);

            var moves = new List<Move>(48);
            Rules.LegalMoves(p, moves);
            int best = -Win * 2;
            foreach (var m in moves)
            {
                var child = p.Clone();
                Rules.Apply(child, m);
                int score = -Negamax(child, depth - 1, -beta, -alpha);
                if (score > best) best = score;
                if (score > alpha) alpha = score;
                if (alpha >= beta) break;
            }
            return best;
        }

        /// <summary>Score from the point of view of the side to move: material, advancement and near-goal pieces.</summary>
        static int Evaluate(Position p)
        {
            int white = 0, black = 0;
            for (int x = 0; x < Position.Size; x++)
                for (int y = 0; y < Position.Size; y++)
                {
                    Cell c = p.Cells[x, y];
                    if (c == Cell.White)
                    {
                        white += 100 + 8 * y + (y == Position.Size - 2 ? 400 : 0);
                    }
                    else if (c == Cell.Black)
                    {
                        int adv = Position.Size - 1 - y;
                        black += 100 + 8 * adv + (y == 1 ? 400 : 0);
                    }
                }
            int diff = white - black;
            return p.SideToMove == Side.White ? diff : -diff;
        }
    }
}
