namespace TaskbarEmbed;

/// <summary>
/// 任务栏中显示的一个数据项：标签 + 数值 + 可自定义颜色
/// </summary>
public class TaskbarItem
{
    /// <summary>标签文字（左侧显示）</summary>
    public string? Label { get; set; }

    /// <summary>数值文字（右侧显示）</summary>
    public string? Value { get; set; }

    /// <summary>
    /// 标签文字色 — "auto"=跟随主题、色名（红/橙/黄/绿/青/蓝/紫/黑/白）或 #hex；null = 继承 embed 的 LabelColor
    /// </summary>
    public string? LabelColor { get; set; }

    /// <summary>
    /// 数值文字色 — "auto"=跟随主题、色名（红/橙/黄/绿/青/蓝/紫/黑/白）或 #hex；null = 继承 embed 的 ValueColor
    /// </summary>
    public string? ValueColor { get; set; }

    /// <summary>是否显示标签（false 时仅显示 Value，左对齐）</summary>
    public bool ShowLabel { get; set; } = true;

    /// <summary>
    /// 标签与值的间距（px），null = 继承 embed 的 InnerSpacing
    /// </summary>
    public int? InnerSpacing { get; set; }
}

/// <summary>
/// 任务栏视觉样式——作为批量模板，通过三层继承（Manager → Embed → Item）生效
/// </summary>
public class TaskbarStyle
{
    private string _labelColor = "auto";

    /// <summary>标签文字色 — "auto"=跟随主题、色名 或 #hex；null 转为 "auto"（管理器层不保留 null）</summary>
    public string LabelColor
    {
        get => _labelColor;
        set => _labelColor = value ?? "auto";
    }

    private string _valueColor = "auto";

    /// <summary>数值文字色 — "auto"=跟随主题、色名 或 #hex；null 转为 "auto"（管理器层不保留 null）</summary>
    public string ValueColor
    {
        get => _valueColor;
        set => _valueColor = value ?? "auto";
    }

    /// <summary>项间距（px，含管道符 `|` 空间）；null = 6</summary>
    public int? ItemSpacing { get; set; }

    /// <summary>标签与数值间距（px，大字模式自动 +2）；null = 6</summary>
    public int? InnerSpacing { get; set; }
}

/// <summary>刷新速率（UltraFast=200ms / Fast=500ms / Balanced=1000ms / Slow=2000ms / UltraSlow=5000ms / Manual=no auto refresh）</summary>
public enum RefreshRate
{
    /// <summary>极快（200ms）</summary>
    UltraFast = 200,

    /// <summary>快（500ms）</summary>
    Fast = 500,

    /// <summary>平衡（1000ms）</summary>
    Balanced = 1000,

    /// <summary>慢（2000ms）</summary>
    Slow = 2000,

    /// <summary>极慢（5000ms）</summary>
    UltraSlow = 5000,

    /// <summary>手动——不自动刷新，仅在创建时和调用 ReRender() 时刷新；定时器仍以 2345ms 间隔检测 Explorer 重启</summary>
    Manual = 2345,
}

/// <summary>显示模式：单行（所有项排在一行） / 双行</summary>
public enum TaskbarDisplayMode
{
    /// <summary>单行模式：所有项排在一行</summary>
    SingleLine,
    /// <summary>双行模式</summary>
    DualLine,
}

/// <summary>
/// 任务栏嵌入配置项（行为配置，不参与样式继承）
/// </summary>
public class TaskbarEmbedOptions
{
    /// <summary>显示模式（默认双行）</summary>
    public TaskbarDisplayMode DisplayMode { get; set; } = TaskbarDisplayMode.DualLine;

    /// <summary>刷新速率（默认 Balanced）</summary>
    public RefreshRate RefreshRate { get; set; } = RefreshRate.Balanced;

    /// <summary>是否启用鼠标穿透</summary>
    public bool ClickThrough { get; set; } = false;

    /// <summary>是否靠左对齐（仅 Win11 有效，Win10 强制靠右）</summary>
    public bool AlignLeft { get; set; } = true;

    /// <summary>是否启用大字模式（字号 10 + 加粗，默认关闭）</summary>
    public bool LargeMode { get; set; } = false;

    /// <summary>
    /// 是否启用紧凑模式（false = 整齐模式：奇偶项分上下行且列宽对齐；true = 紧凑模式：按内容平衡两行宽度）
    /// </summary>
    public bool CompactMode { get; set; } = false;
}

/// <summary>悬停事件类型</summary>
public enum HoverType
{
    /// <summary>鼠标进入（进入后 100ms 延迟触发，每次进入仅一次）</summary>
    MoveIn,
    /// <summary>悬停中移动（每 100ms 刷新鼠标坐标）</summary>
    MoveTo,
    /// <summary>鼠标离开</summary>
    MoveOut,
}

/// <summary>悬停事件参数</summary>
public class HoverChangedEventArgs : EventArgs
{
    /// <summary>悬停事件类型（MoveIn/MoveTo/MoveOut）</summary>
    public HoverType Type { get; }
    /// <summary>当前鼠标屏幕坐标</summary>
    public Point CursorPosition { get; }

    /// <summary>悬停事件参数</summary>
    /// <param name="type">悬停事件类型</param>
    /// <param name="cursorPosition">当前鼠标屏幕坐标</param>
    public HoverChangedEventArgs(HoverType type, Point cursorPosition)
    {
        Type = type;
        CursorPosition = cursorPosition;
    }
}
