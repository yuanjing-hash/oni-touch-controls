using UnityEngine;
using UnityEngine.EventSystems;

namespace OniTouchControls
{
    public sealed class TouchDockDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private TouchHud hud;
        private PointerEventData owner;

        internal void Initialize(TouchHud touchHud)
        {
            hud = touchHud;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;
            eventData.eligibleForClick = false;
            if (owner != null)
                return;
            owner = eventData;
            hud.BeginDockDrag(eventData.pressPosition);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (owner == eventData)
                hud.MoveDockDrag(eventData.position);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (owner != eventData)
                return;
            hud.MoveDockDrag(eventData.position);
            Finish();
        }

        internal void Finish()
        {
            if (owner == null)
                return;
            owner.pointerDrag = null;
            owner.dragging = false;
            owner = null;
            hud.EndDockDrag();
        }

        private void OnDisable()
        {
            Finish();
        }
    }
}
