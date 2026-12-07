using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StraitCommander.Mission
{
    /// <summary>Works with both the new Input System and the legacy Input Manager.</summary>
    public static class PlayerInputReader
    {
#if ENABLE_INPUT_SYSTEM
        static Keyboard K { get { return Keyboard.current; } }
        public static float Throttle() { var k = K; if (k == null) return 0; return (k.wKey.isPressed || k.upArrowKey.isPressed ? 1f : 0f) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1f : 0f); }
        public static float Rudder() { var k = K; if (k == null) return 0; return (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f); }
        public static bool Brake() { var k = K; return k != null && k.spaceKey.isPressed; }
        public static bool WarningPressed() { var k = K; return k != null && k.fKey.wasPressedThisFrame; }
        public static bool SearchlightPressed() { var k = K; return k != null && k.lKey.wasPressedThisFrame; }
        public static bool AbortPressed() { var k = K; return k != null && k.escapeKey.wasPressedThisFrame; }
        public static bool RestartPressed() { var k = K; return k != null && k.rKey.wasPressedThisFrame; }
        public static bool RadarZoomPressed() { var k = K; return k != null && k.xKey.wasPressedThisFrame; }
        public static bool MutePressed() { var k = K; return k != null && k.mKey.wasPressedThisFrame; }
        public static bool MissilePressed() { var k = K; return k != null && k.vKey.wasPressedThisFrame; }
#else
        public static float Throttle() { return (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f); }
        public static float Rudder() { return (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f); }
        public static bool Brake() { return Input.GetKey(KeyCode.Space); }
        public static bool WarningPressed() { return Input.GetKeyDown(KeyCode.F); }
        public static bool SearchlightPressed() { return Input.GetKeyDown(KeyCode.L); }
        public static bool AbortPressed() { return Input.GetKeyDown(KeyCode.Escape); }
        public static bool RestartPressed() { return Input.GetKeyDown(KeyCode.R); }
        public static bool RadarZoomPressed() { return Input.GetKeyDown(KeyCode.X); }
        public static bool MutePressed() { return Input.GetKeyDown(KeyCode.M); }
        public static bool MissilePressed() { return Input.GetKeyDown(KeyCode.V); }
#endif
    }
}
