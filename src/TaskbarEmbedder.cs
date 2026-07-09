namespace TaskbarEmbed;

/// <summary>
/// 任务栏嵌入器——全局唯一，一个进程只能有一个嵌入窗口
/// 同名进程间通过命名 Mutex 互斥（第二个创建者会得到已占用的错误）
/// </summary>
/// <example>
/// <code>
/// // 创建（仅需数据源回调，无需接口）
/// var embed = TaskbarEmbedder.Create(
///     dataSource: () => new List&lt;TaskbarItem&gt;
///     {
///         new() { Label = "CPU", Value = "45%" },
///         new() { Label = "MEM", Value = "62%" },
///     },
///     tooltipSource: () => GetTooltipGroups()
/// );
///
/// // 控制
/// embed.ClickThrough = true;
/// embed.AlignLeft = true;   // Win11 有效，Win10 自动 false
///
/// // 事件
/// embed.BuildContextMenu += (s, e) => { e.Items.Add(...); };
/// embed.DoubleClicked += (_, _) => Process.Start("taskmgr");
///
/// // 释放
/// embed.Dispose();  // 恢复任务栏 + 释放互斥锁
/// </code>
/// </example>
public class TaskbarEmbedder : IDisposable
{
    private const string MUTEX_NAME = "Global\\TaskbarEmbed_InstanceLock";

    // per-process 单例
    private static TaskbarEmbedder? _instance;
    private static readonly object _staticLock = new();

    private readonly Internal.TaskbarForm _form;
    private readonly TaskbarEmbedOptions _options;
    private readonly Mutex? _instanceMutex;
    private bool _disposed;

    // 事件转发
    private EventHandler<TaskbarMenuEventArgs>? _buildContextMenu;
    private EventHandler? _clicked;
    private EventHandler? _doubleClicked;

    // ────────────── 静态工厂 ──────────────

    /// <summary>
    /// 创建任务栏嵌入器（全局唯一）
    /// </summary>
    /// <param name="dataSource">数据源回调（每秒调用一次），返回要在任务栏中显示的项</param>
    /// <param name="options">配置（null = 默认值）</param>
    /// <param name="tooltipSource">悬浮浮窗数据源回调（null = 不显示浮窗）</param>
    /// <returns>TaskbarEmbedder 实例</returns>
    /// <exception cref="InvalidOperationException">窗口已被其他进程占用时抛出</exception>
    public static TaskbarEmbedder Create(
        Func<List<TaskbarItem>> dataSource,
        TaskbarEmbedOptions? options = null,
        Func<List<TooltipGroup>?>? tooltipSource = null)
    {
        ArgumentNullException.ThrowIfNull(dataSource);

        lock (_staticLock)
        {
            // 同一进程已有实例 → 返回已有的
            if (_instance is { _disposed: false })
                return _instance;

            // 跨进程互斥：尝试获取系统级互斥锁
            Mutex? mutex = TryAcquireMutex()
                ?? throw new InvalidOperationException(
                    "任务栏嵌入已被其他进程占用。同一系统上只允许一个进程嵌入任务栏。");

            options ??= new TaskbarEmbedOptions();
            if (!IsWin11)
                options.AlignLeft = false;

            var embedder = new TaskbarEmbedder(dataSource, tooltipSource, options, mutex);
            _instance = embedder;
            return embedder;
        }
    }

    /// <summary>是否为 Windows 11</summary>
    public static bool IsWin11 =>
        Environment.OSVersion.Version.Major == 10 &&
        Environment.OSVersion.Version.Build >= 22000;

    // ────────────── 属性 ──────────────

    /// <summary>是否已嵌入到任务栏</summary>
    public bool IsEmbedded => !_disposed && !_form.IsDisposed;

    /// <summary>
    /// 是否靠左对齐
    /// Win11 任务栏居中方可用；Win10 强制 false
    /// </summary>
    public bool AlignLeft
    {
        get => _options.AlignLeft;
        set
        {
            if (!IsWin11) return;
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

    /// <summary>是否启用悬浮浮窗</summary>
    public bool TooltipEnabled
    {
        get => _options.TooltipEnabled;
        set
        {
            _options.TooltipEnabled = value;
            if (IsEmbedded) _form.SetTooltipEnabled(value);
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

    /// <summary>
    /// 是否启用紧凑模式（false = 整齐：奇偶分列+列宽对齐；true = 紧凑：按内容平衡两行宽度）
    /// </summary>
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

    /// <summary>右键菜单事件——订阅以添加自定义菜单项</summary>
    public event EventHandler<TaskbarMenuEventArgs>? BuildContextMenu
    {
        add => _buildContextMenu += value;
        remove => _buildContextMenu -= value;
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

    // ────────────── 构造 ──────────────

    private TaskbarEmbedder(
        Func<List<TaskbarItem>> dataSource,
        Func<List<TooltipGroup>?>? tooltipSource,
        TaskbarEmbedOptions options,
        Mutex? instanceMutex)
    {
        _options = options;
        _instanceMutex = instanceMutex;

        // 构造时应用 LargeMode 字体配置（属性 setter 也能做，但构造时不会触发）
        if (_options.LargeMode)
        {
            _options.Font ??= new TaskbarFontConfig();
            _options.Font.Size = 10;
            _options.Font.Bold = true;
            _options.Font.VerticalPadding = 3;
        }

        _form = new Internal.TaskbarForm(dataSource, tooltipSource, options);

        // 事件转发
        _form.BuildContextMenu += (s, e) => _buildContextMenu?.Invoke(s, e);
        _form.Clicked += (s, e) => _clicked?.Invoke(s, e);
        _form.DoubleClicked += (s, e) => _doubleClicked?.Invoke(s, e);

        _form.Show();

        // 注册进程退出清理
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Dispose();
    }

    // ────────────── 方法 ──────────────

    /// <summary>显示窗口（仅在调用 Hide 后需要重新显示时使用）</summary>
    public void Show()
    {
        if (IsEmbedded) _form.Show();
    }

    /// <summary>隐藏窗口（不从任务栏分离）</summary>
    public void Hide()
    {
        if (IsEmbedded) _form.Hide();
    }

    /// <summary>强制刷新内容（立即获取新数据并重绘，不等定时器）</summary>
    public void ForceRefresh()
    {
        if (IsEmbedded)
        {
            _form!.ForceTick();
            _form.Invalidate();
        }
    }

    /// <summary>释放资源，恢复任务栏，释放互斥锁</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        lock (_staticLock)
        {
            if (ReferenceEquals(_instance, this))
                _instance = null;
        }

        _form?.Dispose();
        _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();
    }

    // ────────────── 辅助 ──────────────

    private static Mutex? TryAcquireMutex()
    {
        try
        {
            var mutex = new Mutex(false, MUTEX_NAME);
            if (mutex.WaitOne(0, false))
                return mutex;

            // 已被其他进程占用
            mutex.Dispose();
            return null;
        }
        catch (AbandonedMutexException)
        {
            // 前一个持有者崩溃，我们接替
            return new Mutex(false, MUTEX_NAME);
        }
        catch (UnauthorizedAccessException)
        {
            // 权限不足（如终端服务限制），允许继续但不加锁
            return new Mutex(false, MUTEX_NAME);
        }
    }
}