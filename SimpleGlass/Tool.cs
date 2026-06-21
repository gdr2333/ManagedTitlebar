using PInvoke;
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using static PInvoke.User32;

namespace SimpleGlass
{
    internal static class Tool
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct TITLEBARINFO
        {
            public int cbSize;
            public RECT rcTitleBar;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)]
            public int[] rgstate;
        }

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern bool GetTitleBarInfo(IntPtr hwnd, ref TITLEBARINFO pti);

        public static int GetTitleBarHeight(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return -1;
            TITLEBARINFO tbi = new TITLEBARINFO
            {
                rgstate = new int[6]
            };
            tbi.cbSize = Marshal.SizeOf(tbi);
            if (GetTitleBarInfo(hWnd, ref tbi))
            {
                int height = tbi.rcTitleBar.bottom - tbi.rcTitleBar.top;
                return height > 0 ? height : 0;
            }
            return -1;
        }

        public static int GetActualTopHeight(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return 0;

            TITLEBARINFO tbi = new TITLEBARINFO
            {
                rgstate = new int[6]
            };
            tbi.cbSize = Marshal.SizeOf(tbi);

            if (GetTitleBarInfo(hWnd, ref tbi))
            {
                GetWindowRect(hWnd, out RECT windowRect);

                return tbi.rcTitleBar.bottom - windowRect.top;
            }
            return 0;
        }
        private const int GWL_STYLE = -16;
        private const int WS_CAPTION = 0x00C00000;

        private const int DWMWA_NCRENDERING_ENABLED = 1;

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int pvAttribute, int cbAttribute);

        public static bool HasStandardTitleBar(IntPtr hWnd)
        {
            long style = GetWindowLong(hWnd, WindowLongIndexFlags.GWL_STYLE);
            bool hasCaptionStyle = (style & WS_CAPTION) == WS_CAPTION;
            if (!hasCaptionStyle)
                return false;
            if (Environment.OSVersion.Version.Major >= 6) // Windows Vista 及以上
            {
                int hr = DwmGetWindowAttribute(hWnd, DWMWA_NCRENDERING_ENABLED, out int ncRenderingEnabled, sizeof(int));
                if (hr == 0)
                    if (ncRenderingEnabled == 0)
                        return false;
            }
            return true;
        }

        /// <summary>
        /// 获取窗口标题
        /// </summary>
        public static string GetWindowTitle(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return string.Empty;

            int length = GetWindowTextLength(hwnd);
            if (length == 0) return string.Empty;

            char[] str = new char[length + 1];
            GetWindowText(hwnd, str, length + 1);
            return new string(str);
        }

        /// <summary>
        /// 获取窗口图标
        /// </summary>
        /// <param name="hwnd">窗口句柄</param>
        /// <param name="largeIcon">是否获取大图标</param>
        public static Icon GetWindowIcon(IntPtr hwnd, bool largeIcon = true)
        {
            if (hwnd == IntPtr.Zero) return null;

            // ICON_BIG = 1, ICON_SMALL = 0
            IntPtr iconType = largeIcon ? new IntPtr(1) : IntPtr.Zero;

            // 尝试通过发送 WM_GETICON 消息获取图标
            IntPtr hIcon = SendMessage(hwnd, WindowMessage.WM_GETICON, iconType, IntPtr.Zero);

            if (hIcon != IntPtr.Zero)
            {
                // 将句柄转换为 System.Drawing.Icon
                return Icon.FromHandle(hIcon);
            }

            return null;
        }
    }
}
