using System.Collections.Generic;
using NUnit.Framework;

namespace BreakthroughGame.Tests
{
    /// <summary>
    /// Checks the C# rules port against the engine's own rule code (gui/gui_engine.cpp, guiLegalMoves
    /// and guiApplyMove). The expected counts were produced by compiling those C++ functions verbatim and
    /// counting the move tree. A game-ending move counts as one leaf and is not expanded further.
    /// Run with Window > General > Test Runner (EditMode tab), or from the command line with -runTests.
    /// </summary>
    public class RulesTests
    {
        // boards/puzzle3.txt from the engine repo, a tactical midgame position.
        const string Puzzle3 =
            "..B.B.B.\n.B.B.B.B\n..B.B.B.\n.B.BWB.B\n..BW.WB.\n........\n........\n........\n";

        static ulong Count(Position p, int depth, ref ulong terminals)
        {
            var moves = new List<Move>();
            Rules.LegalMoves(p, moves);
            if (depth == 0) return 1;
            ulong total = 0;
            foreach (var m in moves)
            {
                var q = p.Clone();
                if (Rules.Apply(q, m) != Side.None) { terminals++; total++; }
                else total += Count(q, depth - 1, ref terminals);
            }
            return total;
        }

        [Test]
        public void StartPositionMoveTreeMatchesEngine()
        {
            ulong[] expected = { 22, 484, 11132, 256036 };
            for (int d = 1; d <= expected.Length; d++)
            {
                ulong terminals = 0;
                Assert.AreEqual(expected[d - 1], Count(Position.Start(), d, ref terminals), $"depth {d}");
                Assert.AreEqual(0UL, terminals, $"depth {d} terminals");
            }
        }

        [Test]
        public void TacticalPositionMoveTreeMatchesEngineIncludingWins()
        {
            Assert.IsTrue(Position.TryParse(Puzzle3, out Position p, out string err), err);
            ulong[] expected = { 4, 84, 468, 10672, 56498 };
            ulong[] expectedTerminals = { 0, 0, 0, 0, 3929 };
            for (int d = 1; d <= expected.Length; d++)
            {
                ulong terminals = 0;
                Assert.AreEqual(expected[d - 1], Count(p, d, ref terminals), $"depth {d}");
                Assert.AreEqual(expectedTerminals[d - 1], terminals, $"depth {d} terminals");
            }
        }

        [Test]
        public void StartPositionHas16PiecesPerSideAnd22Moves()
        {
            var p = Position.Start();
            Rules.CountPieces(p, out int w, out int b);
            Assert.AreEqual(16, w);
            Assert.AreEqual(16, b);
            Assert.AreEqual(22, Rules.LegalMoves(p, new List<Move>()));
            Assert.AreEqual(Side.None, Rules.Winner(p));
        }

        [Test]
        public void StraightMoveCannotCapture()
        {
            var p = new Position();
            p[3, 3] = Cell.White;
            p[3, 4] = Cell.Black;
            Assert.IsFalse(Rules.IsLegal(p, 3, 3, 3));
        }

        [Test]
        public void DiagonalMoveCapturesAndOwnPieceBlocks()
        {
            var p = new Position();
            p[3, 3] = Cell.White;
            p[4, 4] = Cell.Black;
            p[2, 4] = Cell.White;
            Assert.IsTrue(Rules.IsLegal(p, 3, 3, 4));
            Assert.IsFalse(Rules.IsLegal(p, 3, 3, 2));
            Assert.IsTrue(Rules.IsCapture(p, new Move(3, 3, 4, 4)));
        }

        [Test]
        public void ReachingFarRowWinsAndCapturingEverythingWins()
        {
            var p = new Position();
            p[2, 6] = Cell.White;
            p[5, 5] = Cell.Black;
            Assert.AreEqual(Side.White, Rules.Apply(p, new Move(2, 6, 2, 7)));

            var q = new Position();
            q[2, 3] = Cell.White;
            q[3, 4] = Cell.Black;
            Assert.AreEqual(Side.White, Rules.Apply(q, new Move(2, 3, 3, 4)));
        }

        [Test]
        public void BoardTextRoundTripAndMoveNotation()
        {
            string start = "BBBBBBBB\nBBBBBBBB\n........\n........\n........\n........\nWWWWWWWW\nWWWWWWWW\n";
            Assert.IsTrue(Position.TryParse(start, out Position p, out string err), err);
            Assert.AreEqual(start, p.ToBoardText());
            Assert.AreEqual(start, Position.Start().ToBoardText());
            Assert.AreEqual("a1b", new Move(0, 1, 1, 2).ToString());
            Assert.IsTrue(Move.TryParse("a1b", Side.White, out Move m));
            Assert.AreEqual(new Move(0, 1, 1, 2), m);
            Assert.IsFalse(Position.TryParse("BBBB", out _, out _));
        }

        [Test]
        public void SquareGeometryRoundTrips()
        {
            for (int c = 0; c < Position.Size; c++)
                for (int r = 0; r < Position.Size; r++)
                {
                    BoardGeometry.SquareCenter(c, r, 0.05f, out float x, out float z);
                    Assert.IsTrue(BoardGeometry.TryGetSquare(x, z, 0.05f, out int c2, out int r2));
                    Assert.AreEqual(c, c2);
                    Assert.AreEqual(r, r2);
                }
            Assert.IsFalse(BoardGeometry.TryGetSquare(1f, 0f, 0.05f, out _, out _));
        }

        [Test]
        public void PresetsParseIntoThreeDifficulties()
        {
            string text = "# comment\n" +
                          "easy | Easy | ab(deep=6)@3.x@1 | note\n" +
                          "hard | Hard | ab(deep=6)@3.y@1 | note\n";
            var list = AgentPresets.Parse(text);
            Assert.AreEqual(2, list.Count);
            Assert.AreEqual("ab(deep=6)@3.y@1", AgentPresets.FindByRole(list, "hard").CanonicalId);
        }

        [Test]
        public void MoveLogWritesNumberedLinesAndTruncates()
        {
            var log = new MoveLog();
            log.Add(new Move(1, 1, 1, 2), false);
            log.Add(new Move(6, 6, 6, 5), false);
            log.Add(new Move(2, 3, 3, 4), true);
            Assert.AreEqual("1. b2-b3  g7-g6\n2. c4xd5", log.Format());
            Assert.AreEqual(2, log.Lines);
            Assert.IsNull(log.Result);
            log.TruncateTo(1);
            Assert.AreEqual("1. b2-b3", log.Format());
        }

        [Test]
        public void MoveLogMarksTheWinningMoveAndAddsTheResult()
        {
            var white = new MoveLog();
            white.Add(new Move(0, 6, 0, 7), false, true);
            Assert.AreEqual("1. a7-a8#\n1-0", white.Format());

            var black = new MoveLog();
            black.Add(new Move(1, 1, 1, 2), false);
            black.Add(new Move(6, 1, 7, 0), true, true);
            Assert.AreEqual("1. b2-b3  g2xh1#\n0-1", black.Format());
            black.TruncateTo(1);
            Assert.IsNull(black.Result);
        }

        [Test]
        public void PiecesAreSolidToThePointer()
        {
            // From the near side and above, aimed at the middle of the top of the piece on d2.
            const float size = 0.05f, radius = 0.018f, height = 0.024f;
            BoardGeometry.SquareCenter(3, 1, size, out float x, out float z);
            float oy = 0.2f, oz = -0.4f, dy = height - oy, dz = z - oz;
            System.Func<int, int, bool> onD2 = (c, r) => c == 3 && r == 1;

            Assert.IsTrue(BoardGeometry.TryPickSolid(x, oy, oz, 0f, dy, dz, size, radius, height, onD2, out int col, out int row, out float t));
            Assert.AreEqual((3, 1), (col, row));
            Assert.AreEqual(1f, t, 1e-4f);

            // Without the piece the same ray reaches the square behind, and so does one that passes beside it.
            BoardGeometry.TryPickSolid(x, oy, oz, 0f, dy, dz, size, radius, height, (c, r) => false, out col, out row, out _);
            Assert.AreEqual((3, 2), (col, row));
            BoardGeometry.TryPickSolid(x + 0.022f, oy, oz, 0f, dy, dz, size, radius, height, onD2, out col, out row, out _);
            Assert.AreEqual((3, 2), (col, row));
        }

        [Test]
        public void VoteWindowKeepsTheLongestHeldValueThroughAFlick()
        {
            var votes = new VoteWindow<int>();
            Assert.IsFalse(votes.TryWinner(out _));
            votes.Add(0.00f, 0.01f, 7);
            votes.Add(0.01f, 0.01f, 7);
            votes.Add(0.02f, 0.01f, 9);
            votes.TryWinner(out int winner);
            Assert.AreEqual(7, winner);

            // A tie goes to the newer value.
            votes.Add(0.03f, 0.01f, 9);
            votes.TryWinner(out winner);
            Assert.AreEqual(9, winner);

            // Everything old is forgotten, but the newest sample stays.
            votes.Trim(1f, 0.2f);
            Assert.IsTrue(votes.TryWinner(out winner));
            Assert.AreEqual(9, winner);
        }

        [Test]
        public void EveryAiStrengthTakesAWinningMove()
        {
            var p = new Position();
            p[2, 6] = Cell.White;
            p[0, 0] = Cell.White;
            p[5, 3] = Cell.Black;
            var rng = new System.Random(1);
            foreach (AiStrength s in new[] { AiStrength.Easy, AiStrength.Normal, AiStrength.Hard })
                for (int i = 0; i < 20; i++)
                    Assert.AreEqual(7, SimpleAI.Choose(p, s, rng).Dy, s.ToString());
        }

        [Test]
        public void FlickGoesTheWayTheStickPointsForTheViewer()
        {
            // Viewer on White's side (negative Z), then on Black's, then to the left of the board.
            QuickMove.StickToBoard(1f, 0f, 0f, -0.5f, out float x, out float z);
            Assert.AreEqual((1f, 0f), (x, z));
            QuickMove.StickToBoard(0f, 1f, 0.1f, -0.5f, out x, out z);
            Assert.AreEqual((0f, 1f), (x, z));
            QuickMove.StickToBoard(1f, 0f, 0f, 0.5f, out x, out z);
            Assert.AreEqual((-1f, 0f), (x, z));
            QuickMove.StickToBoard(1f, 0f, -0.5f, 0f, out x, out z);
            Assert.AreEqual((0f, -1f), (x, z));
        }

        [Test]
        public void FlickNamesOneOfThreeColumnsOrNothing()
        {
            void Expect(float x, float z, Side mover, int want)
            {
                Assert.IsTrue(QuickMove.TryColumnStep(x, z, mover, out int step), $"{x},{z}");
                Assert.AreEqual(want, step, $"{x},{z}");
            }
            Expect(0f, 1f, Side.White, 0);
            Expect(0.3f, 0.95f, Side.White, 0);
            Expect(0.7f, 0.7f, Side.White, 1);
            Expect(-1f, 0f, Side.White, -1);
            // Black moves toward negative Z, and a positive X is still a higher column.
            Expect(0f, -1f, Side.Black, 0);
            Expect(0.7f, -0.7f, Side.Black, 1);
            Assert.IsFalse(QuickMove.TryColumnStep(0f, -1f, Side.White, out _));
            Assert.IsFalse(QuickMove.TryColumnStep(0f, 1f, Side.Black, out _));
        }

        [Test]
        public void PremoveAllowsWhatTheReplyCouldMakeLegal()
        {
            var p = new Position();
            p[3, 2] = Cell.White;
            p[4, 3] = Cell.White;
            p[3, 3] = Cell.Black;
            p.SideToMove = Side.Black;
            // Straight into an enemy that may move away, a diagonal onto an own piece to take back, and an empty diagonal.
            Assert.IsTrue(QuickMove.CanPremove(p, new Move(3, 2, 3, 3), Side.White));
            Assert.IsTrue(QuickMove.CanPremove(p, new Move(3, 2, 4, 3), Side.White));
            Assert.IsTrue(QuickMove.CanPremove(p, new Move(3, 2, 2, 3), Side.White));
            // Off the board, two columns over, or not an own piece.
            Assert.IsFalse(QuickMove.CanPremove(p, new Move(3, 2, 5, 3), Side.White));
            Assert.IsFalse(QuickMove.CanPremove(p, new Move(3, 3, 3, 4), Side.White));
            // Straight onto an own piece can never become legal in one reply.
            p[3, 3] = Cell.White;
            Assert.IsFalse(QuickMove.CanPremove(p, new Move(3, 2, 3, 3), Side.White));
        }
    }
}
