using System.Collections.Generic;
using System.Text;

namespace BreakthroughGame
{
    /// <summary>The moves of one game in order, written as "b2-b3", or "c4xd5" for a capture. Ranks are 1 to 8.</summary>
    public sealed class MoveLog
    {
        readonly List<string> moves = new List<string>();

        public int Count => moves.Count;
        public string this[int i] => moves[i];

        public static string Notation(Move m, bool capture) =>
            $"{(char)('a' + m.Sx)}{m.Sy + 1}{(capture ? 'x' : '-')}{(char)('a' + m.Dx)}{m.Dy + 1}";

        public void Add(Move m, bool capture) => moves.Add(Notation(m, capture));

        public void Clear() => moves.Clear();

        /// <summary>Drops the moves after the first <paramref name="count"/>, for undo.</summary>
        public void TruncateTo(int count)
        {
            if (count >= 0 && count < moves.Count) moves.RemoveRange(count, moves.Count - count);
        }

        /// <summary>Numbered lines, White's move then Black's. Keeps only the latest <paramref name="maxLines"/>.</summary>
        public string Format(int maxLines = int.MaxValue)
        {
            var sb = new StringBuilder();
            int lines = (moves.Count + 1) / 2;
            for (int line = lines > maxLines ? lines - maxLines : 0; line < lines; line++)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(line + 1).Append(". ").Append(moves[line * 2]);
                if (line * 2 + 1 < moves.Count) sb.Append("  ").Append(moves[line * 2 + 1]);
            }
            return sb.ToString();
        }
    }
}
