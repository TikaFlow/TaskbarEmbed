namespace TaskbarEmbed;

/// <summary>
/// 任务栏嵌入窗口——每个 target（显示器）对应一个实例
/// 属性/事件直接操作，生命周期通过 TaskbarManager 统一管理
/// </summary>
public class TaskbarEmbedder
{
    internal readonly Internal.TaskbarForm _form;
    internal readonly TaskbarEmbedOptions _options;
    internal bool _disposed;

    // 事件转发
    internal EventHandler? _rightClicked;
    internal EventHandler? _clicked;
    internal EventHandler? _doubleClicked;
    internal EventHandler<bool>? _hoverChanged;

    internal TaskbarEmbedder(
        Func<List<TaskbarItem>> dataSource,
        TaskbarEmbedOptions options,
        string target)
    {
        _options = options;

        // 构造时应用 LargeMode 字体配置
        if (_options.LargeMode)
        {
            _options.Font ??= new TaskbarFontConfig();
            _options.Font.Size = 10;
            _options.Font.Bold = true;
            _options.Font.VerticalPadding = 3;
        }

        _options.TargetMonitor = target;
        Target = string.IsNullOrEmpty(target) ? "(primary)" : target;

        _form = new Internal.TaskbarForm(dataSource, options);

        // 事件转发
        _form.RightClicked += (s, e) => _rightClicked?.Invoke(s, e);
        _form.Clicked += (s, e) => _clicked?.Invoke(s, e);
        _form.DoubleClicked += (s, e) => _doubleClicked?.Invoke(s, e);
        _form.HoverChanged += (s, e) => _hoverChanged?.Invoke(s, e);

        _form.Show();
    }

    // ────────────── 属性 ──────────────

    /// <summary>显示器设备名</summary>
    public string Target { get; }

    /// <summary>是否已嵌入到任务栏</summary>
    public bool IsEmbedded => !_disposed && !_form.IsDisposed;

    /// <summary>嵌入窗体的窗口句柄（用于弹窗等场景）</summary>
    public IntPtr WindowHandle => _form?.IsDisposed == false ? _form.Handle : IntPtr.Zero;

    /// <summary>是否靠左对齐（Win11 有效；Win10 强制 false）</summary>
    public bool AlignLeft
    {
        get => _options.AlignLeft;
        set
        {
            if (!TaskbarManager.IsWin11) return;
            _options.AlignLeft = value;
            try { _form.AlignLeft = value; } catch { }
        }
    }

    /// <summary>是否启用鼠标穿透</summary>
    public bool ClickThrough
    {
        get => _options.ClickThrough;
        set
        {
            _options.ClickThrough = value;
            if (IsEmbedded) _form.SetClickThrough(value);
        }
    }

    /// <summary>显示模式（单行/双行）</summary>
    public TaskbarDisplayMode DisplayMode => _options.DisplayMode;

    /// <summary>是否启用大字模式（字号 10 + 加粗）</summary>
    public bool LargeMode
    {
        get => _options.LargeMode;
        set
        {
            if (_options.LargeMode == value) return;
            _options.LargeMode = value;
            _options.Font ??= new TaskbarFontConfig();
            if (value)
            {
                _options.Font.Size = 10;
                _options.Font.Bold = true;
                _options.Font.VerticalPadding = 3;
            }
            else
            {
                _options.Font.Size = 9;
                _options.Font.Bold = false;
                _options.Font.VerticalPadding = 4;
            }
            if (IsEmbedded) _form.ApplyLargeMode();
        }
    }

    /// <summary>是否启用紧凑模式</summary>
    public bool CompactMode
    {
        get => _options.CompactMode;
        set
        {
            if (_options.CompactMode == value) return;
            _options.CompactMode = value;
            if (IsEmbedded) _form.ForceTick();
        }
    }

    // ────────────── 事件 ──────────────

    /// <summary>右键点击事件</summary>
    public event EventHandler? RightClicked
    {
        add => _rightClicked += value;
        remove => _rightClicked -= value;
    }

    /// <summary>双击事件</summary>
    public event EventHandler? DoubleClicked
    {
        add => _doubleClicked += value;
        remove => _doubleClicked -= value;
    }

    /// <summary>单击事件</summary>
    public event EventHandler? Clicked
    {
        add => _clicked += value;
        remove => _clicked -= value;
    }

    /// <summary>悬停状态变化事件</summary>
    public event EventHandler<bool>? HoverChanged
    {
        add => _hoverChanged += value;
        remove => _hoverChanged -= value;
    }
}