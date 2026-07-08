using Microsoft.Win32;
using static TaskbarEmbed.Internal.NativeMethods;

namespace TaskbarEmbed.Internal;

/// <summary>
/// 任务栏窗口底层助手——统一入口，根据系统版本委托给具体策略处理挂载和布局
/// </summary>
internal class TaskbarWinHelper
{
    private static readonly bool _isWin11 =
        Environment.OSVersion.Version.Major == 10 && Environment.OSVersion.Version.Build >= 22000;

    private readonly Form _form;
    private readonly ITaskbarStrategy _strategy;
    private Rectangle _lastWindowRect;
    private Rectangle _cachedResult;
    private bool _isCacheValid;

    public bool UsesInternalLayout => _strategy.HasInternalLayout;
    public bool IsWin11 => _isWin11;

    public TaskbarWinHelper(Form form)
    {
        _form = form;
        _strategy = _isWin11
            ? new TaskbarStrategyWin11(form)
            : new TaskbarStrategyWin10(form);
    }

    // ========== 挂载 ==========

    public void AttachToTaskbar(IntPtr taskbarHandle) => _strategy.Attach(taskbarHandle);

    public void SetPosition(IntPtr taskbarHandle, int left, int top, int w, int h, int manualOffset = 0, bool alignLeft = true)
    {
        IntPtr currentParent = GetParent(_form.Handle);
        IntPtr expectedParent = _strategy.GetExpectedParent(taskbarHandle);

        if (currentParent != expectedParent)
            AttachToTaskbar(taskbarHandle);

        _strategy.SetPosition(taskbarHandle, left, top, w, h, manualOffset, alignLeft);
    }

    public void RestoreTaskbar() => _strategy.Restore();

    // ========== 样式 ==========

    public void ApplyLayeredStyle(Color transparentKey, bool clickThrough)
    {
        _form.BackColor = transparentKey;

        if (_form.IsHandleCreated)
        {
            uint colorKey = (uint)(transparentKey.R | (transparentKey.G << 8) | (transparentKey.B << 16));
            SetLayeredWindowAttributes(_form.Handle, colorKey, 0, LWA_COLORKEY);
        }

        int exStyle = GetWindowLong(_form.Handle, GWL_EXSTYLE);
        if (clickThrough)
            exStyle |= WS_EX_TRANSPARENT;
        else
            exStyle &= ~WS_EX_TRANSPARENT;
        SetWindowLong(_form.Handle, GWL_EXSTYLE, exStyle);

        _form.Invalidate();
    }

    public bool IsSystemLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key != null && key.GetValue("SystemUsesLightTheme") is int i)
                return i == 1;
        }
        catch { }
        return false;
    }

    // ========== 句柄查找 ==========

    public (IntPtr hTaskbar, IntPtr hTray) FindHandles(string? targetDevice)
    {
        Screen target = string.IsNullOrEmpty(targetDevice)
            ? Screen.PrimaryScreen!
            : Screen.AllScreens.FirstOrDefault(s => s.DeviceName == targetDevice) ?? Screen.PrimaryScreen!;

        if (target.Primary)
        {
            IntPtr hTaskbar = FindWindow("Shell_TrayWnd", null);
            IntPtr hTray = FindWindowEx(hTaskbar, IntPtr.Zero, "TrayNotifyWnd", null);
            return (hTaskbar, hTray);
        }
        else
        {
            return (FindSecondaryTaskbar(target), IntPtr.Zero);
        }
    }

    private IntPtr FindSecondaryTaskbar(Screen screen)
    {
        IntPtr hWnd = IntPtr.Zero;
        while ((hWnd = FindWindowEx(IntPtr.Zero, hWnd, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
        {
            GetWindowRect(hWnd, out RECT rect);
            Rectangle r = Rectangle.FromLTRB(rect.left, rect.top, rect.right, rect.bottom);
            if (screen.Bounds.Contains(r.Location) || screen.Bounds.IntersectsWith(r))
                return hWnd;
        }
        return FindWindow("Shell_TrayWnd", null);
    }

    // ========== 任务栏区域 ==========

    public Rectangle GetTaskbarRect(IntPtr hTaskbar, string? targetDevice)
    {
        if (hTaskbar == IntPtr.Zero) return Rectangle.Empty;

        if (!GetWindowRect(hTaskbar, out RECT r)) return Rectangle.Empty;
        var rectPhys = Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom);

        if (_isCacheValid && rectPhys == _lastWindowRect) return _cachedResult;

        Rectangle finalRect = rectPhys;

        try
        {
            Screen? screen = null;
            if (!string.IsNullOrEmpty(targetDevice))
                screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == targetDevice);
            screen ??= Screen.FromHandle(hTaskbar);

            if (screen != null)
            {
                Rectangle workArea = screen.WorkingArea;
                Rectangle screenBounds = screen.Bounds;
                int reservedBottom = screenBounds.Bottom - workArea.Bottom;

                if (reservedBottom > 2)
                {
                    finalRect = new Rectangle(rectPhys.Left, workArea.Bottom, rectPhys.Width, reservedBottom);
                }
                else if (_isWin11)
                {
                    bool isVertical = rectPhys.Height > rectPhys.Width;
                    if (!isVertical)
                    {
                        int dpi = GetTaskbarDpi();
                        int standardHeight = (int)Math.Round(48.0 * dpi / 96.0);
                        if (rectPhys.Height > standardHeight * 0.8)
                        {
                            finalRect = new Rectangle(rectPhys.Left, rectPhys.Bottom - standardHeight,
                                rectPhys.Width, standardHeight);
                        }
                    }
                }
            }
        }
        catch { }

        _lastWindowRect = rectPhys;
        _cachedResult = finalRect;
        _isCacheValid = true;
        return _cachedResult;
    }

    // ========== 工具方法 ==========

    public bool GetWindowRectWrapper(IntPtr hWnd, out Rectangle rect)
    {
        if (GetWindowRect(hWnd, out RECT r))
        {
            rect = Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom);
            return true;
        }
        rect = Rectangle.Empty;
        return false;
    }

    public static bool IsCenterAligned()
    {
        if (Environment.OSVersion.Version.Major < 10 || Environment.OSVersion.Version.Build < 22000)
            return false;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
            return (int)(key?.GetValue("TaskbarAl", 1) ?? 1) == 1;
        }
        catch { return false; }
    }

    public static int GetTaskbarDpi()
    {
        IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
        if (taskbar != IntPtr.Zero)
        {
            try { return (int)GetDpiForWindow(taskbar); } catch { }
        }
        return 96;
    }

    public static int GetWidgetsWidth()
    {
        int dpi = GetTaskbarDpi();
        if (_isWin11)
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string pkg = Path.Combine(local, "Packages");
            bool hasWidgetPkg = false;
            try { hasWidgetPkg = Directory.GetDirectories(pkg, "MicrosoftWindows.Client.WebExperience*").Any(); } catch { }
            if (!hasWidgetPkg) return 0;

            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
            if (key == null) return 0;
            if (key.GetValue("TaskbarDa") is int i && i != 0)
                return 150 * dpi / 96;
        }
        return 0;
    }

    public static void ActivateWindow(IntPtr handle) => SetForegroundWindow(handle);
    public static bool IsWindow(IntPtr hWnd) => NativeMethods.IsWindow(hWnd);
    public static void ApplyChildWindowStyle(IntPtr hWnd)
    {
        int style = GetWindowLong(hWnd, GWL_STYLE);
        style &= (int)~0x80000000;
        style |= WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS;
        SetWindowLong(hWnd, GWL_STYLE, style);
    }
}