using System;
using System.IO;
using Newtonsoft.Json;

namespace OniTouchControls
{
    internal sealed class TouchPreferences
    {
        private readonly string path;

        internal TouchPreferences(string gameRoot)
        {
            path = Path.Combine(gameRoot, "mods", "OniTouchControls.json");
        }

        internal TouchSettings Load()
        {
            try
            {
                if (File.Exists(path))
                {
                    var settings = JsonConvert.DeserializeObject<TouchSettings>(File.ReadAllText(path));
                    if (settings != null)
                    {
                        Normalize(settings);
                        return settings;
                    }
                }
            }
            catch (Exception error) when (error is JsonException || error is IOException || error is UnauthorizedAccessException)
            {
                UnityEngine.Debug.LogWarning("[ONI Touch Controls] Could not read preferences: " + error.Message);
            }
            return new TouchSettings();
        }

        internal void Save(TouchSettings settings)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Normalize(settings);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(temporary, JsonConvert.SerializeObject(settings, Formatting.Indented));
                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }
            catch (Exception error) when (error is JsonException || error is IOException || error is UnauthorizedAccessException)
            {
                UnityEngine.Debug.LogWarning("[ONI Touch Controls] Could not save preferences: " + error.Message);
            }
            finally
            {
                if (File.Exists(temporary))
                {
                    try { File.Delete(temporary); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        private static void Normalize(TouchSettings settings)
        {
            settings.DragThreshold = Clamp(settings.DragThreshold, 4f, 36f, 10f);
            settings.LongPressSeconds = Clamp(settings.LongPressSeconds, .25f, 1.25f, .52f);
            settings.ZoomSensitivity = Clamp(settings.ZoomSensitivity, .4f, 2.5f, 1f);
            settings.AimOffset = Clamp(settings.AimOffset, 0f, 110f, 38f);
        }

        private static float Clamp(float value, float minimum, float maximum, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Math.Max(minimum, Math.Min(maximum, value));
        }
    }
}
