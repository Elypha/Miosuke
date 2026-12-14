using System.Text.RegularExpressions;
using Dalamud.Interface.ManagedFontAtlas;

namespace Miosuke.UiHelper;

public sealed class ChangelogView
{
    private static readonly Regex Heading = new(
        @"^## v(?<version>[0-9]+(?:\.[0-9]+){3})(?: - (?<title>[^\r\n]+?))?(?: \((?<date>[0-9]{4}-[0-9]{2}-[0-9]{2})\))?[ \t]*\r?$",
        RegexOptions.Multiline);

    private static readonly Regex Announcement = new(
        @"\A(?:[ \t]*\r?\n)*<!-- announce(?::[ \t]*(?<message>[^\r\n]+?))? -->[ \t]*(?:\r?\n|\z)");

    private sealed class Entry(Version version, string label, string? date, string? message, Lazy<MarkdownView> body)
    {
        public readonly Version Version = version;
        public readonly string Label = label;
        public readonly string? Date = date;
        public readonly string? Message = message;
        public readonly Lazy<MarkdownView> Body = body;
        public bool Expanded;
        public bool IsNew;
    }

    private readonly List<Entry> _entries = [];

    public ChangelogView(string markdown, Func<string, bool>? opensBrowser = null)
    {
        var headings = Heading.Matches(markdown);
        for (var i = 0; i < headings.Count; i++)
        {
            var heading = headings[i];
            var version = Version.Parse(heading.Groups["version"].Value);
            var title = Value(heading.Groups["title"]);
            var label = title == null ? $"v{version}" : $"v{version} - {title}";
            var end = i + 1 < headings.Count ? headings[i + 1].Index : markdown.Length;
            var body = markdown[(heading.Index + heading.Length)..end];
            var announcement = Announcement.Match(body);
            var message = announcement.Success ? Value(announcement.Groups["message"]) ?? label : null;
            var content = body[announcement.Length..];
            var view = new Lazy<MarkdownView>(() => new MarkdownView(content, opensBrowser));
            _entries.Add(new Entry(version, label, Value(heading.Groups["date"]), message, view));
        }
        BeginVisit(null);

        static string? Value(Group group) => group.Success ? group.Value.Trim() : null;
    }

    public IEnumerable<string> Headings => _entries.Select(entry => entry.Label);
    public Version LatestVersion => _entries.Count > 0 ? _entries[0].Version : new Version(0, 0, 0, 0);

    public (Version Version, string Message)? LatestAnnouncementAfter(Version version)
    {
        foreach (var entry in _entries)
        {
            if (entry.Message != null && entry.Version > version) return (entry.Version, entry.Message);
        }
        return null;
    }

    public void BeginVisit(Version? lastRead)
    {
        foreach (var entry in _entries)
        {
            entry.IsNew = lastRead != null && entry.Version > lastRead;
            entry.Expanded = entry.IsNew || entry == _entries[0];
        }
    }

    public void Draw(IFontHandle? headingFont = null, Action<string>? openLink = null)
    {
        using var id = ImRaii.PushId(GetHashCode());
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, ImGui.GetStyle().ItemSpacing with { Y = 0 });
        var em = ImGui.GetFontSize();
        for (var i = 0; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            using var row = ImRaii.PushId(i);
            SectionHeading.Draw(entry.Label, ref entry.Expanded, headingFont, entry.Date, entry.IsNew);
            if (!entry.Expanded) continue;

            ImGui.Dummy(new Vector2(0, MathF.Round(em * 0.25f)));
            entry.Body.Value.Draw(headingFont, openLink);
            if (i + 1 < _entries.Count) ImGui.Dummy(new Vector2(0, MathF.Round(em)));
        }
    }
}
