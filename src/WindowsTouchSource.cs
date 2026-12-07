using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace OniTouchControls
{
    public sealed class WindowsTouchSource : IDisposable
    {
        private enum Transport { None, Pointer, Legacy }

        private const uint WmTouch = 0x0240;
        private const uint WmPointerUpdate = 0x0245;
        private const uint WmPointerDown = 0x0246;
        private const uint WmPointerUp = 0x0247;
        private const uint WmPointerEnter = 0x0249;
        private const uint WmPointerLeave = 0x024A;
        private const uint WmPointerCaptureChanged = 0x024C;
        private const uint WmDestroy = 0x0082; // WM_NCDESTROY
        private const uint WmSize = 0x0005;
        private const uint WmDpiChanged = 0x02E0;
        private const uint WmKillFocus = 0x0008;
        private const uint WmCancelMode = 0x001F;
        private const uint WmActivateApp = 0x001C;
        private const uint WmMouseMove = 0x0200;
        private const uint WmLeftButtonDown = 0x0201;
        private const uint WmLeftButtonDoubleClick = 0x0203;
        private const uint WmRightButtonDown = 0x0204;
        private const uint WmRightButtonDoubleClick = 0x0206;
        private const uint WmMiddleButtonDown = 0x0207;
        private const uint WmMiddleButtonDoubleClick = 0x0209;
        private const uint WmMouseWheel = 0x020A;
        private const uint WmExtraButtonDown = 0x020B;
        private const uint WmExtraButtonDoubleClick = 0x020D;
        private const uint WmMouseHorizontalWheel = 0x020E;
        private const uint PointerTypeTouch = 2;
        private const uint InputDeviceTouch = 4;
        private const uint PointerCanceled = 0x00008000;
        private const uint TouchMove = 1;
        private const uint TouchDown = 2;
        private const uint TouchUp = 4;
        private const uint TouchPalm = 0x0080;
        private const int MaxPending = 4096;

        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static readonly ContactPhase[] LegacyDispatchOrder =
            { ContactPhase.Cancel, ContactPhase.Down, ContactPhase.Move, ContactPhase.Up };
        private static readonly UIntPtr SubclassId = new UIntPtr(0x4F4E4954);
        private static readonly object AttachedGate = new object();
        // Keep reverse P/Invoke delegates alive even if disposal comes from a different thread.
        private static readonly Dictionary<IntPtr, WindowsTouchSource> Attached = new Dictionary<IntPtr, WindowsTouchSource>();

        private readonly SubclassProc callback;
        private readonly System.Action<Vector2> setMousePosition;
        private readonly Queue<TouchContact> pending = new Queue<TouchContact>();
        private readonly Dictionary<int, TouchPoint> active = new Dictionary<int, TouchPoint>();
        private readonly TouchInput[] legacyBuffer = new TouchInput[64];
        private IntPtr hwnd;
        private uint windowThread;
        private bool ownsLegacyRegistration;
        private bool attachFailed;
        private bool canReadInputMessageSource = true;
        private bool trackMouseButtons;
        private uint mouseDownSequence;
        private bool trackMouseActivity;
        private bool awaitingMouseTakeover;
        private bool hasMouseClientPosition;
        private uint mouseClientPosition;
        private volatile bool disposed;
        private Transport transport;
        private double lastContact;
        private TouchSourceState status = TouchSourceState.WaitingForWindow;
        private string statusError;

        public WindowsTouchSource() : this(null)
        {
        }

        internal WindowsTouchSource(System.Action<Vector2> setMousePosition)
        {
            this.setMousePosition = setMousePosition;
            callback = WindowMessage;
        }

        public bool IsAttached { get { return hwnd != IntPtr.Zero && !disposed; } }
        public int ActiveCount { get { return active.Count; } }
        public string Status { get { return GetDisplayStatus(default(TouchText)); } }

        internal string GetDisplayStatus(TouchText text) { return text.SourceStatus(status, statusError); }

        private void SetStatus(TouchSourceState state, string error = null)
        {
            status = state;
            statusError = error;
        }
        public static double Now { get { return Clock.Elapsed.TotalSeconds; } }

        internal bool TrackMouseButtons
        {
            get { return trackMouseButtons; }
            set
            {
                trackMouseButtons = value;
                if (!value) LastMouseDown = null;
            }
        }

        internal MouseDownSample? LastMouseDown { get; private set; }

        internal bool TrackMouseActivity
        {
            get { return trackMouseActivity; }
            set
            {
                if (trackMouseActivity == value) return;
                trackMouseActivity = value;
                if (value && IsAttached) SeedMouseClientPosition(hwnd);
                else ClearMouseActivity();
            }
        }

        internal double? LastMouseActivitySeconds { get; private set; }
        internal System.Action MouseActivity { get; set; }

        public bool TryAttach()
        {
            if (IsAttached) return true;
            if (disposed || attachFailed) return false;
            if (Environment.OSVersion.Platform != PlatformID.Win32NT)
            {
                SetStatus(TouchSourceState.Unavailable);
                attachFailed = true;
                return false;
            }

            try
            {
                var owner = GetCurrentThreadId();
                var process = GetCurrentProcessId();
                var target = FindGameWindow(owner, process);
                if (target == IntPtr.Zero) return false;

                lock (AttachedGate)
                {
                    if (Attached.ContainsKey(target)) return false;
                    if (!SetWindowSubclass(target, callback, SubclassId, UIntPtr.Zero))
                    {
                        SetStatus(TouchSourceState.AttachRejected);
                        return false;
                    }
                    hwnd = target;
                    windowThread = owner;
                    Attached.Add(target, this);
                }

                uint flags;
                if (!IsTouchWindow(hwnd, out flags)) ownsLegacyRegistration = RegisterTouchWindow(hwnd, 0);
                if (trackMouseActivity) SeedMouseClientPosition(hwnd);
                SetStatus(TouchSourceState.WaitingForTouch);
                return true;
            }
            catch (Exception exception)
            {
                if (hwnd != IntPtr.Zero) Detach(hwnd, false);
                SetStatus(TouchSourceState.AttachFailed, exception.GetType().Name);
                attachFailed = true;
                return false;
            }
        }

        public void Drain(System.Action<TouchContact> dispatch)
        {
            if (dispatch == null) throw new ArgumentNullException("dispatch");
            if (active.Count > 0 && Now - lastContact > 12d)
            {
                Reset();
                SetStatus(TouchSourceState.StaleContact);
            }

            if (pending.Count == 0) return;

            int width = Screen.width;
            int height = Screen.height;
            if (width <= 0 || height <= 0) Reset();
            while (pending.Count != 0)
            {
                var contact = pending.Dequeue();
                var point = new TouchPoint(contact.Point.X * width, contact.Point.Y * height);
                dispatch(new TouchContact(contact.Id, point, contact.Phase, contact.Seconds));
            }
        }

        public void Reset()
        {
            active.Clear();
            pending.Clear();
            pending.Enqueue(new TouchContact(0, default(TouchPoint), ContactPhase.CancelAll, Now));
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            var target = hwnd;
            if (target == IntPtr.Zero) return;
            if (GetCurrentThreadId() == windowThread) Detach(target, false);
            else PostMessage(target, 0, IntPtr.Zero, IntPtr.Zero); // Owner-thread cleanup.
        }

        private IntPtr WindowMessage(IntPtr target, uint message, IntPtr wParam, IntPtr lParam, UIntPtr id, UIntPtr data)
        {
            if (message == WmDestroy || disposed)
            {
                Detach(target, message == WmDestroy);
                return DefSubclassProc(target, message, wParam, lParam);
            }

            try
            {
                if (message == WmKillFocus || message == WmCancelMode || message == WmSize ||
                    message == WmDpiChanged || (message == WmActivateApp && wParam == IntPtr.Zero))
                {
                    Reset();
                }
                else if (IsPointerMessage(message) && HandlePointer(target, message, wParam, lParam))
                {
                    return IntPtr.Zero;
                }
                else if (message == WmTouch && HandleLegacy(target, UnpackContactId(wParam), lParam))
                {
                    return IntPtr.Zero;
                }
                else if (message >= WmMouseMove && message <= WmMouseHorizontalWheel)
                {
                    if (IsTouchMouseMessage(message)) return IntPtr.Zero;
                    if (trackMouseActivity) ObserveMouseActivity(message, lParam);
                    if (trackMouseButtons && message == WmLeftButtonDown)
                    {
                        Point point = UnpackMessagePoint(lParam);
                        LastMouseDown = new MouseDownSample(point.X, point.Y, Now, unchecked(++mouseDownSequence));
                    }
                    // A real mouse click may take over an active touch edit, with no held synthetic input left behind.
                    if (active.Count != 0 && (message == WmLeftButtonDown || message == WmRightButtonDown ||
                        message == WmMiddleButtonDown)) Reset();
                    if (setMousePosition != null && IsMouseButtonMessage(message))
                        UpdateMousePosition(target, lParam);
                }
            }
            catch (Exception exception)
            {
                Reset();
                SetStatus(TouchSourceState.MessageCanceled, exception.GetType().Name);
            }

            return DefSubclassProc(target, message, wParam, lParam);
        }

        private bool IsTouchMouseMessage(uint message)
        {
            uint extraInfo = unchecked((uint)GetMessageExtraInfo().ToInt64());
            return IsTouchPromotedMouse(extraInfo) || (IsMouseButtonMessage(message) && IsTouchMessageFromDevice());
        }

        private bool IsTouchMessageFromDevice()
        {
            if (!canReadInputMessageSource) return false;
            try
            {
                InputMessageSource source;
                return GetCurrentInputMessageSource(out source) && source.DeviceType == InputDeviceTouch;
            }
            catch (EntryPointNotFoundException)
            {
                canReadInputMessageSource = false;
                return false;
            }
        }

        private void ObserveMouseActivity(uint message, IntPtr lParam)
        {
            bool move = message == WmMouseMove;
            bool button = IsMouseButtonMessage(message);
            if (move || button)
            {
                uint position = unchecked((uint)lParam.ToInt64());
                if (move && ((hasMouseClientPosition && position == mouseClientPosition) ||
                    (awaitingMouseTakeover && IsTouchMessageFromDevice()))) return;
                mouseClientPosition = position;
                hasMouseClientPosition = true;
            }

            if (!awaitingMouseTakeover || (!move && !IsMouseTakeoverMessage(message))) return;
            // Wheel messages retain their usual forwarding even if their source was touch.
            if (!move && !button && IsTouchMessageFromDevice()) return;
            LastMouseActivitySeconds = Now;
            awaitingMouseTakeover = false;
            if (MouseActivity != null) MouseActivity();
        }

        private void SeedMouseClientPosition(IntPtr target)
        {
            Point point;
            if (!GetCursorPos(out point) || !ScreenToClient(target, ref point)) return;
            mouseClientPosition = unchecked((uint)(ushort)point.X | (uint)(ushort)point.Y << 16);
            hasMouseClientPosition = true;
        }

        private void ClearMouseActivity()
        {
            awaitingMouseTakeover = false;
            hasMouseClientPosition = false;
            LastMouseActivitySeconds = null;
        }

        internal static bool IsTouchPromotedMouse(uint extraInfo, uint deviceType = 0)
        {
            // Microsoft tablet packet signature, including the touch-versus-pen bit.
            return (extraInfo & 0xFFFFFF80u) == 0xFF515780u || deviceType == InputDeviceTouch;
        }

        internal static bool IsMouseButtonMessage(uint message)
        {
            return (message >= WmLeftButtonDown && message <= WmMiddleButtonDoubleClick) ||
                (message >= WmExtraButtonDown && message <= WmExtraButtonDoubleClick);
        }

        internal static bool IsMouseTakeoverMessage(uint message)
        {
            return message == WmLeftButtonDown || message == WmLeftButtonDoubleClick ||
                message == WmRightButtonDown || message == WmRightButtonDoubleClick ||
                message == WmMiddleButtonDown || message == WmMiddleButtonDoubleClick ||
                message == WmExtraButtonDown || message == WmExtraButtonDoubleClick ||
                message == WmMouseWheel || message == WmMouseHorizontalWheel;
        }

        private void UpdateMousePosition(IntPtr target, IntPtr lParam)
        {
            Rect client;
            if (!GetClientRect(target, out client)) return;
            Vector2 point;
            if (TryProjectClientMouse(lParam, client.Right - client.Left, client.Bottom - client.Top,
                Screen.width, Screen.height, out point))
            {
                // GLFW's button callback reads the cached render-space cursor instead of the Win32 button coordinates.
                setMousePosition(point);
            }
        }

        internal static bool TryProjectClientMouse(IntPtr location, int clientWidth, int clientHeight,
            int viewportWidth, int viewportHeight, out Vector2 position)
        {
            position = default(Vector2);
            if (clientWidth <= 0 || clientHeight <= 0 || viewportWidth <= 0 || viewportHeight <= 0) return false;
            var clientPoint = UnpackMessagePoint(location);
            position = new Vector2(clientPoint.X * (viewportWidth / (float)clientWidth),
                viewportHeight - 1f - clientPoint.Y * (viewportHeight / (float)clientHeight));
            return true;
        }

        private static bool IsPointerMessage(uint message)
        {
            return message == WmPointerDown || message == WmPointerUpdate || message == WmPointerUp ||
                message == WmPointerEnter || message == WmPointerLeave || message == WmPointerCaptureChanged;
        }

        private static int UnpackContactId(IntPtr parameter)
        {
            return (int)(parameter.ToInt64() & 0xffffL);
        }

        private static Point UnpackMessagePoint(IntPtr location)
        {
            long packed = location.ToInt64();
            return new Point(unchecked((short)packed), unchecked((short)(packed >> 16)));
        }

        private bool HandlePointer(IntPtr target, uint message, IntPtr wParam, IntPtr lParam)
        {
            int id = UnpackContactId(wParam);
            uint pointerType;
            bool tracked = transport == Transport.Pointer && active.ContainsKey(id);
            if (GetPointerType((uint)id, out pointerType))
            {
                if (pointerType != PointerTypeTouch)
                {
                    if (tracked) EndContact(id, ContactPhase.Cancel);
                    return false;
                }
            }
            else if (!tracked) return false;

            if (message == WmPointerCaptureChanged)
            {
                if (tracked && lParam != target) EndContact(id, ContactPhase.Cancel);
                return true;
            }
            if (message == WmPointerEnter || message == WmPointerLeave) return true;

            PointerInfo info;
            bool hasInfo = GetPointerInfo((uint)id, out info);
            uint messageFlags = unchecked((uint)(wParam.ToInt64() >> 16)) & 0xFFFFu;
            uint flags = messageFlags | (hasInfo ? info.Flags : 0u);
            var phase = (flags & PointerCanceled) != 0 ? ContactPhase.Cancel :
                message == WmPointerDown ? ContactPhase.Down : message == WmPointerUp ? ContactPhase.Up : ContactPhase.Move;
            // Verified touch messages also carry signed screen coordinates in lParam.
            ApplyContact(target, Transport.Pointer, id, phase, hasInfo ? info.PixelLocation : UnpackMessagePoint(lParam));
            return true;
        }

        private bool HandleLegacy(IntPtr target, int count, IntPtr handle)
        {
            if (count < 1 || count > legacyBuffer.Length ||
                !GetTouchInputInfo(handle, (uint)count, legacyBuffer, Marshal.SizeOf(typeof(TouchInput)))) return false;

            // A successfully owned WM_TOUCH handle is closed exactly once, including ignored duplicate contacts.
            try
            {
                // One WM_TOUCH message is one frame. A cancellation or a second finger
                // takes precedence over a release which might otherwise submit a tool stroke.
                foreach (var dispatchPhase in LegacyDispatchOrder)
                {
                    for (int i = 0; i < count; i++)
                    {
                        var touch = legacyBuffer[i];
                        var phase = (touch.Flags & TouchPalm) != 0 ? ContactPhase.Cancel :
                            (touch.Flags & TouchUp) != 0 ? ContactPhase.Up :
                            (touch.Flags & TouchDown) != 0 ? ContactPhase.Down : ContactPhase.Move;
                        if (phase != dispatchPhase || (phase == ContactPhase.Move && (touch.Flags & TouchMove) == 0))
                            continue;
                        var pixel = new Point(touch.X / 100, touch.Y / 100);
                        ApplyContact(target, Transport.Legacy, unchecked((int)touch.Id), phase, pixel);
                    }
                }
            }
            catch (Exception exception)
            {
                Reset();
                SetStatus(TouchSourceState.FrameCanceled, exception.GetType().Name);
            }
            finally { CloseTouchInputHandle(handle); }
            return true;
        }

        private void ApplyContact(IntPtr target, Transport kind, int id, ContactPhase phase, Point pixels)
        {
            var now = Now;
            // Windows can expose both message families. Keep one stream for the whole gesture
            // and ignore its briefly delayed duplicate rather than treating it as another touch.
            if (kind != transport && (phase != ContactPhase.Down || active.Count != 0 ||
                (transport != Transport.None && now - lastContact < .20d))) return;

            if (phase == ContactPhase.Cancel)
            {
                EndContact(id, phase);
                return;
            }
            if (phase != ContactPhase.Down && !active.ContainsKey(id)) return;
            TouchPoint point;
            if (!TryNormalize(target, pixels, out point))
            {
                if (phase == ContactPhase.Up) EndContact(id, ContactPhase.Cancel);
                return;
            }
            bool inClient = point.X >= 0f && point.X < 1f && point.Y >= 0f && point.Y < 1f;
            if (phase == ContactPhase.Down && !inClient) return;
            // A reused ID without Up usually means the previous contact was interrupted.
            if (phase == ContactPhase.Down && active.ContainsKey(id)) Reset();
            if (phase == ContactPhase.Up && !inClient)
            {
                EndContact(id, ContactPhase.Cancel);
                return;
            }

            transport = kind;
            lastContact = now;
            if (phase == ContactPhase.Up) active.Remove(id);
            else active[id] = point;
            SetStatus(kind == Transport.Pointer ? TouchSourceState.Pointer : TouchSourceState.Legacy);
            if (trackMouseActivity) awaitingMouseTakeover = true;
            Enqueue(new TouchContact(id, point, phase, now));
        }

        private void EndContact(int id, ContactPhase phase)
        {
            TouchPoint last;
            if (!active.TryGetValue(id, out last)) return;
            active.Remove(id);
            lastContact = Now;
            Enqueue(new TouchContact(id, last, phase, lastContact));
        }

        private void Enqueue(TouchContact contact)
        {
            if (pending.Count >= MaxPending)
            {
                Reset();
                SetStatus(TouchSourceState.QueueFull);
                return;
            }
            pending.Enqueue(contact);
        }

        private static bool TryNormalize(IntPtr target, Point pixels, out TouchPoint point)
        {
            point = default(TouchPoint);
            Rect client;
            if (!ScreenToClient(target, ref pixels) || !GetClientRect(target, out client)) return false;
            int width = client.Right - client.Left;
            int height = client.Bottom - client.Top;
            if (width <= 0 || height <= 0) return false;
            // Moono scales client positions per axis into its render surface and flips Y.
            point = new TouchPoint((pixels.X - client.Left + .5f) / width,
                1f - (pixels.Y - client.Top + .5f) / height);
            return true;
        }

        private void Detach(IntPtr target, bool destroying)
        {
            if (ownsLegacyRegistration && !destroying) UnregisterTouchWindow(target);
            ownsLegacyRegistration = false;
            var removed = RemoveWindowSubclass(target, callback, SubclassId);
            if (!removed && !destroying) return;

            lock (AttachedGate) Attached.Remove(target);
            hwnd = IntPtr.Zero;
            windowThread = 0;
            transport = Transport.None;
            ClearMouseActivity();
            Reset();
            SetStatus(TouchSourceState.WaitingForWindow);
        }

        private static IntPtr FindGameWindow(uint thread, uint process)
        {
            var current = GetActiveWindow();
            if (IsGameWindow(current, thread, process)) return current;

            IntPtr main;
            using (var running = Process.GetCurrentProcess()) main = running.MainWindowHandle;
            if (IsGameWindow(main, thread, process)) return main;

            var found = IntPtr.Zero;
            EnumThreadWindows(thread, (target, data) =>
            {
                if (!IsGameWindow(target, thread, process)) return true;
                found = target;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        private static bool IsGameWindow(IntPtr target, uint thread, uint process)
        {
            uint pid;
            Rect rect;
            if (target == IntPtr.Zero || !IsWindowVisible(target) ||
                GetWindowThreadProcessId(target, out pid) != thread || pid != process ||
                !GetClientRect(target, out rect) || rect.Right <= rect.Left || rect.Bottom <= rect.Top) return false;

            var text = new StringBuilder(160);
            GetClassName(target, text, text.Capacity);
            if (String.Equals(text.ToString(), "UnityWndClass", StringComparison.Ordinal)) return true;

            text.Length = 0;
            GetWindowText(target, text, text.Capacity);
            var title = text.ToString();
            return title.IndexOf("Oxygen Not Included", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("缺氧", StringComparison.Ordinal) >= 0;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }

        internal struct MouseDownSample
        {
            internal readonly int ClientX, ClientY;
            internal readonly double Seconds;
            internal readonly uint Sequence;

            internal MouseDownSample(int clientX, int clientY, double seconds, uint sequence)
            {
                ClientX = clientX;
                ClientY = clientY;
                Seconds = seconds;
                Sequence = sequence;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Point
        {
            public int X, Y;
            public Point(int x, int y) { X = x; Y = y; }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct InputMessageSource { public uint DeviceType, OriginId; }

        [StructLayout(LayoutKind.Sequential)]
        private struct PointerInfo
        {
            public uint Type, Id, Frame, Flags;
            public IntPtr Device, Target;
            public Point PixelLocation, HimetricLocation, RawPixelLocation, RawHimetricLocation;
            public uint Time, HistoryCount;
            public int InputData;
            public uint KeyStates;
            public ulong PerformanceCount;
            public uint ButtonChange;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TouchInput
        {
            public int X, Y;
            public IntPtr Source;
            public uint Id, Flags, Mask, Time;
            public UIntPtr ExtraInfo;
            public uint ContactWidth, ContactHeight;
        }

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate IntPtr SubclassProc(IntPtr target, uint message, IntPtr wParam, IntPtr lParam, UIntPtr id, UIntPtr data);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate bool WindowEnumProc(IntPtr target, IntPtr lParam);

        [DllImport("comctl32.dll")] private static extern bool SetWindowSubclass(IntPtr window, SubclassProc proc, UIntPtr id, UIntPtr data);
        [DllImport("comctl32.dll")] private static extern bool RemoveWindowSubclass(IntPtr window, SubclassProc proc, UIntPtr id);
        [DllImport("comctl32.dll")] private static extern IntPtr DefSubclassProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool RegisterTouchWindow(IntPtr window, uint flags);
        [DllImport("user32.dll")] private static extern bool UnregisterTouchWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsTouchWindow(IntPtr window, out uint flags);
        [DllImport("user32.dll")] private static extern bool GetTouchInputInfo(IntPtr input, uint count, [Out] TouchInput[] touch, int size);
        [DllImport("user32.dll")] private static extern bool CloseTouchInputHandle(IntPtr input);
        [DllImport("user32.dll")] private static extern bool GetPointerType(uint id, out uint type);
        [DllImport("user32.dll")] private static extern bool GetPointerInfo(uint id, out PointerInfo info);
        [DllImport("user32.dll")] private static extern IntPtr GetMessageExtraInfo();
        [DllImport("user32.dll")] private static extern bool GetCurrentInputMessageSource(out InputMessageSource source);
        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect rect);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr window, ref Point point);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint thread, WindowEnumProc callback, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int capacity);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
    }
}
