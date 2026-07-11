using System.Drawing;

namespace TaskbarEmbed.Internal;

/// <summary>
/// 颜色解析工具——将色名或 #hex 转为 Color 对象
/// </summary>
internal static class ColorHelper
{
    // 9 色调色板（自定义色系）
    private static readonly Dictionary<string, Color> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        { "黑", Color.FromArgb(0x1C, 0x1C, 0x1C) },
        { "白", Color.FromArgb(0xFC, 0xFC, 0xFC) },
        { "红", Color.FromArgb(0xFC, 0x2C, 0x6C) },
        { "橙", Color.FromArgb(0xFC, 0x6C, 0x2C) },
        { "黄", Color.FromArgb(0xFC, 0xFC, 0x2C) },
        { "绿", Color.FromArgb(0x2C, 0xCC, 0x2C) },
        { "青", Color.FromArgb(0x1C, 0xFC, 0xFC) },
        { "蓝", Color.FromArgb(0x2C, 0xAC, 0xFC) },
        { "紫", Color.FromArgb(0xCC, 0x2C, 0xFC) },
    };

    /// <summary>
    /// 解析颜色字符串
    /// </summary>
    /// <param name="color">"auto"、色名 或 #hex；null/空/无效 → null</param>
    /// <param name="isLightTheme">仅用于 auto 回退时决定默认色，返回 null</param>
    /// <returns>解析到的 Color，或 null（应使用主题默认色）</returns>
    public static Color? Resolve(string? color, bool isLightTheme)
    {
        if (string.IsNullOrEmpty(color) || color == "auto")
            return null;

        // 色名查找
        if (Named.TryGetValue(color, out var named))
            return named;

        // #hex 解析
        try { return ColorTranslator.FromHtml(color); }
        catch { return null; }
    }
}