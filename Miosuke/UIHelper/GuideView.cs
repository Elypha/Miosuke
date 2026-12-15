using System.Text.RegularExpressions;
using Dalamud.Interface.ManagedFontAtlas;

namespace Miosuke.UiHelper;

public sealed class GuideView
{
    private static readonly Regex Heading = new(@"^##[ \t]+([^\r\n]+)", RegexOptions.Multiline);
    private readonly Lazy<MarkdownView> _intro;
    private readonly List<(string Title, Action Draw)> _sections = [];

    public IEnumerable<string> Headings => _sections.Select(section => section.Title);

    public GuideView(string markdown)
    {
        var headings = Heading.Matches(markdown);
        var intro = headings.Count == 0 ? markdown : markdown[..headings[0].Index];
        _intro = new Lazy<MarkdownView>(() => new MarkdownView(intro));
        for (var i = 0; i < headings.Count; i++)
        {
            var heading = headings[i];
            var end = i + 1 < headings.Count ? headings[i + 1].Index : markdown.Length;
            var content = markdown[(heading.Index + heading.Length)..end];
            var body = new Lazy<MarkdownView>(() => new MarkdownView(content));
            AddSection(heading.Groups[1].Value.Trim(), () => body.Value.Draw());
        }
    }

    public void AddSection(string title, Action draw) => _sections.Add((title, draw));

    public void Draw(IFontHandle headingFont)
    {
        _intro.Value.Draw(headingFont);
        var em = ImGui.GetFontSize();
        ImGui.Dummy(new Vector2(0, MathF.Round(em * 0.65f)));

        var storage = ImGui.GetStateStorage();
        for (var i = 0; i < _sections.Count; i++)
        {
            using var row = ImRaii.PushId(i);
            var section = _sections[i];
            var key = ImGui.GetID("##expanded");
            var wasExpanded = storage.GetBool(key);
            var expanded = wasExpanded;
            SectionHeading.Draw(section.Title, ref expanded, headingFont);
            if (expanded != wasExpanded) storage.SetBool(key, expanded);
            if (!expanded) continue;

            section.Draw();
            if (i + 1 < _sections.Count) ImGui.Dummy(new Vector2(0, MathF.Round(em * 0.6f)));
        }
    }
}
