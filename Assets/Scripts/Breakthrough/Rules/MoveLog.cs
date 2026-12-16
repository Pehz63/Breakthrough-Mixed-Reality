using System;
using System.Collections.Generic;
using System.Text;

namespace BreakthroughGame
{
    /// <summary>
    /// The moves of one game in order, written like chess: "b2-b3", "c4xd5" for a capture, and "#" after the move that
    /// wins, followed by the result 1-0 or 0-1. Ranks are 1 to 8.
    /// </summary>
    public sealed class MoveLog
    {
        readonly List<string> moves = new List<string>();

        public int Count => moves.Count;
        public string this[int i] => moves[i];
        /// <summary>Numbered lines, each holding White's move and then Black's.</summary>
        public int Lines => (moves.Count + 1) / 2;
        /// <summary>"1-0" or "0-1" once the last move has won the game, otherwise null. White moves first.</summary>
        public string Result => moves.Count > 0 && moves[moves.Count - 1].EndsWith("#", StringComparison.Ordinal)
            ? (moves.Count % 2 == 1 ? "1-0" : "0-1") : null;

        public static string Notation(Move m, bool capture, bool wins = false) =>
            $"{(char)('a' + m.Sx)}{m.Sy + 1}{(capture ? 'x' : '-')}{(char)('a' + m.Dx)}{m.Dy + 1}{(wins ? "#" : "")}";

        public void Add(Move m, bool capture, bool wins = false) => moves.Add(Notation(m, capture, wins));

        public void Clear() => moves.Clear();

        /// <summary>Drops the moves after the first <paramref name="count"/>, for undo.</summary>
        public void TruncateTo(int count)
        {
            if (count >= 0 && count < moves.Count) moves.RemoveRange(count, moves.Count - count);
        }

        /// <summary>The whole game as text, one numbered line per pair of moves, with the result at the end.</summary>
        public string Format()
        {
            var sb = new StringBuilder();
            for (int line = 0; line < Lines; line++)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(line + 1).Append(". ").Append(moves[line * 2]);
                if (line * 2 + 1 < moves.Count) sb.Append("  ").Append(moves[line * 2 + 1]);
            }
            if (Result != null) sb.Append('\n').Append(Result);
            return sb.ToString();
        }
    }
}
