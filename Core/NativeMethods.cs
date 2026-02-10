using System.Runtime.InteropServices;

namespace WinFluidScroll.Core;

/// <summary>
/// P/Invoke declarations for Win32 API functions used for mouse hooking and input simulation.
/// </summary>
internal static class NativeMethods
{
    #region Constants

    public const int WH_MOUSE_LL = 14;
    public const int WM_MOUSEWHEEL = 0x020A;
    public const int WM_MOUSEHWHEEL = 0x020E;
    public const int WHEEL_DELTA = 120;

    public const uint INPUT_MOUSE = 0;
    public const uint MOUSEEVENTF_WHEEL = 0x0800;
    public const uint MOUSEEVENTF_HWHEEL = 0x01000;

    #endregion

    #region Delegates

    public delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    #endregion

    #region Structures

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MSLLHOOKSTRUCT
    {
        public POINT pt;
        public int mouseData;
        public int flags;
        public int time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public int mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public uint type;
        public MOUSEINPUT mi;
    }

    #endregion

    #region Win32 API Imports

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    public static extern IntPtr GetMessageExtraInfo();

    #endregion

    #region Helper Methods

    /// <summary>
    /// Extracts the high-order word (wheel delta) from mouseData.
    /// </summary>
    public static short GetWheelDelta(int mouseData)
    {
        return (short)((mouseData >> 16) & 0xFFFF);
    }

    // Marker to identify our injected events (prevents re-interception by hook)
    public static readonly IntPtr InjectedMarker = new(0x574653); // "WFS" in hex

    /// <summary>
    /// Sends a mouse wheel input event with InjectedMarker to prevent re-interception.
    /// </summary>
    public static void SendMouseWheel(int delta, bool isHorizontal = false)
    {
        var input = new INPUT
        {
            type = INPUT_MOUSE,
            mi = new MOUSEINPUT
            {
                dx = 0,
                dy = 0,
                mouseData = delta,
                dwFlags = isHorizontal ? MOUSEEVENTF_HWHEEL : MOUSEEVENTF_WHEEL,
                time = 0,
                dwExtraInfo = InjectedMarker
            }
        };

        SendInput(1, [input], Marshal.SizeOf<INPUT>());
    }

    #endregion
}
