using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SHIC.UI
{
    /// <summary>Each surface owns one pointer, so move, look and actions can run simultaneously.</summary>
    public class SeekTouchSurface : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
    {
        public enum SurfaceKind { Stick, Look, Hold }
        public SurfaceKind Kind;
        public RectTransform Knob;
        public Action<Vector2> Changed;
        public Action<bool> Held;
        private int pointer = int.MinValue;
        public void OnInitializePotentialDrag(PointerEventData data) { data.useDragThreshold = false; }
        public void OnPointerDown(PointerEventData data)
        {
            if (pointer != int.MinValue) return;
            pointer = data.pointerId; Held?.Invoke(true);
            if (Kind == SurfaceKind.Stick) Move(data);
        }
        public void OnDrag(PointerEventData data)
        {
            if (data.pointerId != pointer) return;
            if (Kind == SurfaceKind.Stick) Move(data);
            else if (Kind == SurfaceKind.Look)
            {
                var canvas = GetComponentInParent<Canvas>();
                Changed?.Invoke(data.delta / Mathf.Max(.01f, canvas.scaleFactor));
            }
        }
        public void OnPointerUp(PointerEventData data) { if (data.pointerId == pointer) Release(); }
        private void Move(PointerEventData data)
        {
            var rect = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position, data.pressEventCamera, out var point)) return;
            float radius = Mathf.Max(1, Mathf.Min(rect.rect.width, rect.rect.height) * .4f);
            var move = Vector2.ClampMagnitude(point / radius, 1);
            if (Knob != null) Knob.anchoredPosition = move * radius * .65f;
            Changed?.Invoke(move);
        }
        private void OnDisable() { Release(); }
        private void OnApplicationFocus(bool focused) { if (!focused) Release(); }
        private void OnApplicationPause(bool paused) { if (paused) Release(); }
        private void Release()
        {
            pointer = int.MinValue;
            if (Knob != null) Knob.anchoredPosition = Vector2.zero;
            if (Kind == SurfaceKind.Stick) Changed?.Invoke(Vector2.zero);
            Held?.Invoke(false);
        }
    }
}
