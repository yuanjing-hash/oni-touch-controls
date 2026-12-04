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
        TouchWorldSelection.Collect(tool, touch, candidates);
        Check(candidates.Count == 1 && candidates[0] == tool.TouchObject, "Touch chooser excludes the physical hover override");
        Check(!KInputManager.isMousePosLocked && KInputManager.lockedMousePos.x == mouse.x && tool.MouseOverride == tool.MouseObject &&
            Input.mousePosition.x == mouse.x && Input.mousePosition.y == mouse.y,
            "Touch queries restore the game and Moono pointer as well as the physical hover override");

        tool.OnLeftClickDown(mouse);
        Check(tool.Selected == tool.MouseObject, "Ordinary mouse cycling continues after touch");
        tool.TouchObject.IsSelectable = false;
        TouchWorldSelection.Tap(tool, touch, world, 47);
        Check(tool.Selected == null, "Touch selection still applies the native selectability filter");
        Console.WriteLine("Touch world selection regression passed.");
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
    public class Component { }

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
        var item = (cycle ? MouseObject : hoverOverride ?? ObjectAtPointer) as T;
        return item != null && filter(item) ? item : null;
    }

    public void GetSelectablesUnderCursor(List<KSelectable> targets)
    {
        if (hoverOverride != null)
            targets.Add(hoverOverride);
        targets.Add(ObjectAtPointer);
    }
}

public sealed class SelectTool : InterfaceTool
{
    private int selectedCell;
    public KSelectable Selected { get; private set; }

    public int GetSelectedCell() { return selectedCell; }

    public void OnLeftClickDown(Vector3 world)
    {
        selectedCell = (int)world.x;
        Select(GetObjectUnderCursor<KSelectable>(true, item => item.IsSelectable, Selected), false);
    }

    public void Select(KSelectable target, bool keepSelection)
    {
        Selected = target;
    }
}

public class DevToolSimDebug
{
    public static DevToolSimDebug Instance;
    public int LastCell { get; private set; }
    public void SetCell(int cell) { LastCell = cell; }
}

public class DevToolNavGrid : DevToolSimDebug { public new static DevToolNavGrid Instance; }
