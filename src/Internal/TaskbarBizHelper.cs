namespace TaskbarEmbed.Internal;

/// <summary>
/// 任务栏业务助手——布局计算、位置定位、主题检测、菜单与交互
/// </summary>
internal class TaskbarBizHelper
{
    private readonly Form _form;
    private readonly TaskbarWinHelper _winHelper;

    private readonly string _targetDevice;
    private Rectangle _taskbarRect = Rectangle.Empty;
    private int _taskbarHeight = 32;
    private IntPtr _hTaskbar = IntPtr.Zero;
    private IntPtr _hTray = IntPtr.Zero;

    // 样式状态
    private bool _lastIsLightTheme;
    private Color _transparentKey = Color.Black;

    public int Height => _taskbarHeight;
    public Rectangle Rect => _taskbarRect;
    public IntPtr HandleTaskbar => _hTaskbar;
    public Color TransparentKey => _transparentKey;
    public bool LastIsLightTheme => _lastIsLightTheme;

    /// <summary>鼠标穿透状态（由外部设置后 CheckTheme 使用）</summary>
    public bool ClickThrough { get; set; }

    /// <summary>
    /// 当前是否允许靠左对齐（仅 Win11 + 任务栏居中方可用）
    /// </summary>
    public bool CanAlignLeft =>
        _winHelper.IsWin11 && TaskbarWinHelper.IsCenterAligned();

    public TaskbarBizHelper(Form form, TaskbarWinHelper winHelper, string targetDevice)
    {
        _form = form;
        _winHelper = winHelper;
        _targetDevice = targetDevice;
    }

    // ========== 样式与主题 ==========

    public void CheckTheme(bool force = false)
    {
        bool isLight = _winHelper.IsSystemLightTheme();
        if (!force && isLight == _lastIsLightTheme) return;
        _lastIsLightTheme = isLight;

        // 背景色始终自动跟随系统主题
        _transparentKey = isLight
            ? Color.FromArgb(210, 210, 211)
            : Color.FromArgb(40, 40, 41);

        _winHelper.ApplyLayeredStyle(_transparentKey, ClickThrough);
    }

    // ========== 布局与定位 ==========

    public void FindHandles()
    {
        var handles = _winHelper.FindHandles(_targetDevice);
        _hTaskbar = handles.hTaskbar;
        _hTray = handles.hTray;
    }

    public bool IsTaskbarValid()
    {
        if (_hTaskbar == IntPtr.Zero) return false;
        return TaskbarWinHelper.IsWindow(_hTaskbar);
    }

    public void AttachToTaskbar()
    {
        if (_hTaskbar == IntPtr.Zero) FindHandles();
        if (_hTaskbar == IntPtr.Zero) return;
        _winHelper.AttachToTaskbar(_hTaskbar);
    }

    public void UpdateTaskbarRect()
    {
        _taskbarRect = _winHelper.GetTaskbarRect(_hTaskbar, _targetDevice);
        _taskbarHeight = Math.Max(24, _taskbarRect.Height);
    }

    public bool IsVertical() => _taskbarRect.Height > _taskbarRect.Width;

    public void UpdatePlacement(int panelWidth, bool alignLeft)
    {
        if (_hTaskbar == IntPtr.Zero) return;

        int leftScreen = _taskbarRect.Left;
        int topScreen;

        if (IsVertical())
        {
            // 垂直任务栏
            if (_winHelper.UsesInternalLayout)
            {
                _winHelper.SetPosition(_hTaskbar, 0, 0, _taskbarRect.Width, _form.Height,
                    0, alignLeft && CanAlignLeft);
                return;
            }

            int bottomLimit = _taskbarRect.Bottom;
            if (_hTray != IntPtr.Zero && _winHelper.GetWindowRectWrapper(_hTray, out Rectangle trayRect))
            {
                if (trayRect.Top >= _taskbarRect.Top && trayRect.Bottom <= _taskbarRect.Bottom)
                    bottomLimit = trayRect.Top;
            }

            topScreen = bottomLimit - _form.Height;  // ManualOffset removed (0)
            if (topScreen < _taskbarRect.Top) topScreen = _taskbarRect.Top;

            _winHelper.SetPosition(_hTaskbar, leftScreen, topScreen, _taskbarRect.Width, _form.Height);
            return;
        }

        // 水平任务栏
        Screen currentScreen = Screen.FromRectangle(_taskbarRect);
        currentScreen ??= Screen.PrimaryScreen!;
        bool sysCentered = TaskbarWinHelper.IsCenterAligned();
        bool isPrimary = currentScreen.Primary;

        int rawWidgetWidth = TaskbarWinHelper.GetWidgetsWidth();
        int leftModeTotalOffset = rawWidgetWidth;                     // ManualOffset 移除
        int sysRightAvoid = sysCentered ? 0 : rawWidgetWidth;
        int rightModeTotalOffset = sysRightAvoid;                     // ManualOffset 移除

        int timeWidth = _winHelper.IsWin11 ? 90 : 0;

        topScreen = _taskbarRect.Top;

        if (alignLeft && CanAlignLeft)
        {
            int startX = _taskbarRect.Left;
            if (leftModeTotalOffset > 0) startX += leftModeTotalOffset;
            leftScreen = startX;
        }
        else
        {
            if (_winHelper.UsesInternalLayout)
            {
                _winHelper.SetPosition(_hTaskbar, 0, 0, panelWidth, _taskbarHeight,
                    0, alignLeft && CanAlignLeft);
                return;
            }

            if (isPrimary && _hTray != IntPtr.Zero && _winHelper.GetWindowRectWrapper(_hTray, out Rectangle tray))
            {
                leftScreen = tray.Left - panelWidth - rightModeTotalOffset;
            }
            else
            {
                leftScreen = _taskbarRect.Right - panelWidth - rightModeTotalOffset - timeWidth;
            }
        }

        _winHelper.SetPosition(_hTaskbar, leftScreen, topScreen, panelWidth, _taskbarHeight);
    }
}
