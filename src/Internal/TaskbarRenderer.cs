using System.Drawing.Text;

namespace TaskbarEmbed.Internal;

/// <summary>
/// 任务栏渲染器——负责将 RenderedItem 渲染为标签+数值的文本
/// </summary>
internal static class TaskbarRenderer
{
    private static Font? _cachedFont;

    // 浅色主题默认色
    private static readonly Color LABEL_LIGHT = Color.FromArgb(20, 20, 20);

    // 深色主题默认色
    private static readonly Color LABEL_DARK = Color.White;

    // embed 层解析后的样式值（每次渲染时用于 per-item 继承）
    private static string _embedLabelColor = "auto";
    private static string? _embedValueColor;  // null = 跟随 label

    /// <summary>
    /// 设置 embed 层解析后的样式字串（每次渲染时被 per-item 继承）
    /// </summary>
    public static void SetEmbedColors(string labelColor, string? valueColor)
    {
        _embedLabelColor = string.IsNullOrEmpty(labelColor) ? "auto" : labelColor;
        _embedValueColor = valueColor;  // null = follow label
    }

    /// <summary>
    /// 刷新缓存字体（大字模式切换时调用）
    /// </summary>
    public static void ReloadFont(float size, bool bold)
    {
        _cachedFont?.Dispose();
        _cachedFont = GetFont("Microsoft YaHei UI", size, bold);
    }

    /// <summary>
    /// 根据字体配置获取 Font 对象
    /// </summary>
    public static Font GetFont(string family, float size, bool bold)
    {
        var style = bold ? FontStyle.Bold : FontStyle.Regular;
        try { return new Font(family, size, style); }
        catch { return new Font("Microsoft YaHei UI", size, style); }
    }

    /// <summary>解析色值字符串为 Color，失败时返回 fallback</summary>
    private static Color ResolveColor(string? colorStr, bool isLightTheme, Color fallback)
    {
        if (string.IsNullOrEmpty(colorStr) || colorStr == "auto")
            return fallback;
        return ColorHelper.Resolve(colorStr, isLightTheme) ?? fallback;
    }

    /// <summary>
    /// 渲染任务栏内容
    /// </summary>
    public static void Render(Graphics g, List<RenderedItem> items, bool isLightTheme)
    {
        if (_cachedFont == null)
            ReloadFont(9, false);

        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        Color themeLabel = isLightTheme ? LABEL_LIGHT : LABEL_DARK;

        for (int i = 0; i < items.Count; i++)
        {
            DrawItem(g, items[i], isLightTheme, themeLabel);

            // 在同行相邻项之间绘制管道符分隔线
            if (i < items.Count - 1 && items[i].Bounds.Y == items[i + 1].Bounds.Y)
            {
                var a = items[i].Bounds;
                var b = items[i + 1].Bounds;
                int midX = (a.Right + b.Left) / 2;

                // 管道符始终使用硬编码主题色（不跟随 LabelColor）
                var sepRc = new Rectangle(midX - 1, a.Y, 2, a.Height);
                TextRenderer.DrawText(g, "|", _cachedFont!, sepRc, themeLabel,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding);
            }
        }
    }

    private static void DrawItem(Graphics g, RenderedItem item, bool isLightTheme, Color themeLabel)
    {
        var font = _cachedFont!;
        bool showLabel = item.ShowLabel && !string.IsNullOrEmpty(item.Label) && item.Label != " ";
        string label = showLabel ? item.Label! : "";
        string value = item.Value ?? "";

        // ── 标签色：item → embed → 主题 ──
        Color labelColor;
        string effectiveLabel = item.LabelColor ?? _embedLabelColor;
        if (string.IsNullOrEmpty(effectiveLabel) || effectiveLabel == "auto")
            labelColor = themeLabel;
        else
            labelColor = ColorHelper.Resolve(effectiveLabel, isLightTheme) ?? themeLabel;

        // ── 数值色：item → embed → 标签色（→ 主题）──
        Color valueColor;
        string effectiveValue = (item.ValueColor ?? _embedValueColor) ?? "";
        if (string.IsNullOrEmpty(effectiveValue) || effectiveValue == "auto")
        {
            valueColor = labelColor;  // 跟随标签色（标签色已解析到主题或自定义）
        }
        else
        {
            valueColor = ColorHelper.Resolve(effectiveValue, isLightTheme) ?? labelColor;
        }

        var rc = item.Bounds;

        if (!showLabel)
        {
            // 仅显示数值（左对齐）
            TextRenderer.DrawText(g, value, font, rc, valueColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoClipping);
            return;
        }

        // 标签左对齐
        TextRenderer.DrawText(g, label, font, rc, labelColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPadding | TextFormatFlags.NoClipping);

        if (!string.IsNullOrEmpty(value))
        {
            // 数值右对齐
            TextRenderer.DrawText(g, value, font, rc, valueColor,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoClipping);
        }
    }
}

/// <summary>
/// 渲染项——由布局引擎计算出 Bounds 后交给 TaskbarRenderer 绘制
/// </summary>
internal class RenderedItem
{
    public string? Label { get; set; }
    public string? Value { get; set; }
    public string? LabelColor { get; set; }
    public string? ValueColor { get; set; }
    public bool ShowLabel { get; set; } = true;
    public Rectangle Bounds { get; set; }
}
