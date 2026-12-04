using System;
using System.Reflection;
using UnityEngine;

namespace OniTouchControls
{
    internal static class MoonoPointerPosition
    {
        private static readonly Action<Vector2> Write = Bind();

        internal static bool IsAvailable { get { return Write != null; } }

        internal static bool TryRead(out Vector2 position)
        {
            if (!IsAvailable)
            {
                position = default(Vector2);
                return false;
            }

            var input = Input.mousePosition;
            position = new Vector2(input.x, input.y);
            return true;
        }

        internal static void Set(Vector2 position)
        {
            if (Write != null)
                Write(position);
        }

        private static Action<Vector2> Bind()
        {
            var assembly = typeof(Input).Assembly;
            var stateType = assembly.GetType("OniMoono.Engine.Platform.InputState", false);
            if (stateType == null)
            {
                if (assembly.GetName().Name == "OniMoono.UnityEngine")
                    UnityEngine.Debug.LogWarning("[ONI Touch Controls] Moono pointer position unavailable: InputState was not found.");
                return null;
            }

            try
            {
                const BindingFlags staticFields = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                var instance = stateType.GetField("Instance", staticFields);
                var state = instance == null ? null : instance.GetValue(null);
                var setter = stateType.GetMethod("MouseMoved", BindingFlags.Public | BindingFlags.Instance,
                    null, new[] { typeof(Vector2) }, null);
                if (state == null || setter == null)
                {
                    UnityEngine.Debug.LogWarning("[ONI Touch Controls] Moono pointer position unavailable: InputState or position setter was not found.");
                    return null;
                }

                // InputState stores pixels. Desktop.InputStateFeed also queues mouse events.
                return (Action<Vector2>)setter.CreateDelegate(typeof(Action<Vector2>), state);
            }
            catch (Exception error)
            {
                UnityEngine.Debug.LogWarning("[ONI Touch Controls] Moono pointer position unavailable: " + error.GetType().Name);
                return null;
            }
        }
    }
}
