using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Interface.ImGuiSeStringRenderer;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Utility;
using Lumina.Text;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Miosuke.UiHelper;

public sealed class MarkdownView
{
    public const char ExternalLinkIcon = (char)FontAwesomeIcon.ArrowUpRightFromSquare;
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().DisableHtml().Build();
    private static readonly Vector4 StrongColour = Ui.HslaToDecimal(210, 0.85, 0.80);

    private abstract record Part;
    private sealed record Paragraph(byte[] Text, int Heading, int LinkId) : Part;
    private sealed record Quote(Part[] Content) : Part;
    private sealed record Rule : Part;
    private sealed record Items(Item[] Rows, bool Loose) : Part;
    private sealed record Item(string? Number, Part[] Content);

    private readonly Part[] _parts;
    private readonly Func<string, bool>? _opensBrowser;
    private readonly HashSet<(int Paragraph, int Offset)> _browserLinks = [];

    public MarkdownView(string markdown, Func<string, bool>? opensBrowser = null)
    {
        _opensBrowser = opensBrowser;
        _parts = ReadBlocks(Markdown.Parse(markdown, Pipeline));
    }

    private Part[] ReadBlocks(ContainerBlock blocks)
    {
        var parts = new List<Part>();
        foreach (var block in blocks)
        {
            switch (block)
            {
                case ThematicBreakBlock:
                    parts.Add(new Rule());
                    break;
                case QuoteBlock quote:
                    parts.Add(new Quote(ReadBlocks(quote)));
                    break;
                case ListBlock list:
                    var number = int.TryParse(list.OrderedStart, out var start) ? start : 1;
                    var rows = new List<Item>();
                    foreach (ListItemBlock item in list)
                    {
                        var label = list.IsOrdered ? $"{number++}{list.OrderedDelimiter}" : null;
                        rows.Add(new Item(label, ReadBlocks(item)));
                    }
                    parts.Add(new Items(rows.ToArray(), list.IsLoose));
                    break;
                case LeafBlock { Inline: { } content } leaf:
                    parts.Add(ReadParagraph(content, leaf is HeadingBlock heading ? heading.Level : 0, leaf.Span.Start + 1));
                    break;
            }
        }
        return parts.ToArray();
    }

    private Paragraph ReadParagraph(ContainerInline content, int heading, int id)
    {
        var text = new SeStringBuilder();
        var linkId = 0;
        Append(content, heading == 0, false);
        return new Paragraph(text.ToArray(), heading, linkId);

        void Append(ContainerInline parent, bool canHighlight, bool italic)
        {
            foreach (var child in parent)
            {
                switch (child)
                {
                    case LiteralInline literal:
                        text.Append(literal.Content.AsSpan());
                        break;
                    case HtmlEntityInline entity:
                        text.Append(entity.Transcoded.AsSpan());
                        break;
                    case LineBreakInline lineBreak:
                        if (lineBreak.IsHard) text.AppendNewLine();
                        else text.Append(" ");
                        break;
                    case CodeInline code:
                        text.PushColorRgba(Ui.ColourAccentLight).Append(code.Content).PopColor();
                        break;
                    case EmphasisInline emphasis:
                        var highlight = canHighlight && emphasis.DelimiterCount >= 2;
                        var slanted = italic || emphasis.DelimiterCount % 2 == 1;
                        if (highlight) text.PushColorRgba(StrongColour);
                        if (slanted != italic) text.AppendSetItalic(slanted);
                        Append(emphasis, canHighlight && !highlight, slanted);
                        if (slanted != italic) text.AppendSetItalic(italic);
                        if (highlight) text.PopColor();
                        break;
                    case LinkInline { IsImage: false, Url: { Length: > 0 } url } link:
                        AppendLink(url, link, italic);
                        break;
                    case AutolinkInline auto:
                        AppendLink(auto.Url, null, italic);
                        break;
                    case ContainerInline nested:
                        Append(nested, canHighlight, italic);
                        break;
                }
            }
        }

        void AppendLink(string url, ContainerInline? label, bool italic)
        {
            linkId = id;
            text.PushColorRgba(Ui.ColourCyan);
            var external = _opensBrowser?.Invoke(url) == true;
            if (external) _browserLinks.Add((id, text.GetViewAsSpan().Length));
            text.PushDalamudLink(0, nameof(MarkdownView), 0, 0, url);
            if (label == null) text.Append(url);
            else Append(label, false, italic);
            if (external) text.Append('\u00A0').Append(ExternalLinkIcon);
            text.PopLink().PopColor();
        }
    }

    public void Draw(IFontHandle? headingFont = null, Action<string>? openLink = null)
    {
        using var id = ImRaii.PushId(GetHashCode());
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, ImGui.GetStyle().ItemSpacing with { Y = 0 });
        var em = ImGui.GetFontSize();
        var left = ImGui.GetCursorPosX();
        var right = left + ImGui.GetContentRegionAvail().X;
        DrawBlocks(_parts, left);

        void Gap(float lines) => ImGui.Dummy(new Vector2(0, MathF.Round(em * lines)));

        void DrawBlocks(Part[] parts, float x)
        {
            for (var i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                if (i != 0)
                {
                    Gap(part switch
                    {
                        Paragraph { Heading: 1 or 2 } => 1.2f,
                        Paragraph { Heading: > 0 } => 0.75f,
                        _ when parts[i - 1] is Paragraph { Heading: > 0 } => 0.35f,
                        _ => 0.55f,
                    });
                }

                ImGui.SetCursorPosX(x);
                var pos = ImGui.GetCursorScreenPos();
                switch (part)
                {
                    case Paragraph paragraph:
                        DrawParagraph(paragraph, headingFont, openLink);
                        break;
                    case Quote quote:
                        DrawBlocks(quote.Content, x + em);
                        var end = ImGui.GetCursorScreenPos().Y;
                        var lineX = pos.X + MathF.Round(em * 0.25f);
                        ImGui.GetWindowDrawList().AddLine(new Vector2(lineX, pos.Y), new Vector2(lineX, end),
                            ImGui.GetColorU32(Ui.ColourKhaki), MathF.Round(em * 0.18f));
                        break;
                    case Rule:
                        ImGui.GetWindowDrawList().AddLine(pos, pos + new Vector2(right - x, 0), ImGui.GetColorU32(ImGuiCol.Separator));
                        ImGui.Dummy(new Vector2(0, 1));
                        break;
                    case Items list:
                        DrawItems(list, x);
                        break;
                }
            }
        }

        void DrawItems(Items list, float x)
        {
            var width = em;
            foreach (var item in list.Rows)
            {
                if (item.Number != null) width = Math.Max(width, ImGui.CalcTextSize(item.Number).X + em * 0.5f);
            }

            var colour = ImGui.GetColorU32(Ui.ColourSkyBlue);
            var drawList = ImGui.GetWindowDrawList();
            for (var i = 0; i < list.Rows.Length; i++)
            {
                if (i > 0) Gap(list.Loose ? 0.55f : 0.22f);
                ImGui.SetCursorPosX(x);
                var pos = ImGui.GetCursorScreenPos();
                var item = list.Rows[i];
                if (item.Number == null)
                    drawList.AddCircleFilled(pos + new Vector2(em * 0.35f, em * 0.6f), em * 0.12f, colour);
                else
                    drawList.AddText(pos + new Vector2(width - em * 0.5f - ImGui.CalcTextSize(item.Number).X, em * 0.1f), colour, item.Number);
                DrawBlocks(item.Content, x + width);
            }
        }
    }

    private void DrawParagraph(Paragraph paragraph, IFontHandle? headingFont, Action<string>? openLink)
    {
        using var font = paragraph.Heading is 1 or 2 ? headingFont?.Push() : null;
        var style = new SeStringDrawParams
        {
            LineHeight = 1.2f,
            LinkUnderlineThickness = 1f,
            Color = ImGui.ColorConvertFloat4ToU32(paragraph.Heading switch
            {
                0 => ImGui.GetStyle().Colors[(int)ImGuiCol.Text],
                1 => Ui.ColourWhite,
                2 => Ui.ColourCyan,
                _ => Ui.ColourAccentLight,
            }),
            Bold = paragraph.Heading is 1 or 3,
        };
        var result = ImGuiHelpers.SeStringWrapped(paragraph.Text, style, openLink == null ? 0 : paragraph.LinkId);
        if (result.InteractedPayloadOffset < 0) return;
        ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        if (_browserLinks.Contains((paragraph.LinkId, result.InteractedPayloadOffset))) ImGui.SetTooltip("Open in browser");
        if (result.Clicked && result.InteractedPayload is DalamudLinkPayload link) openLink?.Invoke(link.ExtraString);
    }
}
