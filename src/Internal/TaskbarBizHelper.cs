namespace TaskbarEmbed.Internal;

/// <summary>
/// 任务栏业务助手——布局计算、位置定位、主题检测、菜单与交互
/// </summary>
internal class TaskbarBizHelper
{
    private readonly Form _form;
    private readonly TaskbarWinHelper _winHelper;
    private readonly TaskbarEmbedOptions _options;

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

    /// <summary>
    /// 当前是否允许靠左对齐（仅 Win11 + 任务栏居中方可用）
    /// </summary>
    public bool CanAlignLeft =>
        _winHelper.IsWin11 && TaskbarWinHelper.IsCenterAligned();

    public TaskbarBizHelper(Form form, TaskbarEmbedOptions options, TaskbarWinHelper winHelper)
    {
        _form = form;
        _options = options;
        _winHelper = winHelper;
    }

    // ========== 样式与主题 ==========

    public void CheckTheme(bool force = false)
    {
        bool isLight = _winHelper.IsSystemLightTheme();
        if (!force && isLight == _lastIsLightTheme) return;
        _lastIsLightTheme = isLight;

        // 自定义颜色 → 用最接近的纯色
        if (_options.Colors?.BackgroundHex != null)
        {
            try
            {
                var customColor = ColorTranslator.FromHtml(_options.Colors.BackgroundHex);
                _transparentKey = MakeOpaque(customColor);
            }
            catch
            {
                _transparentKey = Color.Black;
            }
        }
        else
        {
            // 自适应跟随系统：生成一个与任务栏背景相近的颜色作为透明键
            _transparentKey = isLight
                ? Color.FromArgb(210, 210, 211)
                : Color.FromArgb(40, 40, 41);
        }

        _winHelper.ApplyLayeredStyle(_transparentKey, _options.ClickThrough);
    }

    /// <summary>
    /// 将可能半透明的颜色转为纯色（防止 Alt+Tab 预览时的透明瑕疵）
    /// </summary>
    private static Color MakeOpaque(Color c) =>
        c.A < 255 ? Color.FromArgb(255, c.R, c.G, c.B) : c;

    // ========== 布局与定位 ==========

    public void FindHandles()
    {
        var handles = _winHelper.FindHandles(_options.TargetMonitor);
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
        _taskbarRect = _winHelper.GetTaskbarRect(_hTaskbar, _options.TargetMonitor);
        _taskbarHeight = Math.Max(24, _taskbarRect.Height);
    }

    public bool IsVertical() => _taskbarRect.Height > _taskbarRect.Width;

    public void UpdatePlacement(int panelWidth)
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
                    _options.ManualOffset, _options.AlignLeft && CanAlignLeft);
                return;
            }

            int bottomLimit = _taskbarRect.Bottom;
            if (_hTray != IntPtr.Zero && _winHelper.GetWindowRectWrapper(_hTray, out Rectangle trayRect))
            {
                if (trayRect.Top >= _taskbarRect.Top && trayRect.Bottom <= _taskbarRect.Bottom)
                    bottomLimit = trayRect.Top;
            }

            topScreen = bottomLimit - _form.Height - _options.ManualOffset - 6;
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
        int manualOffset = _options.ManualOffset;
        int leftModeTotalOffset = rawWidgetWidth + manualOffset;
        int sysRightAvoid = sysCentered ? 0 : rawWidgetWidth;
        int rightModeTotalOffset = sysRightAvoid + manualOffset;

        int timeWidth = _winHelper.IsWin11 ? 90 : 0;
        bool alignLeft = _options.AlignLeft && CanAlignLeft;

        topScreen = _taskbarRect.Top;

        if (alignLeft)
        {
            int startX = _taskbarRect.Left + 6;
            if (leftModeTotalOffset > 0) startX += leftModeTotalOffset;
            leftScreen = startX;
        }
        else
        {
            if (_winHelper.UsesInternalLayout)
            {
                _winHelper.SetPosition(_hTaskbar, 0, 0, panelWidth, _taskbarHeight,
                    _options.ManualOffset, _options.AlignLeft && CanAlignLeft);
                return;
            }

            if (isPrimary && _hTray != IntPtr.Zero && _winHelper.GetWindowRectWrapper(_hTray, out Rectangle tray))
            {
                leftScreen = tray.Left - panelWidth - 6 - rightModeTotalOffset;
            }
            else
            {
                leftScreen = _taskbarRect.Right - panelWidth - 10 - rightModeTotalOffset - timeWidth;
            }
        }

        _winHelper.SetPosition(_hTaskbar, leftScreen, topScreen, panelWidth, _taskbarHeight);
    }

    public void BuildVerticalLayout(List<RenderedItem> items)
    {
        int w = _taskbarRect.Width;
        if (w < 20) w = 60;

        int fontSize = _options.Font?.Size is { } fs ? (int)(fs * 1.5f + 6) : 20;
        int itemHeight = Math.Max(20, fontSize);

        int inner = _options.Font?.InnerSpacing ?? 6;
        int margin = Math.Max(0, inner / 2);
        int contentWidth = w - margin * 2;

        int vPad = _options.Font?.VerticalPadding ?? 4;
        int y = 0;
        foreach (var item in items)
        {
            item.Bounds = new Rectangle(margin, y, contentWidth, itemHeight);
            y += itemHeight + vPad;
        }

        _form.Width = w;
        _form.Height = y;
    }
}