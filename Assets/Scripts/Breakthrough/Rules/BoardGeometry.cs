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

        /// <summary>
        /// The square a ray points at when pieces are solid cylinders: the first piece it enters, otherwise the square
        /// where it meets the board. Everything is in board-local units, and <paramref name="t"/> is the ray parameter
        /// of the hit.
        /// </summary>
        public static bool TryPickSolid(float ox, float oy, float oz, float dx, float dy, float dz, float squareSize,
            float radius, float height, Func<int, int, bool> occupied, out int col, out int row, out float t)
        {
            col = row = -1;
            t = float.MaxValue;
            for (int c = 0; c < Position.Size; c++)
                for (int r = 0; r < Position.Size; r++)
                {
                    if (!occupied(c, r)) continue;
                    SquareCenter(c, r, squareSize, out float x, out float z);
                    if (!TryHitCylinder(ox - x, oy, oz - z, dx, dy, dz, radius, height, out float hit) || hit >= t) continue;
                    t = hit;
                    col = c;
                    row = r;
                }
            // Pieces stand on the board, so a piece that is hit is always in front of the surface.
            if (col >= 0) return true;
            if (dy == 0f) return false;
            t = -oy / dy;
            return t > 0f && TryGetSquare(ox + t * dx, oz + t * dz, squareSize, out col, out row);
        }

        /// <summary>Where a ray first meets the side or top of an upright cylinder standing on the origin.</summary>
        static bool TryHitCylinder(float ox, float oy, float oz, float dx, float dy, float dz, float radius, float height, out float t)
        {
            t = float.MaxValue;
            if (dy != 0f)
            {
                float top = (height - oy) / dy;
                float x = ox + top * dx, z = oz + top * dz;
                if (top > 0f && x * x + z * z <= radius * radius) t = top;
            }
            float a = dx * dx + dz * dz;
            float b = 2f * (ox * dx + oz * dz);
            float disc = b * b - 4f * a * (ox * ox + oz * oz - radius * radius);
            if (a > 1e-12f && disc >= 0f)
            {
                float side = (-b - (float)Math.Sqrt(disc)) / (2f * a);
                float y = oy + side * dy;
                if (side > 0f && side < t && y >= 0f && y <= height) t = side;
            }
            return t < float.MaxValue;
        }

        static int Clamp(int v) => v < 0 ? 0 : (v >= Position.Size ? Position.Size - 1 : v);

        /// <summary>Whether a square is dark. Square a0 is dark, like a chessboard with a dark near-left corner.</summary>
        public static bool IsDark(int col, int row) => ((col + row) & 1) == 0;
    }
}
