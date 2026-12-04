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
            settings.Precision = true;
            settings.LeftHanded = true;
            settings.DragThreshold = -20;
            settings.AimOffset = float.NaN;
            preferences.Save(settings);

            var reread = preferences.Load();
            Check(reread.Precision && reread.LeftHanded, "Independent preferences survive restart");
            Check(reread.DragThreshold == 4 && reread.AimOffset == 38, "Invalid settings are normalized");
            reread.Enabled = false;
            preferences.Save(reread);
            Check(!preferences.Load().Enabled, "Replacing a preference file publishes the update");

            string file = Path.Combine(root, "mods", "OniTouchControls.json");
            File.WriteAllText(file, "{invalid");
            Check(preferences.Load().Enabled, "Malformed preferences use the defaults");
            Check(File.ReadAllText(file) == "{invalid", "Read-only fallback keeps the original file");
            Check(Directory.GetFiles(Path.GetDirectoryName(file), "*.tmp").Length == 0, "Temporary files are cleaned up");
            Console.WriteLine("PASS preferences defaults, persistence, limits, atomic replacement and malformed-file recovery");
        }
    }
}
