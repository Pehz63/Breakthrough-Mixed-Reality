using System;
using TMPro;
using UnityEngine;

namespace BreakthroughGame
{
    /// <summary>
    /// The scoresheet left of the board: numbered moves with a column for each side, then the result.
    /// Scrolls with its buttons, by dragging the list, or with a thumbstick.
    /// </summary>
    public class MovesPanel : FloatingPanel
    {
        const int Rows = 10;
        const float LineHeight = 0.025f;
        const float Width = 0.24f;
        const int PageStep = 5;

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
        int total;
        TextMeshPro emptyText;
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
            Column(-0.032f, headerY, 0.075f, TextAlignmentOptions.Left, "White").color = Faint;
            Column(0.048f, headerY, 0.075f, TextAlignmentOptions.Left, "Black").color = Faint;

            const float firstY = -0.064f;
            for (int i = 0; i < Rows; i++)
            {
                float y = firstY - i * LineHeight;
                var row = rows[i] = new Row();
                row.stripe = AddBox(Root, "Stripe", new Vector3(-0.006f, y, 0.0045f), new Vector3(0.212f, LineHeight, 0.0005f), style.stripe);
                row.stripeRenderer = row.stripe.GetComponent<MeshRenderer>();
                row.number = Column(-0.092f, y, 0.03f, TextAlignmentOptions.Right, "");
                row.number.color = Faint;
                row.white = Column(-0.032f, y, 0.075f, TextAlignmentOptions.Left, "");
                row.black = Column(0.048f, y, 0.075f, TextAlignmentOptions.Left, "");
            }

            float listHeight = Rows * LineHeight;
            float listCenter = firstY - (Rows - 1) * LineHeight * 0.5f;
            listArea = AddTouchArea("Move List Area", new Vector3(0f, listCenter, 0.001f), new Vector3(Width - 0.01f, listHeight, 0.002f));
            emptyText = Column(0f, listCenter, 0.2f, TextAlignmentOptions.Center, "No moves yet");
            emptyText.color = Faint;
            track = AddBox(Root, "Scroll Track", new Vector3(0.108f, listCenter, 0.004f), new Vector3(0.006f, listHeight, 0.001f), style.stripe);
            thumb = AddBox(Root, "Scroll Thumb", new Vector3(0.108f, listCenter, 0.0028f), new Vector3(0.006f, listHeight, 0.001f), style.selected);

            float footerY = firstY - (Rows - 1) * LineHeight - 0.04f;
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

        /// <summary>The part of the panel that can be dragged.</summary>
        public Collider ListArea => listArea;

        public void BeginDrag(Ray ray)
        {
            TryPanelHeight(ray, out dragStartY);
            dragStartBack = back;
        }

        /// <summary>The list follows the pointer, so pulling down shows earlier moves.</summary>
        public void Drag(Ray ray)
        {
            if (!TryPanelHeight(ray, out float y)) return;
            back = dragStartBack + Mathf.RoundToInt((dragStartY - y) / LineHeight);
            Redraw();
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
            int first = max - back;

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
                row.white.text = isMove ? log[line * 2]
                    : isResult ? "<b>" + log.Result + "  " + (log.Result == "1-0" ? "White" : "Black") + " wins</b>" : "";
                row.black.text = isMove && line * 2 + 1 < log.Count ? log[line * 2 + 1] : "";
            }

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
