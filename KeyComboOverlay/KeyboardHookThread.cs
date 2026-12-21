using System.ComponentModel;
using System.Runtime.InteropServices;

namespace KeyComboOverlay;

/// <summary>
/// Installs a global low-level keyboard hook on its own thread with its own message loop, so the
/// hook callback is never delayed by UI work (drawing, settings dialog...). The callback only
/// observes keys and always passes them on: key entry is never blocked or swallowed.
/// </summary>
internal sealed class KeyboardHookThread : IDisposable
{
    public delegate void KeyHandler(uint vk, uint scanCode, uint flags, bool isDown);

    private readonly KeyHandler _handler;
    private readonly ManualResetEventSlim _ready = new(false);
    private Thread? _thread;
    private uint _threadId;
    private IntPtr _hook;
    private int _startError;
    private Native.LowLevelKeyboardProc? _proc; // kept referenced so the GC can't collect it

    public KeyboardHookThread(KeyHandler handler) => _handler = handler;

    public void Start()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "KeyboardHook", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
        _ready.Wait();
        if (_hook == IntPtr.Zero) throw new Win32Exception(_startError, "Could not install the keyboard hook.");
    }

    private void Run()
    {
        _threadId = Native.GetCurrentThreadId();
        _proc = HookCallback;
        _hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _proc, Native.GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero) _startError = Marshal.GetLastWin32Error();
        _ready.Set();
        if (_hook == IntPtr.Zero) return;

        while (Native.GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            Native.TranslateMessage(ref msg);
            Native.DispatchMessage(ref msg);
        }
        Native.UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                int msg = (int)wParam;
                bool down = msg is Native.WM_KEYDOWN or Native.WM_SYSKEYDOWN;
                bool up = msg is Native.WM_KEYUP or Native.WM_SYSKEYUP;
                if (down || up)
                {
                    var k = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
                    if (Log.Enabled) Log.Write($"key vk=0x{k.vkCode:X2} {(down ? "down" : "up")} flags=0x{k.flags:X}");
                    _handler(k.vkCode, k.scanCode, k.flags, down);
                }
            }
            catch
            {
                // Never let an exception escape into the hook chain.
            }
        }
        // Always pass the key on — the overlay only observes.
        return Native.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_thread is { IsAlive: true })
        {
            Native.PostThreadMessage(_threadId, Native.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            _thread.Join(1000);
        }
        _ready.Dispose();
    }
}
