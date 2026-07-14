namespace TaskbarEmbed.Internal;

/// <summary>
/// 字体配置（内部使用，字体名称/大小/粗细由 LargeMode 开关控制）
/// </summary>
internal class TaskbarFontConfig
{
    public string Family { get; set; } = "Microsoft YaHei UI";
    public float Size { get; set; } = 9f;
    public bool Bold { get; set; } = false;
    public int ItemSpacing { get; set; } = 6;
    public int InnerSpacing { get; set; } = 6;
    public int VerticalPadding { get; set; } = 4;
}
