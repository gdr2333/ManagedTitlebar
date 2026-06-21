using System;
using System.Collections.Generic;
using System.Windows;
using static PInvoke.User32;

namespace SimpleGlass
{
    public partial class DumbWindow : Window
    {
        readonly Dictionary<IntPtr, Window> TitlebarWindows = new Dictionary<IntPtr, Window>();
        readonly WindowWatcher globalWatcher = new WindowWatcher((IntPtr)0);
        public DumbWindow()
        {
            WindowState = WindowState.Minimized;
            InitializeComponent();
            EnumWindows((w, a) =>
            {
                if (IsWindowVisible(w) && Tool.HasStandardTitleBar(w) && (Tool.GetTitleBarHeight(w) == GetSystemMetricsForDpi((int)SystemMetric.SM_CYCAPTION, GetDpiForWindow(w))))
                {
                    var tb = new TitlebarWindow(w, () => TitlebarWindows.Remove(w));
                    TitlebarWindows.Add(w, tb);
                    tb.Show();
                }
                return true;
            }, (IntPtr)0);
            globalWatcher.NewWindowCreated += (w) =>
            {
                if ((!TitlebarWindows.ContainsKey(w)) && IsWindowVisible(w) && Tool.HasStandardTitleBar(w) && (Tool.GetTitleBarHeight(w) == GetSystemMetricsForDpi((int)SystemMetric.SM_CYCAPTION, GetDpiForWindow(w))))
                {
                    var tb = new TitlebarWindow(w, () => TitlebarWindows.Remove(w));
                    TitlebarWindows.Add(w, tb);
                    tb.Show();
                }
            };
        }
    }
}
