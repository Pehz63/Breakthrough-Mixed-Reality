using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace BreakthroughGame
{
    /// <summary>A floating panel of +/- dials for the Tuning values.</summary>
    public class TuningPanel : FloatingPanel
    {
        class Dial
        {
            public string name, format;
            public Func<float> get;
            public Action<float> set;
            public float step, min, max = float.PositiveInfinity;
            public bool isBool;
        }

        const int Rows = 7;
        const int BuzzPage = 3;
        static readonly (Buzz kind, string label)[] Events =
        {
            (Buzz.Move, "Move"), (Buzz.Capture, "Capture"), (Buzz.GameOver, "Game end"), (Buzz.Aim, "On a piece"),
            (Buzz.Refused, "Refused"), (Buzz.Premove, "Premove"), (Buzz.Grab, "Pick up"), (Buzz.Snap, "Drag snap"),
            (Buzz.Button, "Buttons"),
        };
        readonly Tuning t;
        readonly Action changed, logValues, resetAll, close;
        readonly Action<Buzz> preview;
        readonly string[] pageNames = { "Board", "Touch", "View", "Buzz" };
        readonly List<Dial>[] pages;
        readonly TextMeshPro[] labelTexts = new TextMeshPro[Rows];
        readonly TextMeshPro[] valueTexts = new TextMeshPro[Rows];
        readonly GameObject[] rowObjects = new GameObject[Rows];
        readonly PanelButton[] tabButtons = new PanelButton[4];
        /// <summary>The on and off switches of the Buzz page, below its dials.</summary>
        readonly PanelButton[] eventButtons = new PanelButton[Events.Length];
        GameObject eventRoot;
        int page;

        public TuningPanel(Tuning tuning, Action onChanged, Action onLogValues, Action onReset, Action onClose,
            Action<Buzz> onPreview, Action<Collider, Action> register, PanelStyle style)
            : base(register, style)
        {
            close = onClose;
            preview = onPreview;
            t = tuning;
            changed = onChanged;
            logValues = onLogValues;
            resetAll = onReset;
            pages = new[]
            {
                new List<Dial>
                {
                    new Dial { name = "Board size", format = "0.000 m", get = () => t.squareSize, set = v => t.squareSize = v, step = 0.005f, min = 0.005f },
                    new Dial { name = "Thickness", format = "0.000 m", get = () => t.boardThickness, set = v => t.boardThickness = v, step = 0.002f, min = float.NegativeInfinity },
                    new Dial { name = "Piece width", format = "0.00", get = () => t.pieceDiameter, set = v => t.pieceDiameter = v, step = 0.04f },
                    new Dial { name = "Piece height", format = "0.000 m", get = () => t.pieceHeight, set = v => t.pieceHeight = v, step = 0.002f },
                    new Dial { name = "Occlusion", isBool = true, get = () => t.occlusion ? 1f : 0f, set = v => t.occlusion = v > 0.5f, step = 1f },
                    new Dial { name = "Table margin", format = "0.000 m", get = () => t.occlusionMargin, set = v => t.occlusionMargin = v, step = 0.005f, min = float.NegativeInfinity },
                },
                new List<Dial>
                {
                    new Dial { name = "Reach radius", format = "0.000 m", get = () => t.reachRadius, set = v => t.reachRadius = v, step = 0.005f },
                    new Dial { name = "Reach below", format = "0.000 m", get = () => t.reachBelow, set = v => t.reachBelow = v, step = 0.005f, min = float.NegativeInfinity },
                    new Dial { name = "Reach above", format = "0.000 m", get = () => t.reachAbove, set = v => t.reachAbove = v, step = 0.005f, min = float.NegativeInfinity },
                    new Dial { name = "Ctrl offset", format = "0.000 m", get = () => t.controllerGrabOffset, set = v => t.controllerGrabOffset = v, step = 0.01f, min = float.NegativeInfinity },
                    new Dial { name = "Snap radius", format = "0.00 sq", get = () => t.snapRadius, set = v => t.snapRadius = v, step = 0.05f },
                    new Dial { name = "Press window", format = "0.0 s", get = () => t.voteWindow, set = v => t.voteWindow = v, step = 0.1f },
                },
                new List<Dial>
                {
                    new Dial { name = "Ray line", isBool = true, get = () => t.showRay ? 1f : 0f, set = v => t.showRay = v > 0.5f, step = 1f },
                    new Dial { name = "Ray width", format = "0.000 m", get = () => t.rayWidth, set = v => t.rayWidth = v, step = 0.001f },
                    new Dial { name = "Hit dot size", format = "0.000 m", get = () => t.reticleSize, set = v => t.reticleSize = v, step = 0.004f },
                    new Dial { name = "Hand tip", isBool = true, get = () => t.showTip ? 1f : 0f, set = v => t.showTip = v > 0.5f, step = 1f },
                    new Dial { name = "Tip size", format = "0.000 m", get = () => t.tipSize, set = v => t.tipSize = v, step = 0.004f },
                    new Dial { name = "Hide ctrl", isBool = true, get = () => t.hideControllers ? 1f : 0f, set = v => t.hideControllers = v > 0.5f, step = 1f },
                    new Dial { name = "Debug view", isBool = true, get = () => t.debugView ? 1f : 0f, set = v => t.debugView = v > 0.5f, step = 1f },
                },
                new List<Dial>
                {
                    new Dial { name = "Strength", format = "0.0", get = () => t.buzzStrength, set = v => t.buzzStrength = v, step = 0.1f },
                    new Dial { name = "Length", format = "0.00 s", get = () => t.buzzLength, set = v => t.buzzLength = v, step = 0.01f },
                },
            };
        }

        public void Build()
        {
            CreateRoot("Tuning Panel");

            // Layout, top to bottom: title, tabs, seven dial rows, presets, actions.
            const float width = 0.42f;
            float y = 0f;
            AddTitle("Tuning", y, width, () => close());

            y -= RowHeight;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                int p = i;
                tabButtons[i] = AddButton(new Vector3((i - 1.5f) * 0.1f, y, 0f), 0.094f, pageNames[i], () => { page = p; Refresh(); });
            }

            eventRoot = new GameObject("Events");
            eventRoot.transform.SetParent(Root, false);
            for (int i = 0; i < Events.Length; i++)
            {
                Buzz kind = Events[i].kind;
                // Two to a row, starting under the two dials.
                var at = new Vector3(i % 2 == 0 ? -0.097f : 0.097f, y - RowHeight * (3 + i / 2), 0f);
                eventButtons[i] = AddButton(at, 0.188f, Events[i].label, () => { t.ToggleBuzz(kind); Changed(); preview(kind); }, eventRoot.transform);
            }

            for (int row = 0; row < Rows; row++)
            {
                y -= RowHeight;
                int r = row;
                var rowRoot = new GameObject("Row " + row);
                rowRoot.transform.SetParent(Root, false);
                rowObjects[row] = rowRoot;
                labelTexts[row] = AddText(rowRoot.transform, new Vector3(-0.115f, y, -0.005f), new Vector2(0.17f, 0.036f), TextAlignmentOptions.Left);
                valueTexts[row] = AddText(rowRoot.transform, new Vector3(0.05f, y, -0.005f), new Vector2(0.1f, 0.036f), TextAlignmentOptions.Center);
                AddButton(new Vector3(0.12f, y, 0f), 0.04f, "-", () => Nudge(r, -1), rowRoot.transform);
                AddButton(new Vector3(0.17f, y, 0f), 0.04f, "+", () => Nudge(r, +1), rowRoot.transform);
            }

            y -= RowHeight * 1.1f;
            string[] presets = { "Tight", "Medium", "Loose" };
            for (int i = 0; i < 3; i++)
            {
                string name = presets[i];
                AddButton(new Vector3((i - 1) * 0.13f, y, 0f), 0.12f, name, () => { t.ApplyPreset(name); Changed(); });
            }

            y -= RowHeight;
            AddButton(new Vector3(-0.095f, y, 0f), 0.18f, "Log values", () => logValues());
            AddButton(new Vector3(0.095f, y, 0f), 0.18f, "Reset", () => resetAll());
            AddPlate(width, 0f, y);

            Refresh();
        }

        void Nudge(int row, int dir)
        {
            var list = pages[page];
            if (row >= list.Count) return;
            var d = list[row];
            float v = d.isBool ? (d.get() > 0.5f ? 0f : 1f) : d.get() + dir * d.step;
            v = Mathf.Clamp(v, d.min, d.max);
            // Adding zero turns a rounded negative zero into zero.
            if (!d.isBool) v = Mathf.Round(v / d.step) * d.step + 0f;
            d.set(Mathf.Clamp(v, d.min, d.max));
            Changed();
            // Feel the new strength or length straight away.
            if (page == BuzzPage) preview(Buzz.Move);
        }

        void Changed()
        {
            changed();
            Refresh();
        }

        public void Refresh()
        {
            for (int i = 0; i < tabButtons.Length; i++)
                tabButtons[i].Show(i == page);
            eventRoot.SetActive(page == BuzzPage);
            for (int i = 0; i < Events.Length; i++)
                eventButtons[i].Show(t.Buzzes(Events[i].kind));
            var list = pages[page];
            for (int row = 0; row < Rows; row++)
            {
                bool used = row < list.Count;
                rowObjects[row].SetActive(used);
                labelTexts[row].gameObject.SetActive(used);
                valueTexts[row].gameObject.SetActive(used);
                if (!used) continue;
                var d = list[row];
                labelTexts[row].text = d.name;
                if (d.isBool)
                {
                    valueTexts[row].text = d.get() > 0.5f ? "On" : "Off";
                    continue;
                }
                string[] parts = d.format.Split(' ');
                valueTexts[row].text = d.get().ToString(parts[0], CultureInfo.InvariantCulture) + (parts.Length > 1 ? " " + parts[1] : "");
            }
        }
    }
}
