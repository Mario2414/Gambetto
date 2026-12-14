using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Gambetto.Scripts.Community
{
    /// <summary>
    /// Builds the level maker and community screens from code, in the game's style
    /// (Roboto Serif, white on deep blue, magenta accent).
    /// </summary>
    public static class UiKit
    {
        public static readonly Color TextColor = new(0.91f, 0.91f, 0.95f);
        public static readonly Color Muted = new(0.71f, 0.72f, 0.84f);
        public static readonly Color Accent = new(0.77f, 0.35f, 0.85f);
        public static readonly Color PanelColor = new(0.06f, 0.08f, 0.23f, 0.86f);
        public static readonly Color ButtonColor = new(1f, 1f, 1f, 0.08f);
        public static readonly Color Selected = new(1f, 1f, 1f, 0.2f);
        public static readonly Color Good = new(0.5f, 0.88f, 0.69f);
        public static readonly Color Bad = new(1f, 0.6f, 0.6f);

        private static TMP_FontAsset _font;
        private static TMP_FontAsset _italic;
        private static Sprite _rounded;

        public static TMP_FontAsset Font =>
            _font ??= Resources.Load<TMP_FontAsset>("Font/Robot Serif/RobotoSerif-Regular SDF");

        public static TMP_FontAsset Italic =>
            _italic ??= Resources.Load<TMP_FontAsset>("Font/Robot Serif/RobotoSerif-LightItalic SDF");

        public static Sprite Rounded => _rounded ??= Resources.Load<Sprite>("Sprites/RoundedRectange");

        public static Sprite Sprite(string path) => Resources.Load<Sprite>("Sprites/" + path);

        public static Canvas CreateCanvas(string name, int sortingOrder = 10)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Positions a rect: anchor and pivot share the same normalized point.</summary>
        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static Image Panel(Transform parent, string name, Color color, float radius = 16)
        {
            var image = Rect(name, parent).gameObject.AddComponent<Image>();
            image.sprite = Rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 40f / Mathf.Max(1f, radius);
            image.color = color;
            return image;
        }

        public static TextMeshProUGUI Label(
            Transform parent,
            string text,
            float size = 22,
            Color? color = null,
            TextAlignmentOptions align = TextAlignmentOptions.Left,
            bool italic = false
        )
        {
            var label = Rect("Label", parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = italic ? Italic : Font;
            label.fontSize = size;
            label.color = color ?? TextColor;
            label.alignment = align;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        public static Button Button(Transform parent, string text, UnityAction onClick, float fontSize = 20, Color? fill = null)
        {
            var image = Panel(parent, "Button " + text, fill ?? ButtonColor, 10);
            var button = image.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            button.onClick.AddListener(onClick);
            var label = Label(image.transform, text, fontSize, null, TextAlignmentOptions.Center);
            label.rectTransform.Stretch(8, 8);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return button;
        }

        public static Button IconButton(Transform parent, string sprite, UnityAction onClick, float iconSize = 34)
        {
            var hit = Rect("IconButton " + sprite, parent).gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0); // invisible, but catches clicks
            var button = hit.gameObject.AddComponent<Button>();
            button.onClick.AddListener(onClick);
            var icon = Rect("Icon", hit.transform).gameObject.AddComponent<Image>();
            icon.sprite = Sprite(sprite);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(iconSize, iconSize));
            button.targetGraphic = icon;
            return button;
        }

        public static void SetText(this Button button, string text)
        {
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null)
                label.text = text;
        }

        public static void SetFill(this Button button, Color color)
        {
            if (button.targetGraphic != null)
                button.targetGraphic.color = color;
        }

        public static TMP_InputField Input(Transform parent, string placeholder, int characterLimit, float fontSize = 20)
        {
            var background = Panel(parent, "Input", new Color(1, 1, 1, 0.1f), 10);
            var area = Rect("Text Area", background.transform).Stretch(12, 12, 4, 4);
            area.gameObject.AddComponent<RectMask2D>();

            var hint = Label(area, placeholder, fontSize, Muted, TextAlignmentOptions.MidlineLeft, true);
            hint.rectTransform.Stretch();
            hint.textWrappingMode = TextWrappingModes.NoWrap;

            var text = Label(area, "", fontSize, TextColor, TextAlignmentOptions.MidlineLeft);
            text.rectTransform.Stretch();
            text.textWrappingMode = TextWrappingModes.NoWrap;

            var input = background.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = hint;
            input.fontAsset = Font;
            input.pointSize = fontSize;
            input.characterLimit = characterLimit;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.caretColor = TextColor;
            input.selectionColor = new Color(Accent.r, Accent.g, Accent.b, 0.5f);
            return input;
        }

        public static HorizontalLayoutGroup Row(Transform parent, string name, float spacing = 8)
        {
            var row = Rect(name, parent).gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = spacing;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = true;
            return row;
        }

        public static LayoutElement Size(this Component c, float preferredHeight = -1, float preferredWidth = -1, float flexibleWidth = -1)
        {
            // not "??": in the editor GetComponent returns a fake-null object that "??" treats as real
            var layout = c.gameObject.GetComponent<LayoutElement>();
            if (layout == null)
                layout = c.gameObject.AddComponent<LayoutElement>();
            if (preferredHeight >= 0)
            {
                layout.preferredHeight = layout.minHeight = preferredHeight;
                layout.flexibleHeight = 0; // don't soak up the column's spare height
            }
            if (preferredWidth >= 0)
                layout.preferredWidth = preferredWidth;
            if (flexibleWidth >= 0)
                layout.flexibleWidth = flexibleWidth;
            return layout;
        }

        public static VerticalLayoutGroup Column(RectTransform rt, float spacing = 8, int padding = 16)
        {
            var column = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = spacing;
            column.padding = new RectOffset(padding, padding, padding, padding);
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            return column;
        }

        /// <summary>A small text heading for a group of controls.</summary>
        public static TextMeshProUGUI Heading(Transform parent, string text)
        {
            var label = Label(parent, text, 17, Muted);
            label.Size(24);
            return label;
        }

        public static void Spacer(Transform parent, float height)
        {
            Rect("Spacer", parent).gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        }

        /// <summary>Whether the mouse is over any UI that catches clicks.</summary>
        public static bool PointerOverUi() =>
            UnityEngine.EventSystems.EventSystem.current != null
            && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

        public static string Plural(int n, string word) => n + " " + word + (n == 1 ? "" : "s");

        public static string Ago(double unixSeconds)
        {
            var seconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - unixSeconds;
            if (seconds < 60)
                return "just now";
            if (seconds < 3600)
                return Plural((int)(seconds / 60), "minute") + " ago";
            if (seconds < 86400)
                return Plural((int)(seconds / 3600), "hour") + " ago";
            return Plural((int)(seconds / 86400), "day") + " ago";
        }
    }
}
