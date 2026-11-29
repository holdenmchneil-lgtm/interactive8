using Interactive8.Chat;
using Interactive8.Game;
using Interactive8.Overlay;

namespace Interactive8;

/// <summary>
/// Owns everything that runs in the background: the game monitor (always on),
/// and the Twitch chat client + overlay server (while "connected").
/// </summary>
public sealed class BotService
{
    public Ff8Game Game { get; } = new();

    private readonly EventFeed _feed = new();
    private readonly ChatLog _chatLog = new();
    private CancellationTokenSource? _monitorCts;
    private Task? _monitorTask;
    private CancellationTokenSource? _botCts;
    private Task? _botTask;
    private TwitchChatClient? _chat;
    private Settings? _settings;

    public bool IsRunning => _botTask is { IsCompleted: false };
    public bool ChatConnected => _chat?.IsConnected == true;

    /// <summary>Watches for the FF8 process and expires timed effects. Safe to call once at startup.</summary>
    public void StartMonitor()
    {
        if (_monitorTask != null) return;
        Game.EffectEnded += OnEffectEnded;
        _monitorCts = new CancellationTokenSource();
        var ct = _monitorCts.Token;
        _monitorTask = Task.Run(async () =>
        {
            var loop = 0;
            var was = false;
            while (!ct.IsCancellationRequested)
            {
                if (loop++ % 4 == 0)
                {
                    var attached = Game.Attach();
                    if (attached != was)
                    {
                        AppLog.Write(attached ? "[game] attached to FF8." : "[game] FF8 not running.");
                        if (attached) _ = Task.Run(() => GameAssets.ExtractPortraits(Game.ExePath));
                    }
                    was = attached;
                }
                Game.Tick();
                try { await Task.Delay(250, ct); }
                catch (OperationCanceledException) { break; }
            }
        });
    }

    public void Connect(Settings settings)
    {
        if (IsRunning) return;

        _botCts = new CancellationTokenSource();
        var ct = _botCts.Token;

        var router = new CommandRouter(settings, Game, _feed);
        var chat = new TwitchChatClient(settings);
        chat.OnMessage = async (user, text) =>
        {
            if (!text.TrimStart().StartsWith('!')) _chatLog.Add(user.Name, text);
            var reply = router.Handle(user, text);
            if (reply == null) return;
            AppLog.Write($"{user.Name}: {text}  ->  {reply}");
            if (settings.ReplyInChat) await SafeSendAsync(chat, reply);
        };
        _settings = settings;
        _chat = chat;

        if (!chat.CanSend) AppLog.Write("[chat] no OAuth token set: read-only, chat replies disabled.");

        var tasks = new List<Task> { chat.RunAsync(ct) };
        if (settings.OverlayEnabled)
            tasks.Add(new OverlayServer(Game, _feed, _chatLog, settings).RunAsync(ct));
        _botTask = Task.WhenAll(tasks);
    }

    public async Task DisconnectAsync()
    {
        var cts = _botCts;
        if (cts == null) return;

        cts.Cancel();
        try { if (_botTask != null) await _botTask; }
        catch (Exception ex) { AppLog.Write($"[bot] stopped with error: {ex.Message}"); }

        _botCts = null;
        _botTask = null;
        _chat = null;
        _settings = null;
        Game.SetEncounters(EncounterMode.Normal, TimeSpan.Zero); // don't leave an effect running with nobody in control
        AppLog.Write("Disconnected.");
    }

    private static async Task SafeSendAsync(TwitchChatClient chat, string message)
    {
        try { await chat.SendAsync(message); }
        catch (Exception ex) { AppLog.Write($"[chat] couldn't send message: {ex.Message}"); }
    }

    /// <summary>A timed encounter effect ran out on its own: log it and tell chat (not a reply, a standalone message).</summary>
    private void OnEffectEnded(string desc)
    {
        AppLog.Write($"[game] The {desc} effect has worn off.");
        var chat = _chat;
        if (chat == null || _settings is not { ReplyInChat: true }) return;
        _ = SafeSendAsync(chat, $"The {desc} effect has worn off. Encounters are back to normal!");
    }

    /// <summary>Synchronous teardown for window close.</summary>
    public void Shutdown()
    {
        try { _botCts?.Cancel(); _botTask?.Wait(2000); } catch { }
        try { _monitorCts?.Cancel(); _monitorTask?.Wait(2000); } catch { }
        Game.Shutdown();
    }
}