using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace Syumu
{
    /// <summary>
    /// キーボード・マウスの入力。新しいInput Systemと古いInput Managerのどちらでも動く。
    /// スマホのボタンは後で VirtualPressed などを足して入れる。
    /// </summary>
    public static class InputReader
    {
        public static Vector2 Move
        {
            get
            {
                float x = (Held(KeyCode.D) ? 1f : 0f) - (Held(KeyCode.A) ? 1f : 0f);
                float y = (Held(KeyCode.W) ? 1f : 0f) - (Held(KeyCode.S) ? 1f : 0f);
                var v = new Vector2(x, y) + VirtualStick;
                return v.sqrMagnitude > 1f ? v.normalized : v;
            }
        }

        /// <summary>スマホのスティック用（今は未使用）</summary>
        public static Vector2 VirtualStick;

        public static bool Run => Held(KeyCode.LeftShift) || Held(KeyCode.RightShift);
        public static bool JumpDown => Down(KeyCode.Space);
        public static bool FireDown => Down(KeyCode.J) || Down(KeyCode.Z);
        public static bool WaterDown => Down(KeyCode.K) || Down(KeyCode.X);
        public static bool ThunderDown => Down(KeyCode.L) || Down(KeyCode.C);
        public static bool BarrierDown => Down(KeyCode.B);
        public static bool SwitchDown => Down(KeyCode.Q);
        public static bool InteractDown => Down(KeyCode.F) || Down(KeyCode.G);

        /// <summary>カメラを回す量（右ドラッグか矢印キー）</summary>
        public static Vector2 Look
        {
            get
            {
                Vector2 keys = new Vector2(
                    (Held(KeyCode.RightArrow) ? 1f : 0f) - (Held(KeyCode.LeftArrow) ? 1f : 0f),
                    (Held(KeyCode.UpArrow) ? 1f : 0f) - (Held(KeyCode.DownArrow) ? 1f : 0f)) * 2.5f;
                return keys + MouseDrag;
            }
        }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        static readonly Dictionary<KeyCode, Key> map = new Dictionary<KeyCode, Key>();

        static Key ToKey(KeyCode code)
        {
            if (map.TryGetValue(code, out var k)) return k;
            string name = code.ToString();
            if (name.StartsWith("Alpha")) name = "Digit" + name.Substring(5);
            if (!Enum.TryParse(name, out k)) k = Key.None;
            map[code] = k;
            return k;
        }

        public static bool Held(KeyCode code)
        {
            var kb = Keyboard.current;
            var k = ToKey(code);
            return kb != null && k != Key.None && kb[k].isPressed;
        }

        public static bool Down(KeyCode code)
        {
            var kb = Keyboard.current;
            var k = ToKey(code);
            return kb != null && k != Key.None && kb[k].wasPressedThisFrame;
        }

        static Vector2 MouseDrag
        {
            get
            {
                var m = Mouse.current;
                if (m == null || !m.rightButton.isPressed) return Vector2.zero;
                return m.delta.ReadValue() * 0.1f;
            }
        }
#else
        public static bool Held(KeyCode code) => Input.GetKey(code);
        public static bool Down(KeyCode code) => Input.GetKeyDown(code);

        static Vector2 MouseDrag
        {
            get
            {
                if (!Input.GetMouseButton(1)) return Vector2.zero;
                return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            }
        }
#endif
    }
}
