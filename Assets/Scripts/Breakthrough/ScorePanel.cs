using System;
using TMPro;
using UnityEngine;

namespace BreakthroughGame
{
    /// <summary>The panel left of the board: each side's clock, a button that turns the timer off, and the latest moves.</summary>
    public class ScorePanel : FloatingPanel
    {
        const int MoveLines = 8;

        readonly Action toggleTimer;
        TextMeshPro whiteText, blackText, timerText, movesText;

        public ScorePanel(Action toggleTimer, Action<Collider, Action> register, Material button, Material plate, Material text)
            : base(register, button, plate, text)
        {
            this.toggleTimer = toggleTimer;
        }

        public void Build()
        {
            CreateRoot("Score Panel");
            const float width = 0.23f;
            float y = 0.2f;
            float top = y;

            whiteText = Line(y, TextAlignmentOptions.Midline);
            y -= RowHeight;
            blackText = Line(y, TextAlignmentOptions.Midline);
            y -= RowHeight;
            timerText = AddButton(new Vector3(0f, y, 0f), 0.16f, "Timer: On", () => toggleTimer());

            y -= RowHeight;
            Line(y, TextAlignmentOptions.Midline).text = "<b>Moves</b>";
            // The move list is one text block that spans the rest of the panel.
            float listTop = y - RowHeight * 0.5f;
            const float listHeight = 0.18f;
            movesText = AddText(Root, new Vector3(0f, listTop - listHeight * 0.5f, -0.005f),
                new Vector2(width - 0.03f, listHeight), TextAlignmentOptions.TopLeft);

            AddPlate(width, top, listTop - listHeight + RowHeight * 0.5f);
        }

        TextMeshPro Line(float y, TextAlignmentOptions align) =>
            AddText(Root, new Vector3(0f, y, -0.005f), new Vector2(0.2f, 0.036f), align);

        public void ShowClocks(bool on, float white, float black, Side toMove)
        {
            whiteText.gameObject.SetActive(on);
            blackText.gameObject.SetActive(on);
            timerText.text = on ? "Timer: On" : "Timer: Off";
            if (!on) return;
            whiteText.text = Mark("White  " + Clock(white), toMove == Side.White);
            blackText.text = Mark("Black  " + Clock(black), toMove == Side.Black);
        }

        public void ShowMoves(MoveLog log) => movesText.text = log.Count == 0 ? "No moves yet" : log.Format(MoveLines);

        public static string Clock(float seconds)
        {
            int s = (int)seconds;
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
