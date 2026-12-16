using System;
using TMPro;
using UnityEngine;

namespace BreakthroughGame
{
    /// <summary>Materials shared by every button and panel, so they all look and react the same way.</summary>
    public class PanelStyle
    {
        public readonly Material button, selected, disabled, plate, stripe, highlight, text;

        public PanelStyle(Material button, Material plate, Material text)
        {
            this.button = button;
            this.plate = plate;
            this.text = text;
            selected = Tint(button, new Color(0.72f, 0.4f, 0.05f));
            disabled = Tint(button, new Color(0.17f, 0.19f, 0.23f));
            stripe = Tint(plate, new Color(0.15f, 0.17f, 0.22f));
            highlight = Tint(plate, new Color(0.5f, 0.3f, 0.06f));
        }

        static Material Tint(Material source, Color color) => new Material(source) { color = color };
    }

    /// <summary>A box with a label that can be shown as normal, selected or unavailable.</summary>
    public class PanelButton
    {
        static readonly Color Dimmed = new Color(0.55f, 0.57f, 0.62f);

        readonly PanelStyle style;
        readonly MeshRenderer body;
        readonly TextMeshPro label;
        readonly Material idle;

        public PanelButton(PanelStyle style, MeshRenderer body, TextMeshPro label, Material idle = null)
        {
            this.style = style;
            this.body = body;
            this.label = label;
            this.idle = idle != null ? idle : style.button;
            body.sharedMaterial = this.idle;
        }

        public string Text { set => label.text = value; }

        public void Show(bool selected, bool available = true)
        {
            body.sharedMaterial = !available ? style.disabled : selected ? style.selected : idle;
            label.color = available ? Color.white : Dimmed;
        }
    }

    /// <summary>
    /// Base for the panels that float around the board. They are built from plain cubes and TextMeshPro text,
    /// pressed with the pointer ray like the board buttons, and turned to face the player by GameController.
    /// </summary>
    public abstract class FloatingPanel
    {
        protected const float RowHeight = 0.042f;
        protected const float FontSize = 0.16f;
        protected static readonly Color Faint = new Color(0.62f, 0.66f, 0.75f);

        /// <summary>Registers a collider with its press action. A null action only stops the ray.</summary>
        readonly Action<Collider, Action> register;
        protected readonly PanelStyle style;
        bool oriented;

        public Transform Root { get; private set; }
        /// <summary>Height of the backing plate. The root is at its center.</summary>
        public float Height { get; private set; }

        public bool Visible
        {
            get => Root != null && Root.gameObject.activeSelf;
            set
            {
                if (Root == null || value == Visible) return;
                // A panel that was hidden turns straight to the player instead of swinging round.
                oriented = false;
                Root.gameObject.SetActive(value);
            }
        }

        protected FloatingPanel(Action<Collider, Action> registerCollider, PanelStyle panelStyle)
        {
            register = registerCollider;
            style = panelStyle;
        }

        /// <summary>The rotation that shows an object's front to the player, eased so it does not twitch.</summary>
        public static Quaternion FaceViewer(Quaternion current, Vector3 at, Vector3 head, bool snap)
        {
            Vector3 away = at - head;
            if (away.sqrMagnitude < 1e-4f) return current;
            Quaternion want = Quaternion.LookRotation(away.normalized, Vector3.up);
            return snap ? want : Quaternion.Slerp(current, want, 1f - Mathf.Exp(-8f * Time.deltaTime));
        }

        public void Place(Vector3 position, Vector3 head)
        {
            if (!Visible) return;
            Root.position = position;
            Root.rotation = FaceViewer(Root.rotation, position, head, !oriented);
            oriented = true;
        }

        protected void CreateRoot(string name) => Root = new GameObject(name).transform;

        /// <summary>A heading at the left and a close button at the right.</summary>
        protected void AddTitle(string title, float y, float width, Action close)
        {
            AddText(Root, new Vector3(-0.022f, y, -0.005f), new Vector2(width - 0.07f, 0.036f), TextAlignmentOptions.Left)
                .text = "<b>" + title + "</b>";
            AddButton(new Vector3(width * 0.5f - 0.027f, y, 0f), 0.034f, "X", close);
        }

        /// <summary>
        /// The dark backing, given the center height of the first and last rows. It also moves everything so that the
        /// root is the middle of the panel, which is the point it turns around.
        /// </summary>
        protected void AddPlate(float width, float top, float bottom)
        {
            float center = (top + bottom) * 0.5f;
            Height = top - bottom + RowHeight + 0.016f;
            foreach (Transform child in Root) child.localPosition -= new Vector3(0f, center, 0f);
            var plate = AddBox(Root, "Plate", new Vector3(0f, 0f, 0.007f), new Vector3(width, Height, 0.004f), style.plate);
            register(plate.GetComponent<Collider>(), null);
        }

        /// <summary>A box without a collider unless the caller registers one.</summary>
        protected GameObject AddBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, Action action = null)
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
            if (action != null) register(b.GetComponent<Collider>(), action);
            else if (name != "Plate") UnityEngine.Object.Destroy(b.GetComponent<Collider>());
            return b;
        }

        /// <summary>An invisible area that stops the ray, for dragging.</summary>
        protected Collider AddTouchArea(string name, Vector3 localPos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root, false);
            go.transform.localPosition = localPos;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            register(box, null);
            return box;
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
            if (style.text != null) tmp.fontSharedMaterial = style.text;
            return tmp;
        }

        protected PanelButton AddButton(Vector3 localPos, float width, string label, Action action, Transform parent = null,
            Material idle = null, float height = 0.034f, float fontSize = FontSize)
        {
            parent = parent != null ? parent : Root;
            var body = AddBox(parent, "Button " + label, localPos, new Vector3(width, height, 0.008f), style.button, action);
            var text = AddText(parent, localPos + new Vector3(0f, 0f, -0.0055f), new Vector2(width, height), TextAlignmentOptions.Center);
            text.fontSize = fontSize;
            text.text = label;
            return new PanelButton(style, body.GetComponent<MeshRenderer>(), text, idle);
        }
    }
}
