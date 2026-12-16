using System;
using TMPro;
using UnityEngine;

namespace BreakthroughGame
{
    /// <summary>The AI menu: opponent on or off, its strength, and the move recommendation arrows.</summary>
    public class AiMenu : FloatingPanel
    {
        static readonly string[] StrengthNames = { "Easy", "Normal", "Hard" };
        static readonly string[] ArrowNames = { "Off", "Best", "Top 3" };
        static readonly int[] ArrowCounts = { 0, 1, 3 };

        readonly Options options;
        readonly Action toggleOpponent;
        readonly Action<AiStrength> setStrength;
        readonly Action<int> setArrows;
        TextMeshPro opponentText;
        readonly TextMeshPro[] strengthTexts = new TextMeshPro[3];
        readonly TextMeshPro[] arrowTexts = new TextMeshPro[3];

        public AiMenu(Options options, Action toggleOpponent, Action<AiStrength> setStrength, Action<int> setArrows,
            Action<Collider, Action> register, Material button, Material plate, Material text)
            : base(register, button, plate, text)
        {
            this.options = options;
            this.toggleOpponent = toggleOpponent;
            this.setStrength = setStrength;
            this.setArrows = setArrows;
        }

        public void Build()
        {
            CreateRoot("AI Menu");
            const float width = 0.42f;
            float y = 0.2f;
            float top = y;

            Label("<b>AI</b>", y, TextAlignmentOptions.Midline);

            y -= RowHeight;
            Label("Computer plays Black", y, TextAlignmentOptions.MidlineLeft);
            opponentText = AddButton(new Vector3(0.13f, y, 0f), 0.12f, "On", () => { toggleOpponent(); Refresh(); });

            y -= RowHeight;
            Label("Strength", y, TextAlignmentOptions.MidlineLeft);
            y -= RowHeight;
            for (int i = 0; i < 3; i++)
            {
                var s = (AiStrength)i;
                strengthTexts[i] = AddButton(new Vector3((i - 1) * 0.13f, y, 0f), 0.12f, StrengthNames[i],
                    () => { setStrength(s); Refresh(); });
            }

            y -= RowHeight;
            Label("Move arrows", y, TextAlignmentOptions.MidlineLeft);
            y -= RowHeight;
            for (int i = 0; i < 3; i++)
            {
                int n = ArrowCounts[i];
                arrowTexts[i] = AddButton(new Vector3((i - 1) * 0.13f, y, 0f), 0.12f, ArrowNames[i],
                    () => { setArrows(n); Refresh(); });
            }

            AddPlate(width, top, y);
            Refresh();
        }

        void Label(string text, float y, TextAlignmentOptions align) =>
            AddText(Root, new Vector3(0f, y, -0.005f), new Vector2(0.38f, 0.036f), align).text = text;

        public void Refresh()
        {
            opponentText.text = options.aiEnabled ? "On" : "Off";
            for (int i = 0; i < 3; i++)
            {
                strengthTexts[i].text = Mark(StrengthNames[i], (int)options.strength == i);
                arrowTexts[i].text = Mark(ArrowNames[i], options.arrows == ArrowCounts[i]);
            }
        }
    }
}
