using System;
using TMPro;
using UnityEngine;

namespace BreakthroughGame
{
    /// <summary>
    /// Base for the panels that float beside the board. They are built from plain cubes and TextMeshPro text,
    /// pressed with the pointer ray like the board buttons, and positioned each frame by GameController.
    /// </summary>
    public abstract class FloatingPanel
    {
        protected const float RowHeight = 0.042f;
        protected const float FontSize = 0.16f;

        readonly Action<Collider, Action> register;
        readonly Material buttonMat, plateMat, textMat;

        public Transform Root { get; private set; }

        public bool Visible
        {
            get => Root != null && Root.gameObject.activeSelf;
            set { if (Root != null) Root.gameObject.SetActive(value); }
        }

        protected FloatingPanel(Action<Collider, Action> registerButton, Material button, Material plate, Material text)
        {
            register = registerButton;
            buttonMat = button;
            plateMat = plate;
            textMat = text;
        }

        protected void CreateRoot(string name) => Root = new GameObject(name).transform;

        /// <summary>The dark backing, given the center height of its first and last rows.</summary>
        protected void AddPlate(float width, float top, float bottom)
        {
            float height = top - bottom + RowHeight + 0.02f;
            AddBox(Root, "Plate", new Vector3(0f, (top + bottom) * 0.5f, 0.006f), new Vector3(width, height, 0.004f), plateMat, null);
        }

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

        protected TextMeshPro AddText(Transform parent, Vector3 localPos, Vector2 size, TextAlignmentOptions align)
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

        protected TextMeshPro AddButton(Vector3 localPos, float width, string label, Action action, Transform parent = null)
        {
            parent = parent != null ? parent : Root;
            AddBox(parent, "Button " + label, localPos, new Vector3(width, 0.034f, 0.008f), buttonMat, action);
            var text = AddText(parent, localPos + new Vector3(0f, 0f, -0.0055f), new Vector2(width, 0.034f), TextAlignmentOptions.Midline);
            text.text = label;
            return text;
        }

        /// <summary>Marks the chosen button of a group.</summary>
        protected static string Mark(string label, bool chosen) => chosen ? "<b>[" + label + "]</b>" : label;
    }
}
