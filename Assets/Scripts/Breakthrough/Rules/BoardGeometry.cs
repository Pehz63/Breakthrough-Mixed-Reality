using System;

namespace BreakthroughGame
{
    /// <summary>
    /// Maps squares to board-local coordinates and back, with no Unity dependency.
    /// Board-local space: origin at the board center, X runs along columns (a to h),
    /// Z runs along rows (White's home row 0 at negative Z, nearest a player standing
    /// on White's side), Y is up. Convert with a Transform for world space.
    /// </summary>
    public static class BoardGeometry
    {
        /// <summary>Center of a square in board-local coordinates. Y is 0 (the board surface).</summary>
        public static void SquareCenter(int col, int row, float squareSize, out float x, out float z)
        {
            x = (col - (Position.Size - 1) * 0.5f) * squareSize;
            z = (row - (Position.Size - 1) * 0.5f) * squareSize;
        }

        /// <summary>The square containing a board-local point, or false when the point is off the board.</summary>
        public static bool TryGetSquare(float x, float z, float squareSize, out int col, out int row)
        {
            float half = Position.Size * 0.5f;
            col = (int)Math.Floor(x / squareSize + half);
            row = (int)Math.Floor(z / squareSize + half);
            return col >= 0 && col < Position.Size && row >= 0 && row < Position.Size;
        }

        /// <summary>The nearest square to a board-local point, always on the board. Use for snapping a released piece.</summary>
        public static void NearestSquare(float x, float z, float squareSize, out int col, out int row)
        {
            float half = Position.Size * 0.5f;
            col = Clamp((int)Math.Floor(x / squareSize + half));
            row = Clamp((int)Math.Floor(z / squareSize + half));
        }

        static int Clamp(int v) => v < 0 ? 0 : (v >= Position.Size ? Position.Size - 1 : v);

        /// <summary>Whether a square is dark. Square a0 is dark, like a chessboard with a dark near-left corner.</summary>
        public static bool IsDark(int col, int row) => ((col + row) & 1) == 0;
    }
}
