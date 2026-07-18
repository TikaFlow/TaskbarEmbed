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

    // ─── 静态缓存（5s 过期，适应运行时变化） ───
    private static bool? _cachedIsLight;
    private static DateTime _lastLightFetch;
    private static bool? _cachedCenterAligned;
    private static DateTime _lastCenterFetch;
    private static int _cachedDpi = 96;
    private static DateTime _lastDpiFetch;
    private static int _cachedWidgetsWidth;
    private static DateTime _lastWidgetsFetch;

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

    public void SetPosition(IntPtr taskbarHandle, int left, int top, int w, int h, bool alignLeft = true)
    {
        IntPtr currentParent = GetParent(_form.Handle);
        IntPtr expectedParent = _strategy.GetExpectedParent(taskbarHandle);

        if (currentParent != expectedParent)
            AttachToTaskbar(taskbarHandle);

        _strategy.SetPosition(taskbarHandle, left, top, w, h, alignLeft);
    }

    public void RestoreTaskbar() => _strategy.Restore();

    // ========== 样式 ==========

    public void ApplyLayeredStyle(Color transparentKey, bool clickThrough)
    {
        _form.BackColor = transparentKey;

        // 先读取窗口样式（_form.Handle 强制创建句柄），确保 SetLayeredWindowAttributes 时句柄已存在
        int exStyle = (int)(long)GetWindowLongPtr(_form.Handle, GWL_EXSTYLE);
        if (clickThrough)
            exStyle |= WS_EX_TRANSPARENT;
        else
            exStyle &= ~WS_EX_TRANSPARENT;
        SetWindowLongPtr(_form.Handle, GWL_EXSTYLE, (IntPtr)exStyle);

        uint colorKey = (uint)(transparentKey.R | (transparentKey.G << 8) | (transparentKey.B << 16));
        if (!SetLayeredWindowAttributes(_form.Handle, colorKey, 0, LWA_COLORKEY))
            System.Diagnostics.Debug.WriteLine("[Win32] SetLayeredWindowAttributes 失败");

        _form.Invalidate();
    }

    public bool IsSystemLightTheme()
    {
        if (_lastLightFetch != default && (DateTime.Now - _lastLightFetch).TotalSeconds < 5)
            return _cachedIsLight ?? false;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            _cachedIsLight = key?.GetValue("SystemUsesLightTheme") is int i && i == 1;
        }
        catch { _cachedIsLight = false; }
        _lastLightFetch = DateTime.Now;
        return _cachedIsLight.Value;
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
        if (_lastCenterFetch != default && (DateTime.Now - _lastCenterFetch).TotalSeconds < 5)
            return _cachedCenterAligned ?? false;

        if (Environment.OSVersion.Version.Major < 10 || Environment.OSVersion.Version.Build < 22000)
            _cachedCenterAligned = false;
        else try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
            _cachedCenterAligned = (int)(key?.GetValue("TaskbarAl", 1) ?? 1) == 1;
        }
        catch { _cachedCenterAligned = false; }
        _lastCenterFetch = DateTime.Now;
        return _cachedCenterAligned.Value;
    }

    public static int GetTaskbarDpi()
    {
        if (_lastDpiFetch != default && (DateTime.Now - _lastDpiFetch).TotalSeconds < 5)
            return _cachedDpi;

        IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
        if (taskbar != IntPtr.Zero)
        {
            try { _cachedDpi = (int)GetDpiForWindow(taskbar); } catch { _cachedDpi = 96; }
        }
        _lastDpiFetch = DateTime.Now;
        return _cachedDpi;
    }

    public static int GetWidgetsWidth()
    {
        if (_lastWidgetsFetch != default && (DateTime.Now - _lastWidgetsFetch).TotalSeconds < 5)
            return _cachedWidgetsWidth;

        _cachedWidgetsWidth = 0;
        if (_isWin11)
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string pkg = Path.Combine(local, "Packages");
            bool hasWidgetPkg = false;
            try { hasWidgetPkg = Directory.GetDirectories(pkg, "MicrosoftWindows.Client.WebExperience*").Any(); } catch { }
            if (hasWidgetPkg)
            {
                using var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
                if (key?.GetValue("TaskbarDa") is int i && i != 0)
                    _cachedWidgetsWidth = 150 * GetTaskbarDpi() / 96;
            }
        }
        _lastWidgetsFetch = DateTime.Now;
        return _cachedWidgetsWidth;
    }

    public static void ActivateWindow(IntPtr handle) => SetForegroundWindow(handle);
    public static bool IsWindow(IntPtr hWnd) => NativeMethods.IsWindow(hWnd);
}