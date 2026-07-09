using System.Drawing.Text;

namespace TaskbarEmbed.Internal;

/// <summary>
/// 任务栏渲染器——负责将 RenderedItem 渲染为标签+数值的文本
/// </summary>
internal static class TaskbarRenderer
{
    private static Font? _cachedFont;
    private static Color? _fixedLabelColor; // 非 null 时覆盖主题默认标签色

    // 浅色主题默认色
    private static readonly Color LABEL_LIGHT = Color.FromArgb(20, 20, 20);
    private static readonly Color VALUE_LIGHT = Color.FromArgb(0x00, 0x80, 0x40);

    // 深色主题默认色
    private static readonly Color LABEL_DARK = Color.White;
    private static readonly Color VALUE_DARK = Color.FromArgb(0x66, 0xFF, 0x99);

    /// <summary>
    /// 刷新字体和颜色配置
    /// </summary>
    public static void ReloadStyle(TaskbarFontConfig? font, TaskbarColorConfig? colors)
    {
        font ??= new TaskbarFontConfig();
        colors ??= new TaskbarColorConfig();

        _cachedFont?.Dispose();
        _cachedFont = GetFont(font.Family, font.Size, font.Bold);

        // 缓存标签色（auto/null → 跟随主题，不缓存）
        _fixedLabelColor = string.IsNullOrEmpty(colors.LabelColor) || colors.LabelColor == "auto"
            ? null
            : ColorHelper.Resolve(colors.LabelColor, false);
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

    /// <summary>
    /// 渲染任务栏内容
    /// </summary>
    public static void Render(Graphics g, List<RenderedItem> items, bool isLightTheme)
    {
        if (_cachedFont == null)
            ReloadStyle(null, null);

        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        for (int i = 0; i < items.Count; i++)
        {
            DrawItem(g, items[i], isLightTheme);

            // 在同行相邻项之间绘制管道符分隔线
            if (i < items.Count - 1 && items[i].Bounds.Y == items[i + 1].Bounds.Y)
            {
                var a = items[i].Bounds;
                var b = items[i + 1].Bounds;
                int midX = (a.Right + b.Left) / 2;
                Color sepColor = _fixedLabelColor ?? (isLightTheme ? LABEL_LIGHT : LABEL_DARK);
                var sepRc = new Rectangle(midX - 1, a.Y, 2, a.Height);
                TextRenderer.DrawText(g, "|", _cachedFont!, sepRc, sepColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding);
            }
        }
    }

    private static void DrawItem(Graphics g, RenderedItem item, bool isLightTheme)
    {
        var font = _cachedFont!;
        bool showLabel = item.ShowLabel && !string.IsNullOrEmpty(item.Label) && item.Label != " ";
        string label = showLabel ? item.Label! : "";
        string value = item.Value ?? "";

        // 标签色：优先缓存的自定义色，否则跟随主题
        Color labelColor = _fixedLabelColor ?? (isLightTheme ? LABEL_LIGHT : LABEL_DARK);

        // 数值色：优先 item 自定义色，否则跟随标签色
        Color? customValue = ColorHelper.Resolve(item.Color, isLightTheme);
        Color valueColor = customValue ?? labelColor;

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
    public string? Color { get; set; }
    public bool ShowLabel { get; set; } = true;
    public Rectangle Bounds { get; set; }
}