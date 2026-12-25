using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KeyHelper
{
    internal static class GameInput
    {
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(Keys key);
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, Keys key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] inputs, int size);

        [StructLayout(LayoutKind.Sequential)]
        private struct Input { internal uint Type; internal Payload Data; }
        [StructLayout(LayoutKind.Sequential)]
        private struct MouseData {
            internal int X, Y;
            internal uint Data, Flags, Time;
            internal UIntPtr ExtraInfo;
        }
        [StructLayout(LayoutKind.Explicit)]
        private struct Payload {
            [FieldOffset(0)] internal ushort Key;
            [FieldOffset(4)] internal uint KeyFlags;
            [FieldOffset(0)] internal MouseData Mouse;
        }

        internal static bool InGame()
        {
            int pid;
            GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            if (pid == 0) return false;
            try {
                using (Process process = Process.GetProcessById(pid)) {
                    string running = process.ProcessName;
                    return Array.Exists(Watch.Games, name => String.Equals(name, running, StringComparison.OrdinalIgnoreCase));
                }
            } catch (ArgumentException) { return false; }
              catch (InvalidOperationException) { return false; }
              catch (System.ComponentModel.Win32Exception) { return false; }
        }

        internal static bool IsDown(Keys key) { return GetAsyncKeyState(key) < 0; }

        internal static bool InterruptRequested()
        {
            return GetAsyncKeyState(Keys.Enter) < 0 || GetAsyncKeyState(Keys.Escape) < 0 || GetAsyncKeyState(Keys.Tab) < 0;
        }

        internal static bool Send(string key, bool down)
        {
            if (down && !InGame()) return false;
            Input input = new Input();
            if (key == "LButton") input.Data.Mouse.Flags = down ? 2u : 4u;
            else if (key == "RButton") input.Data.Mouse.Flags = down ? 8u : 16u;
            else {
                input.Type = 1;
                input.Data.Key = key[0];
                input.Data.KeyFlags = down ? 0u : 2u;
            }
            return SendInput(1, new[] { input }, Marshal.SizeOf(typeof(Input))) == 1;
        }
    }
}
