using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface.ImGuiSeStringRenderer;
using Dalamud.Interface.ManagedFontAtlas;
using Miosuke.Extensions;

namespace Miosuke.UiHelper;

public sealed record HelpGuide(string Code, string Name, GuideView View)
{
    internal readonly string MenuLabel = $"{HelpWindow.LanguageIcon}  {Name}  {HelpWindow.CaretIcon}###GuideLanguageMenu";
}

public readonly record struct HelpCommand(string Command, string Description);
public readonly record struct HelpShortcut(string Label, bool Enabled, VirtualKey[] Keys, bool Hold = false);
public readonly record struct HelpSupportLink(string Name, string Url, string Description);

public sealed record HelpCommandsText(string Disabled = "Disabled", string HoldFormat = "Hold {0}")
{
    public static readonly HelpCommandsText Default = new();
}

public sealed record HelpInterfaceCuesText(
    string OrdinaryLabel = "Ordinary",
    string ManagedLabel = "Managed",
    string ModifiedLabel = "Modified",
    string ManagedDescription = "A warm camel tint on a control means changing it also triggers an action behind the scenes, such as loading data or refreshing the UI.",
    string ModifiedDescription = "A light blue outline means you've changed a setting from its default. Right-click it to reset.")
{
    public static readonly HelpInterfaceCuesText Default = new();
}

public sealed class HelpWindow : Window, IDisposable
{
    public const char HelpIcon = (char)FontAwesomeIcon.BookOpen;
    public const char LanguageIcon = (char)FontAwesomeIcon.Language;
    public const char CaretIcon = (char)FontAwesomeIcon.CaretDown;
    public static readonly char[] RequiredIcons = [HelpIcon, LanguageIcon, CaretIcon, MarkdownView.ExternalLinkIcon];

    private static readonly Vector4 HelpButtonColour = Ui.HslaToDecimal(39, 1.00, 0.82);
    private static readonly string HelpLabel = $"Help {HelpIcon}###Help";
    private static readonly string HelpLabelUnread = $"Help {HelpIcon}*###Help";

    private enum Page { Guide, Changelog, Support }

    private readonly IFontHandle _uiFont;
    private readonly IFontHandle _headingFont;
    private readonly IReadOnlyList<HelpGuide> _guides;
    private readonly PluginChangelog _changelog;
    private readonly Action _drawSupport;
    private readonly Func<IDisposable?>? _pushTheme;
    private readonly Action<string>? _onLanguageChanged;
    private HelpGuide _guide;
    private Page? _requestedPage;
    private bool _visitedChangelog;
    private IDisposable? _theme;

    public string CurrentLanguage => _guide.Code;

    public HelpWindow(
        string title,
        IFontHandle uiFont,
        IReadOnlyList<HelpGuide> guides,
        PluginChangelog changelog,
        Action onOpenConfig,
        Action drawSupport,
        Func<IDisposable?>? pushTheme = null,
        string? initialLanguage = null,
        Action<string>? onLanguageChanged = null,
        float headingFontSize = 22f) : base(title)
    {
        if (guides.Count == 0) throw new ArgumentException("At least one guide is required.", nameof(guides));

        _uiFont = uiFont;
        _guides = guides;
        _changelog = changelog;
        _drawSupport = drawSupport;
        _pushTheme = pushTheme;
        _onLanguageChanged = onLanguageChanged;

        Size = new Vector2(720, 760);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(280, 180) };

        TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.Cog,
            IconOffset = new Vector2(1.5f, 1f),
            Click = _ => onOpenConfig(),
            ShowTooltip = () => ImGui.SetTooltip("Open settings"),
        });

        var language = initialLanguage ?? Service.PluginInterface.UiLanguage;
        _guide = _guides.FirstOrDefault(guide => guide.Code == language) ?? _guides[0];

        var headings = _changelog.Headings.Concat(_guides.SelectMany(guide => guide.View.Headings));
        _headingFont = Fonts.CreateSubsetNotoSansCjk(headingFontSize, headings);
    }

    public void Dispose() => _headingFont.Dispose();

    public void OpenGuide() => OpenPage(Page.Guide);
    public void OpenChangelog() => OpenPage(Page.Changelog);
    public void OpenSupport() => OpenPage(Page.Support);

    public override void OnOpen() => _visitedChangelog = false;

    public override void PreDraw() => _theme = _pushTheme?.Invoke();

    public override void PostDraw()
    {
        _theme?.Dispose();
        _theme = null;
    }

    public override void Draw()
    {
        using var font = _uiFont.Push();
        using var tabs = ImRaii.TabBar("##HelpTabs");
        if (!tabs) return;

        DrawTab(Page.Guide, "Guide");
        DrawTab(Page.Changelog, _changelog.HasUnread ? "Changelog*###Changes" : "Changelog###Changes");
        DrawTab(Page.Support, "Support");
    }

    public static void DrawTabButton(bool hasUnread, Action onClick, IFontHandle? font = null)
    {
        var label = hasUnread ? HelpLabelUnread : HelpLabel;
        using (font?.Push())
        using (ImRaii.PushColor(ImGuiCol.Text, HelpButtonColour))
        {
            if (ImGui.TabItemButton(label, ImGuiTabItemFlags.Trailing | ImGuiTabItemFlags.NoTooltip))
                onClick();
        }

        if (!ImGui.IsItemHovered()) return;
        ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        const string hint = "Open the guide, changelog and support links.";
        ImGui.SetTooltip(hasUnread ? hint + "\nNew changelog available." : hint);
    }

    public static void DrawGuideText(string text) =>
        ImGuiHelpers.CompileSeStringWrapped(text, new SeStringDrawParams { LineHeight = 1.2f });

    public static void DrawCommandsSection(
        IEnumerable<HelpCommand> commands,
        string? shortcutIntro = null,
        IEnumerable<HelpShortcut>? shortcuts = null,
        HelpCommandsText? text = null)
    {
        var labels = text ?? HelpCommandsText.Default;
        var em = ImGui.GetFontSize();
        var wide = ImGui.GetContentRegionAvail().X >= 25 * em;
        var descriptionX = ImGui.GetCursorPosX() + 11 * em;

        foreach (var item in commands)
        {
            ImGui.TextColored(Ui.ColourAccentLight, item.Command);
            if (wide) ImGui.SameLine(descriptionX);
            DrawGuideText(item.Description);
        }

        if (shortcutIntro is null && shortcuts is null) return;

        ImGui.Dummy(new Vector2(0, em * 0.55f));
        if (shortcutIntro is not null)
        {
            DrawGuideText(shortcutIntro);
            ImGui.Spacing();
        }

        if (shortcuts is null) return;
        foreach (var item in shortcuts)
        {
            ImGui.TextUnformatted(item.Label);
            if (wide) ImGui.SameLine(descriptionX);
            if (!item.Enabled)
            {
                ImGui.TextDisabled(labels.Disabled);
                continue;
            }

            var display = item.Keys.HotkeyToString();
            if (item.Hold) display = string.Format(labels.HoldFormat, display);
            ImGui.TextWrapped(display);
        }
    }

    public static void DrawInterfaceCuesSection(HelpInterfaceCuesText? text = null)
    {
        var labels = text ?? HelpInterfaceCuesText.Default;
        var em = ImGui.GetFontSize();
        var wide = ImGui.GetContentRegionAvail().X >= 21 * em;
        DrawCuePreview(labels.OrdinaryLabel, null, null);
        if (wide) ImGui.SameLine(0, em * 0.5f);
        DrawCuePreview(labels.ManagedLabel, SettingsControls.ManagedControlBackgroundColour, null);
        if (wide) ImGui.SameLine(0, em * 0.5f);
        DrawCuePreview(labels.ModifiedLabel, null, SettingsControls.ModifiedInputBorderColour);
        ImGui.Spacing();
        DrawGuideText(labels.ManagedDescription);
        ImGui.Spacing();
        DrawGuideText(labels.ModifiedDescription);
    }

    public static void DrawSupportSection(IEnumerable<string> introLines, IEnumerable<HelpSupportLink> links)
    {
        foreach (var line in introLines)
            ImGui.TextWrapped(line);
        ImGui.Spacing();

        foreach (var link in links)
            DrawSupportLink(link);
        ImGui.Spacing();
    }

    public static void DrawSupportLink(HelpSupportLink link)
    {
        Ui.DrawQuotedBlock(() =>
        {
            ImGui.TextColored(Ui.ColourCyan, link.Name);
            Ui.SameLineInlineCopyActionButton(link.Url, $"HelpCopy:{link.Name}");
            Ui.SameLineInlineOpenUrlActionButton(link.Url, $"HelpOpen:{link.Name}");
            ImGui.TextWrapped(link.Url);
            ImGui.Spacing();
            ImGui.TextWrapped(link.Description);
        });
    }

    private void OpenPage(Page page)
    {
        _requestedPage = page;
        IsOpen = true;
        BringToFront();
    }

    private void DrawTab(Page page, string label)
    {
        var flags = _requestedPage == page ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
        using var tab = ImRaii.TabItem(label, flags);
        // SetSelected can take a frame
        if (!tab || (_requestedPage.HasValue && _requestedPage != page)) return;
        _requestedPage = null;

        if (page == Page.Guide && _guides.Count > 1) DrawGuideLanguage();
        if (page == Page.Changelog && !_visitedChangelog) ImGuiP.SetNextWindowScroll(Vector2.Zero);
        using var child = BeginPage();
        if (!child) return;

        switch (page)
        {
            case Page.Guide:
                _guide.View.Draw(_headingFont);
                break;
            case Page.Changelog:
                if (!_visitedChangelog)
                {
                    _changelog.BeginVisit();
                    _visitedChangelog = true;
                }
                _changelog.Draw(_headingFont);
                break;
            case Page.Support:
                _drawSupport();
                break;
        }
    }

    private void DrawGuideLanguage()
    {
        const string popupId = "##GuideLanguage";
        var bar = ImGui.GetCurrentContext().CurrentTabBar;
        var cursor = ImGui.GetCursorScreenPos();
        var right = bar.BarRect.Max.X;
        var available = right - bar.BarRect.Min.X - bar.WidthAllTabs - ImGui.GetStyle().ItemSpacing.X;
        var label = _guide.MenuLabel;
        var width = ButtonWidth(label);
        if (width > available)
        {
            label = $"{LanguageIcon} {CaretIcon}###GuideLanguageMenu";
            width = ButtonWidth(label);
        }

        var fits = width <= available;
        ImGui.SetCursorScreenPos(new Vector2(right - width, fits ? bar.BarRect.Min.Y : cursor.Y));
        using (ImRaii.PushColor(ImGuiCol.Button, Vector4.Zero))
        {
            if (ImGui.Button(label)) ImGui.OpenPopup(popupId);
        }
        if (ImGui.IsItemHovered()) ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        if (fits) ImGui.SetCursorScreenPos(cursor);

        ImGui.SetNextWindowPos(ImGui.GetItemRectMax(), ImGuiCond.Appearing, new Vector2(1, 0));
        using var popup = ImRaii.Popup(popupId);
        if (!popup) return;
        foreach (var guide in _guides)
        {
            if (!ImGui.Selectable(guide.Name, guide == _guide) || guide == _guide) continue;
            _guide = guide;
            _onLanguageChanged?.Invoke(guide.Code);
        }

        static float ButtonWidth(string label) => ImGui.CalcTextSize(label, true).X + 2 * ImGui.GetStyle().FramePadding.X;
    }

    private static ImRaii.ChildDisposable BeginPage()
    {
        var em = ImGui.GetFontSize();
        var width = ImGui.GetContentRegionAvail().X - ImGui.GetStyle().ScrollbarSize;
        var margin = MathF.Max(em, (width - 42 * em) / 2);
        using var padding = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(margin, em));
        return ImRaii.Child("##Page", Vector2.Zero, false, ImGuiWindowFlags.AlwaysUseWindowPadding | ImGuiWindowFlags.NoBackground);
    }

    private static void DrawCuePreview(string label, Vector4? backgroundColour, Vector4? borderColour)
    {
        var frameHeight = ImGui.GetFrameHeight();
        var size = new Vector2(6.5f * ImGui.GetFontSize(), frameHeight);
        var position = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();
        var style = ImGui.GetStyle();
        var background = backgroundColour ?? style.Colors[(int)ImGuiCol.FrameBg];
        var border = borderColour ?? style.Colors[(int)ImGuiCol.Border];
        var borderThickness = borderColour.HasValue ? 1f : 0f;

        drawList.AddRectFilled(
            position,
            position + size,
            ImGui.GetColorU32(background),
            style.FrameRounding);
        if (borderThickness > 0)
        {
            drawList.AddRect(
                position,
                position + size,
                ImGui.GetColorU32(border),
                style.FrameRounding,
                ImDrawFlags.None,
                borderThickness);
        }

        var textSize = ImGui.CalcTextSize(label);
        drawList.AddText(
            position + new Vector2(style.FramePadding.X, (frameHeight - textSize.Y) * 0.5f),
            ImGui.GetColorU32(Ui.ColourWhite),
            label);
        ImGui.Dummy(size);
    }
}
