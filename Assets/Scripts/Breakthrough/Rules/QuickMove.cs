using System;

namespace BreakthroughGame
{
    /// <summary>
    /// Reading a thumbstick flick as a move, and which moves can be queued before they are legal. No Unity dependency.
    /// </summary>
    public static class QuickMove
    {
        /// <summary>A push within this many degrees of straight ahead means straight.</summary>
        const double StraightDegrees = 30;
        /// <summary>A push further than this from straight ahead pulls back, which names no move.</summary>
        const double BackDegrees = 120;

        /// <summary>
        /// Turns a stick push into a direction on the board, so a piece goes the way the stick points as the viewer sees
        /// it. The viewer's position is in board space, and the side of the board they are on decides which way is away.
        /// </summary>
        public static void StickToBoard(float stickX, float stickY, float viewerX, float viewerZ, out float x, out float z)
        {
            // Away from the viewer, rounded to the nearest board axis.
            float awayX = 0f, awayZ = 0f;
            if (Math.Abs(viewerX) > Math.Abs(viewerZ)) awayX = viewerX > 0f ? -1f : 1f;
            else awayZ = viewerZ > 0f ? -1f : 1f;
            // The viewer's right is "away" turned a quarter turn clockwise, seen from above.
            x = stickX * awayZ + stickY * awayX;
            z = -stickX * awayX + stickY * awayZ;
        }

        /// <summary>
        /// The column step that a push along the board means for the side moving: -1, 0 or 1. False when it pulls back.
        /// Anything from a diagonal to fully sideways counts as a diagonal.
        /// </summary>
        public static bool TryColumnStep(float x, float z, Side mover, out int step)
        {
            step = 0;
            double ahead = mover == Side.White ? z : -z;
            double angle = Math.Atan2(x, ahead) * 180.0 / Math.PI;
            if (Math.Abs(angle) > BackDegrees) return false;
            if (Math.Abs(angle) > StraightDegrees) step = angle > 0 ? 1 : -1;
            return true;
        }

        /// <summary>
        /// Whether a move is worth queueing while the other side thinks, because their reply could leave it legal. Unlike
        /// Rules.IsLegal this allows a diagonal onto an own piece (to take back) and a straight step into an enemy piece
        /// (which may move away).
        /// </summary>
        public static bool CanPremove(Position p, Move m, Side mover)
        {
            Cell me = mover == Side.White ? Cell.White : Cell.Black;
            int dy = m.Sy + (mover == Side.White ? 1 : -1);
            if (m.Sx < 0 || m.Sx >= Position.Size || m.Sy < 0 || m.Sy >= Position.Size) return false;
            if (m.Dx < 0 || m.Dx >= Position.Size || dy < 0 || dy >= Position.Size) return false;
            if (Math.Abs(m.Dx - m.Sx) > 1 || p[m.Sx, m.Sy] != me) return false;
            return m.Dx != m.Sx || p[m.Dx, dy] != me;
        }
    }
}
