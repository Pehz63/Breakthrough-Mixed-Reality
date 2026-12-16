using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BreakthroughGame
{
    /// <summary>
    /// Draws the 8x8 board and the pieces as a view of a Position. The transform of this object is the
    /// board center, with +Y up and +Z pointing from White's home row toward Black's.
    /// Holds no game state beyond which GameObject sits on which square.
    /// </summary>
    public class BoardView : MonoBehaviour
    {
        [Header("Size (meters)")]
        public float squareSize = 0.05f;
        public float tileThickness = 0.008f;
        public float pieceHeight = 0.012f;
        [Range(0.5f, 0.95f)] public float pieceDiameterFraction = 0.72f;

        [Header("Materials")]
        public Material lightMat;
        public Material darkMat;
        public Material whiteMat;
        public Material blackMat;
        public Material selectMat;
        public Material legalMat;
        public Material captureMat;

        readonly GameObject[,] pieces = new GameObject[Position.Size, Position.Size];
        readonly Cell[,] pieceCells = new Cell[Position.Size, Position.Size];
        readonly List<GameObject> markers = new List<GameObject>();
        Transform tiles;
        Side breathing = Side.None;

        [Header("Grabbing")]
        [Tooltip("Translucent material for the ghost that shows where a held piece will land. Falls back to the piece material.")]
        public Material ghostWhiteMat;
        public Material ghostBlackMat;
        [Tooltip("Translucent highlight on the square the pointer ray is over.")]
        public Material pointerMat;
        [Tooltip("Very translucent material for the debug view of touch volumes.")]
        public Material debugMat;
        GameObject pointerTile;
        [Tooltip("How high above the board a held piece floats (meters).")]
        public float holdHeight = 0.035f;

        GameObject held;
        Vector3 heldTarget;
        bool heldDirect;
        GameObject ghost;
        GameObject hover;

        [Header("Turn indicator")]
        [Tooltip("Seconds for one full grow-and-shrink cycle of the side to move.")]
        public float breathPeriod = 2.4f;
        [Tooltip("Peak size change as a fraction of normal size.")]
        [Range(0f, 0.3f)] public float breathAmount = 0.08f;

        [Header("Hint arrows")]
        [Tooltip("Material for the best recommended move.")]
        public Material arrowMat;
        [Tooltip("Material for the other recommended moves.")]
        public Material arrowAltMat;
        readonly List<GameObject> arrows = new List<GameObject>();
        GameObject premoveArrow;
        static readonly Color PremoveColor = new Color(0.75f, 0.3f, 1f, 0.9f);

        /// <summary>How long a moved piece takes to slide to its square.</summary>
        public const float SlideSeconds = 0.25f;

        public float HalfExtent => Position.Size * squareSize * 0.5f;

        void Awake() => BuildTiles();

        /// <summary>Makes the given side's pieces slowly grow and shrink. Side.None stops all breathing.</summary>
        public void SetBreathing(Side side) => breathing = side;

        void Update()
        {
            float d = squareSize * pieceDiameterFraction;
            float wave = Mathf.Sin(Time.time * (2f * Mathf.PI / breathPeriod));
            for (int c = 0; c < Position.Size; c++)
                for (int r = 0; r < Position.Size; r++)
                {
                    var p = pieces[c, r];
                    if (p == null) continue;
                    Cell cell = pieceCells[c, r];
                    bool active = (cell == Cell.White && breathing == Side.White) || (cell == Cell.Black && breathing == Side.Black);
                    float k = active ? 1f + breathAmount * wave : 1f;
                    if (p == hover) k *= 1.18f;
                    p.transform.localScale = new Vector3(d * k, pieceHeight * 0.5f * k, d * k);
                }

            if (held != null)
            {
                // Ease toward the target so hand jitter does not shake the piece.
                // A piece in the hand tracks it closely. A piece on a ray eases in more.
                float follow = 1f - Mathf.Exp(-(heldDirect ? 40f : 25f) * Time.deltaTime);
                held.transform.localPosition = Vector3.Lerp(held.transform.localPosition, heldTarget, follow);
            }
        }

        // ---------- Holding a piece ----------

        /// <summary>
        /// Intersects a world ray with the board surface and returns the point in board space. The held piece floats
        /// above this point, so it stays under the pointer reticle. Using the raised plane instead would shift it
        /// toward the user by about a square at a typical pointing angle.
        /// </summary>
        public bool TryHoldPoint(Ray worldRay, out Vector3 local)
        {
            local = default;
            var plane = new Plane(transform.up, transform.position);
            if (!plane.Raycast(worldRay, out float t) || t > 10f) return false;
            local = transform.InverseTransformPoint(worldRay.GetPoint(t));
            return true;
        }

        /// <summary>
        /// Starts lifting the piece on a square. Returns false when the square is empty.
        /// A direct hold follows a hand and keeps whatever height it is given. A ray hold floats at holdHeight.
        /// </summary>
        public bool BeginHold(int col, int row, bool direct = false)
        {
            held = pieces[col, row];
            if (held == null) return false;
            heldDirect = direct;
            heldTarget = held.transform.localPosition;
            if (!direct) heldTarget.y = holdHeight;
            return true;
        }

        /// <summary>Sets the exact board-space position of a piece held in the hand. It never sinks into the board.</summary>
        public void MoveHoldLocal(Vector3 local)
        {
            local.y = Mathf.Max(local.y, pieceHeight * 0.5f);
            heldTarget = local;
        }

        /// <summary>Highlights the square the pointer ray is over. Pass -1 to hide.</summary>
        public void SetPointerSquare(int col, int row)
        {
            if (col < 0 || row < 0 || pointerMat == null)
            {
                if (pointerTile != null) pointerTile.SetActive(false);
                return;
            }
            if (pointerTile == null)
            {
                pointerTile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pointerTile.name = "Pointer Square";
                DestroyCollider(pointerTile);
                pointerTile.transform.SetParent(transform, false);
                var mr = pointerTile.GetComponent<MeshRenderer>();
                mr.sharedMaterial = pointerMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            BoardGeometry.SquareCenter(col, row, squareSize, out float x, out float z);
            pointerTile.transform.localPosition = new Vector3(x, 0.0004f, z);
            pointerTile.transform.localScale = new Vector3(squareSize * 0.96f, 0.0006f, squareSize * 0.96f);
            pointerTile.SetActive(true);
        }

        /// <summary>Enlarges the piece on a square to show it can be grabbed. Pass -1 to clear.</summary>
        public void SetHover(int col, int row)
        {
            hover = col >= 0 && row >= 0 ? pieces[col, row] : null;
        }

        /// <summary>Sets where the held piece floats, in board space. Height is fixed.</summary>
        public void MoveHold(Vector3 local) => heldTarget = new Vector3(local.x, holdHeight, local.z);

        /// <summary>Puts the held piece back on its square without moving it in the game.</summary>
        public void ReturnHeld(int col, int row)
        {
            HideGhost();
            if (held == null) return;
            StartCoroutine(Slide(held.transform, PieceLocalPosition(col, row), 0f));
            held = null;
        }

        /// <summary>Shows a translucent copy of the held piece on the square it would land on.</summary>
        public void ShowGhost(int col, int row, Cell cell, bool capture)
        {
            if (ghost == null)
            {
                ghost = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ghost.name = "Ghost";
                DestroyCollider(ghost);
                ghost.transform.SetParent(transform, false);
                var gr = ghost.GetComponent<MeshRenderer>();
                gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                gr.receiveShadows = false;
            }
            float d = squareSize * pieceDiameterFraction;
            // A slightly taller body keeps the ghost from fighting the captured piece it covers.
            ghost.transform.localScale = new Vector3(d, pieceHeight * 0.5f * 1.15f, d);
            ghost.transform.localPosition = PieceLocalPosition(col, row) + new Vector3(0f, capture ? 0.004f : 0.001f, 0f);
            var mat = cell == Cell.White ? (ghostWhiteMat != null ? ghostWhiteMat : whiteMat) : (ghostBlackMat != null ? ghostBlackMat : blackMat);
            ghost.GetComponent<MeshRenderer>().sharedMaterial = mat;
            ghost.SetActive(true);
        }

        public void HideGhost()
        {
            if (ghost != null) ghost.SetActive(false);
        }

        /// <summary>Thickness in board units. The tiles keep their top surface at height zero.</summary>
        public void SetTileThickness(float thickness)
        {
            tileThickness = thickness;
            if (tiles == null) return;
            foreach (Transform t in tiles)
            {
                t.localPosition = new Vector3(t.localPosition.x, -thickness * 0.5f, t.localPosition.z);
                t.localScale = new Vector3(t.localScale.x, thickness, t.localScale.z);
            }
        }

        void BuildTiles()
        {
            if (tiles != null) return;
            var parent = tiles = new GameObject("Tiles").transform;
            parent.SetParent(transform, false);
            for (int c = 0; c < Position.Size; c++)
                for (int r = 0; r < Position.Size; r++)
                {
                    var t = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    t.name = $"Tile {(char)('a' + c)}{r}";
                    DestroyCollider(t);
                    t.transform.SetParent(parent, false);
                    BoardGeometry.SquareCenter(c, r, squareSize, out float x, out float z);
                    t.transform.localPosition = new Vector3(x, -tileThickness * 0.5f, z);
                    t.transform.localScale = new Vector3(squareSize, tileThickness, squareSize);
                    var mr = t.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = BoardGeometry.IsDark(c, r) ? darkMat : lightMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
        }

        static void DestroyCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
        }

        Vector3 PieceLocalPosition(int col, int row)
        {
            BoardGeometry.SquareCenter(col, row, squareSize, out float x, out float z);
            return new Vector3(x, pieceHeight * 0.5f, z);
        }

        GameObject CreatePiece(Cell cell, int col, int row)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            p.name = $"{cell} piece";
            DestroyCollider(p);
            p.transform.SetParent(transform, false);
            float d = squareSize * pieceDiameterFraction;
            // The built-in cylinder is 2 units tall and 1 unit wide.
            p.transform.localScale = new Vector3(d, pieceHeight * 0.5f, d);
            p.transform.localPosition = PieceLocalPosition(col, row);
            var mr = p.GetComponent<MeshRenderer>();
            mr.sharedMaterial = cell == Cell.White ? whiteMat : blackMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return p;
        }

        /// <summary>Destroys all pieces and markers and recreates them from the position.</summary>
        public void Rebuild(Position pos)
        {
            BuildTiles();
            StopAllCoroutines();
            held = null;
            hover = null;
            HideGhost();
            ClearMarkers();
            for (int c = 0; c < Position.Size; c++)
                for (int r = 0; r < Position.Size; r++)
                {
                    if (pieces[c, r] != null) Destroy(pieces[c, r]);
                    pieces[c, r] = null;
                    Cell cell = pos[c, r];
                    pieceCells[c, r] = cell;
                    if (cell != Cell.Empty) pieces[c, r] = CreatePiece(cell, c, r);
                }
        }

        /// <summary>Moves a piece view, removing the captured piece first when the move captures.</summary>
        public void ApplyMove(Move m)
        {
            var moving = pieces[m.Sx, m.Sy];
            var captured = pieces[m.Dx, m.Dy];
            if (captured != null) Destroy(captured);
            pieces[m.Dx, m.Dy] = moving;
            pieceCells[m.Dx, m.Dy] = pieceCells[m.Sx, m.Sy];
            pieces[m.Sx, m.Sy] = null;
            pieceCells[m.Sx, m.Sy] = Cell.Empty;
            // A piece dropped from the hand already floats, so it settles without the hop.
            float hop = moving == held ? 0f : squareSize * 0.6f;
            if (moving == held) held = null;
            HideGhost();
            if (moving != null) StartCoroutine(Slide(moving.transform, PieceLocalPosition(m.Dx, m.Dy), hop));
        }

        IEnumerator Slide(Transform piece, Vector3 target, float lift)
        {
            Vector3 start = piece.localPosition;
            for (float t = 0f; t < SlideSeconds; t += Time.deltaTime)
            {
                if (piece == null) yield break;
                float k = t / SlideSeconds;
                k = k * k * (3f - 2f * k);
                Vector3 p = Vector3.Lerp(start, target, k);
                p.y += Mathf.Sin(k * Mathf.PI) * lift;
                piece.localPosition = p;
                yield return null;
            }
            if (piece != null) piece.localPosition = target;
        }

        /// <summary>Draws an arrow for each recommended move, just above the pieces. The first is the best one.</summary>
        public void ShowArrows(IList<Move> moves)
        {
            HideArrows();
            for (int i = 0; i < moves.Count; i++)
            {
                if (i >= arrows.Count) arrows.Add(MakeArrow());
                var go = arrows[i];
                // Lower ranks sit slightly lower, so the best arrow is on top where they cross.
                ShapeArrow(go, moves[i], i == 0 ? 1f : 0.65f, pieceHeight * 0.6f + 0.008f - i * 0.0006f);
                go.GetComponent<MeshRenderer>().sharedMaterial = i == 0 || arrowAltMat == null ? arrowMat : arrowAltMat;
                go.SetActive(true);
            }
        }

        /// <summary>Draws the move that is queued to play after the computer's reply.</summary>
        public void ShowPremove(Move m)
        {
            if (premoveArrow == null)
            {
                premoveArrow = MakeArrow();
                premoveArrow.name = "Premove Arrow";
                var mat = new Material(arrowMat);
                mat.SetColor("_BaseColor", PremoveColor);
                premoveArrow.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            ShapeArrow(premoveArrow, m, 1.2f, pieceHeight * 0.6f + 0.009f);
            premoveArrow.SetActive(true);
        }

        public void HidePremove()
        {
            if (premoveArrow != null) premoveArrow.SetActive(false);
        }

        /// <param name="k">Width relative to a normal arrow.</param>
        void ShapeArrow(GameObject go, Move m, float k, float lift)
        {
            Vector3 from = PieceLocalPosition(m.Sx, m.Sy), to = PieceLocalPosition(m.Dx, m.Dy);
            Vector3 dir = (to - from).normalized;
            var side = new Vector3(dir.z, 0f, -dir.x);
            Vector3 tail = from + dir * squareSize * 0.1f, tip = to + dir * squareSize * 0.2f;
            Vector3 neck = tip - dir * squareSize * 0.38f * k;
            Vector3 shaft = side * squareSize * 0.09f * k, head = side * squareSize * 0.24f * k;
            var up = new Vector3(0f, lift, 0f);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            mesh.Clear();
            mesh.vertices = new[]
            {
                tail - shaft + up, neck - shaft + up, neck + shaft + up, tail + shaft + up,
                neck - head + up, tip + up, neck + head + up,
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        public void HideArrows()
        {
            foreach (var a in arrows) if (a != null) a.SetActive(false);
        }

        GameObject MakeArrow()
        {
            var go = new GameObject("Hint Arrow");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = new Mesh { name = "Hint Arrow" };
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        public void ClearMarkers()
        {
            foreach (var m in markers) if (m != null) Destroy(m);
            markers.Clear();
        }

        void AddMarker(int col, int row, Material mat, float scale)
        {
            var m = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            m.name = "Marker";
            DestroyCollider(m);
            m.transform.SetParent(transform, false);
            BoardGeometry.SquareCenter(col, row, squareSize, out float x, out float z);
            float d = squareSize * scale;
            m.transform.localPosition = new Vector3(x, 0.0012f, z);
            m.transform.localScale = new Vector3(d, 0.0005f, d);
            var mr = m.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            markers.Add(m);
        }

        /// <summary>Highlights the selected square and its destinations. Capturing destinations use a different color.</summary>
        public void ShowSelection(int col, int row, IList<Move> destinations, Position pos)
        {
            ClearMarkers();
            AddMarker(col, row, selectMat, 0.98f);
            foreach (var d in destinations)
            {
                // A capture marker is wider than the piece it sits under, so it shows as a red ring around it.
                bool capture = pos[d.Dx, d.Dy] != Cell.Empty;
                AddMarker(d.Dx, d.Dy, capture ? captureMat : legalMat, capture ? 0.94f : 0.6f);
            }
        }

        /// <summary>
        /// The square a world ray points at. Pieces are solid, so pointing at any part of one picks its square and not
        /// the square behind it. <paramref name="solid"/> narrows which pieces stop the ray. Null means all of them.
        /// </summary>
        public bool TryPickSolid(Ray worldRay, Position pos, out int col, out int row, out float distance,
            System.Func<int, int, bool> solid = null)
        {
            // InverseTransformVector keeps the board's scale, so the ray parameter stays a world distance.
            Vector3 o = transform.InverseTransformPoint(worldRay.origin);
            Vector3 d = transform.InverseTransformVector(worldRay.direction);
            bool hit = BoardGeometry.TryPickSolid(o.x, o.y, o.z, d.x, d.y, d.z, squareSize,
                squareSize * pieceDiameterFraction * 0.5f, pieceHeight,
                (c, r) => pos[c, r] != Cell.Empty && (solid == null || solid(c, r)), out col, out row, out distance);
            return hit && distance < 10f;
        }
    }
}
