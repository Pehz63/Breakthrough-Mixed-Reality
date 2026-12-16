using System;
using System.Collections.Generic;

namespace BreakthroughGame
{
    public enum AiStrength { Easy = 0, Normal = 1, Hard = 2 }

    /// <summary>
    /// Small fixed-depth alpha-beta opponent with no Unity dependency. Used as the local opponent and for move
    /// hints, safe to run on a worker thread because it only touches the positions it is given.
    /// </summary>
    public static class SimpleAI
    {
        const int Win = 100000;

        const int EasyDepth = 1, NormalDepth = 3, HardDepth = 5;
        /// <summary>How often the easy opponent plays a random move instead of its best one.</summary>
        const double EasyRandomChance = 0.3;
        /// <summary>A hint other than the best one is only offered when it scores within this much of it.</summary>
        const int HintMargin = 60;

        public static int Depth(AiStrength s) =>
            s == AiStrength.Easy ? EasyDepth : s == AiStrength.Hard ? HardDepth : NormalDepth;

        /// <summary>The opponent's move at a strength setting. The position must have at least one legal move.</summary>
        public static Move Choose(Position root, AiStrength strength, Random rng)
        {
            if (strength == AiStrength.Easy && rng.NextDouble() < EasyRandomChance)
            {
                var moves = new List<Move>(48);
                Rules.LegalMoves(root, moves);
                // Even the easy opponent does not pass up a win.
                foreach (var m in moves)
                    if (Rules.Apply(root.Clone(), m) != Side.None) return m;
                if (moves.Count > 0) return moves[rng.Next(moves.Count)];
            }
            return Choose(root, Depth(strength), rng);
        }

        /// <summary>Picks a move for the side to move. The position must have at least one legal move.</summary>
        public static Move Choose(Position root, int depth, Random rng)
        {
            var ranked = Rank(root, depth, 1, rng, out _);
            if (ranked.Count == 0) throw new InvalidOperationException("No legal moves.");
            return ranked[0];
        }

        /// <summary>Up to <paramref name="count"/> recommended moves, best first, searched at hard strength.</summary>
        public static List<Move> Hints(Position root, int count, Random rng)
        {
            var ranked = Rank(root, HardDepth, count, rng, out var scores);
            for (int i = ranked.Count - 1; i > 0; i--)
                if (scores[i] < scores[0] - HintMargin) ranked.RemoveAt(i);
            return ranked;
        }

        /// <summary>The best <paramref name="count"/> moves with exact scores, best first.</summary>
        static List<Move> Rank(Position root, int depth, int count, Random rng, out List<int> scores)
        {
            var moves = new List<Move>(48);
            Rules.LegalMoves(root, moves);

            // Shuffle so equal-scoring moves vary between games.
            for (int i = moves.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (moves[i], moves[j]) = (moves[j], moves[i]);
            }

            var best = new List<Move>(count + 1);
            scores = new List<int>(count + 1);
            foreach (var m in moves)
            {
                // A move only matters if it beats the weakest one kept so far.
                int alpha = best.Count < count ? -Win * 2 : scores[best.Count - 1];
                int score = Score(root, m, depth, alpha, Win * 2);
                if (best.Count >= count && score <= alpha) continue;
                int at = scores.Count;
                while (at > 0 && scores[at - 1] < score) at--;
                scores.Insert(at, score);
                best.Insert(at, m);
                if (best.Count > count)
                {
                    best.RemoveAt(count);
                    scores.RemoveAt(count);
                }
            }
            return best;
        }

        /// <summary>Value of playing a move, from the mover's point of view.</summary>
        static int Score(Position p, Move m, int depth, int alpha, int beta)
        {
            var child = p.Clone();
            // Only the mover can win on their own move. A sooner win has more depth left, so it scores higher.
            if (Rules.Apply(child, m) != Side.None) return Win + depth;
            return depth <= 1 ? -Evaluate(child) : -Negamax(child, depth - 1, -beta, -alpha);
        }

        static int Negamax(Position p, int depth, int alpha, int beta)
        {
            var moves = new List<Move>(48);
            Rules.LegalMoves(p, moves);
            PromisingFirst(p, moves);
            int best = -Win * 2;
            foreach (var m in moves)
            {
                int score = Score(p, m, depth, alpha, beta);
                if (score > best) best = score;
                if (score > alpha) alpha = score;
                if (alpha >= beta) break;
            }
            return best;
        }

        /// <summary>Puts captures and advanced pieces first, which lets alpha-beta skip far more of the tree.</summary>
        static void PromisingFirst(Position p, List<Move> moves)
        {
            int Key(Move m) => (p.Cells[m.Dx, m.Dy] != Cell.Empty ? 100 : 0)
                             + (p.SideToMove == Side.White ? m.Dy : Position.Size - 1 - m.Dy);
            for (int i = 1; i < moves.Count; i++)
            {
                Move m = moves[i];
                int key = Key(m), j = i - 1;
                while (j >= 0 && Key(moves[j]) < key)
                {
                    moves[j + 1] = moves[j];
                    j--;
                }
                moves[j + 1] = m;
            }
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
