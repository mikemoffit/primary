using UnityEngine;
using UnityEngine.InputSystem;

namespace Newport
{
    /// <summary>Keyboard, mouse and gamepad read through one place.</summary>
    public static class In
    {
        static Keyboard K { get { return Keyboard.current; } }
        static Gamepad G { get { return Gamepad.current; } }
        static Mouse Ms { get { return Mouse.current; } }

        public static Vector2 Move
        {
            get
            {
                Vector2 v = G != null ? G.leftStick.ReadValue() : Vector2.zero;
                if (K != null)
                {
                    if (K.wKey.isPressed || K.upArrowKey.isPressed) v.y += 1;
                    if (K.sKey.isPressed || K.downArrowKey.isPressed) v.y -= 1;
                    if (K.dKey.isPressed || K.rightArrowKey.isPressed) v.x += 1;
                    if (K.aKey.isPressed || K.leftArrowKey.isPressed) v.x -= 1;
                }
                return Vector2.ClampMagnitude(v, 1f);
            }
        }
        public static float Throttle
        {
            get
            {
                float t = Move.y;
                if (G != null) t += G.rightTrigger.ReadValue() - G.leftTrigger.ReadValue();
                return Mathf.Clamp(t, -1f, 1f);
            }
        }
        static float sens;   // degrees of camera turn per unit of mouse movement; [ and ] adjust it
        public static Vector2 Look
        {
            get
            {
                Vector2 v = Vector2.zero;
                if (sens <= 0) sens = PlayerPrefs.GetFloat("lookSens", 0.03f);
                if (K != null && (K.leftBracketKey.wasPressedThisFrame || K.rightBracketKey.wasPressedThisFrame))
                {
                    sens = Mathf.Clamp(sens * (K.rightBracketKey.wasPressedThisFrame ? 1.25f : 0.8f), 0.004f, 0.3f);
                    PlayerPrefs.SetFloat("lookSens", sens);
                }
                if (Ms != null && Cursor.lockState == CursorLockMode.Locked) v += Ms.delta.ReadValue() * sens;
                if (G != null) v += G.rightStick.ReadValue() * 160f * Time.unscaledDeltaTime;
                return v;
            }
        }
        public static float Zoom { get { return Ms != null ? Ms.scroll.ReadValue().y : 0f; } }
        public static bool Run { get { return (K != null && K.leftShiftKey.isPressed) || (G != null && G.leftStickButton.isPressed); } }
        public static bool Handbrake { get { return (K != null && K.spaceKey.isPressed) || (G != null && G.buttonSouth.isPressed); } }
        public static bool Jump { get { return (K != null && K.spaceKey.wasPressedThisFrame) || (G != null && G.buttonSouth.wasPressedThisFrame); } }
        public static bool Use { get { return (K != null && (K.fKey.wasPressedThisFrame || K.eKey.wasPressedThisFrame)) || (G != null && G.buttonNorth.wasPressedThisFrame); } }
        public static bool Reset { get { return (K != null && K.rKey.wasPressedThisFrame) || (G != null && G.selectButton.wasPressedThisFrame); } }
        public static bool Map { get { return (K != null && K.mKey.wasPressedThisFrame) || (G != null && G.startButton.wasPressedThisFrame); } }
        public static bool CameraNext { get { return (K != null && K.vKey.wasPressedThisFrame) || (G != null && G.rightStickButton.wasPressedThisFrame); } }
        public static bool Aim { get { return (Ms != null && Ms.rightButton.isPressed && Cursor.lockState == CursorLockMode.Locked) || (G != null && G.leftTrigger.ReadValue() > 0.4f); } }
        public static bool Crouch { get { return (K != null && K.cKey.wasPressedThisFrame) || (G != null && G.buttonEast.wasPressedThisFrame); } }
        public static bool WalkToggle { get { return K != null && K.zKey.wasPressedThisFrame; } }
        public static bool SwapShoulder { get { return (K != null && K.qKey.wasPressedThisFrame) || (G != null && G.dpad.left.wasPressedThisFrame); } }
        public static bool Ground { get { return K != null && K.gKey.wasPressedThisFrame; } }
        public static bool Photo { get { return K != null && K.pKey.wasPressedThisFrame; } }
        public static bool Help { get { return K != null && K.hKey.wasPressedThisFrame; } }
        public static bool Escape { get { return K != null && K.escapeKey.wasPressedThisFrame; } }
        public static bool Click { get { return Ms != null && Ms.leftButton.wasPressedThisFrame; } }
        public static Vector2 Pointer { get { return Ms != null ? Ms.position.ReadValue() : Vector2.zero; } }
    }
}
