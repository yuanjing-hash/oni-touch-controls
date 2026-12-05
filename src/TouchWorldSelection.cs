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
        private static readonly FieldInfo SelectionLayerMask = typeof(InterfaceTool).GetField("layerMask", PrivateInstance);
        private static readonly FieldInfo SelectedCell = typeof(SelectTool).GetField("selectedCell", PrivateInstance);
        private static readonly FieldInfo CellProxyA = typeof(CellSelectionObject).GetField("selectionObjectA", BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly FieldInfo CellProxyB = typeof(CellSelectionObject).GetField("selectionObjectB", BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly FieldInfo CellOverlayFilter = typeof(CellSelectionObject).GetField("overlayFilterMap", PrivateInstance);
        private static readonly Action<CellSelectionObject> UpdateCellProxy = BindProxyUpdate<CellSelectionObject>();
        private static readonly Action<BackwallSelectionObject> UpdateBackwallProxy = BindProxyUpdate<BackwallSelectionObject>();
        private static readonly Query PickAtCursor = BindQuery();
        private static bool fallbackReported;

        internal static KSelectable Tap(SelectTool tool, TouchPoint point, Vector3 position, int cell)
        {
            using (new WorldQueryScope(tool, point))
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
                    target = PickAtCursor(tool, false, item => item.IsSelectable && MatchesProxyCell(tool, item, cell), null);

                // Native status items add their hits before the collider predicate runs.
                if (!MatchesProxyCell(tool, target, cell))
                    return target;

                SelectedCell.SetValue(tool, cell);
                tool.Select(target, false);
                if (DevToolSimDebug.Instance != null)
                    DevToolSimDebug.Instance.SetCell(cell);
                if (DevToolNavGrid.Instance != null)
                    DevToolNavGrid.Instance.SetCell(cell);
                return target;
            }
        }

        internal static void Collect(SelectTool tool, TouchPoint point, int cell, List<KSelectable> targets, System.Action snapshot = null)
        {
            using (new WorldQueryScope(tool, point))
            {
                CollectHoverTargets(tool, cell, targets);
                if (snapshot != null)
                    snapshot();
            }
        }

        internal static void CollectHoverTargets(SelectTool tool, int cell, List<KSelectable> targets)
        {
            using (new SpatialHoverScope(tool))
                tool.GetSelectablesUnderCursor(targets);
            // The stock card draws elements from Grid[cell]. An old hover proxy at another cell is irrelevant.
            for (int i = targets.Count - 1; i >= 0; --i)
                if (!MatchesProxyCell(tool, targets[i], cell))
                    targets.RemoveAt(i);
        }

        internal static void SelectChoice(SelectTool tool, KSelectable target, TouchPoint point, int cell)
        {
            if (target.GetComponent<CellSelectionObject>() == null && target.GetComponent<BackwallSelectionObject>() == null)
            {
                tool.Select(target, false);
                return;
            }

            // The chooser can stay open while the free proxy resumes following the mouse.
            using (new WorldQueryScope(tool, point))
            {
                if (!MatchesProxyCell(tool, target, cell) || !LayerAllows(tool, target))
                    return;
                if (SelectedCell != null)
                    SelectedCell.SetValue(tool, cell);
                tool.Select(target, false);
            }
        }

        private static bool MatchesProxyCell(SelectTool tool, KSelectable target, int cell)
        {
            if (target == null)
                return true;
            var proxy = target.GetComponent<CellSelectionObject>();
            if (proxy != null)
                return (target == tool.selected ? proxy.SelectedCell : proxy.mouseCell) == cell &&
                    Grid.PosToCell(proxy.gameObject) == cell && IsCurrentProxy(target, cell) && OverlayAllows(proxy);
            var backwall = target.GetComponent<BackwallSelectionObject>();
            return backwall == null || ((target != tool.selected || backwall.SelectedCell == cell) &&
                Grid.PosToCell(backwall.gameObject) == cell && IsCurrentProxy(target, cell));
        }

        private static bool IsCurrentProxy(KSelectable target, int cell)
        {
            var collider = target.GetComponent<KBoxCollider2D>();
            return collider != null && collider.enabled && Grid.IsValidCell(cell) && Grid.IsVisible(cell) &&
                Grid.IsActiveWorld(cell);
        }

        private static bool LayerAllows(SelectTool tool, KSelectable target)
        {
            return SelectionLayerMask == null || ((1 << target.gameObject.layer) & (int)SelectionLayerMask.GetValue(tool)) != 0;
        }

        private static bool OverlayAllows(CellSelectionObject proxy)
        {
            var overlay = OverlayScreen.Instance;
            if (overlay == null || CellOverlayFilter == null)
                return true;
            var filters = CellOverlayFilter.GetValue(proxy) as Dictionary<HashedString, Func<bool>>;
            Func<bool> allow;
            return filters == null || !filters.TryGetValue(overlay.GetMode(), out allow) || allow == null || allow();
        }

        private static Action<T> BindProxyUpdate<T>()
        {
            var method = typeof(T).GetMethod("Update", PrivateInstance, null, Type.EmptyTypes, null);
            if (method == null)
                return null;
            try
            {
                return (Action<T>)method.CreateDelegate(typeof(Action<T>));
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

        private static void PrepareGridProxies(SelectTool tool)
        {
            if (UpdateCellProxy != null)
            {
                RefreshUnselected(tool, CellProxyA == null ? null : CellProxyA.GetValue(null) as CellSelectionObject, UpdateCellProxy);
                RefreshUnselected(tool, CellProxyB == null ? null : CellProxyB.GetValue(null) as CellSelectionObject, UpdateCellProxy);
            }
            if (UpdateBackwallProxy != null)
                RefreshUnselected(tool, BackwallSelectionObject.Instance, UpdateBackwallProxy);
        }

        private static void RefreshUnselected<T>(SelectTool tool, T proxy, Action<T> update) where T : Behaviour
        {
            if (proxy == null || !proxy.isActiveAndEnabled || proxy.GetComponent<KSelectable>() == tool.selected)
                return;
            update(proxy);
            var collider = proxy.GetComponent<KBoxCollider2D>();
            if (collider != null && collider.enabled)
                collider.MarkDirty(false);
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

        private struct WorldQueryScope : IDisposable
        {
            private readonly SelectTool tool;
            private readonly CursorScope cursor;

            internal WorldQueryScope(SelectTool tool, TouchPoint point)
            {
                this.tool = tool;
                cursor = new CursorScope(point);
                try
                {
                    // The game's hover proxies normally move once per frame, outside a touch cursor scope.
                    PrepareGridProxies(tool);
                }
                catch
                {
                    cursor.Dispose();
                    throw;
                }
            }

            public void Dispose()
            {
                cursor.Dispose();
                PrepareGridProxies(tool);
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
