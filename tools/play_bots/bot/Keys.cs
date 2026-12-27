using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace RRPlay
{
    /// <summary>If this window has the keyboard of the computer. Application.isFocused says yes until the first change.</summary>
    public static class Front
    {
        [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.dylib")] private static extern System.IntPtr objc_getClass(string name);
        [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.dylib")] private static extern System.IntPtr sel_registerName(string name);
        [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")] private static extern System.IntPtr Send(System.IntPtr on, System.IntPtr sel);
        [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")] private static extern byte SendBool(System.IntPtr on, System.IntPtr sel);
        public static bool Was; // Keys has freed the pointer at least once
        public static bool Is => SendBool(Send(objc_getClass("NSApplication"), sel_registerName("sharedApplication")), sel_registerName("isActive")) != 0;
    }

    /// <summary>A keyboard and a mouse that exist only in this process. The game reads them like real ones.</summary>
    [DefaultExecutionOrder(-1000)]
    public class Keys : MonoBehaviour
    {
        public static Keys I;
        private Keyboard keyboard;
        private Mouse mouse;
        private readonly HashSet<Key> held = new();
        private readonly Dictionary<Key, float> until = new();
        private Vector2 look;
        private Vector2 pointer;
        private bool mouseDown;
        private readonly List<Key> over = new();

        private void Awake()
        {
            I = this;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (var d in InputSystem.devices.ToArray())
                InputSystem.DisableDevice(d); // the real keyboard and mouse of this computer
            keyboard = InputSystem.AddDevice<Keyboard>("PlayKeyboard");
            mouse = InputSystem.AddDevice<Mouse>("PlayMouse");
            InputSystem.actions.devices = new InputDevice[] { keyboard, mouse };
            InputSystem.actions.Enable();
        }

        public void Hold(Key key, bool on) { if (on) held.Add(key); else held.Remove(key); }
        public void Tap(Key key, float seconds = 0.08f) { until[key] = Time.unscaledTime + seconds; fresh.Add(key); }
        private readonly HashSet<Key> fresh = new(); // a slow frame must not swallow a key
        public void Turn(Vector2 pixels) => look += pixels;
        public void Point(Vector2 at) => pointer = at;
        public void Fire(bool on) => mouseDown = on;
        public bool Firing => mouseDown;
        public void ReleaseAll() { held.Clear(); mouseDown = false; look = Vector2.zero; }

        public void Move(Vector2 dir)
        {
            // Eight directions, as WASD gives them
            const float half = 0.3827f;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.zero;
            Hold(Key.W, dir.y > half); Hold(Key.S, dir.y < -half);
            Hold(Key.D, dir.x > half); Hold(Key.A, dir.x < -half);
        }

        public bool Moving => held.Contains(Key.W) || held.Contains(Key.A) || held.Contains(Key.S) || held.Contains(Key.D);

        private void Update()
        {
            foreach (var kv in until) if (Time.unscaledTime > kv.Value && !fresh.Contains(kv.Key)) over.Add(kv.Key);
            foreach (var k in over) until.Remove(k);
            over.Clear();
            fresh.Clear();

            var down = new List<Key>(held);
            foreach (var k in until.Keys) if (!down.Contains(k)) down.Add(k);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(down.ToArray()));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer, delta = look }.WithButton(MouseButton.Left, mouseDown));
            look = Vector2.zero;
        }

        // The night locks the pointer; that must not take the mouse away from whoever uses this computer
        private void LateUpdate()
        {
            if (!Session.Graphics || !Front.Is) return;
            Front.Was = true; // an unfocused window does not hold the pointer, and the checks want to see the game's own choice
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
        }
    }
}
