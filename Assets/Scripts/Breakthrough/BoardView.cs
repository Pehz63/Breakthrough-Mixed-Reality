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
        bool tilesBuilt;
        Side breathing = Side.None;

        [Header("Turn indicator")]
        [Tooltip("Seconds for one full grow-and-shrink cycle of the side to move.")]
        public float breathPeriod = 2.4f;
        [Tooltip("Peak size change as a fraction of normal size.")]
        [Range(0f, 0.3f)] public float breathAmount = 0.08f;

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
                    p.transform.localScale = new Vector3(d * k, pieceHeight * 0.5f * k, d * k);
                }
        }

        void BuildTiles()
        {
            if (tilesBuilt) return;
            tilesBuilt = true;
            var parent = new GameObject("Tiles").transform;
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
            if (moving != null) StartCoroutine(Slide(moving.transform, PieceLocalPosition(m.Dx, m.Dy)));
        }

        IEnumerator Slide(Transform piece, Vector3 target)
        {
            Vector3 start = piece.localPosition;
            const float duration = 0.25f;
            float lift = squareSize * 0.6f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                if (piece == null) yield break;
                float k = t / duration;
                k = k * k * (3f - 2f * k);
                Vector3 p = Vector3.Lerp(start, target, k);
                p.y += Mathf.Sin(k * Mathf.PI) * lift;
                piece.localPosition = p;
                yield return null;
            }
            if (piece != null) piece.localPosition = target;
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

        /// <summary>Intersects a world-space ray with the board plane and returns the square under it, if any.</summary>
        public bool TryPick(Ray worldRay, out int col, out int row)
        {
            col = row = -1;
            var plane = new Plane(transform.up, transform.position);
            if (!plane.Raycast(worldRay, out float t) || t > 10f) return false;
            Vector3 local = transform.InverseTransformPoint(worldRay.GetPoint(t));
            return BoardGeometry.TryGetSquare(local.x, local.z, squareSize, out col, out row);
        }
    }
}
