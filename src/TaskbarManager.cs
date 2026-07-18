namespace TaskbarEmbed;

/// <summary>
/// 任务栏管理器——统一管理多个目标（显示器）的嵌入窗口
/// 每个 target 进程内单例，同一 target 重复调用 Create 返回已有实例
/// Win10 跨进程通过命名 Mutex 互斥；Win11 允许多进程共存
/// </summary>
/// <example>
/// <code>
/// var mgr = TaskbarManager.GetOrCreate();
///
/// // 每个显示器创建（重复调用同一 target 返回同一实例）
/// var primary = mgr.Create(null, () => cpuItems);
/// var monitor2 = mgr.Create(@"\\.\DISPLAY2", () => gpuItems);
///
/// primary.AlignLeft = true;
///
/// primary.Dispose();
/// mgr.DisposeAll();
/// </code>
/// </example>
public class TaskbarManager : IDisposable
{
    private const string MUTEX_NAME = "Global\\TaskbarEmbed_InstanceLock";

    private static TaskbarManager? _instance;
    private static readonly object _staticLock = new();

    // 全局默认样式（内置默认 → 最后 SetDefaultStyle 覆盖）
    private static TaskbarStyle? _defaultStyle;

    private static readonly TaskbarStyle _builtinDefaults = new()
    {
        LabelColor = "auto",
        ValueColor = "auto",
        ItemSpacing = 6,
        InnerSpacing = 6,
    };

    /// <summary>设置全局默认样式——仅对未来 Create() 调用生效</summary>
    public static void SetDefaultStyle(TaskbarStyle style)
    {
        _defaultStyle = MergeStyle(style);
    }

    /// <summary>将 overlay 合并到内置硬编码默认，返回全量样式（所有字段均非 null，继承链止于此处）</summary>
    private static TaskbarStyle MergeStyle(TaskbarStyle? overlay)
    {
        var b = _builtinDefaults;
        return new TaskbarStyle
        {
            LabelColor = overlay?.LabelColor ?? b.LabelColor,
            ValueColor = overlay?.ValueColor ?? b.ValueColor,
            ItemSpacing = overlay?.ItemSpacing ?? b.ItemSpacing,
            InnerSpacing = overlay?.InnerSpacing ?? b.InnerSpacing,
        };
    }

    private readonly Dictionary<string, TaskbarEmbedder> _embeds = new(StringComparer.OrdinalIgnoreCase);
    private readonly Mutex? _instanceMutex;
    private bool _disposed;

    // ────────────── 单例工厂 ──────────────

    /// <summary>获取或创建管理器单例</summary>
    public static TaskbarManager GetOrCreate()
    {
        lock (_staticLock)
        {
            if (_instance is { _disposed: false })
                return _instance;

            Mutex? mutex = null;
            if (!IsWin11)
            {
                mutex = TryAcquireMutex()
                    ?? throw new InvalidOperationException(
                        "任务栏嵌入已被其他进程占用。Win10 下同一系统只允许一个进程嵌入任务栏。");
            }

            _instance = new TaskbarManager(mutex);
            return _instance;
        }
    }

    /// <summary>是否为 Windows 11</summary>
    public static bool IsWin11 =>
        Environment.OSVersion.Version.Major == 10 &&
        Environment.OSVersion.Version.Build >= 22000;

    private TaskbarManager(Mutex? instanceMutex)
    {
        _instanceMutex = instanceMutex;
    }

    // ────────────── 嵌入管理 ──────────────

    /// <summary>
    /// 创建或获取指定 target 的嵌入窗口
    /// </summary>
    /// <param name="target">显示器设备名（null 或空 = 主显示器）</param>
    /// <param name="dataSource">数据源回调</param>
    /// <param name="options">可选配置（null = 全部用内建默认）</param>
    /// <param name="style">可选样式覆盖（合并到当前 DefaultStyle 后作为 embed 初始样式）</param>
    /// <returns>TaskbarEmbedder 实例（同一 target 返回同一实例）</returns>
    public TaskbarEmbedder Create(
        string? target,
        Func<List<TaskbarItem>> dataSource,
        TaskbarEmbedOptions? options = null,
        TaskbarStyle? style = null)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        ObjectDisposedException.ThrowIf(_disposed, this);

        string key = ResolveTarget(target);
        options ??= new TaskbarEmbedOptions();

        // 创建内部副本，不修改调用者的 options 对象（Win10 约束由内部处理）
        var resolvedOptions = new TaskbarEmbedOptions
        {
            DisplayMode = options.DisplayMode,
            RefreshRate = options.RefreshRate,
            ClickThrough = options.ClickThrough,
            AlignLeft = IsWin11 && options.AlignLeft,
            LargeMode = options.LargeMode,
            CompactMode = options.CompactMode,
        };

        // 合并样式：DefaultStyle 上覆盖 per-embed style
        var baseStyle = _defaultStyle ?? MergeStyle(null);
        var resolvedStyle = new TaskbarStyle
        {
            LabelColor = style?.LabelColor ?? baseStyle.LabelColor,
            ValueColor = style?.ValueColor ?? baseStyle.ValueColor,
            ItemSpacing = style?.ItemSpacing ?? baseStyle.ItemSpacing,
            InnerSpacing = style?.InnerSpacing ?? baseStyle.InnerSpacing,
        };

        lock (_embeds)
        {
            if (_embeds.TryGetValue(key, out var existing))
            {
                if (!existing._disposed)
                    return existing;

                _embeds.Remove(key);
            }

            var embedder = new TaskbarEmbedder(dataSource, resolvedOptions, resolvedStyle, key, this);
            _embeds[key] = embedder;
            return embedder;
        }
    }

    /// <summary>获取指定 target 的嵌入窗口（不存在返回 null）</summary>
    public TaskbarEmbedder? Get(string target)
    {
        lock (_embeds)
        {
            return _embeds.TryGetValue(target, out var embed) && !embed._disposed ? embed : null;
        }
    }

    /// <summary>释放所有嵌入窗口</summary>
    public void DisposeAll()
    {
        if (_disposed) return;

        List<TaskbarEmbedder> all;
        lock (_embeds)
        {
            all = [.. _embeds.Values];
            _embeds.Clear();
        }

        foreach (var embed in all)
        {
            embed._disposed = true;
            embed._form.Dispose();
        }
    }

    /// <summary>释放管理器及所有资源</summary>
    public void Dispose()
    {
        if (_disposed) return;

        // 先 DisposeAll 再置空 _instance + _disposed，防止并发 GetOrCreate 创建新实例
        DisposeAll();

        lock (_staticLock)
        {
            if (ReferenceEquals(_instance, this))
                _instance = null;
        }

        _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();

        _disposed = true;
    }

    // ────────────── 内部 ──────────────

    /// <summary>从管理器字典中移除已释放的 embed</summary>
    internal void Unregister(string resolvedKey, TaskbarEmbedder embed)
    {
        lock (_embeds)
        {
            if (_embeds.TryGetValue(resolvedKey, out var existing) && existing == embed)
                _embeds.Remove(resolvedKey);
        }
    }

    private static string ResolveTarget(string? target)
    {
        if (!string.IsNullOrEmpty(target))
            return target;
        return Screen.PrimaryScreen?.DeviceName ?? "DISPLAY1";
    }

    private static Mutex? TryAcquireMutex()
    {
        Mutex? mutex = null;
        try
        {
            mutex = new Mutex(false, MUTEX_NAME);
            if (mutex.WaitOne(0, false))
                return mutex;

            mutex.Dispose();
            return null;
        }
        catch (AbandonedMutexException)
        {
            // WaitOne 在 abandoned 时已 acquire 原始 mutex，直接返回
            if (mutex != null)
                return mutex;
            return new Mutex(false, MUTEX_NAME);
        }
        catch (UnauthorizedAccessException)
        {
            // 无权限打开全局互斥体，放弃跨进程互斥
            return null;
        }
    }
}
