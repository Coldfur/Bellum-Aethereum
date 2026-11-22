using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Eldoria.Gameplay
{
    /// <summary>
    /// Plays the game with a gamepad by driving the mouse pointer: the left stick moves it (faster the further it's pushed),
    /// A clicks (held, it holds the button down), and, on screens without a battlefield camera (the menus and the army
    /// builder), the right stick scrolls. The clicks are real mouse clicks (Windows), so every button, list and order that
    /// works with the mouse works with the gamepad. The other buttons are shortcuts: see <see cref="GameInput"/>.
    /// Starts itself when play begins; does nothing in batch runs (tests) or without a gamepad.
    /// </summary>
    public class GamepadCursor : MonoBehaviour
    {
        /// <summary>Stick deflection below this is ignored (worn sticks drift).</summary>
        public const float DeadZone = 0.2f;
        /// <summary>Pointer speed at full deflection, in screen heights per second.</summary>
        public const float FullSpeed = 1.1f;
        /// <summary>Scroll speed at full deflection, in mouse-wheel notches per second.</summary>
        public const float ScrollNotchesPerSecond = 14f;

        private static GamepadCursor instance;
        private Vector2 position;
        private bool positioned;
        private float scrollCarry;
        private bool buttonDown;
        /// <summary>The scene has a battlefield camera (the right stick is the camera's, not the scroll wheel).</summary>
        private bool onBattlefield;

        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            onBattlefield = FindFirstObjectByType<CameraControl.TacticalCameraController>() != null;
        }

        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) =>
            onBattlefield = FindFirstObjectByType<CameraControl.TacticalCameraController>() != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null || Application.isBatchMode) return;
            var go = new GameObject("GamepadCursor");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GamepadCursor>();
        }

        /// <summary>
        /// Where the pointer goes after <paramref name="dt"/> seconds with the stick at <paramref name="stick"/>: nowhere inside
        /// the dead zone; beyond it, speed rises with the square of the deflection (fine control near the centre), and it
        /// stays on the screen.
        /// </summary>
        public static Vector2 Step(Vector2 from, Vector2 stick, float dt, Vector2 screen)
        {
            float m = stick.magnitude;
            if (m <= DeadZone) return from;
            float t = Mathf.Clamp01((m - DeadZone) / (1f - DeadZone));
            Vector2 velocity = stick / m * (t * t * FullSpeed * screen.y);
            Vector2 to = from + velocity * dt;
            return new Vector2(Mathf.Clamp(to.x, 0f, screen.x - 1f), Mathf.Clamp(to.y, 0f, screen.y - 1f));
        }

        private void Update()
        {
            var pad = Gamepad.current;
            var mouse = Mouse.current;
            if (pad == null || mouse == null) return;

            if (!positioned) { position = mouse.position.ReadValue(); positioned = true; }
            Vector2 stick = pad.leftStick.ReadValue();
            if (stick.magnitude > DeadZone)
            {
                position = Step(position, stick, Time.unscaledDeltaTime, new Vector2(Screen.width, Screen.height));
                mouse.WarpCursorPosition(position);
            }
            else position = mouse.position.ReadValue();   // the real mouse may have moved it

            // A is the left mouse button (pressed and released with it, so holding works too).
            if (pad.buttonSouth.wasPressedThisFrame && !buttonDown) { NativeMouse.Button(left: true, down: true); buttonDown = true; }
            if (pad.buttonSouth.wasReleasedThisFrame && buttonDown) { NativeMouse.Button(left: true, down: false); buttonDown = false; }

            // Menus: the right stick scrolls (on the battlefield it moves the camera instead).
            if (!onBattlefield)
            {
                float y = pad.rightStick.ReadValue().y;
                if (Mathf.Abs(y) > DeadZone)
                {
                    scrollCarry += y * ScrollNotchesPerSecond * Time.unscaledDeltaTime;
                    int notches = (int)scrollCarry;
                    if (notches != 0) { NativeMouse.Wheel(notches); scrollCarry -= notches; }
                }
                else scrollCarry = 0f;
            }
        }

        private void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            if (buttonDown) { NativeMouse.Button(left: true, down: false); buttonDown = false; }
        }
    }

    /// <summary>Real mouse clicks and wheel turns, sent to the operating system (Windows; elsewhere they do nothing).</summary>
    internal static class NativeMouse
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        private struct MouseInput
        {
            public int dx, dy;
            public int mouseData;
            public uint dwFlags, time;
            public System.IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Input
        {
            public uint type;   // 0 = mouse
            public MouseInput mi;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint count, Input[] inputs, int size);

        private const uint LeftDown = 0x0002, LeftUp = 0x0004, RightDown = 0x0008, RightUp = 0x0010, WheelFlag = 0x0800;

        private static void Send(uint flags, int data = 0)
        {
            if (Application.isBatchMode) return;
            var input = new Input { type = 0, mi = new MouseInput { dwFlags = flags, mouseData = data } };
            SendInput(1, new[] { input }, Marshal.SizeOf<Input>());
        }

        public static void Button(bool left, bool down) => Send(left ? (down ? LeftDown : LeftUp) : (down ? RightDown : RightUp));
        public static void Wheel(int notches) => Send(WheelFlag, notches * 120);
#else
        public static void Button(bool left, bool down) { }
        public static void Wheel(int notches) { }
#endif
    }
}
