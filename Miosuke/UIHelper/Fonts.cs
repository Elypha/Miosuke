using Dalamud;
using Dalamud.Interface.ManagedFontAtlas;

namespace Miosuke.UiHelper;

public static class Fonts
{
    public static readonly ushort[] ExtendedCjkGlyphRanges =
    [
        0x0020, 0x007E, // Basic Latin
        0x00A0, 0x00FF, // Latin-1 Supplement
        0x0100, 0x017F, // Latin Extended-A
        0x0370, 0x03FF, // Greek and Coptic
        0x0400, 0x04FF, // Cyrillic
        0x2000, 0x206F, // General Punctuation
        0x20A0, 0x20CF, // Currency Symbols
        0x2100, 0x214F, // Letterlike Symbols
        0x2150, 0x218F, // Number Forms
        0x2190, 0x21FF, // Arrows
        0x2200, 0x22FF, // Mathematical Operators
        0x2500, 0x257F, // Box Drawing
        0x25A0, 0x25FF, // Geometric Shapes
        0x2600, 0x26FF, // Miscellaneous Symbols
        0x3000, 0x303F, // CJK Symbols and Punctuation
        0x3040, 0x309F, // Hiragana
        0x30A0, 0x30FF, // Katakana
        0x3130, 0x318F, // Hangul Compatibility Jamo
        0x31F0, 0x31FF, // Katakana Phonetic Extensions
        0x4E00, 0x9FFF, // CJK Unified Ideographs
        0xAC00, 0xD7AF, // Hangul Syllables
        0xFF00, 0xFFEF, // Halfwidth and Fullwidth Forms
        0,
    ];

    public static ImFontPtr AddNotoSansCjk(
        IFontAtlasBuildToolkitPreBuild preBuild,
        float sizePx,
        bool pixelSnapH = true,
        float? rasterizerGamma = null,
        bool withGameSymbols = true,
        ReadOnlySpan<char> icons = default)
    {
        var config = new SafeFontConfig
        {
            SizePx = sizePx,
            PixelSnapH = pixelSnapH,
            GlyphRanges = ExtendedCjkGlyphRanges,
        };
        if (rasterizerGamma.HasValue) config.RasterizerGamma = rasterizerGamma.Value;

        var font = preBuild.AddDalamudAssetFont(DalamudAsset.NotoSansCjkRegular, config);
        if (withGameSymbols)
            preBuild.AddGameSymbol(new SafeFontConfig { SizePx = sizePx, MergeFont = font });
        if (!icons.IsEmpty)
            AddIcons(preBuild, font, sizePx, icons);

        preBuild.RegisterPostBuild(() => AddFormattingGlyph(font));
        return font;
    }

    public static void AddIcons(
        IFontAtlasBuildToolkitPreBuild preBuild,
        ImFontPtr mergeInto,
        float baseSizePx,
        ReadOnlySpan<char> icons)
    {
        if (icons.IsEmpty) return;

        var builder = new FluentGlyphRangeBuilder();
        foreach (var icon in icons)
            builder.With(icon);

        preBuild.AddDalamudAssetFont(DalamudAsset.FontAwesomeFreeSolid, new SafeFontConfig
        {
            SizePx = baseSizePx * 0.7f,
            GlyphRanges = builder.BuildExact(),
            MergeFont = mergeInto,
        });
    }

    public static IFontHandle CreateNotoSansCjk(
        float sizePx,
        bool pixelSnapH = true,
        float? rasterizerGamma = null,
        bool withGameSymbols = true,
        ReadOnlySpan<char> icons = default,
        IFontAtlas? atlas = null)
    {
        var iconCopy = icons.IsEmpty ? null : icons.ToArray();
        return (atlas ?? Service.PluginInterface.UiBuilder.FontAtlas).NewDelegateFontHandle(toolkit =>
            toolkit.OnPreBuild(preBuild =>
            {
                preBuild.Font = AddNotoSansCjk(
                    preBuild,
                    sizePx,
                    pixelSnapH,
                    rasterizerGamma,
                    withGameSymbols,
                    iconCopy);
            }));
    }

    public static IFontHandle CreateSubsetNotoSansCjk(
        float sizePx,
        IEnumerable<string> texts,
        IFontAtlas? atlas = null)
    {
        var glyphs = new FluentGlyphRangeBuilder().With(' ', '~');
        foreach (var text in texts)
            glyphs.With(text);
        var ranges = glyphs.Build();

        return (atlas ?? Service.PluginInterface.UiBuilder.FontAtlas).NewDelegateFontHandle(toolkit =>
            toolkit.OnPreBuild(preBuild =>
            {
                preBuild.Font = preBuild.AddDalamudAssetFont(DalamudAsset.NotoSansCjkRegular, new SafeFontConfig
                {
                    SizePx = sizePx,
                    PixelSnapH = true,
                    GlyphRanges = ranges,
                });
            }));
    }

    private static unsafe void AddFormattingGlyph(ImFontPtr font)
    {
        // a korean name has a RLM (U+200F) in it, don't draw a box for it
        font.AddGlyph(null, '\u200F', 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
