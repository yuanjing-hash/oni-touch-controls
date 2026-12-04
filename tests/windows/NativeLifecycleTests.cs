using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using OniTouchControls;

internal static class NativeLifecycleTests
{
    private const int ToolWindowWithoutActivation = 0x08000080;
    private const uint VisiblePopup = 0x90000000;
    private const uint WantPalm = 0x00000002;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(uint extendedStyle, string className, string title,
        uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu,
        IntPtr instance, IntPtr creationData);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(IntPtr window);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterTouchWindow(IntPtr window, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsTouchWindow(IntPtr window, out uint flags);

    [STAThread]
    private static void Main()
    {
        TestWindow(false);
        TestWindow(true);
        Console.WriteLine("PASS offscreen Win32 subclass, registration restoration, duplicate guard, and window teardown");
    }

    private static void TestWindow(bool alreadyRegistered)
    {
        var window = CreateWindowEx(ToolWindowWithoutActivation, "STATIC",
            "Oxygen Not Included - isolated offscreen window lifecycle probe", VisiblePopup,
            -30000, -30000, 50, 50, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (window == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not create an offscreen test window");

        try
        {
            if (alreadyRegistered && !RegisterTouchWindow(window, WantPalm))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not pre-register the test window for touch");

            uint initialFlags;
            bool initiallyRegistered = IsTouchWindow(window, out initialFlags);
            using (var first = new WindowsTouchSource())
            using (var replacement = new WindowsTouchSource())
            {
                if (!first.TryAttach() || !first.IsAttached)
                    throw new InvalidOperationException("Could not attach the touch source: " + first.Status);
                if (replacement.TryAttach())
                    throw new InvalidOperationException("A duplicate source attached to the same window");

                first.Dispose();
                uint restoredFlags;
                bool restoredRegistration = IsTouchWindow(window, out restoredFlags);
                if (first.IsAttached || restoredRegistration != initiallyRegistered ||
                    (initiallyRegistered && restoredFlags != initialFlags))
                    throw new InvalidOperationException("Disposal did not restore the window's touch registration");

                if (!replacement.TryAttach() || !replacement.IsAttached)
                    throw new InvalidOperationException("The replacement source could not attach: " + replacement.Status);
                if (!DestroyWindow(window))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not destroy the test window");
                window = IntPtr.Zero;
                if (replacement.IsAttached)
                    throw new InvalidOperationException("Window destruction did not detach the source");
            }
        }
        finally
        {
            if (window != IntPtr.Zero)
                DestroyWindow(window);
        }
    }
}
