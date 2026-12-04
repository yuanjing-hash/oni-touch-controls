using System;
using System.IO;

namespace UnityEngine
{
    public static class Debug
    {
        public static void LogWarning(object message) { Console.WriteLine(message); }
    }
}

namespace OniTouchControls
{
    internal static class PreferencesTests
    {
        private static void Check(bool success, string message)
        {
            if (!success) throw new InvalidOperationException(message);
        }

        private static void Main(string[] args)
        {
            string root = args[0];
            var preferences = new TouchPreferences(root);
            var settings = preferences.Load();
            Check(settings.Enabled && settings.Toolbar && !settings.Precision, "Fresh install defaults");
            Check(settings.DockScalePercent == 75f && !settings.DockPositionX.HasValue && !settings.DockPositionY.HasValue,
                "Fresh install uses compact controls in the default dock position");
            settings.Precision = true;
            settings.LeftHanded = true;
            settings.DragThreshold = -20;
            settings.AimOffset = float.NaN;
            settings.DockScalePercent = 65f;
            settings.DockPositionX = 0.25f;
            settings.DockPositionY = 0.75f;
            preferences.Save(settings);

            var reread = preferences.Load();
            Check(reread.Precision && reread.LeftHanded, "Independent preferences survive restart");
            Check(reread.DragThreshold == 4 && reread.AimOffset == 38, "Invalid settings are normalized");
            Check(reread.DockScalePercent == 65f && reread.DockPositionX == 0.25f && reread.DockPositionY == 0.75f,
                "Custom dock position and scale survive restart");
            reread.Enabled = false;
            preferences.Save(reread);
            Check(!preferences.Load().Enabled, "Replacing a preference file publishes the update");

            string file = Path.Combine(root, "mods", "OniTouchControls.json");
            File.WriteAllText(file, "{\"LeftHanded\":true,\"Precision\":true}");
            var oldSettings = preferences.Load();
            Check(oldSettings.LeftHanded && oldSettings.Precision && oldSettings.DockScalePercent == 75f &&
                oldSettings.DockPositionX == null && oldSettings.DockPositionY == null, "Old settings gain the compact dock defaults");
            File.WriteAllText(file, "{\"DockScalePercent\":155,\"DockPositionX\":-2,\"DockPositionY\":4}");
            var bounded = preferences.Load();
            Check(bounded.DockScalePercent == 120f && bounded.DockPositionX == 0f && bounded.DockPositionY == 1f,
                "Out-of-range layout values clamp to the nearest supported limits");
            File.WriteAllText(file, "{\"DockScalePercent\":\"NaN\",\"DockPositionX\":0.2}");
            var incomplete = preferences.Load();
            Check(incomplete.DockScalePercent == 75f && incomplete.DockPositionX == null && incomplete.DockPositionY == null,
                "Incomplete position and nonfinite scale return to defaults");

            File.WriteAllText(file, "{invalid");
            Check(preferences.Load().Enabled, "Malformed preferences use the defaults");
            Check(File.ReadAllText(file) == "{invalid", "Read-only fallback keeps the original file");
            Check(Directory.GetFiles(Path.GetDirectoryName(file), "*.tmp").Length == 0, "Temporary files are cleaned up");
            CheckDockBounds();
            Console.WriteLine("PASS preferences defaults, persistence, limits, atomic replacement, malformed-file recovery and dock bounds");
        }

        private static void CheckDockBounds()
        {
            var bounds = new TouchDockBounds(1280f, 720f, 69f, 334.5f, 10f);
            TouchPoint outside = bounds.Fraction(new TouchPoint(2000f, -1000f));
            Check(outside.X == 1f && outside.Y == 0f, "Drag outside the viewport stops at the available edges");
            TouchPoint fitted = bounds.Position(outside.X, outside.Y);
            Check(fitted.X + 69f == 630f && fitted.Y - 334.5f == -350f, "The whole dock retains its margin");

            var resized = new TouchDockBounds(1280f, 800f, 110.4f, 535.2f, 10f);
            TouchPoint restored = resized.Position(outside.X, outside.Y);
            Check(Math.Abs(restored.X + 110.4f - 630f) < 0.01f && Math.Abs(restored.Y - 535.2f + 390f) < 0.01f,
                "A saved edge position keeps the dock reachable when scale and viewport change");

            var exactFit = new TouchDockBounds(110f, 50f, 110f, 50f, 10f);
            TouchPoint center = exactFit.Fraction(new TouchPoint(0f, 0f));
            Check(center.X == 0.5f && center.Y == 0.5f, "Exact-fit geometry keeps a finite stored position");
        }
    }
}
