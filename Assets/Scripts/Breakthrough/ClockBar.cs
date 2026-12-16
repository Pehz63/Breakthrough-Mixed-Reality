using System;
using UnityEngine;

namespace BreakthroughGame
{
    /// <summary>Both clocks, side by side under the status text like a chess clock. The side to move is lit.</summary>
    public class ClockBar : FloatingPanel
    {
        PanelButton whiteClock, blackClock;

        public ClockBar(Action<Collider, Action> register, PanelStyle style) : base(register, style) { }

        public void Build(Transform parent, Vector3 localPos)
        {
            CreateRoot("Clock Bar");
            Root.SetParent(parent, false);
            Root.localPosition = localPos;
            whiteClock = Plaque(-0.081f, "White");
            blackClock = Plaque(0.081f, "Black");
        }

        PanelButton Plaque(float x, string label) =>
            AddButton(new Vector3(x, 0f, 0f), 0.152f, label, null, null, style.disabled, 0.044f, 0.22f);

        public void Show(float white, float black, Side toMove)
        {
            whiteClock.Text = "White  <b>" + Clock(white) + "</b>";
            blackClock.Text = "Black  <b>" + Clock(black) + "</b>";
            whiteClock.Show(toMove == Side.White);
            blackClock.Show(toMove == Side.Black);
        }

        public static string Clock(float seconds)
        {
            int s = (int)seconds;
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
