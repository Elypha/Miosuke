using System.IO;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Utility;
using Miosuke.Configuration;

namespace Miosuke.UiHelper;

public sealed class PluginChangelog : IDisposable
{
    private const string ProgressFile = "changelog.json";
    private const ushort TagColour = 34;
    private const ushort MessageColour = 33;
    private const ushort CommandColour = 24;
    private const ushort LinkColour = 31;
    private static readonly ConditionFlag[] Busy =
    [
        ConditionFlag.InCombat, ConditionFlag.OccupiedInCutSceneEvent,
        ConditionFlag.WatchingCutscene, ConditionFlag.WatchingCutscene78,
        ConditionFlag.BetweenAreas, ConditionFlag.BetweenAreas51, ConditionFlag.LoggingOut,
    ];

    private sealed record Progress(Version LastRead, Version? LastAnnounced = null) : IMioConfig;

    private readonly ChangelogView _view;
    private readonly IReadOnlyDictionary<string, string>? _webLinks;
    private readonly string _pluginName;
    private readonly long _announceDelayMs;
    private readonly DalamudLinkPayload _link;
    private Progress _progress;
    private (Version Version, string Message)? _pending;
    private long? _announceAfter;

    public IEnumerable<string> Headings => _view.Headings;
    public Version LatestVersion => _view.LatestVersion;
    public bool HasUnread => _view.LatestVersion > _progress.LastRead;

    public PluginChangelog(
        string markdown,
        Version lastVersionWithoutChangelog,
        uint chatLinkCommandId,
        Action onOpenChangelog,
        IReadOnlyDictionary<string, string>? webLinks = null,
        string? pluginName = null,
        TimeSpan? announceDelay = null,
        bool? isUpgrading = null)
    {
        _webLinks = webLinks;
        _pluginName = pluginName ?? Service.PluginInterface.InternalName;
        _announceDelayMs = (long)Math.Max(0, (announceDelay ?? TimeSpan.FromSeconds(5)).TotalMilliseconds);
        _view = new ChangelogView(markdown, webLinks is null ? null : webLinks.ContainsKey);

        _progress = LoadProgress(lastVersionWithoutChangelog, isUpgrading);
        var since = _progress.LastAnnounced > _progress.LastRead ? _progress.LastAnnounced : _progress.LastRead;
        _pending = _view.LatestAnnouncementAfter(since);
        _link = Service.Chat.AddChatLinkHandler(chatLinkCommandId, (_, _) => onOpenChangelog());
    }

    public void Dispose() => Service.Chat.RemoveChatLinkHandler(_link.CommandId);

    public void BeginVisit()
    {
        _view.BeginVisit(_progress.LastRead);
        if (!HasUnread) return;

        _pending = null;
        _progress = _progress with { LastRead = _view.LatestVersion };
        _progress.Save(ProgressFile, async: false);
    }

    public void Draw(IFontHandle? headingFont = null) => _view.Draw(headingFont, OpenLink);

    public void TryAnnounce()
    {
        if (_pending is not { } update) return;
        if (!Service.ClientState.IsLoggedIn || Service.GameGui.GameUiHidden || Service.Condition.Any(Busy))
        {
            _announceAfter = null;
            return;
        }

        _announceAfter ??= Environment.TickCount64 + _announceDelayMs;
        if (Environment.TickCount64 < _announceAfter) return;

        PrintAnnouncement(update.Message);
        _pending = null;
        _progress = _progress with { LastAnnounced = update.Version };
        _progress.Save(ProgressFile, async: false);
    }

    public void PreviewAnnouncement()
    {
        if (_view.LatestAnnouncementAfter(new Version()) is { } update) PrintAnnouncement(update.Message);
    }

    private Progress LoadProgress(Version lastVersionWithoutChangelog, bool? isUpgrading)
    {
        var path = Path.Combine(MioConfig.ConfigDirectory, ProgressFile);
        if (File.Exists(path))
        {
            try
            {
                if (MioConfig.ConfigIo.Deserialize<Progress>(File.ReadAllBytes(path)) is { LastRead: not null } saved)
                    return saved;
            }
            catch (Exception ex)
            {
                Service.Log.Warning(ex, "Couldn't read changelog progress.");
            }
            return new Progress(_view.LatestVersion);
        }

        var upgrading = isUpgrading
            ?? (File.Exists(MioConfig.MainConfigFile) || Service.PluginInterface.Reason == PluginLoadReason.Update);
        var initial = new Progress(upgrading ? lastVersionWithoutChangelog : _view.LatestVersion);
        initial.Save(ProgressFile, async: false);
        return initial;
    }

    private void OpenLink(string target)
    {
        if (_webLinks is not null && _webLinks.TryGetValue(target, out var url)) Util.OpenLink(url);
    }

    private void PrintAnnouncement(string text)
    {
        var parts = text.Split('`');
        var message = new SeStringBuilder();
        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length > 0)
                message.AddUiForeground(parts[i], i % 2 == 0 ? MessageColour : CommandColour);
        }

        message.AddText(" ").Add(_link).AddUiForeground("[What's new?]", LinkColour).Add(RawPayload.LinkTerminator);
        Service.Chat.Print(message.Build(), _pluginName, TagColour);
    }
}
