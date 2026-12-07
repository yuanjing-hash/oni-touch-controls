using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UiEventSystem = UnityEngine.EventSystems.EventSystem;

namespace OniTouchControls
{
    public sealed partial class GameTouchActions
    {
        private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        private GameObject uiDragTarget;
        private PointerEventData uiDragEvent;
        private RaycastResult uiStartHit;
        private bool hasUiStartHit;
        private const int TouchUiPointerId = -21900;
        private static readonly FieldInfo ScreenStack = typeof(KScreenManager).GetField("screenStack", InstanceFields);

        internal string LastSurfaceDiagnostic { get; set; }

        private TouchRoute SurfaceAt(TouchPoint point, bool captureUi = false)
        {
            if (captureUi && uiDragEvent == null)
                hasUiStartHit = false;
            if (point.X < 0f || point.Y < 0f || point.X >= Screen.width || point.Y >= Screen.height)
            {
                if (captureUi && settings.Diagnostics)
                    LastSurfaceDiagnostic = text.Select("视口外", "Outside viewport");
                return TouchRoute.Ignore;
            }
            RaycastResult hit;
            bool foundUi = TryHitUi(point, out hit);
            var hitObject = foundUi ? hit.gameObject : null;
            var modal = CurrentModal();
            if (captureUi && settings.Diagnostics)
            {
                LastSurfaceDiagnostic = hitObject != null ? hitObject.name : text.Route(TouchRoute.Browse);
                if (modal != null)
                    LastSurfaceDiagnostic += text.Select(" / 对话框 ", " / Dialog ") + modal.GetType().Name;
            }
            if (modal != null && foundUi && !hitObject.transform.IsChildOf(modal.transform))
            {
                hit = default(RaycastResult);
                hitObject = null;
                foundUi = false;
            }
            if (captureUi && foundUi && uiDragEvent == null)
            {
                uiStartHit = hit;
                hasUiStartHit = true;
            }
            var research = CurrentResearch();
            if (research != null && (modal == null || modal == research))
            {
                var content = CurrentResearchContent();
                if (content != null && IsWithinSurface(point, hitObject, content.parent, research.transform, hit))
                    return TouchRoute.Research;
                return foundUi ? TouchRoute.Ui : TouchRoute.Ignore;
            }
            var legacyMap = CurrentLegacyStarmap();
            if (legacyMap != null && (modal == null || modal == legacyMap))
            {
                if (IsWithinSurface(point, hitObject, legacyMap.Map, legacyMap.transform, hit))
                    return TouchRoute.StarMap;
                return foundUi ? TouchRoute.Ui : TouchRoute.Ignore;
            }
            var cluster = CurrentClusterMap();
            if (cluster != null && modal == null)
            {
                var scroll = CurrentClusterScroll();
                if (scroll != null && IsWithinSurface(point, hitObject, scroll.transform, cluster.transform, hit))
                    return TouchRoute.StarMap;
                return foundUi ? TouchRoute.Ui : TouchRoute.Ignore;
            }
            return foundUi ? TouchRoute.Ui : modal == null ? TouchRoute.Browse : TouchRoute.Ignore;
        }

        private static KScreen CurrentModal()
        {
            var manager = KScreenManager.Instance;
            var stack = manager == null || ScreenStack == null ? null : ScreenStack.GetValue(manager) as List<KScreen>;
            if (stack != null)
            {
                for (int i = stack.Count - 1; i >= 0; --i)
                {
                    var screen = stack[i];
                    if (screen != null && screen.isActiveAndEnabled && screen.IsScreenActive() && screen.IsModal())
                        return screen;
                }
            }
            return null;
        }

        private static bool IsWithinSurface(TouchPoint point, GameObject hitObject, Transform surface, Transform screen, RaycastResult hit)
        {
            if (surface == null)
                return false;
            if (hitObject != null && hitObject.transform != screen)
                return hitObject.transform.IsChildOf(surface);
            var rect = surface as RectTransform;
            var camera = hit.module == null ? null : hit.module.eventCamera;
            return rect != null && RectTransformUtility.RectangleContainsScreenPoint(rect, ToVector(point), camera);
        }

        private bool TryHitUi(TouchPoint point, out RaycastResult hit)
        {
            hit = default(RaycastResult);
            var system = UiEventSystem.current;
            if (system == null || !system.isActiveAndEnabled)
                return false;
            var pointer = CreatePointer(system, point, PointerEventData.InputButton.Left);
            uiHits.Clear();
            using (new CursorScope(point))
                system.RaycastAll(pointer, uiHits);
            foreach (var candidate in uiHits)
            {
                if (!(candidate.module is GraphicRaycaster) || candidate.gameObject == null || !candidate.gameObject.activeInHierarchy)
                    continue;
                hit = candidate;
                uiHits.Clear();
                return true;
            }
            return false;
        }

        private void ClickUi(TouchPoint point, bool alternate)
        {
            var start = hasUiStartHit ? uiStartHit.gameObject : null;
            var firstHit = uiStartHit;
            hasUiStartHit = false;
            var system = UiEventSystem.current;
            RaycastResult hit;
            if (system == null || start == null || !start.activeInHierarchy ||
                !TryCurrentUiHit(point, out hit))
                return;
            var clicked = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject);
            var pressed = ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit.gameObject);
            if ((clicked == null && pressed == null) ||
                ExecuteEvents.GetEventHandler<IPointerClickHandler>(start) != clicked ||
                ExecuteEvents.GetEventHandler<IPointerDownHandler>(start) != pressed)
                return;
            var data = CreatePointer(system, point, alternate ? PointerEventData.InputButton.Right : PointerEventData.InputButton.Left);
            data.pointerCurrentRaycast = hit;
            data.pointerPressRaycast = firstHit;
            data.pointerEnter = hit.gameObject;
            data.pressPosition = data.position;
            data.eligibleForClick = true;
            data.clickCount = 1;
            data.clickTime = Time.unscaledTime;
            using (new CursorScope(point))
            {
                data.pointerPress = pressed != null ? pressed : clicked;
                data.rawPointerPress = start;
                if (pressed != null)
                    ExecuteEvents.Execute(pressed, data, ExecuteEvents.pointerDownHandler);
                if (data.pointerPress != null)
                    ExecuteEvents.Execute(data.pointerPress, data, ExecuteEvents.pointerUpHandler);
                if (clicked != null && clicked.activeInHierarchy)
                    ExecuteEvents.Execute(clicked, data, ExecuteEvents.pointerClickHandler);
            }
        }

        private bool TryCurrentUiHit(TouchPoint point, out RaycastResult hit)
        {
            if (!TryHitUi(point, out hit))
                return false;
            var modal = CurrentModal();
            return modal == null || hit.gameObject.transform.IsChildOf(modal.transform);
        }

        private void StartUiDrag(TouchPoint point)
        {
            FinishUiDrag(default(TouchPoint), true, false);
            var system = UiEventSystem.current;
            var hit = uiStartHit;
            var hasStart = hasUiStartHit;
            hasUiStartHit = false;
            var modal = CurrentModal();
            if (system == null || !hasStart || hit.gameObject == null || !hit.gameObject.activeInHierarchy ||
                (modal != null && !hit.gameObject.transform.IsChildOf(modal.transform)))
                return;
            var target = ExecuteEvents.GetEventHandler<IDragHandler>(hit.gameObject);
            if (target == null)
                return;
            uiDragTarget = target;
            uiDragEvent = CreatePointer(system, point, PointerEventData.InputButton.Left);
            uiDragEvent.dragging = true;
            uiDragEvent.useDragThreshold = false;
            uiDragEvent.pointerDrag = target;
            uiDragEvent.pointerCurrentRaycast = hit;
            uiDragEvent.pointerPressRaycast = hit;
            uiDragEvent.pointerEnter = hit.gameObject;
            uiDragEvent.pressPosition = uiDragEvent.position;
            using (new CursorScope(point))
            {
                ExecuteEvents.Execute(target, uiDragEvent, ExecuteEvents.initializePotentialDrag);
                ExecuteEvents.Execute(target, uiDragEvent, ExecuteEvents.beginDragHandler);
            }
        }

        private void MoveUiDrag(TouchPoint point)
        {
            if (uiDragEvent == null || uiDragTarget == null || !uiDragTarget.activeInHierarchy)
                return;
            var modal = CurrentModal();
            if (modal != null && !uiDragTarget.transform.IsChildOf(modal.transform))
            {
                FinishUiDrag(point, true);
                return;
            }
            var next = ToVector(point);
            uiDragEvent.delta = next - uiDragEvent.position;
            uiDragEvent.position = next;
            RaycastResult hit;
            uiDragEvent.pointerCurrentRaycast = TryCurrentUiHit(point, out hit) ? hit : default(RaycastResult);
            using (new CursorScope(point))
                ExecuteEvents.Execute(uiDragTarget, uiDragEvent, ExecuteEvents.dragHandler);
        }

        private void FinishUiDrag(TouchPoint point, bool cancelled, bool clearStart = true)
        {
            var data = uiDragEvent;
            var target = uiDragTarget;
            uiDragEvent = null;
            uiDragTarget = null;
            if (clearStart)
                hasUiStartHit = false;
            if (data == null || target == null)
                return;
            data.eligibleForClick = false;
            var modal = CurrentModal();
            cancelled = cancelled || (modal != null && !target.transform.IsChildOf(modal.transform));
            if (!cancelled)
            {
                data.delta = ToVector(point) - data.position;
                data.position = ToVector(point);
                RaycastResult hit;
                data.pointerCurrentRaycast = TryCurrentUiHit(point, out hit) ? hit : default(RaycastResult);
            }
            else
            {
                point = new TouchPoint(data.position.x, data.position.y);
            }
            using (new CursorScope(point))
            {
                try
                {
                    if (!cancelled && target.GetComponent<TouchDockDrag>() == null && data.pointerCurrentRaycast.gameObject != null)
                        ExecuteEvents.ExecuteHierarchy(data.pointerCurrentRaycast.gameObject, data, ExecuteEvents.dropHandler);
                }
                finally
                {
                    ExecuteEvents.Execute(target, data, ExecuteEvents.endDragHandler);
                    data.dragging = false;
                }
            }
            var scroll = target != null ? target.GetComponent<ScrollRect>() : null;
            if (cancelled && scroll != null)
                scroll.StopMovement();
        }

        private static PointerEventData CreatePointer(UiEventSystem system, TouchPoint point, PointerEventData.InputButton button)
        {
            return new PointerEventData(system) { position = ToVector(point), button = button, pointerId = TouchUiPointerId };
        }

        private static Vector2 ToVector(TouchPoint point)
        {
            return new Vector2(point.X, point.Y);
        }
    }
}
