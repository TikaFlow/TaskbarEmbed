namespace TaskbarEmbed;

/// <summary>
/// 任务栏中显示的一个数据项：标签 + 数值 + 自定义颜色
/// </summary>
public class TaskbarItem
{
    /// <summary>标签文字（左侧显示）</summary>
    public string? Label { get; set; }

    /// <summary>数值文字（右侧显示）</summary>
    public string? Value { get; set; }

    /// <summary>
    /// 数值颜色 — "auto"、色名（红/橙/黄/绿/青/蓝/紫/黑/白）或 #hex；null → 跟随主题
    /// </summary>
    public string? Color { get; set; }

    /// <summary>是否显示标签（false 时仅显示 Value，左对齐）</summary>
    public bool ShowLabel { get; set; } = true;

    /// <summary>
    /// 常规模式下标签与值的间距（null = 使用全局 InnerSpacing，需同时设置 GapRegular + GapLarge）
    /// </summary>
    public int? GapRegular { get; set; }

    /// <summary>
    /// 大字模式下标签与值的间距（需 >= GapRegular > 0，与 GapRegular 同时设置才生效）
    /// </summary>
    public int? GapLarge { get; set; }
}

/// <summary>
/// 悬浮浮窗中的一个分组
/// </summary>
public class TooltipGroup
{
    /// <summary>分组名称（不直接显示，用于逻辑区分）</summary>
    public string? Name { get; set; }

    /// <summary>组内显示项</summary>
    public List<TooltipItem> Items { get; set; } = new();
}

/// <summary>
/// 悬浮浮窗中的一个键值对
/// </summary>
public class TooltipItem
{
    /// <summary>标签</summary>
    public string? Label { get; set; }

    /// <summary>数值</summary>
    public string? Value { get; set; }

    /// <summary>自定义文字颜色（null = 使用主题默认色）</summary>
    public string? ColorHex { get; set; }
}

/// <summary>
/// 任务栏字体配置
/// </summary>
public class TaskbarFontConfig
{
    /// <summary>字体名称（默认 "Microsoft YaHei UI"）</summary>
    public string Family { get; set; } = "Microsoft YaHei UI";

    /// <summary>字号（磅，默认 9）</summary>
    public float Size { get; set; } = 9f;

    /// <summary>是否加粗</summary>
    public bool Bold { get; set; } = false;

    /// <summary>项间距（px）</summary>
    public int ItemSpacing { get; set; } = 6;

    /// <summary>标签与数值间距（px，全局默认值，可被 item 级 GapRegular/GapLarge 覆盖）</summary>
    public int InnerSpacing { get; set; } = 6;

    /// <summary>垂直内边距（px）</summary>
    public int VerticalPadding { get; set; } = 4;
}

/// <summary>
/// 任务栏颜色配置
/// </summary>
public class TaskbarColorConfig
{
    /// <summary>背景色（null = 自动跟随系统主题）</summary>
    public string? BackgroundHex { get; set; }

    /// <summary>
    /// 标签文字色 — "auto"、色名 或 #hex；auto → 浅色主题黑(#272822)、深色主题白(#FDFFF1)
    /// </summary>
    public string? LabelColor { get; set; } = "auto";
}

/// <summary>刷新速率（Fast=500ms / Medium=1000ms / Slow=2000ms）</summary>
public enum RefreshRate
{
    /// <summary>快（500ms）</summary>
    Fast = 500,
    /// <summary>中（1000ms）</summary>
    Medium = 1000,
    /// <summary>慢（2000ms）</summary>
    Slow = 2000,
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
/// 任务栏嵌入选项
/// </summary>
public class TaskbarEmbedOptions
{
    /// <summary>显示模式（默认双行）</summary>
    public TaskbarDisplayMode DisplayMode { get; set; } = TaskbarDisplayMode.DualLine;

    /// <summary>刷新速率（默认 Medium）</summary>
    public RefreshRate RefreshRate { get; set; } = RefreshRate.Medium;

    /// <summary>是否启用鼠标穿透</summary>
    public bool ClickThrough { get; set; } = false;

    /// <summary>是否启用悬浮浮窗</summary>
    public bool TooltipEnabled { get; set; } = true;

    /// <summary>是否靠左对齐（仅 Win11 有效，Win10 强制靠右）</summary>
    public bool AlignLeft { get; set; } = true;

    /// <summary>手动偏移量（px）</summary>
    public int ManualOffset { get; set; } = 0;

    /// <summary>目标显示器设备名（null = 自动检测主显示器）</summary>
    public string? TargetMonitor { get; set; }

    /// <summary>是否启用大字模式（字号 10 + 加粗，默认关闭）</summary>
    public bool LargeMode { get; set; } = false;

    /// <summary>
    /// 是否启用紧凑模式（false = 整齐模式：奇偶项分上下行且列宽对齐；true = 紧凑模式：按内容平衡两行宽度）
    /// </summary>
    public bool CompactMode { get; set; } = false;

    /// <summary>字体配置</summary>
    public TaskbarFontConfig? Font { get; set; }

    /// <summary>颜色配置</summary>
    public TaskbarColorConfig? Colors { get; set; }
}

/// <summary>
/// 右键菜单事件参数，调用方可向菜单添加自定义项
/// </summary>
public class TaskbarMenuEventArgs : EventArgs
{
    /// <summary>菜单项列表</summary>
    public List<TaskbarMenuItem> Items { get; } = new();
}

/// <summary>
/// 右键菜单项
/// </summary>
public class TaskbarMenuItem
{
    /// <summary>菜单文字</summary>
    public string Text { get; set; } = "";

    /// <summary>点击回调</summary>
    public EventHandler? Click { get; set; }

    /// <summary>是否为分割线</summary>
    public bool IsSeparator { get; set; }
}