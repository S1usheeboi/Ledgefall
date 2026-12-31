using System;
using System.Collections.Generic;
using System.Text;
using Ledgefall.Client;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Ledgefall.UnityHost
{
    /// <summary>Copies Unity Input System devices into the game's own device list. Hot-plugging works because the list is rebuilt every frame.</summary>
    public sealed class DeviceReader : IDisposable
    {
        private const int KeysLeftId = 1, KeysRightId = 2;
        private readonly Dictionary<int, DeviceState> _states = new Dictionary<int, DeviceState>();
        private readonly List<DeviceState> _list = new List<DeviceState>();
        private readonly List<(Code code, Key key)> _keys = new List<(Code, Key)>();
        private readonly StringBuilder _typed = new StringBuilder();
        private Keyboard _listening;

        public DeviceReader()
        {
            for (var c = Code.A; c < Code.Count; c++)
                if (Enum.TryParse(c.ToString(), out Key key)) _keys.Add((c, key));
        }

        /// <summary>Text typed since the last call. Backspace is '\b' and Enter is '\r'.</summary>
        public string TakeTyped() { string s = _typed.ToString(); _typed.Clear(); return s; }
        private void OnText(char c) => _typed.Append(c);

        /// <summary>Devices for one game tick.</summary>
        public List<DeviceState> Commit()
        {
            foreach (var d in _list) d.Commit();
            return _list;
        }

        /// <summary>Reads the hardware. Call exactly once per rendered frame.</summary>
        public void Sample()
        {
            _list.Clear();
            var keyboard = Keyboard.current;
            if (keyboard != _listening)
            {
                if (_listening != null) _listening.onTextInput -= OnText;
                if (keyboard != null) keyboard.onTextInput += OnText;
                _listening = keyboard;
            }
            if (keyboard != null)
            {
                var left = State(KeysLeftId, DeviceKind.KeysLeft, "Keyboard, left hand");
                var right = State(KeysRightId, DeviceKind.KeysRight, "Keyboard, right hand");
                foreach (var (code, key) in _keys) { Take(left, code, keyboard[key]); Take(right, code, keyboard[key]); }
                var mouse = Mouse.current;
                if (mouse != null) Take(left, Code.MouseLeft, mouse.leftButton);
                if (mouse != null) Take(left, Code.MouseRight, mouse.rightButton);
                if (mouse != null) Take(left, Code.MouseMiddle, mouse.middleButton);
            }

            int number = 0;
            foreach (var pad in Gamepad.all)
            {
                var s = State(100 + pad.deviceId, DeviceKind.Pad, "Controller " + ++number);
                string about = (pad.description.manufacturer + " " + pad.description.product + " " + pad.layout).ToLowerInvariant();
                s.Family = about.Contains("sony") || about.Contains("dualshock") || about.Contains("dualsense") || about.Contains("playstation") ? "playstation" : "xbox";
                void Set(Code c, ButtonControl b) => Take(s, c, b);
                Set(Code.PadSouth, pad.buttonSouth); Set(Code.PadEast, pad.buttonEast); Set(Code.PadWest, pad.buttonWest); Set(Code.PadNorth, pad.buttonNorth);
                Set(Code.PadL1, pad.leftShoulder); Set(Code.PadR1, pad.rightShoulder); Set(Code.PadL2, pad.leftTrigger); Set(Code.PadR2, pad.rightTrigger);
                Set(Code.PadL3, pad.leftStickButton); Set(Code.PadR3, pad.rightStickButton); Set(Code.PadStart, pad.startButton); Set(Code.PadSelect, pad.selectButton);
                Set(Code.PadUp, pad.dpad.up); Set(Code.PadDown, pad.dpad.down); Set(Code.PadLeft, pad.dpad.left); Set(Code.PadRight, pad.dpad.right);
                var l = pad.leftStick.ReadUnprocessedValue();
                var r = pad.rightStick.ReadUnprocessedValue();
                s.LX = l.x; s.LY = l.y; s.RX = r.x; s.RY = r.y;
            }

            // Older generic sticks have no standard layout; buttons map in order and can be remapped in settings.
            foreach (var stick in Joystick.all)
            {
                var s = State(100 + stick.deviceId, DeviceKind.Pad, "Controller " + ++number);
                var v = stick.stick.ReadUnprocessedValue();
                s.LX = v.x; s.LY = v.y;
                var order = new[] { Code.PadSouth, Code.PadEast, Code.PadWest, Code.PadNorth, Code.PadL1, Code.PadR1, Code.PadL2, Code.PadR2, Code.PadSelect, Code.PadStart };
                int n = 0;
                foreach (var control in stick.allControls)
                    if (n < order.Length && control is ButtonControl b && control.parent == stick) Take(s, order[n++], b);
            }
        }

        private static void Take(DeviceState s, Code c, ButtonControl b) => s.Sample(c, b.isPressed, b.wasPressedThisFrame);

        private DeviceState State(int id, DeviceKind kind, string name)
        {
            if (!_states.TryGetValue(id, out var s)) s = _states[id] = new DeviceState { Id = id, Kind = kind };
            s.Name = name;
            _list.Add(s);
            return s;
        }

        public void Dispose() { if (_listening != null) _listening.onTextInput -= OnText; }
    }
}
