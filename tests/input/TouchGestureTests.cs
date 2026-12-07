using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using OniTouchControls;

internal static class TouchGestureTests
{
    private sealed class Recorder : ITouchActions
    {
        internal readonly List<string> Calls = new List<string>();
        internal TouchRoute WorldRoute = TouchRoute.Browse;
        internal float Scale;
        internal TouchPoint Center;
        internal TouchPoint PreviousCenter;
        internal TouchRoute LastHit;

        public TouchRoute HitTest(TouchPoint point)
        {
            LastHit = point.X < 0f ? TouchRoute.Ui : WorldRoute;
            return LastHit;
        }
        public void Tap(TouchRoute route, TouchPoint point) { Record("Tap", route); }
        public void LongPress(TouchRoute route, TouchPoint point) { Record("Long", route); }
        public void AlternateTap(TouchRoute route, TouchPoint point) { Record("Alt", route); }
        public void DragStart(TouchRoute route, TouchPoint point) { Record("Start", route); }
        public void DragMove(TouchRoute route, TouchPoint previous, TouchPoint point) { Record("Move", route); }
        public void DragEnd(TouchRoute route, TouchPoint point) { Record("End", route); }
        public void Cancel(TouchRoute route) { Record("Cancel", route); }
        public void Transform(TouchRoute route, TouchPoint previousCenter, TouchPoint center, float scale)
        {
            Scale = scale;
            Center = center;
            PreviousCenter = previousCenter;
            Record("Transform", route);
        }
        public void EndTransform(TouchRoute route) { Record("TransformEnd", route); }

        private void Record(string action, TouchRoute route) { Calls.Add(action + ":" + route); }

        internal void Expect(params string[] expected)
        {
            if (!Calls.SequenceEqual(expected))
                throw new Exception("Expected " + String.Join(", ", expected) + "; got " + String.Join(", ", Calls));
            Calls.Clear();
        }
    }

    public static void Main()
    {
        var actions = new Recorder();
        var settings = new TouchSettings();
        var gestures = new TouchGestureRecognizer(settings, actions);

        Feed(gestures, 1, ContactPhase.Down, 20, 20, 0);
        actions.Expect();
        Feed(gestures, 1, ContactPhase.Up, 20, 20, .06);
        actions.Expect("Tap:Browse");
        if (gestures.LastTapSeconds != .06)
            throw new Exception("A touch tap must retain its native release time.");

        Feed(gestures, 1, ContactPhase.Down, -20, 20, 1);
        Feed(gestures, 1, ContactPhase.Up, -18, 19, 1.1);
        actions.Expect("Tap:Ui");
        Feed(gestures, 1, ContactPhase.Down, -20, 20, 2);
        Feed(gestures, 1, ContactPhase.Move, 40, 20, 2.1);
        Feed(gestures, 1, ContactPhase.Up, 40, 20, 2.2);
        actions.Expect("Start:Ui", "Move:Ui", "End:Ui");
        Feed(gestures, 1, ContactPhase.Down, -20, 20, 2.3);
        Feed(gestures, 2, ContactPhase.Down, 20, 20, 2.4);
        Feed(gestures, 1, ContactPhase.Up, -20, 20, 2.5);
        Feed(gestures, 2, ContactPhase.Up, 20, 20, 2.6);
        actions.Expect();

        Feed(gestures, 1, ContactPhase.Down, 20, 20, 3);
        gestures.Tick(3.6);
        Feed(gestures, 1, ContactPhase.Up, 20, 20, 3.8);
        actions.Expect("Long:Browse");

        actions.WorldRoute = TouchRoute.Tool;
        Feed(gestures, 1, ContactPhase.Down, 20, 20, 4);
        actions.Expect("Start:Tool");
        Feed(gestures, 1, ContactPhase.Up, 20, 20, 4.1);
        actions.Expect("End:Tool");
        Feed(gestures, 1, ContactPhase.Down, 20, 20, 5);
        Feed(gestures, 1, ContactPhase.Move, 32, 20, 5.1);
        Feed(gestures, 2, ContactPhase.Down, 60, 20, 5.2);
        Feed(gestures, 1, ContactPhase.Move, 36, 36, 5.3);
        Feed(gestures, 2, ContactPhase.Move, 92, 36, 5.3);
        gestures.Tick(5.3);
        if (Math.Abs(actions.Scale - 2f) > .001f || actions.Center.X != 64f || actions.PreviousCenter.X != 46f)
            throw new Exception("Pan and pinch must share the same two-finger update.");
        Feed(gestures, 2, ContactPhase.Up, 92, 36, 5.4);
        Feed(gestures, 1, ContactPhase.Move, 75, 40, 5.5);
        Feed(gestures, 1, ContactPhase.Up, 75, 40, 5.6);
        actions.Expect("Start:Tool", "Move:Tool", "Cancel:Tool", "Transform:Tool", "TransformEnd:Tool");

        Feed(gestures, 1, ContactPhase.Down, 20, 20, 6);
        Feed(gestures, 1, ContactPhase.Move, 45, 50, 6.1);
        Feed(gestures, 0, ContactPhase.CancelAll, 0, 0, 6.2);
        Feed(gestures, 1, ContactPhase.Up, 45, 50, 6.3);
        actions.Expect("Start:Tool", "Move:Tool", "Cancel:Tool");

        actions.WorldRoute = TouchRoute.StarMap;
        Feed(gestures, 1, ContactPhase.Down, 20, 20, 7);
        Feed(gestures, 2, ContactPhase.Down, 55, 20, 7.01);
        Feed(gestures, 1, ContactPhase.Move, 40, 40, 7.1);
        Feed(gestures, 2, ContactPhase.Move, 75, 40, 7.1);
        gestures.Tick(7.1);
        Feed(gestures, 3, ContactPhase.Down, 75, 65, 7.2);
        Feed(gestures, 1, ContactPhase.Up, 40, 40, 7.21);
        Feed(gestures, 2, ContactPhase.Up, 75, 40, 7.22);
        Feed(gestures, 3, ContactPhase.Up, 75, 65, 7.23);
        actions.Expect("Transform:StarMap", "TransformEnd:StarMap", "Cancel:StarMap");

        actions.WorldRoute = TouchRoute.Browse;
        settings.TwoFingerTapCancel = true;
        Feed(gestures, 1, ContactPhase.Down, 20, 20, 8);
        Feed(gestures, 2, ContactPhase.Down, 21, 20, 8.035);
        Feed(gestures, 1, ContactPhase.Up, 20, 20, 8.11);
        Feed(gestures, 2, ContactPhase.Up, 21, 20, 8.14);
        actions.Expect("Alt:Browse");

        settings.DoubleTapAlternate = true;
        Feed(gestures, 1, ContactPhase.Down, 20, 20, 9);
        Feed(gestures, 1, ContactPhase.Up, 20, 20, 9.10);
        Feed(gestures, 1, ContactPhase.Down, 20, 20, 9.18);
        Feed(gestures, 1, ContactPhase.Up, 20, 20, 9.28);
        gestures.Tick(10.0);
        actions.Expect("Alt:Browse");
        Feed(gestures, 1, ContactPhase.Down, 20, 20, 10.1);
        Feed(gestures, 1, ContactPhase.Up, 20, 20, 10.2);
        gestures.Tick(10.5);
        actions.Expect("Tap:Browse");
        if (gestures.LastTapSeconds != 10.2)
            throw new Exception("A delayed tap must use the touch release time, not the timer time.");

        Feed(gestures, 1, ContactPhase.Down, 20, 20, 11);
        Feed(gestures, 1, ContactPhase.Up, 20, 20, 11.05);
        Feed(gestures, 2, ContactPhase.Down, -35, 20, 11.10);
        if (actions.LastHit != TouchRoute.Ui)
            throw new Exception("A delayed world tap must preserve the next UI press snapshot.");
        if (gestures.LastTapSeconds != 11.05)
            throw new Exception("A pending world tap must retain its own time when a newer UI touch arrives.");
        Feed(gestures, 2, ContactPhase.Up, -35, 20, 11.15);
        actions.Expect("Tap:Browse", "Tap:Ui");

        VerifyGameLanguageLabels();
        VerifyGestureTrace();
        VerifyDiagnosticRoutes();
        VerifyNativeBoundary();
        Console.WriteLine("PASS touch gestures, cancellation, UI ownership, mouse source and button coordinates, and Win64 contact ABI.");
    }

    private static void Feed(TouchGestureRecognizer gestures, int id, ContactPhase phase, float x, float y, double time)
    {
        gestures.Feed(new TouchContact(id, new TouchPoint(x, y), phase, time));
    }

    private static void VerifyGameLanguageLabels()
    {
        foreach (string code in new[] { "zh", "zh_klei", "zh-Hans", "ZH_Hant", " zh-TW " })
        {
            var chinese = new TouchText(code);
            if (chinese.Select("设置", "Settings") != "设置" ||
                chinese.Route(TouchRoute.StarMap) != "星图" ||
                chinese.Gesture("WaitForRelease") != "等待抬起" ||
                chinese.Contact(ContactPhase.Up) != "抬起" ||
                chinese.SourceStatus(TouchSourceState.AttachFailed, "IOException") != "Windows 触控连接失败：IOException")
                throw new Exception("A Chinese game locale must use Chinese labels: " + code);
        }

        foreach (string code in new[] { null, "", " ", "en", "en-US", "fr", "ja_klei", "zhx" })
        {
            var english = new TouchText(code);
            if (english.Select("设置", "Settings") != "Settings" ||
                english.Route(TouchRoute.StarMap) != "Starmap" ||
                english.Gesture("WaitForRelease") != "Waiting for release" ||
                english.Contact(ContactPhase.Up) != "Up" ||
                english.SourceStatus(TouchSourceState.AttachFailed, "IOException") != "Windows touch attachment failed: IOException")
                throw new Exception("A non-Chinese or unspecified game locale must use English labels: " + code);
        }

        using (var source = new WindowsTouchSource())
        {
            if (source.Status != "Waiting for game window" ||
                source.GetDisplayStatus(new TouchText("zh_klei")) != "等待游戏窗口")
                throw new Exception("Native receiver state must retain its invariant status and support a localized display.");
        }

        Console.WriteLine("PASS Chinese locale variants, English fallback, touch routing labels, and native source status localization.");
    }

    private static void VerifyDiagnosticRoutes()
    {
        var actions = new Recorder();
        var settings = new TouchSettings();
        var gestures = new TouchGestureRecognizer(settings, actions);
        var trace = new List<string>();
        gestures.TraceGesture = (route, action) => trace.Add(route + "/" + action);

        Feed(gestures, 1, ContactPhase.Down, 20, 20, 0);
        Feed(gestures, 1, ContactPhase.Up, 20, 20, .06);
        actions.Expect("Tap:Browse");

        actions.WorldRoute = TouchRoute.Ignore;
        Feed(gestures, 1, ContactPhase.Down, 20, 20, 1);
        Feed(gestures, 1, ContactPhase.Up, 20, 20, 1.06);
        actions.Expect();
        if (!trace.SequenceEqual(new[] { "Browse/Down", "Browse/Tap", "Ignore/Down", "Ignore/WaitForRelease" }))
            throw new Exception("Diagnostics must distinguish applied taps from ignored gestures.");

        gestures.TraceGesture = null;
        actions.WorldRoute = TouchRoute.Browse;
        Feed(gestures, 1, ContactPhase.Down, 20, 20, 2);
        Feed(gestures, 1, ContactPhase.Up, 20, 20, 2.06);
        actions.Expect("Tap:Browse");
        if (trace.Count != 4)
            throw new Exception("Normal gestures must continue when diagnostics are disabled.");
    }

    private static void VerifyGestureTrace()
    {
        var actions = new Recorder();
        var gestures = new TouchGestureRecognizer(new TouchSettings(), actions);
        var trace = new List<string>();
        gestures.TraceGesture = (route, action) => trace.Add(route + ":" + action);

        Feed(gestures, 1, ContactPhase.Down, 20, 20, 0);
        Feed(gestures, 1, ContactPhase.Up, 20, 20, .06);
        actions.Expect("Tap:Browse");
        if (trace.First() != "Browse:Down" || trace.Last() != "Browse:Tap")
            throw new Exception("A world touch must report its initial route and dispatched tap.");

        trace.Clear();
        actions.WorldRoute = TouchRoute.Ignore;
        Feed(gestures, 1, ContactPhase.Down, 20, 20, 1);
        Feed(gestures, 1, ContactPhase.Up, 20, 20, 1.06);
        actions.Expect();
        if (!trace.SequenceEqual(new[] { "Ignore:Down", "Ignore:WaitForRelease" }))
            throw new Exception("An ignored release must remain distinguishable from a dispatched tap.");
    }

    private static void VerifyNativeBoundary()
    {
        if (!WindowsTouchSource.IsTouchPromotedMouse(0xff515781u) ||
            WindowsTouchSource.IsTouchPromotedMouse(0xff515701u) ||
            !WindowsTouchSource.IsTouchPromotedMouse(0u, 4u) ||
            WindowsTouchSource.IsTouchPromotedMouse(0u) ||
            WindowsTouchSource.IsTouchPromotedMouse(0u, 2u) ||
            WindowsTouchSource.IsTouchPromotedMouse(0u, 8u))
            throw new Exception("Only identified touch-promoted mouse events should be filtered.");
        if (!WindowsTouchSource.IsMouseButtonMessage(0x0201) ||
            !WindowsTouchSource.IsMouseButtonMessage(0x0208) ||
            !WindowsTouchSource.IsMouseButtonMessage(0x020D) ||
            WindowsTouchSource.IsMouseButtonMessage(0x0200) ||
            WindowsTouchSource.IsMouseButtonMessage(0x020A) ||
            WindowsTouchSource.IsMouseButtonMessage(0x020E))
            throw new Exception("Only mouse button messages should re-anchor the cached cursor.");
        if (!WindowsTouchSource.IsMouseTakeoverMessage(0x0201) ||
            !WindowsTouchSource.IsMouseTakeoverMessage(0x0204) ||
            !WindowsTouchSource.IsMouseTakeoverMessage(0x020B) ||
            !WindowsTouchSource.IsMouseTakeoverMessage(0x020A) ||
            !WindowsTouchSource.IsMouseTakeoverMessage(0x020E) ||
            WindowsTouchSource.IsMouseTakeoverMessage(0x0202) ||
            WindowsTouchSource.IsMouseTakeoverMessage(0x020C) ||
            WindowsTouchSource.IsMouseTakeoverMessage(0x0200))
            throw new Exception("Only button presses and wheels take over without a changed mouse coordinate.");
        VerifyMouseProjection();
        var host = typeof(WindowsTouchSource);
        if (IntPtr.Size != 8 || Marshal.SizeOf(host.GetNestedType("PointerInfo", BindingFlags.NonPublic)) != 96 ||
            Marshal.SizeOf(host.GetNestedType("TouchInput", BindingFlags.NonPublic)) != 48 ||
            Marshal.SizeOf(host.GetNestedType("InputMessageSource", BindingFlags.NonPublic)) != 8)
            throw new Exception("Windows touch structures do not match the Win64 layout.");
        var order = (ContactPhase[])host.GetField("LegacyDispatchOrder", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        if (!order.SequenceEqual(new[] { ContactPhase.Cancel, ContactPhase.Down, ContactPhase.Move, ContactPhase.Up }))
            throw new Exception("A legacy contact frame must dispatch cancel and new contact before release.");
    }

    private static void VerifyMouseProjection()
    {
        UnityEngine.Vector2 point;
        if (!WindowsTouchSource.TryProjectClientMouse(PackPosition(50, 40), 200, 100, 800, 300, out point) ||
            point.x != 200f || point.y != 179f)
            throw new Exception("Mouse buttons should use their client location with each viewport axis scaled independently.");
        if (!WindowsTouchSource.TryProjectClientMouse(PackPosition(-20, -10), 200, 100, 800, 300, out point) ||
            point.x != -80f || point.y != 329f)
            throw new Exception("The coordinates of a captured mouse button outside the client area must stay signed.");
        if (WindowsTouchSource.TryProjectClientMouse(PackPosition(0, 0), 0, 100, 800, 300, out point) ||
            WindowsTouchSource.TryProjectClientMouse(PackPosition(0, 0), 200, 100, 800, 0, out point))
            throw new Exception("A zero-size client or viewport must not move the cached cursor.");
    }

    private static IntPtr PackPosition(short x, short y)
    {
        return new IntPtr(unchecked((long)(ushort)x | (long)(ushort)y << 16));
    }
}
