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
/// primary.Clicked += (_, _) => Console.WriteLine("单击");
/// primary.AlignLeft = true;
///
/// mgr.Dispose(monitor2);
/// mgr.DisposeAll();
/// </code>
/// </example>
public class TaskbarManager : IDisposable
{
    private const string MUTEX_NAME = "Global\\TaskbarEmbed_InstanceLock";

    private static TaskbarManager? _instance;
    private static readonly object _staticLock = new();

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
    /// <param name="options">可选配置</param>
    /// <returns>TaskbarEmbedder 实例（同一 target 返回同一实例）</returns>
    public TaskbarEmbedder Create(
        string? target,
        Func<List<TaskbarItem>> dataSource,
        TaskbarEmbedOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        ObjectDisposedException.ThrowIf(_disposed, this);

        string key = ResolveTarget(target);
        options ??= new TaskbarEmbedOptions();

        if (!IsWin11)
            options.AlignLeft = false;

        lock (_embeds)
        {
            if (_embeds.TryGetValue(key, out var existing))
            {
                if (!existing._disposed)
                    return existing;

                _embeds.Remove(key);
            }

            var embedder = new TaskbarEmbedder(dataSource, options, key);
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

    /// <summary>显示嵌入窗口</summary>
    public void Show(TaskbarEmbedder embed)
    {
        if (embed._disposed) return;
        embed._form.Show();
    }

    /// <summary>隐藏嵌入窗口</summary>
    public void Hide(TaskbarEmbedder embed)
    {
        if (embed._disposed) return;
        embed._form.Hide();
    }

    /// <summary>强制刷新嵌入窗口</summary>
    public void ForceRefresh(TaskbarEmbedder embed)
    {
        if (embed._disposed) return;
        embed._form.ForceTick();
        embed._form.Invalidate();
    }

    /// <summary>释放指定嵌入窗口</summary>
    public void Dispose(TaskbarEmbedder embed)
    {
        if (embed._disposed) return;
        embed._disposed = true;

        lock (_embeds)
        {
            _embeds.Remove(embed.Target);
        }

        embed._form.Dispose();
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
        _disposed = true;

        lock (_staticLock)
        {
            if (ReferenceEquals(_instance, this))
                _instance = null;
        }

        DisposeAll();
        _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();
    }

    // ────────────── 辅助 ──────────────

    private static string ResolveTarget(string? target)
    {
        if (!string.IsNullOrEmpty(target))
            return target;
        return Screen.PrimaryScreen?.DeviceName ?? "DISPLAY1";
    }

    private static Mutex? TryAcquireMutex()
    {
        try
        {
            var mutex = new Mutex(false, MUTEX_NAME);
            if (mutex.WaitOne(0, false))
                return mutex;

            mutex.Dispose();
            return null;
        }
        catch (AbandonedMutexException)
        {
            return new Mutex(false, MUTEX_NAME);
        }
        catch (UnauthorizedAccessException)
        {
            return new Mutex(false, MUTEX_NAME);
        }
    }
}