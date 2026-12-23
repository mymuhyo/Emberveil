using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Emberveil
{
    /// <summary>Small building blocks for the interface, so every screen shares the same look.</summary>
    public static class UiKit
    {
        static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        static TMP_FontAsset _body, _title;

        public static TMP_FontAsset Body => _body != null ? _body : _body = Resources.Load<TMP_FontAsset>("Fonts/Body");
        public static TMP_FontAsset Title => _title != null ? _title : _title = Resources.Load<TMP_FontAsset>("Fonts/Title");

        public static Sprite Icon(string name) => Load("Icons/" + name);
        public static Sprite Portrait(string hero) => Load("Portraits/" + hero);

        static Sprite Load(string path)
        {
            if (!Sprites.TryGetValue(path, out var sprite) || sprite == null) Sprites[path] = sprite = Resources.Load<Sprite>(path);
            return sprite;
        }

        // ---- Layout ------------------------------------------------------------------------

        /// <summary>A box anchored to, and pivoted on, the same corner or edge of its parent.</summary>
        public static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static RectTransform Fill(Transform parent, string name, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        public static readonly Vector2 Center = new Vector2(0.5f, 0.5f), Top = new Vector2(0.5f, 1f), Bottom = new Vector2(0.5f, 0f),
            Left = new Vector2(0f, 0.5f), Right = new Vector2(1f, 0.5f), TopLeft = new Vector2(0f, 1f), TopRight = Vector2.one, BottomLeft = Vector2.zero, BottomRight = new Vector2(1f, 0f);

        // ---- Elements ----------------------------------------------------------------------

        public static Image Picture(RectTransform rect, string icon, Color color, bool blocksTouch = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = icon == null ? null : Icon(icon);
            image.color = color;
            image.raycastTarget = blocksTouch;
            if (image.sprite != null && image.sprite.border.sqrMagnitude > 0f) { image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = 2.2f; }
            return image;
        }

        public static TMP_Text Label(RectTransform rect, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center, bool title = false)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = title ? Title : Body;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        /// <summary>Adds a dark edge, for text drawn straight over the world.</summary>
        public static TMP_Text Outlined(this TMP_Text label) { label.fontSharedMaterial = OutlineMaterial; return label; }

        static Material _outline;
        static Material OutlineMaterial => _outline != null ? _outline : _outline = Resources.Load<Material>("Fonts/BodyOutline");

        public static TMP_Text Wrap(this TMP_Text label) { label.textWrappingMode = TextWrappingModes.Normal; return label; }

        public static RectTransform Panel(RectTransform rect, Color color, float outline = 0.18f)
        {
            Picture(rect, "shape_round", color, true);
            if (outline > 0f) Picture(Fill(rect, "Outline"), "shape_outline", Palette.TextDim.WithAlpha(outline));
            return rect;
        }

        public static Button TextButton(RectTransform rect, string text, Color color, Action onClick, float size = 34f, string icon = null)
        {
            var image = Picture(rect, "shape_button", color, true);
            bool dark = color.r * 0.3f + color.g * 0.6f + color.b * 0.1f > 0.5f;
            Color ink = dark ? Palette.Ink : Palette.Text;
            if (icon != null) Picture(Box(rect, "Icon", Left, new Vector2(26f, 4f), Vector2.one * size * 1.15f), icon, ink);
            Label(Fill(rect, "Text", icon != null ? size * 1.6f : 8f, 8f, 8f, 0f), text, size, ink);
            return MakeButton(image, onClick);
        }

        public static Button IconButton(RectTransform rect, string icon, Color back, Action onClick, float inset = 18f)
        {
            var image = Picture(rect, "shape_circle", back, true);
            Picture(Fill(rect, "Icon", inset, inset, inset, inset), icon, Palette.Text);
            return MakeButton(image, onClick);
        }

        public static Button MakeButton(Image target, Action onClick)
        {
            var button = target.gameObject.AddComponent<Button>();
            button.targetGraphic = target;
            button.transition = Selectable.Transition.None;
            var navigation = button.navigation; navigation.mode = Navigation.Mode.None; button.navigation = navigation;
            target.gameObject.AddComponent<PressScale>();
            button.onClick.AddListener(() => { Sfx.Ui("click", 0.7f); onClick?.Invoke(); });
            return button;
        }

        /// <summary>A labelled slider from 0 to 1.</summary>
        public static Slider Slider(RectTransform rect, float value, Action<float> onChange)
        {
            Picture(Stretch(rect, "Track", 14f), "shape_round", Palette.Ink.WithAlpha(0.9f), true);
            var fillArea = Fill(rect, "Fill Area", 4f, 0f, 4f, 0f);
            var fill = Stretch(fillArea, "Fill", 14f);
            Picture(fill, "shape_round", Palette.Ember);
            var handleArea = Fill(rect, "Handle Area", 18f, 0f, 18f, 0f);
            var handle = Box(handleArea, "Handle", Center, Vector2.zero, new Vector2(48f, 0f));
            var knob = Picture(Box(handle, "Knob", Center, Vector2.zero, Vector2.one * 48f), "shape_circle", Palette.Text, true);
            var slider = rect.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = knob;
            slider.transition = Selectable.Transition.None;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v => onChange(v));
            return slider;

            static RectTransform Stretch(RectTransform parent, string name, float height)
            {
                var r = Fill(parent, name);
                r.anchorMin = new Vector2(0f, 0.5f);
                r.anchorMax = new Vector2(1f, 0.5f);
                r.sizeDelta = new Vector2(0f, height);
                return r;
            }
        }

        public static CanvasGroup Group(RectTransform rect) => rect.gameObject.AddComponent<CanvasGroup>();

        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{s / 60:00}:{s % 60:00}";
        }
    }

    /// <summary>Buttons shrink slightly while held, so a touch always feels acknowledged.</summary>
    public sealed class PressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        float _target = 1f, _scale = 1f;
        public void OnPointerDown(PointerEventData e) => _target = 0.92f;
        public void OnPointerUp(PointerEventData e) => _target = 1f;
        void OnDisable() { _target = _scale = 1f; transform.localScale = Vector3.one; }

        void Update()
        {
            if (Mathf.Approximately(_scale, _target)) return;
            _scale = Mathf.MoveTowards(_scale, _target, Time.unscaledDeltaTime * 1.4f);
            transform.localScale = Vector3.one * _scale;
        }
    }

    /// <summary>Keeps its rectangle inside the part of the screen not covered by notches.</summary>
    public sealed class SafeArea : MonoBehaviour
    {
        Rect _applied;
        Vector2Int _screen;

        void Update()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (Screen.safeArea == _applied && size == _screen) return;
            _applied = Screen.safeArea;
            _screen = size;
            var rect = (RectTransform)transform;
            rect.anchorMin = new Vector2(_applied.xMin / size.x, _applied.yMin / size.y);
            rect.anchorMax = new Vector2(_applied.xMax / size.x, _applied.yMax / size.y);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
