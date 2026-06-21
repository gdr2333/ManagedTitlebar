using PInvoke;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static PInvoke.DwmApi;
using static PInvoke.User32;

namespace SimpleGlass
{
    /// <summary>
    /// TitlebarWindow.xaml 的交互逻辑
    /// </summary>
    public partial class TitlebarWindow : Window
    {
        readonly IntPtr srcWindowHwnd;
        readonly WindowInteropHelper interopHelper;
        readonly WindowWatcher windowWatcher;
        private bool _isSyncing = false;

        public TitlebarWindow(IntPtr srcWindowHwnd, Action close)
        {
            InitializeComponent();
            this.srcWindowHwnd = srcWindowHwnd;
            interopHelper = new WindowInteropHelper(this);
            LocationChanged += (s, e) =>
            {
                // 只有在正常状态下且没有在同步过程中，才反向同步给源应用
                if (WindowState == WindowState.Normal && !_isSyncing)
                {
                    SyncAddrToApp();
                }
            };
            SourceInitialized += TitlebarWindow_SourceInitialized;
            var bitmap = Tool.GetWindowIcon(srcWindowHwnd)?.ToBitmap();
            if (bitmap != null)
            {
                var bmpData = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                BitmapSource bitmapSource = BitmapSource.Create(bitmap.Width, bitmap.Height, 96, 96, PixelFormats.Bgra32, null, bmpData.Scan0, bitmap.Width * bitmap.Height * 4, bitmap.Width * 4);
                bitmap.UnlockBits(bmpData);
                AppImage.Source = bitmapSource;
            }
            windowWatcher = new WindowWatcher(srcWindowHwnd);
            windowWatcher.WindowStatusChanged += () =>
            {
                _isSyncing = true; // 开始状态变更，锁定同步
                try
                {
                    if (IsIconic(srcWindowHwnd))
                    {
                        Visibility = Visibility.Hidden;
                    }
                    else
                    {
                        Visibility = Visibility.Visible;
                        // 使用 Win32 恢复窗口显示
                        ShowWindow(interopHelper.Handle, WindowShowStyle.SW_SHOWNOACTIVATE);
                        // 强制让 WPF 窗口从源窗口同步正确位置
                        SyncAddrFromApp();
                        // 置于最顶层
                        SetWindowPos(interopHelper.Handle, (IntPtr)(-1), 0, 0, 0, 0, SetWindowPosFlags.SWP_NOSIZE | SetWindowPosFlags.SWP_NOMOVE);
                    }
                }
                finally
                {
                    _isSyncing = false; // 解除锁定
                }
            };

            windowWatcher.WindowGotFocus += () =>
            {
                SetWindowPos(interopHelper.Handle, (IntPtr)(-1), 0, 0, 0, 0, SetWindowPosFlags.SWP_NOSIZE | SetWindowPosFlags.SWP_NOMOVE);
            };
            windowWatcher.WindowLostFocus += (target) =>
            {
                SetWindowPos(interopHelper.Handle, (IntPtr)(-2), 0, 0, 0, 0, SetWindowPosFlags.SWP_NOSIZE | SetWindowPosFlags.SWP_NOMOVE);
                SetWindowPos(interopHelper.Handle, target, 0, 0, 0, 0, SetWindowPosFlags.SWP_NOSIZE | SetWindowPosFlags.SWP_NOMOVE);
            };
            windowWatcher.WindowLocationChanged += () =>
            {
                if (WindowState == WindowState.Minimized) return;
                if (!_isSyncing)
                {
                    SyncAddrFromApp();
                }
            };
            windowWatcher.TitleChanged += (t) => SyncTitle();
            windowWatcher.WindowDestroyed += () =>
            {
                windowWatcher.Dispose();
                Close();
                close();
            };
            SyncTitle();
            SyncStatus();
            SyncAddrFromApp();
        }

        private void SyncStatus()
        {
            if (IsZoomed(srcWindowHwnd))
            {
                Max.Visibility = Visibility.Visible;
                Windowed.Visibility = Visibility.Collapsed;
            }
            else
            {
                Max.Visibility = Visibility.Collapsed;
                Windowed.Visibility = Visibility.Visible;
            }
            if (IsIconic(srcWindowHwnd))
                Visibility = Visibility.Hidden;
        }

        private void TitlebarWindow_SourceInitialized(object sender, EventArgs e)
        {
            SetWindowLong(interopHelper.Handle, WindowLongIndexFlags.GWL_EXSTYLE, SetWindowLongFlags.WS_EX_NOACTIVATE | SetWindowLongFlags.WS_EX_TOOLWINDOW);
            // 首次初始化时，手动触发一次状态同步和置顶显示
            if (!IsIconic(srcWindowHwnd))
            {
                ShowWindow(interopHelper.Handle, WindowShowStyle.SW_SHOWNOACTIVATE);
                SyncAddrFromApp();
                // 置于最顶层
                SetWindowPos(interopHelper.Handle, (IntPtr)(-1), 0, 0, 0, 0, SetWindowPosFlags.SWP_NOSIZE | SetWindowPosFlags.SWP_NOMOVE);
            }
            else
            {
                Visibility = Visibility.Hidden;
            }
        }

        private void SyncAddrFromApp()
        {
            IntPtr visiblePtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(RECT)));
            DwmGetWindowAttribute(srcWindowHwnd, DWMWINDOWATTRIBUTE.DWMWA_EXTENDED_FRAME_BOUNDS, visiblePtr, Marshal.SizeOf(typeof(RECT)));
            RECT srcVisible = Marshal.PtrToStructure<RECT>(visiblePtr);

            DwmGetWindowAttribute(interopHelper.Handle, DWMWINDOWATTRIBUTE.DWMWA_EXTENDED_FRAME_BOUNDS, visiblePtr, Marshal.SizeOf(typeof(RECT)));
            RECT wpfVisible = Marshal.PtrToStructure<RECT>(visiblePtr);
            GetWindowRect(interopHelper.Handle, out var wpfOuter);
            Marshal.FreeHGlobal(visiblePtr);
            int wpfOffsetX = wpfVisible.left - wpfOuter.left;
            int wpfOffsetY = wpfVisible.top - wpfOuter.top;
            int newLeft = srcVisible.left - wpfOffsetX;
            int newTop = srcVisible.top - wpfOffsetY;
            int newWidth = srcVisible.right - srcVisible.left;
            var height = Tool.GetActualTopHeight(srcWindowHwnd);
            SetWindowPos(interopHelper.Handle, (IntPtr)0, newLeft, newTop, newWidth, height, 0);
        }

        private void SyncAddrToApp()
        {
            IntPtr visiblePtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(RECT)));
            DwmGetWindowAttribute(srcWindowHwnd, DWMWINDOWATTRIBUTE.DWMWA_EXTENDED_FRAME_BOUNDS, visiblePtr, Marshal.SizeOf(typeof(RECT)));
            RECT srcVisible = Marshal.PtrToStructure<RECT>(visiblePtr);
            GetWindowRect(srcWindowHwnd, out var srcOuter);

            int srcOffsetX = srcVisible.left - srcOuter.left;
            int srcOffsetY = srcVisible.top - srcOuter.top;

            DwmGetWindowAttribute(interopHelper.Handle, DWMWINDOWATTRIBUTE.DWMWA_EXTENDED_FRAME_BOUNDS, visiblePtr, Marshal.SizeOf(typeof(RECT)));
            RECT wpfVisible = Marshal.PtrToStructure<RECT>(visiblePtr);
            Marshal.FreeHGlobal(visiblePtr);

            int newLeft = wpfVisible.left - srcOffsetX;
            int newTop = wpfVisible.top - srcOffsetY;

            SetWindowPos(srcWindowHwnd, (IntPtr)0, newLeft, newTop, 0, 0, SetWindowPosFlags.SWP_NOSIZE);
        }

        private void Grid_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            SetForegroundWindow(srcWindowHwnd);
            DragMove();
        }

        private void SyncTitle()
        {
            TitleText.Text = Tool.GetWindowTitle(srcWindowHwnd);
        }

        private void MinButton_Click(object sender, RoutedEventArgs e)
        {
            if (IsIconic(srcWindowHwnd))
                ShowWindow(srcWindowHwnd, WindowShowStyle.SW_SHOW);
            else
                ShowWindow(srcWindowHwnd, WindowShowStyle.SW_MINIMIZE);

            // 不需要在这里手动改 WindowState，让上面的 WindowStatusChanged 去统一处理即可
            SyncStatus();
        }


        private void MaxWindowButton_Click(object sender, RoutedEventArgs e)
        {
            if (IsZoomed(srcWindowHwnd))
                ShowWindow(srcWindowHwnd, WindowShowStyle.SW_SHOWNORMAL);
            else
                ShowWindow(srcWindowHwnd, WindowShowStyle.SW_MAXIMIZE);
            SyncAddrFromApp();
            SyncStatus();
        }

        private unsafe void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            SendMessage(srcWindowHwnd, WindowMessage.WM_CLOSE, null, null);
        }
    }
}
