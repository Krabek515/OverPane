using System.Runtime.InteropServices;
using static OverPane.NativeMethods;

namespace OverPane;

/// <summary>
/// Low-level keyboard hook that watches for the configured hotkey combos.
/// More reliable than RegisterHotKey inside games (which can swallow or
/// pre-empt global hotkeys), and it can swallow the combo so the bound key
/// never leaks into the game. Matched presses fire <see cref="ComboPressed"/>.
/// </summary>
public sealed class HotkeyHook : IDisposable
{
    private readonly record struct Combo(int Id, uint Mods, uint Vk);

    public event Action<int>? ComboPressed;

    private readonly List<Combo> _combos = new();
    private readonly HashSet<uint> _held = new();
    private LowLevelProc? _proc;
    private IntPtr _hook;

    public void SetCombo(int id, uint mods, uint vk)
    {
        _combos.RemoveAll(c => c.Id == id);
        if (vk != 0) _combos.Add(new Combo(id, mods, vk));
        EnsureHook();
    }

    private void EnsureHook()
    {
        if (_hook != IntPtr.Zero || _combos.Count == 0) return;
        _proc = HookProc;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
    }

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var kbd = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            var msg = wParam.ToInt32();
            if (msg is WM_KEYDOWN_LL or WM_SYSKEYDOWN_LL)
            {
                if ((kbd.flags & 0x10) != 0)   // LLKHF_INJECTED — ignore synthetic keys
                    return CallNextHookEx(_hook, nCode, wParam, lParam);
                foreach (var c in _combos)
                {
                    if (kbd.vkCode != c.Vk || !ModifiersMatch(c.Mods) || _held.Contains(c.Vk))
                        continue;
                    _held.Add(c.Vk);
                    ComboPressed?.Invoke(c.Id);
                    return (IntPtr)1;   // swallow so the game never sees the bound key
                }
            }
            else if (msg is WM_KEYUP_LL or WM_SYSKEYUP_LL)
            {
                _held.Remove(kbd.vkCode);
            }
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private static bool ModifiersMatch(uint mods)
    {
        bool ctrl = (mods & MOD_CONTROL) != 0, alt = (mods & MOD_ALT) != 0,
             shift = (mods & 0x0004) != 0, win = (mods & 0x0008) != 0;
        return Down(VK_CONTROL, 0xA2, 0xA3) == ctrl
            && Down(VK_MENU, 0xA4, 0xA5) == alt
            && Down(VK_SHIFT, 0xA0, 0xA1) == shift
            && Down(0x5B, 0x5B, 0x5C) == win;
    }

    private static bool Down(int vk, int vkL, int vkR) =>
        (GetAsyncKeyState(vk) & 0x8000) != 0
        || (GetAsyncKeyState(vkL) & 0x8000) != 0
        || (GetAsyncKeyState(vkR) & 0x8000) != 0;

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    private const int VK_MENU = 0x12;
}
