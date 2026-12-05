using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace OniTouchControls
{
    internal static class TouchWorldSelection
    {
        private delegate KSelectable Query(InterfaceTool tool, bool cycle, Func<KSelectable, bool> filter, Component previous);

        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo HoverOverride = typeof(InterfaceTool).GetField("hoverOverride", PrivateInstance);
        private static readonly FieldInfo SelectedCell = typeof(SelectTool).GetField("selectedCell", PrivateInstance);
        private static readonly Query PickAtCursor = BindQuery();
        private static readonly Func<KSelectable, bool> IsSelectable = item => item.IsSelectable;
        private static bool fallbackReported;

        internal static KSelectable Tap(SelectTool tool, TouchPoint point, Vector3 position, int cell)
        {
            using (new CursorScope(point))
            {
                if (PickAtCursor == null || SelectedCell == null)
                {
                    if (!fallbackReported)
                    {
                        fallbackReported = true;
                        UnityEngine.Debug.LogWarning("[ONI Touch Controls] Spatial touch selection binding unavailable; using the native click handler.");
                    }
                    using (new SpatialHoverScope(tool))
                        tool.OnLeftClickDown(position);
                    return null;
                }

                KSelectable target;
                // Mouse cycling may use cached hover cards. Keep the native spatial query and overlay filter.
                using (new SpatialHoverScope(tool))
                    target = PickAtCursor(tool, false, IsSelectable, null);

                SelectedCell.SetValue(tool, cell);
                tool.Select(target, false);
                if (DevToolSimDebug.Instance != null)
                    DevToolSimDebug.Instance.SetCell(cell);
                if (DevToolNavGrid.Instance != null)
                    DevToolNavGrid.Instance.SetCell(cell);
                return target;
            }
        }

        internal static void Collect(SelectTool tool, TouchPoint point, List<KSelectable> targets)
        {
            using (new CursorScope(point))
            using (new SpatialHoverScope(tool))
                tool.GetSelectablesUnderCursor(targets);
        }

        private static Query BindQuery()
        {
            var method = typeof(InterfaceTool).GetMethod("GetObjectUnderCursor", PrivateInstance);
            if (method == null || !method.IsGenericMethodDefinition || method.GetGenericArguments().Length != 1)
                return null;

            try
            {
                return (Query)method.MakeGenericMethod(typeof(KSelectable)).CreateDelegate(typeof(Query));
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (MemberAccessException)
            {
                return null;
            }
        }

        private struct SpatialHoverScope : IDisposable
        {
            private readonly InterfaceTool tool;
            private readonly KSelectable previous;

            internal SpatialHoverScope(InterfaceTool tool)
            {
                this.tool = tool;
                previous = HoverOverride == null ? null : HoverOverride.GetValue(tool) as KSelectable;
                if (previous != null)
                    tool.SetHoverOverride(null);
            }

            public void Dispose()
            {
                if (previous != null)
                    tool.SetHoverOverride(previous);
            }
        }
    }

    internal struct CursorScope : IDisposable
    {
        private readonly bool originalLock;
        private readonly Vector3 originalPosition;
        private readonly bool mirrorMoono;
        private readonly Vector2 originalMoonoPosition;

        internal CursorScope(TouchPoint point)
        {
            originalLock = KInputManager.isMousePosLocked;
            originalPosition = KInputManager.lockedMousePos;
            mirrorMoono = MoonoPointerPosition.TryRead(out originalMoonoPosition);
            KInputManager.isMousePosLocked = true;
            try
            {
                Set(point);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal void Set(TouchPoint point)
        {
            KInputManager.lockedMousePos = new Vector3(point.X, point.Y, 0);
            if (mirrorMoono)
                MoonoPointerPosition.Set(new Vector2(point.X, point.Y));
        }

        public void Dispose()
        {
            KInputManager.lockedMousePos = originalPosition;
            KInputManager.isMousePosLocked = originalLock;
            if (mirrorMoono)
                MoonoPointerPosition.Set(originalMoonoPosition);
        }
    }
}
