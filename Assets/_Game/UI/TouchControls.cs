using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Emberveil
{
    /// <summary>Thumb stick that appears wherever the thumb lands inside its zone.</summary>
    public sealed class TouchStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        const float Reach = 105f;

        public Vector2 Value { get; private set; }
        RectTransform _zone, _base, _knob;
        Image _baseImage, _knobImage;
        Vector2 _home;
        int _pointer = int.MinValue;

        public void Build()
        {
            _zone = (RectTransform)transform;
            UiKit.Picture(_zone, null, Color.clear, true);
            _home = new Vector2(250f, 235f);
            _base = UiKit.Box(_zone, "Base", Vector2.zero, _home, Vector2.one * 270f);
            _base.pivot = UiKit.Center;
            _baseImage = UiKit.Picture(_base, "shape_dish", Palette.PanelLight.WithAlpha(0.45f));
            _knob = UiKit.Box(_base, "Knob", UiKit.Center, Vector2.zero, Vector2.one * 118f);
            _knobImage = UiKit.Picture(_knob, "shape_circle", Palette.Text.WithAlpha(0.6f));
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (_pointer != int.MinValue) return;
            _pointer = e.pointerId;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_zone, e.position, e.pressEventCamera, out var local);
            // Stay fully on screen even when the thumb lands near an edge.
            Vector2 p = local - _zone.rect.min;
            _base.anchoredPosition = new Vector2(Mathf.Max(p.x, 145f), Mathf.Max(p.y, 145f));
            _knobImage.color = Palette.Text.WithAlpha(0.95f);
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != _pointer) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_base, e.position, e.pressEventCamera, out var local);
            Vector2 v = Vector2.ClampMagnitude(local / Reach, 1f);
            _knob.anchoredPosition = v * Reach;
            // Full speed after a small dead zone: half-speed walking has no use here.
            Value = v.magnitude < 0.16f ? Vector2.zero : v.normalized;
        }

        public void OnPointerUp(PointerEventData e) { if (e.pointerId == _pointer) Release(); }
        void OnDisable() { if (_base != null) Release(); }

        void Release()
        {
            _pointer = int.MinValue;
            Value = Vector2.zero;
            _knob.anchoredPosition = Vector2.zero;
            _base.anchoredPosition = _home;
            _knobImage.color = Palette.Text.WithAlpha(0.6f);
        }
    }

    /// <summary>A button that reports being held.</summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public bool Held { get; private set; }
        public void OnPointerDown(PointerEventData e) => Held = true;
        public void OnPointerUp(PointerEventData e) => Held = false;
        void OnDisable() => Held = false;
    }

    /// <summary>Tap to cast with automatic aim, or drag to aim and let go to cast.</summary>
    public sealed class SkillButton : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        const float Reach = 130f, DeadZone = 0.2f;

        public int Slot;
        public Func<bool> CanPress;
        /// <summary>Slot, aim from -1 to 1 on each axis, and whether the finger is over the cancel area.</summary>
        public Action<int, Vector2, bool> Aiming;
        public Action<int, Vector2, bool> Released;
        public RectTransform CancelArea;

        int _pointer = int.MinValue;
        Vector2 _start, _aim;
        bool _dragged;

        public bool Active => _pointer != int.MinValue;

        public void OnPointerDown(PointerEventData e)
        {
            if (Active || !CanPress()) return;
            _pointer = e.pointerId;
            _start = Local(e);
            _aim = Vector2.zero;
            _dragged = false;
            Aiming(Slot, _aim, false);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != _pointer) return;
            Vector2 v = Vector2.ClampMagnitude((Local(e) - _start) / Reach, 1f);
            _dragged |= v.magnitude > DeadZone;
            _aim = _dragged ? v : Vector2.zero;
            Aiming(Slot, _aim, OverCancel(e));
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != _pointer) return;
            _pointer = int.MinValue;
            Released(Slot, _aim, OverCancel(e));
        }

        void OnDisable()
        {
            if (!Active) return;
            _pointer = int.MinValue;
            Released(Slot, Vector2.zero, true);
        }

        /// <summary>Repeats the current aim, so the guide follows the hero while the finger is still.</summary>
        public void Repeat(bool cancelling) { if (Active) Aiming(Slot, _aim, cancelling); }

        bool OverCancel(PointerEventData e) => RectTransformUtility.RectangleContainsScreenPoint(CancelArea, e.position, e.pressEventCamera);

        Vector2 Local(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform.parent, e.position, e.pressEventCamera, out var local);
            return local;
        }
    }
}
