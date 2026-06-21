using System;
using System.Runtime.InteropServices;

namespace SimpleGlass
{
    public class WindowWatcher : IDisposable
    {
        // --- Win32 API 和常量定义 ---
        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003; // 前台窗口变更（获取/失去焦点）
        private const uint EVENT_SYSTEM_MINIMIZEEND = 0x0017; // 取消最小化
        private const uint EVENT_SYSTEM_MINIMIZESTART = 0x0016; // 最小化
        private const uint EVENT_OBJECT_CREATE = 0x8000;      // 创建对象（窗口）
        private const uint EVENT_OBJECT_DESTROY = 0x8001;     // 销毁对象（窗口）
        private const uint EVENT_OBJECT_SHOW = 0x8002;        // 显示对象
        private const uint EVENT_OBJECT_NAMECHANGE = 0x800C;  // 名称（标题）改变
        private const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B; // 位置或大小改变

        private const uint WINEVENT_OUTOFCONTEXT = 0x0000; // 回调在调用线程上下文中
        private const uint WINEVENT_SKIPOWNPROCESS = 0x0002; // 忽略自身进程的事件
        private const int OBJID_WINDOW = 0x00000000; // 窗口对象ID

        // 委托和API声明
        public delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType,
            IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax,
            IntPtr hmodWinEventProc, WinEventDelegate lpfnWinEventProc,
            uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        // --- 类成员 ---
        private readonly IntPtr _targetHwnd;
        private IntPtr _hookPtr;
        private readonly WinEventDelegate _procDelegate; // 【重要】必须保存委托，防止被GC回收导致崩溃
        private IntPtr _lastForegroundWindow = IntPtr.Zero;

        // --- C# 事件 ---
        public event Action<string> TitleChanged;
        public event Action WindowStatusChanged;
        public event Action WindowGotFocus;
        public event Action<IntPtr> WindowLostFocus;
        public event Action WindowDestroyed;
        public event Action<IntPtr> NewWindowCreated;
        public event Action WindowLocationChanged;

        public WindowWatcher(IntPtr targetHwnd)
        {
            _targetHwnd = targetHwnd;
            _procDelegate = new WinEventDelegate(WinEventCallback);

            // 设置监听范围：从 EVENT_SYSTEM_FOREGROUND (0x0003) 到 EVENT_OBJECT_NAMECHANGE (0x800C)
            // 这个范围涵盖了我们需要监听的所有事件
            _hookPtr = SetWinEventHook(0x0003, 0x800C, IntPtr.Zero, _procDelegate, 0, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        }

        private void WinEventCallback(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            // 允许 EVENT_SYSTEM_FOREGROUND 和 EVENT_OBJECT_CREATE 事件绕过 idObject 过滤
            if (idObject != OBJID_WINDOW && eventType != EVENT_OBJECT_CREATE && eventType != EVENT_SYSTEM_FOREGROUND) return;

            // --- 全局监听新窗口创建 ---
            if (eventType == EVENT_OBJECT_CREATE)
            {
                NewWindowCreated?.Invoke(hwnd);
                return;
            }

            // --- 焦点变化处理 ---
            // 焦点变化时，hwnd 是获取焦点的窗口。如果直接被上面针对 _targetHwnd 的 return 拦截，就永远无法判断旧窗口是否失去焦点
            if (eventType == EVENT_SYSTEM_FOREGROUND)
            {
                if (hwnd == _targetHwnd)
                {
                    WindowGotFocus?.Invoke();
                }
                else if (_lastForegroundWindow == _targetHwnd)
                {
                    // 如果上一个是目标窗口，现在切到了别的窗口，说明目标窗口失去了焦点
                    WindowLostFocus?.Invoke(hwnd);
                }
                _lastForegroundWindow = hwnd; // 更新最后的前台窗口
                return;
            }

            // --- 针对特定 HWND 的其他事件 ---
            if (hwnd != _targetHwnd) return;

            switch (eventType)
            {
                case EVENT_OBJECT_NAMECHANGE:
                    TitleChanged?.Invoke("窗口标题已更改");
                    break;
                case EVENT_OBJECT_SHOW:
                case EVENT_SYSTEM_MINIMIZEEND:
                case EVENT_SYSTEM_MINIMIZESTART:
                    WindowStatusChanged?.Invoke();
                    break;
                case EVENT_OBJECT_DESTROY:
                    WindowDestroyed?.Invoke();
                    break;
                case EVENT_OBJECT_LOCATIONCHANGE:
                    WindowLocationChanged?.Invoke();
                    break;
            }
        }


        public void Dispose()
        {
            if (_hookPtr != IntPtr.Zero)
            {
                UnhookWinEvent(_hookPtr);
                _hookPtr = IntPtr.Zero;
            }
        }
    }
}
