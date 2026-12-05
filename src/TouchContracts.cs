using System;
using System.Collections.Generic;

namespace OniTouchControls
{
    public struct TouchPoint
    {
        public readonly float X;
        public readonly float Y;

        public TouchPoint(float x, float y)
        {
            X = x;
            Y = y;
        }

        public static TouchPoint operator +(TouchPoint a, TouchPoint b) { return new TouchPoint(a.X + b.X, a.Y + b.Y); }
        public static TouchPoint operator -(TouchPoint a, TouchPoint b) { return new TouchPoint(a.X - b.X, a.Y - b.Y); }
        public static TouchPoint operator *(TouchPoint point, float ratio) { return new TouchPoint(point.X * ratio, point.Y * ratio); }
        public float LengthSquared { get { return X * X + Y * Y; } }
    }

    public enum ContactPhase { Down, Move, Up, Cancel, CancelAll }

    public struct TouchContact
    {
        public readonly int Id;
        public readonly TouchPoint Point;
        public readonly ContactPhase Phase;
        public readonly double Seconds;

        public TouchContact(int id, TouchPoint point, ContactPhase phase, double seconds)
        {
            Id = id;
            Point = point;
            Phase = phase;
            Seconds = seconds;
        }
    }

    public enum TouchRoute { Ignore, Ui, Browse, Tool, Research, StarMap }

    public interface ITouchActions
    {
        TouchRoute HitTest(TouchPoint point);
        void Tap(TouchRoute route, TouchPoint point);
        void LongPress(TouchRoute route, TouchPoint point);
        void AlternateTap(TouchRoute route, TouchPoint point);
        void DragStart(TouchRoute route, TouchPoint point);
        void DragMove(TouchRoute route, TouchPoint previous, TouchPoint point);
        void DragEnd(TouchRoute route, TouchPoint point);
        void Cancel(TouchRoute route);
        void Transform(TouchRoute route, TouchPoint previousCenter, TouchPoint center, float scale);
        void EndTransform(TouchRoute route);
    }

    public enum TouchCommand
    {
        Pause, SpeedOne, SpeedTwo, SpeedThree, Cancel, Rotate, PriorityDown,
        PriorityUp, ToggleOverlays, TogglePrecision, ToggleDiagnostics, ToggleSettings,
        OverlayOxygen, OverlayPower, OverlayTemperature, OverlayPlumbing,
        OverlayVentilation, OverlayAutomation, OverlayConveyors, CommitBuild, ExitBuild
    }

    public sealed class TouchTarget
    {
        public readonly string Name;
        public readonly string Detail;
        public readonly System.Action Select;

        public TouchTarget(string name, string detail, System.Action select)
        {
            Name = name;
            Detail = detail;
            Select = select;
        }
    }

    public interface ITouchHud
    {
        void ShowTargets(IList<TouchTarget> targets, TouchPoint near);
        void SetAim(TouchPoint? point, string detail);
        bool CloseTransient();
    }

    public sealed class TouchSettings
    {
        internal const float DefaultDockScalePercent = 75f;
        internal const float MinimumDockScalePercent = 60f;
        internal const float MaximumDockScalePercent = 120f;

        public bool Enabled = true;
        public bool Toolbar = true;
        public bool Precision;
        public bool LeftHanded;
        public bool Diagnostics;
        public bool DoubleTapAlternate;
        public bool TwoFingerTapCancel;
        public float DragThreshold = 10f;
        public float LongPressSeconds = 0.52f;
        public float ZoomSensitivity = 1f;
        public float AimOffset = 38f;
        public float DockScalePercent = DefaultDockScalePercent;
        public float? DockPositionX;
        public float? DockPositionY;
    }
}
