using System;
using TMPro;
using UnityEngine;

namespace BreakthroughGame
{
    /// <summary>
    /// The scoresheet left of the board: numbered moves with a column for each side, then the result.
    /// Scrolls with its buttons, by dragging the list, or with a thumbstick. Clicking a move goes back to before it.
    /// </summary>
    public class MovesPanel : FloatingPanel
    {
        const int Rows = 10;
        const float LineHeight = 0.025f;
        const float Width = 0.24f;
        const int PageStep = 5;
        // Across the list: left of the split is White's move (and the number), right of it is Black's.
        const float ColumnSplit = 0.008f, ListRight = 0.1f;
        const float WhiteX = -0.032f, BlackX = 0.048f;

        class Row
        {
            public GameObject stripe;
            public MeshRenderer stripeRenderer;
            public TextMeshPro number, white, black;
        }

        readonly Action close;
        readonly Row[] rows = new Row[Rows];
        MoveLog log;
        /// <summary>How many lines the view is scrolled back from the newest one.</summary>
        int back;
        int total, first;
        /// <summary>The move under the pointer, and the first move a click on it would take back. -1 for none.</summary>
        int hoverPly = -1, undoFrom = -1;
        bool dragged;
        GameObject hoverBox;
        TextMeshPro emptyText, hintText;
        PanelButton older, newer, latest;
        Collider listArea;
        GameObject track, thumb;
        float dragStartY;
        int dragStartBack;

        public MovesPanel(Action close, Action<Collider, Action> register, PanelStyle style) : base(register, style)
        {
            this.close = close;
        }

        public void Build()
        {
            CreateRoot("Moves Panel");
            AddTitle("Moves", 0f, Width, () => close());

            const float headerY = -0.036f;
            Column(WhiteX, headerY, 0.075f, TextAlignmentOptions.Left, "White").color = Faint;
            Column(BlackX, headerY, 0.075f, TextAlignmentOptions.Left, "Black").color = Faint;

            const float firstY = -0.064f;
            for (int i = 0; i < Rows; i++)
            {
                float y = firstY - i * LineHeight;
                var row = rows[i] = new Row();
                row.stripe = AddBox(Root, "Stripe", new Vector3(-0.006f, y, 0.0045f), new Vector3(0.212f, LineHeight, 0.0005f), style.stripe);
                row.stripeRenderer = row.stripe.GetComponent<MeshRenderer>();
                row.number = Column(-0.092f, y, 0.03f, TextAlignmentOptions.Right, "");
                row.number.color = Faint;
                row.white = Column(WhiteX, y, 0.075f, TextAlignmentOptions.Left, "");
                row.black = Column(BlackX, y, 0.075f, TextAlignmentOptions.Left, "");
            }
            hoverBox = AddBox(Root, "Hover", new Vector3(WhiteX, firstY, 0.0035f), new Vector3(0.076f, LineHeight, 0.0005f), style.selected);
            hoverBox.SetActive(false);

            float listHeight = Rows * LineHeight;
            float listCenter = firstY - (Rows - 1) * LineHeight * 0.5f;
            listArea = AddTouchArea("Move List Area", new Vector3(0f, listCenter, 0.001f), new Vector3(Width - 0.01f, listHeight, 0.002f));
            emptyText = Column(0f, listCenter, 0.2f, TextAlignmentOptions.Center, "No moves yet");
            emptyText.color = Faint;
            track = AddBox(Root, "Scroll Track", new Vector3(0.108f, listCenter, 0.004f), new Vector3(0.006f, listHeight, 0.001f), style.stripe);
            thumb = AddBox(Root, "Scroll Thumb", new Vector3(0.108f, listCenter, 0.0028f), new Vector3(0.006f, listHeight, 0.001f), style.selected);

            float lastY = firstY - (Rows - 1) * LineHeight;
            hintText = Column(0f, lastY - 0.028f, Width, TextAlignmentOptions.Center, "");
            hintText.fontSize = 0.14f;
            hintText.color = Faint;

            float footerY = lastY - 0.064f;
            older = AddButton(new Vector3(-0.074f, footerY, 0f), 0.068f, "Older", () => Scroll(PageStep));
            newer = AddButton(new Vector3(0f, footerY, 0f), 0.068f, "Newer", () => Scroll(-PageStep));
            latest = AddButton(new Vector3(0.074f, footerY, 0f), 0.068f, "Latest", () => Scroll(-back));

            AddPlate(Width, 0f, footerY);
        }

        TextMeshPro Column(float x, float y, float width, TextAlignmentOptions align, string text)
        {
            var t = AddText(Root, new Vector3(x, y, -0.005f), new Vector2(width, LineHeight), align);
            t.text = text;
            return t;
        }

        /// <summary>
        /// Draws the log. While the player is reading back, new moves do not push the view along. Undo and New Game
        /// return to the newest move.
        /// </summary>
        public void Show(MoveLog moves)
        {
            log = moves;
            int count = moves.Lines + (moves.Result != null ? 1 : 0);
            if (count < total) back = 0;
            else if (back > 0) back += count - total;
            total = count;
            Redraw();
        }

        /// <summary>Positive values move toward the start of the game.</summary>
        public void Scroll(int lines)
        {
            back += lines;
            Redraw();
        }

        /// <summary>The part of the panel that can be clicked and dragged.</summary>
        public Collider ListArea => listArea;

        /// <summary>Whether the pointer has moved far enough since BeginDrag for it to be a scroll and not a click.</summary>
        public bool Dragged => dragged;

        /// <summary>The move at a point on the list, counting White's first as 0. -1 for none.</summary>
        public int PlyAt(Vector3 worldPoint)
        {
            if (log == null) return -1;
            Vector3 p = Root.InverseTransformPoint(worldPoint);
            float top = listArea.transform.localPosition.y + Rows * LineHeight * 0.5f;
            int row = Mathf.FloorToInt((top - p.y) / LineHeight);
            if (row < 0 || row >= Rows || p.x > ListRight) return -1;
            int ply = (first + row) * 2 + (p.x > ColumnSplit ? 1 : 0);
            return ply < log.Count ? ply : -1;
        }

        /// <summary>Marks the move under the pointer and strikes out everything a click would take back.</summary>
        public void SetHover(int ply, int from)
        {
            if (ply == hoverPly && from == undoFrom) return;
            hoverPly = ply;
            undoFrom = from;
            Redraw();
        }

        public void BeginDrag(Ray ray)
        {
            TryPanelHeight(ray, out dragStartY);
            dragStartBack = back;
            dragged = false;
        }

        /// <summary>The list follows the pointer, so pulling down shows earlier moves.</summary>
        public void Drag(Ray ray)
        {
            if (!TryPanelHeight(ray, out float y)) return;
            float moved = dragStartY - y;
            // A click wobbles a little, so small movements do not count.
            if (!dragged && Mathf.Abs(moved) < LineHeight * 0.8f) return;
            dragged = true;
            back = dragStartBack + Mathf.RoundToInt(moved / LineHeight);
            Redraw();
        }

        void WriteMove(TextMeshPro text, int ply)
        {
            bool going = undoFrom >= 0 && ply >= undoFrom;
            text.text = ply >= log.Count ? "" : going ? "<s>" + log[ply] + "</s>" : log[ply];
            text.color = going && ply != hoverPly ? Faint : Color.white;
        }

        /// <summary>How far up the panel a ray crosses its plane.</summary>
        bool TryPanelHeight(Ray ray, out float y)
        {
            y = 0f;
            var plane = new Plane(Root.forward, Root.position);
            if (!plane.Raycast(ray, out float t)) return false;
            y = Root.InverseTransformPoint(ray.GetPoint(t)).y;
            return true;
        }

        void Redraw()
        {
            if (log == null) return;
            int max = Mathf.Max(0, total - Rows);
            back = Mathf.Clamp(back, 0, max);
            first = max - back;

            for (int i = 0; i < Rows; i++)
            {
                var row = rows[i];
                int line = first + i;
                bool isMove = line < log.Lines;
                bool isResult = !isMove && line < total;
                bool isLatest = isMove && line == log.Lines - 1;

                row.stripe.SetActive(isResult || isLatest || (isMove && line % 2 == 1));
                row.stripeRenderer.sharedMaterial = isLatest || isResult ? style.highlight : style.stripe;
                row.number.text = isMove ? (line + 1) + "." : "";
                if (isResult)
                {
                    string result = "<b>" + log.Result + "  " + (log.Result == "1-0" ? "White" : "Black") + " wins</b>";
                    row.white.text = undoFrom >= 0 ? "<s>" + result + "</s>" : result;
                    row.white.color = undoFrom >= 0 ? Faint : Color.white;
                    row.black.text = "";
                }
                else
                {
                    WriteMove(row.white, line * 2);
                    WriteMove(row.black, line * 2 + 1);
                }
            }

            int hoverRow = hoverPly / 2 - first;
            bool hovering = hoverPly >= 0 && hoverPly < log.Count && hoverRow >= 0 && hoverRow < Rows;
            hoverBox.SetActive(hovering);
            if (hovering)
            {
                Vector3 cell = rows[hoverRow].number.transform.localPosition;
                hoverBox.transform.localPosition = new Vector3(hoverPly % 2 == 0 ? WhiteX : BlackX, cell.y, hoverBox.transform.localPosition.z);
            }
            int taken = undoFrom >= 0 ? log.Count - undoFrom : 0;
            hintText.text = taken > 0 ? "Undo " + taken + (taken == 1 ? " move" : " moves")
                : log.Count > 0 ? "Click a move to undo it" : "";

            emptyText.gameObject.SetActive(total == 0);
            older.Show(false, back < max);
            newer.Show(false, back > 0);
            latest.Show(false, back > 0);

            track.SetActive(max > 0);
            thumb.SetActive(max > 0);
            if (max > 0)
            {
                float height = Rows * LineHeight;
                float size = height * Rows / total;
                Vector3 p = track.transform.localPosition;
                thumb.transform.localPosition = new Vector3(p.x, p.y + height * 0.5f - size * 0.5f - height * first / total, thumb.transform.localPosition.z);
                thumb.transform.localScale = new Vector3(0.006f, size, 0.001f);
            }
        }
    }
}
