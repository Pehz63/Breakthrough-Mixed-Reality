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
        readonly Action toggleOpponent, close;
        readonly Action<AiStrength> setStrength;
        readonly Action<int> setArrows;
        PanelButton opponentButton;
        readonly PanelButton[] strengthButtons = new PanelButton[3];
        readonly PanelButton[] arrowButtons = new PanelButton[3];

        public AiMenu(Options options, Action toggleOpponent, Action<AiStrength> setStrength, Action<int> setArrows,
            Action close, Action<Collider, Action> register, PanelStyle style)
            : base(register, style)
        {
            this.options = options;
            this.toggleOpponent = toggleOpponent;
            this.setStrength = setStrength;
            this.setArrows = setArrows;
            this.close = close;
        }

        public void Build()
        {
            CreateRoot("AI Menu");
            const float width = 0.37f;
            float y = 0f;

            AddTitle("Computer opponent", y, width, () => close());

            y -= RowHeight;
            Label("Plays Black", y);
            opponentButton = AddButton(new Vector3(0.116f, y, 0f), 0.108f, "On", () => { toggleOpponent(); Refresh(); });

            y -= RowHeight;
            Label("Strength", y).color = Faint;
            y -= RowHeight;
            for (int i = 0; i < 3; i++)
            {
                var s = (AiStrength)i;
                strengthButtons[i] = AddButton(new Vector3((i - 1) * 0.116f, y, 0f), 0.108f, StrengthNames[i],
                    () => { setStrength(s); Refresh(); });
            }

            y -= RowHeight;
            Label("Move arrows", y).color = Faint;
            y -= RowHeight;
            for (int i = 0; i < 3; i++)
            {
                int n = ArrowCounts[i];
                arrowButtons[i] = AddButton(new Vector3((i - 1) * 0.116f, y, 0f), 0.108f, ArrowNames[i],
                    () => { setArrows(n); Refresh(); });
            }

            AddPlate(width, 0f, y);
            Refresh();
        }

        TextMeshPro Label(string text, float y)
        {
            var t = AddText(Root, new Vector3(0f, y, -0.005f), new Vector2(0.34f, 0.036f), TextAlignmentOptions.Left);
            t.text = text;
            return t;
        }

        public void Refresh()
        {
            opponentButton.Text = options.aiEnabled ? "On" : "Off";
            opponentButton.Show(options.aiEnabled);
            for (int i = 0; i < 3; i++)
            {
                strengthButtons[i].Show((int)options.strength == i);
                arrowButtons[i].Show(options.arrows == ArrowCounts[i]);
            }
        }
    }
}
