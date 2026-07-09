using System.Drawing;

namespace TaskbarEmbed.Internal;

/// <summary>
/// 颜色解析工具——将色名或 #hex 转为 Color 对象
/// </summary>
internal static class ColorHelper
{
    // Monokai 风格 9 色调色板
    private static readonly Dictionary<string, Color> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        { "黑", Color.FromArgb(0x27, 0x28, 0x22) },
        { "白", Color.FromArgb(0xFD, 0xFF, 0xF1) },
        { "红", Color.FromArgb(0xF9, 0x26, 0x72) },
        { "橙", Color.FromArgb(0xFD, 0x97, 0x1F) },
        { "黄", Color.FromArgb(0xE6, 0xDB, 0x74) },
        { "绿", Color.FromArgb(0xA6, 0xE2, 0x2E) },
        { "青", Color.FromArgb(0x66, 0xD9, 0xEF) },
        { "蓝", Color.FromArgb(0x51, 0x9C, 0xFF) },
        { "紫", Color.FromArgb(0xAE, 0x81, 0xFF) },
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