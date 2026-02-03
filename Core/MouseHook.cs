using System.Diagnostics;
using System.Runtime.InteropServices;
using static WinFluidScroll.Core.NativeMethods;

namespace WinFluidScroll.Core;

/// <summary>
/// Low-level mouse hook to intercept scroll wheel events system-wide.
/// </summary>
public class MouseHook
{
    private readonly ScrollEngine _scrollEngine;
    private IntPtr _hookId = IntPtr.Zero;
    private LowLevelMouseProc? _hookProc;

    // Extra info marker to identify our own injected events
    private static readonly IntPtr InjectedMarker = new(0x574653); // "WFS" in hex

    public bool IsInstalled => _hookId != IntPtr.Zero;

    public MouseHook(ScrollEngine scrollEngine)
    {
        _scrollEngine = scrollEngine;
    }

    public void Install()
    {
        if (IsInstalled) return;

        _hookProc = HookCallback;
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        _hookId = SetWindowsHookEx(WH_MOUSE_LL, _hookProc, GetModuleHandle(curModule?.ModuleName), 0);

        if (_hookId == IntPtr.Zero)
        {
            throw new InvalidOperationException($"Failed to install mouse hook. Error: {Marshal.GetLastWin32Error()}");
        }
    }

    public void Uninstall()
    {
        if (!IsInstalled) return;

        UnhookWindowsHookEx(_hookId);
        _hookId = IntPtr.Zero;
        _hookProc = null;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = (int)wParam;
            if (msg == WM_MOUSEWHEEL || msg == WM_MOUSEHWHEEL)
            {
                var hookStruct = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);

                // Skip our own injected events to prevent infinite loop
                if (hookStruct.dwExtraInfo == InjectedMarker)
                {
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                // Extract wheel delta
                short delta = GetWheelDelta(hookStruct.mouseData);
                bool isHorizontal = msg == WM_MOUSEHWHEEL;

                // Queue smooth scroll animation
                _scrollEngine.QueueScroll(delta, isHorizontal);

                // Swallow the original event (return non-zero)
                return new IntPtr(1);
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }
}
