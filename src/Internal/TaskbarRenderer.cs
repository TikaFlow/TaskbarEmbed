using System.Drawing.Text;

namespace TaskbarEmbed.Internal;

/// <summary>
/// 任务栏渲染器——负责将 TaskbarItem 渲染为标签+数值的文本
/// </summary>
internal static class TaskbarRenderer
{
    private static Font? _cachedFont;
    private static bool _useCustomColor;
    private static Color _cLabel, _cSafe, _cWarn, _cCrit;

    // 浅色主题默认色
    private static readonly Color LABEL_LIGHT = Color.FromArgb(20, 20, 20);
    private static readonly Color SAFE_LIGHT = Color.FromArgb(0x00, 0x80, 0x40);
    private static readonly Color WARN_LIGHT = Color.FromArgb(0xB5, 0x75, 0x00);
    private static readonly Color CRIT_LIGHT = Color.FromArgb(0xC0, 0x30, 0x30);

    // 深色主题默认色
    private static readonly Color LABEL_DARK = Color.White;
    private static readonly Color SAFE_DARK = Color.FromArgb(0x66, 0xFF, 0x99);
    private static readonly Color WARN_DARK = Color.FromArgb(0xFF, 0xD6, 0x66);
    private static readonly Color CRIT_DARK = Color.FromArgb(0xFF, 0x66, 0x66);

    /// <summary>
    /// 刷新字体和颜色配置
    /// </summary>
    public static void ReloadStyle(TaskbarFontConfig? font, TaskbarColorConfig? colors)
    {
        font ??= new TaskbarFontConfig();
        colors ??= new TaskbarColorConfig();

        // 释放旧字体
        _cachedFont?.Dispose();
        _cachedFont = null;

        _cachedFont = GetFont(font.Family, font.Size, font.Bold);

        _useCustomColor = false;
        if (colors.LabelHex != null && colors.ValueNormalHex != null)
        {
            try
            {
                _cLabel = ColorTranslator.FromHtml(colors.LabelHex);
                _cSafe = ColorTranslator.FromHtml(colors.ValueNormalHex);
                _cWarn = ColorTranslator.FromHtml(colors.ValueWarningHex ?? colors.ValueNormalHex);
                _cCrit = ColorTranslator.FromHtml(colors.ValueCriticalHex ?? colors.ValueNormalHex);
                _useCustomColor = true;
            }
            catch { }
        }
    }

    /// <summary>
    /// 渲染任务栏内容
    /// </summary>
    /// <param name="g">Graphics 上下文</param>
    /// <param name="items">要绘制的数据项（已计算好 Bounds）</param>
    /// <param name="isLightTheme">是否为浅色主题（仅在无自定义颜色时生效）</param>
    public static void Render(Graphics g, List<RenderedItem> items, bool isLightTheme)
    {
        if (_cachedFont == null)
            ReloadStyle(null, null);

        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        foreach (var item in items)
        {
            DrawItem(g, item, isLightTheme);
        }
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

    private static void DrawItem(Graphics g, RenderedItem item, bool isLightTheme)
    {
        var font = _cachedFont!;
        bool hideLabel = string.IsNullOrEmpty(item.Label) || item.Label == " ";
        string label = !hideLabel ? (item.Label ?? "") : "";
        string value = item.Value ?? "";

        Color labelColor, valueColor;

        if (_useCustomColor)
        {
            labelColor = _cLabel;
            valueColor = item.ColorState switch
            {
                2 => _cCrit,
                1 => _cWarn,
                _ => _cSafe,
            };
        }
        else
        {
            labelColor = isLightTheme ? LABEL_LIGHT : LABEL_DARK;
            valueColor = item.ColorState switch
            {
                2 => isLightTheme ? CRIT_LIGHT : CRIT_DARK,
                1 => isLightTheme ? WARN_LIGHT : WARN_DARK,
                _ => isLightTheme ? SAFE_LIGHT : SAFE_DARK,
            };
        }

        var rc = item.Bounds;

        if (hideLabel)
        {
            TextRenderer.DrawText(g, value, font, rc, valueColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoClipping);
            return;
        }

        // 标签左对齐
        TextRenderer.DrawText(g, label, font, rc, labelColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPadding | TextFormatFlags.NoClipping);

        // 数值右对齐
        TextRenderer.DrawText(g, value, font, rc, valueColor,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPadding | TextFormatFlags.NoClipping);
    }
}

/// <summary>
/// 渲染项——由布局引擎计算出 Bounds 后交给 TaskbarRenderer 绘制
/// </summary>
internal class RenderedItem
{
    public string? Label { get; set; }
    public string? Value { get; set; }
    public int ColorState { get; set; }
    public Rectangle Bounds { get; set; }
}