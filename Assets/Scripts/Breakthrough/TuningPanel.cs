using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace BreakthroughGame
{
    /// <summary>
    /// A floating panel of +/- dials for the Tuning values, pressed with the pointer ray like the board buttons.
    /// It is built from plain cubes and TextMeshPro text, and is positioned each frame by GameController.
    /// </summary>
    public class TuningPanel
    {
        class Dial
        {
            public string name, format;
            public Func<float> get;
            public Action<float> set;
            public float step, min, max;
            public bool isBool;
        }

        const int Rows = 6;
        const float RowHeight = 0.042f;
        const float FontSize = 0.16f;

        readonly Tuning t;
        readonly Action changed, logValues, resetAll;
        readonly Action<Collider, Action> register;
        readonly Material buttonMat, plateMat, textMat;
        readonly string[] pageNames = { "Board", "Touch", "View" };
        readonly List<Dial>[] pages;
        readonly TextMeshPro[] labelTexts = new TextMeshPro[Rows];
        readonly TextMeshPro[] valueTexts = new TextMeshPro[Rows];
        readonly GameObject[] rowObjects = new GameObject[Rows];
        readonly TextMeshPro[] tabTexts = new TextMeshPro[3];
        int page;

        public Transform Root { get; private set; }

        public TuningPanel(Tuning tuning, Action onChanged, Action onLogValues, Action onReset,
            Action<Collider, Action> registerButton, Material button, Material plate, Material text)
        {
            t = tuning;
            changed = onChanged;
            logValues = onLogValues;
            resetAll = onReset;
            register = registerButton;
            buttonMat = button;
            plateMat = plate;
            textMat = text;
            pages = new[]
            {
                new List<Dial>
                {
                    new Dial { name = "Board size", format = "0.000 m", get = () => t.squareSize, set = v => t.squareSize = v, step = 0.005f, min = 0.03f, max = 0.14f },
                    new Dial { name = "Piece width", format = "0.00", get = () => t.pieceDiameter, set = v => t.pieceDiameter = v, step = 0.04f, min = 0.5f, max = 0.95f },
                    new Dial { name = "Piece height", format = "0.000 m", get = () => t.pieceHeight, set = v => t.pieceHeight = v, step = 0.002f, min = 0.004f, max = 0.08f },
                },
                new List<Dial>
                {
                    new Dial { name = "Reach radius", format = "0.000 m", get = () => t.reachRadius, set = v => t.reachRadius = v, step = 0.005f, min = 0.01f, max = 0.12f },
                    new Dial { name = "Reach below", format = "0.000 m", get = () => t.reachBelow, set = v => t.reachBelow = v, step = 0.005f, min = 0f, max = 0.1f },
                    new Dial { name = "Reach above", format = "0.000 m", get = () => t.reachAbove, set = v => t.reachAbove = v, step = 0.005f, min = 0.01f, max = 0.2f },
                    new Dial { name = "Ctrl offset", format = "0.000 m", get = () => t.controllerGrabOffset, set = v => t.controllerGrabOffset = v, step = 0.01f, min = -0.05f, max = 0.2f },
                    new Dial { name = "Snap radius", format = "0.00 sq", get = () => t.snapRadius, set = v => t.snapRadius = v, step = 0.05f, min = 0.4f, max = 1.5f },
                    new Dial { name = "Snap window", format = "0.0 s", get = () => t.voteWindow, set = v => t.voteWindow = v, step = 0.1f, min = 0.1f, max = 1.5f },
                },
                new List<Dial>
                {
                    new Dial { name = "Ray line", isBool = true, get = () => t.showRay ? 1f : 0f, set = v => t.showRay = v > 0.5f, step = 1f, min = 0f, max = 1f },
                    new Dial { name = "Ray width", format = "0.000 m", get = () => t.rayWidth, set = v => t.rayWidth = v, step = 0.001f, min = 0.001f, max = 0.02f },
                    new Dial { name = "Hit dot size", format = "0.000 m", get = () => t.reticleSize, set = v => t.reticleSize = v, step = 0.004f, min = 0.004f, max = 0.05f },
                    new Dial { name = "Hand tip", isBool = true, get = () => t.showTip ? 1f : 0f, set = v => t.showTip = v > 0.5f, step = 1f, min = 0f, max = 1f },
                    new Dial { name = "Tip size", format = "0.000 m", get = () => t.tipSize, set = v => t.tipSize = v, step = 0.004f, min = 0.004f, max = 0.05f },
                    new Dial { name = "Hide ctrl", isBool = true, get = () => t.hideControllers ? 1f : 0f, set = v => t.hideControllers = v > 0.5f, step = 1f, min = 0f, max = 1f },
                    new Dial { name = "Debug view", isBool = true, get = () => t.debugView ? 1f : 0f, set = v => t.debugView = v > 0.5f, step = 1f, min = 0f, max = 1f },
                },
            };
        }

        public void Build(Transform parent)
        {
            var root = new GameObject("Tuning Panel");
            root.transform.SetParent(parent, false);
            Root = root.transform;

            // Layout, top to bottom: tabs, six dial rows, presets, actions.
            const float width = 0.42f;
            float top = 0.2f;
            float height = 9 * RowHeight + 0.02f;
            AddBox(Root, "Plate", new Vector3(0f, top - height * 0.5f + RowHeight * 0.5f, 0.006f), new Vector3(width, height, 0.004f), plateMat, null);

            float y = top;
            for (int i = 0; i < 3; i++)
            {
                int p = i;
                tabTexts[i] = AddButton(new Vector3((i - 1) * 0.13f, y, 0f), 0.12f, pageNames[i], () => { page = p; Refresh(); });
            }

            for (int row = 0; row < Rows; row++)
            {
                y -= RowHeight;
                int r = row;
                var rowRoot = new GameObject("Row " + row);
                rowRoot.transform.SetParent(Root, false);
                rowObjects[row] = rowRoot;
                labelTexts[row] = AddText(rowRoot.transform, new Vector3(-0.115f, y, -0.005f), new Vector2(0.17f, 0.036f), TextAlignmentOptions.MidlineLeft);
                valueTexts[row] = AddText(rowRoot.transform, new Vector3(0.05f, y, -0.005f), new Vector2(0.1f, 0.036f), TextAlignmentOptions.Midline);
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

            Refresh();
        }

        void Nudge(int row, int dir)
        {
            var list = pages[page];
            if (row >= list.Count) return;
            var d = list[row];
            float v = d.isBool ? (d.get() > 0.5f ? 0f : 1f) : d.get() + dir * d.step;
            v = Mathf.Clamp(v, d.min, d.max);
            if (!d.isBool) v = Mathf.Round(v / d.step) * d.step;
            d.set(Mathf.Clamp(v, d.min, d.max));
            Changed();
        }

        void Changed()
        {
            changed();
            Refresh();
        }

        public void Refresh()
        {
            for (int i = 0; i < tabTexts.Length; i++)
                tabTexts[i].text = i == page ? "<b>[" + pageNames[i] + "]</b>" : pageNames[i];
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

        // ---------- Building blocks ----------

        GameObject AddBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, Action action)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = name;
            b.transform.SetParent(parent, false);
            b.transform.localPosition = localPos;
            b.transform.localScale = scale;
            var mr = b.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var col = b.GetComponent<Collider>();
            if (action != null) register(col, action);
            else UnityEngine.Object.Destroy(col);
            return b;
        }

        TextMeshPro AddText(Transform parent, Vector3 localPos, Vector2 size, TextAlignmentOptions align)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.alignment = align;
            tmp.enableAutoSizing = false;
            tmp.fontSize = FontSize;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = size;
            tmp.color = Color.white;
            if (textMat != null) tmp.fontSharedMaterial = textMat;
            return tmp;
        }

        TextMeshPro AddButton(Vector3 localPos, float width, string label, Action action, Transform parent = null)
        {
            parent = parent != null ? parent : Root;
            AddBox(parent, "Button " + label, localPos, new Vector3(width, 0.034f, 0.008f), buttonMat, action);
            var text = AddText(parent, localPos + new Vector3(0f, 0f, -0.0055f), new Vector2(width, 0.034f), TextAlignmentOptions.Midline);
            text.text = label;
            return text;
        }
    }
}
