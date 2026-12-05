using System;
using System.Collections.Generic;
using OniTouchControls;
using UnityEngine;

// Model the game ABI without loading Unity. The mouse hover override and cached
// mouse-cycle card both refer to A while the active touch query is over B.
internal static class TouchWorldSelectionTests
{
    private static void Main()
    {
        var tool = new SelectTool();
        var mouse = new Vector3(12, 31, 0);
        var touch = new TouchPoint(76, 35);
        var world = new Vector3(9, 3, 0);
        KInputManager.lockedMousePos = mouse;
        OniMoono.Engine.Platform.InputState.Instance.MouseMoved(new Vector2(mouse.x, mouse.y));
        tool.SetHoverOverride(tool.MouseObject);

        Check(MoonoPointerPosition.IsAvailable, "Moono position state binds to the singleton engine cache");
        using (new CursorScope(touch))
        {
            CheckBothCursors(touch, "Touch starts with engine and game cursor at the same touch point");
            using (var nested = new CursorScope(new TouchPoint(90, 43)))
            {
                var moved = new TouchPoint(130, 58);
                nested.Set(moved);
                CheckBothCursors(moved, "Cursor changes during touch dispatch update both inputs");
            }
            CheckBothCursors(touch, "Returning from nested dispatch restores the outer touch point");
            tool.OnLeftClickDown(world);
        }
        Check(tool.Selected == tool.MouseObject, "Legacy cycling may pick the cached mouse object even with a scoped cursor");

        DevToolSimDebug.Instance = new DevToolSimDebug();
        DevToolNavGrid.Instance = new DevToolNavGrid();
        TouchWorldSelection.Tap(tool, touch, world, 47);
        Check(tool.Selected == tool.TouchObject, "First tap after mouse movement must select the object under the touch");
        Check(tool.GetSelectedCell() == 47 && DevToolSimDebug.Instance.LastCell == 47 && DevToolNavGrid.Instance.LastCell == 47,
            "Touch selection must retain the game selection cell and debug notifications");

        var candidates = new List<KSelectable>();
        TouchWorldSelection.Collect(tool, touch, 47, candidates);
        Check(candidates.Count == 1 && candidates[0] == tool.TouchObject, "Touch chooser excludes the physical hover override");
        Check(!KInputManager.isMousePosLocked && KInputManager.lockedMousePos.x == mouse.x && tool.MouseOverride == tool.MouseObject &&
            Input.mousePosition.x == mouse.x && Input.mousePosition.y == mouse.y,
            "Touch queries restore the game and Moono pointer as well as the physical hover override");

        tool.OnLeftClickDown(mouse);
        Check(tool.Selected == tool.MouseObject, "Ordinary mouse cycling continues after touch");
        tool.TouchObject.IsSelectable = false;
        TouchWorldSelection.Tap(tool, touch, world, 47);
        Check(tool.Selected == null, "Touch selection still applies the native selectability filter");
        CheckCellProxies(tool, touch, world, candidates);
        Console.WriteLine("Touch world selection regression passed.");
    }

    private static void CheckCellProxies(SelectTool tool, TouchPoint touch, Vector3 world, List<KSelectable> candidates)
    {
        CellSelectionObject.CreatePair(11);
        var a = CellSelectionObject.Proxies[0];
        var b = CellSelectionObject.Proxies[1];
        tool.UseProxyTargets = true;
        tool.Select(a.Selectable, false);

        TouchWorldSelection.Tap(tool, touch, world, 47);
        Check(tool.Selected == b.Selectable && b.SelectedCell == 47 && b.Collider.PublishedCell == 47,
            "The native query hits the republished free proxy at B");
        Check(a.SelectedCell == 11 && Grid.PosToCell(a.gameObject) == 11,
            "The previously selected proxy at A remains anchored through touch selection");
        TouchWorldSelection.Tap(tool, touch, world, 47);
        Check(tool.Selected == b.Selectable && b.SelectedCell == 47,
            "Tapping the same cell preserves the selected proxy at B");

        var chooser = new TouchPoint(90, 43);
        var snapshotCell = -1;
        candidates.Clear();
        TouchWorldSelection.Collect(tool, chooser, 53, candidates, delegate
        {
            if (candidates.Count == 1)
                snapshotCell = Grid.PosToCell(candidates[0].gameObject);
        });
        Check(snapshotCell == 53 && candidates[0] == a.Selectable && Grid.PosToCell(a.gameObject) == 11,
            "The chooser snapshots the requested cell before the free proxy resumes its mouse position");
        tool.StatusTarget = tool.MouseObject;
        TouchWorldSelection.SelectChoice(tool, a.Selectable, chooser, 53);
        Check(tool.Selected == a.Selectable && a.SelectedCell == 53 && Grid.PosToCell(b.gameObject) == 11 &&
            tool.GetSelectedCell() == 53,
            "A delayed chooser selection reprepares the same cell and releases the previous proxy to mouse hover");

        tool.StatusTarget = a.Selectable;
        TouchWorldSelection.Tap(tool, touch, world, 47);
        Check(tool.Selected == a.Selectable && tool.GetSelectedCell() == 53,
            "A stale proxy offered by status hit testing cannot replace the selection or change the prior selected cell");
        tool.StatusTarget = null;

        b.MoveForFixture(47);
        OverlayScreen.Instance = new OverlayScreen();
        b.AllowInOverlay = false;
        TouchWorldSelection.SelectChoice(tool, b.Selectable, touch, 47);
        Check(tool.Selected == a.Selectable,
            "A delayed proxy is rejected by the current overlay even if its old transform is at the requested cell");
        OverlayScreen.Instance = null;
        Grid.InactiveCell = 47;
        TouchWorldSelection.SelectChoice(tool, b.Selectable, touch, 47);
        Check(tool.Selected == a.Selectable, "A delayed chooser cannot select an inactive world's cell");
    }

    private static void CheckBothCursors(TouchPoint point, string message)
    {
        var gamePosition = KInputManager.lockedMousePos;
        var enginePosition = Input.mousePosition;
        Check(KInputManager.isMousePosLocked && gamePosition.x == point.X && gamePosition.y == point.Y &&
            enginePosition.x == point.X && enginePosition.y == point.Y, message);
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }
}

namespace UnityEngine
{
    public class GameObject
    {
        private Component[] components = new Component[0];
        public Vector3 Position;
        public int layer;

        public void Bind(params Component[] items)
        {
            components = items;
            foreach (var item in items)
                item.gameObject = this;
        }

        public T GetComponent<T>() where T : Component
        {
            foreach (var component in components)
            {
                var match = component as T;
                if (match != null) return match;
            }
            return null;
        }
    }

    public class Component
    {
        public GameObject gameObject = new GameObject();
        public T GetComponent<T>() where T : Component { return gameObject.GetComponent<T>(); }
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
        public bool isActiveAndEnabled { get { return enabled; } }
    }

    public struct Vector2
    {
        public readonly float x;
        public readonly float y;

        public Vector2(float x, float y)
        {
            this.x = x;
            this.y = y;
        }
    }

    public struct Vector3
    {
        public readonly float x;
        public readonly float y;

        public Vector3(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
        }
    }

    public static class Input
    {
        public static Vector3 mousePosition
        {
            get { return OniMoono.Engine.Platform.InputState.Instance.MousePosition; }
        }
    }

    public static class Debug
    {
        public static void LogWarning(object message) { throw new InvalidOperationException(message.ToString()); }
    }
}

namespace OniMoono.Engine.Platform
{
    internal sealed class InputState
    {
        internal static readonly InputState Instance = new InputState();
        private Vector2 position;

        public Vector3 MousePosition { get { return new Vector3(position.x, position.y, 0); } }
        public void MouseMoved(Vector2 point) { position = point; }
    }
}

public sealed class KSelectable : Component
{
    public bool IsSelectable = true;
}

public static class KInputManager
{
    public static bool isMousePosLocked;
    public static Vector3 lockedMousePos;
}

public class InterfaceTool
{
    public readonly KSelectable MouseObject = new KSelectable();
    public readonly KSelectable TouchObject = new KSelectable();
    private KSelectable hoverOverride;
    protected int layerMask = -1;

    public bool UseProxyTargets;
    public KSelectable StatusTarget;
    public KSelectable MouseOverride { get { return hoverOverride; } }

    private KSelectable ObjectAtPointer
    {
        get { return KInputManager.isMousePosLocked && KInputManager.lockedMousePos.x == 76 ? TouchObject : MouseObject; }
    }

    public void SetHoverOverride(KSelectable target)
    {
        hoverOverride = target;
    }

    protected T GetObjectUnderCursor<T>(bool cycle, Func<T, bool> filter, Component previous) where T : Component
    {
        if (UseProxyTargets && !cycle)
        {
            if (StatusTarget != null)
                return StatusTarget as T;
            foreach (var proxy in CellSelectionObject.Proxies)
            {
                var candidate = proxy.Selectable as T;
                if (proxy.Collider.enabled && proxy.Collider.PublishedCell == CellSelectionObject.CellAtCursor() && candidate != null &&
                    ((1 << candidate.gameObject.layer) & layerMask) != 0 && filter(candidate))
                    return candidate;
            }
            return null;
        }
        var item = (cycle ? MouseObject : hoverOverride ?? ObjectAtPointer) as T;
        return item != null && filter(item) ? item : null;
    }

    public void GetSelectablesUnderCursor(List<KSelectable> targets)
    {
        if (hoverOverride != null)
            targets.Add(hoverOverride);
        if (UseProxyTargets)
        {
            foreach (var proxy in CellSelectionObject.Proxies)
                if (proxy.Collider.enabled && proxy.Collider.PublishedCell == CellSelectionObject.CellAtCursor())
                    targets.Add(proxy.Selectable);
            return;
        }
        targets.Add(ObjectAtPointer);
    }
}

public sealed class SelectTool : InterfaceTool
{
    public static SelectTool Instance;
    private int selectedCell;
    public KSelectable selected;
    public KSelectable Selected { get { return selected; } }

    public SelectTool() { Instance = this; }

    public int GetSelectedCell() { return selectedCell; }

    public void OnLeftClickDown(Vector3 world)
    {
        selectedCell = (int)world.x;
        Select(GetObjectUnderCursor<KSelectable>(true, item => item.IsSelectable, Selected), false);
    }

    public void Select(KSelectable target, bool keepSelection)
    {
        selected = target;
        if (target == null)
            return;
        var proxy = target.GetComponent<CellSelectionObject>();
        if (proxy != null)
            proxy.SelectedCell = Grid.PosToCell(proxy.gameObject);
    }
}

public static class Grid
{
    public static int InactiveCell = -1;
    public static bool IsValidCell(int cell) { return cell >= 0; }
    public static bool IsVisible(int cell) { return IsValidCell(cell); }
    public static bool IsActiveWorld(int cell) { return cell != InactiveCell; }
    public static int PosToCell(GameObject target) { return (int)target.Position.x; }
}

public sealed class KBoxCollider2D : Behaviour
{
    public int PublishedCell;
    public void MarkDirty(bool force) { PublishedCell = Grid.PosToCell(gameObject); }
}

public struct HashedString { }

public sealed class OverlayScreen
{
    public static OverlayScreen Instance;
    public HashedString GetMode() { return new HashedString(); }
}

public sealed class CellSelectionObject : Behaviour
{
    private static CellSelectionObject selectionObjectA;
    private static CellSelectionObject selectionObjectB;
    private readonly Dictionary<HashedString, Func<bool>> overlayFilterMap = new Dictionary<HashedString, Func<bool>>();
    public readonly KSelectable Selectable = new KSelectable();
    public readonly KBoxCollider2D Collider = new KBoxCollider2D();
    public int SelectedCell;
    public int mouseCell;
    public bool AllowInOverlay = true;

    private CellSelectionObject(int cell)
    {
        gameObject.Bind(this, Selectable, Collider);
        overlayFilterMap.Add(new HashedString(), () => AllowInOverlay);
        MoveForFixture(cell);
    }

    public static CellSelectionObject[] Proxies { get { return new[] { selectionObjectA, selectionObjectB }; } }

    public static void CreatePair(int cell)
    {
        selectionObjectA = new CellSelectionObject(cell);
        selectionObjectB = new CellSelectionObject(cell);
    }

    public void MoveForFixture(int cell)
    {
        mouseCell = cell;
        gameObject.Position = new Vector3(cell, 0, 0);
        Collider.MarkDirty(false);
    }

    public static int CellAtCursor()
    {
        float x = KInputManager.isMousePosLocked ? KInputManager.lockedMousePos.x : Input.mousePosition.x;
        return x == 76 ? 47 : x == 90 ? 53 : 11;
    }

    private void Update()
    {
        mouseCell = CellAtCursor();
        var alternate = this == selectionObjectA ? selectionObjectB : selectionObjectA;
        Collider.enabled = alternate.Selectable != SelectTool.Instance.selected || alternate.SelectedCell != mouseCell;
        var overlay = OverlayScreen.Instance;
        if (overlay != null && !overlayFilterMap[overlay.GetMode()]())
            return;
        gameObject.Position = new Vector3(mouseCell, 0, 0);
    }
}

public sealed class BackwallSelectionObject : Behaviour
{
    public static BackwallSelectionObject Instance { get { return null; } }
    public int SelectedCell { get { return -1; } }
    private void Update() { }
}

public class DevToolSimDebug
{
    public static DevToolSimDebug Instance;
    public int LastCell { get; private set; }
    public void SetCell(int cell) { LastCell = cell; }
}

public class DevToolNavGrid : DevToolSimDebug { public new static DevToolNavGrid Instance; }
