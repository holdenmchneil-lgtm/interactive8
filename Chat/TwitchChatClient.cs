using System.IO;
using System.Net.Security;
using System.Net.Sockets;

namespace Interactive8.Chat;

/// <summary>Minimal Twitch IRC client (TLS, tags). Reconnects automatically.</summary>
public sealed class TwitchChatClient
{
    private readonly string _channel;
    private readonly string _nick;
    private readonly string? _token;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private StreamWriter? _writer;

    public bool CanSend => _token != null;

    /// <summary>True once Twitch has accepted the login (welcome message received).</summary>
    public bool IsConnected { get; private set; }

    public Func<ChatUser, string, Task>? OnMessage { get; set; }

    public TwitchChatClient(Settings settings)
    {
        _channel = settings.Channel.Trim().TrimStart('#').ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(settings.OAuthToken))
        {
            var t = settings.OAuthToken.Trim();
            _token = t.StartsWith("oauth:", StringComparison.OrdinalIgnoreCase) ? t : "oauth:" + t;
            _nick = string.IsNullOrWhiteSpace(settings.BotUsername) ? _channel : settings.BotUsername.Trim().ToLowerInvariant();
        }
        else
        {
            _nick = "justinfan" + Random.Shared.Next(10000, 99999); // anonymous read-only
        }
    }

    public async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await ConnectAndReadAsync(ct);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                AppLog.Write($"[chat] disconnected: {ex.Message}");
            }

            _writer = null;
            IsConnected = false;
            try { await Task.Delay(TimeSpan.FromSeconds(5), ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task ConnectAndReadAsync(CancellationToken ct)
    {
        AppLog.Write($"[chat] connecting to #{_channel} as {_nick}...");
        using var tcp = new TcpClient();
        await tcp.ConnectAsync("irc.chat.twitch.tv", 6697, ct);
        using var ssl = new SslStream(tcp.GetStream(), false);
        await ssl.AuthenticateAsClientAsync("irc.chat.twitch.tv");
        using var reader = new StreamReader(ssl);
        var writer = new StreamWriter(ssl) { NewLine = "\r\n", AutoFlush = true };
        _writer = writer;

        await SendRawAsync("CAP REQ :twitch.tv/tags twitch.tv/commands");
        await SendRawAsync($"PASS {_token ?? "SCHMOOPIIE"}");
        await SendRawAsync($"NICK {_nick}");
        await SendRawAsync($"JOIN #{_channel}");

        while (!ct.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(ct);
            if (line == null) throw new IOException("connection closed");
            await HandleLineAsync(line);
        }
    }

    private async Task HandleLineAsync(string line)
    {
        var rest = line;
        string? tags = null;
        if (rest.StartsWith('@'))
        {
            var sp = rest.IndexOf(' ');
            if (sp < 0) return;
            tags = rest[1..sp];
            rest = rest[(sp + 1)..];
        }

        if (rest.StartsWith("PING"))
        {
            await SendRawAsync("PONG :tmi.twitch.tv");
            return;
        }

        var prefix = "";
        if (rest.StartsWith(':'))
        {
            var sp = rest.IndexOf(' ');
            if (sp < 0) return;
            prefix = rest[1..sp];
            rest = rest[(sp + 1)..];
        }

        var sp2 = rest.IndexOf(' ');
        var command = sp2 < 0 ? rest : rest[..sp2];
        var args = sp2 < 0 ? "" : rest[(sp2 + 1)..];

        switch (command)
        {
            case "RECONNECT":
                throw new IOException("server asked us to reconnect");
            case "001":
                IsConnected = true;
                AppLog.Write("[chat] connected.");
                break;
            case "NOTICE" when args.Contains("Login authentication failed"):
                throw new InvalidOperationException("Twitch rejected the OAuth token.");
            case "PRIVMSG":
                var colon = args.IndexOf(" :", StringComparison.Ordinal);
                if (colon < 0) return;
                var text = args[(colon + 2)..];
                var login = prefix.Split('!')[0];
                var user = BuildUser(login, tags);
                if (OnMessage != null) await OnMessage(user, text);
                break;
        }
    }

    private ChatUser BuildUser(string login, string? tags)
    {
        var display = login;
        var level = PermissionLevel.Everyone;

        if (tags != null)
        {
            foreach (var pair in tags.Split(';'))
            {
                var eq = pair.IndexOf('=');
                if (eq < 0) continue;
                var key = pair[..eq];
                var value = pair[(eq + 1)..];
                if (key == "display-name" && value.Length > 0) display = value;
                else if (key == "badges")
                {
                    foreach (var badge in value.Split(','))
                    {
                        var name = badge.Split('/')[0];
                        var candidate = name switch
                        {
                            "broadcaster" => PermissionLevel.Broadcaster,
                            "moderator" => PermissionLevel.Moderator,
                            "vip" => PermissionLevel.Vip,
                            "subscriber" or "founder" => PermissionLevel.Subscriber,
                            _ => PermissionLevel.Everyone,
                        };
                        if (candidate > level) level = candidate;
                    }
                }
            }
        }

        if (login.Equals(_channel, StringComparison.OrdinalIgnoreCase)) level = PermissionLevel.Broadcaster;
        return new ChatUser(display, level);
    }

    private async Task SendRawAsync(string line)
    {
        var w = _writer;
        if (w == null) return;
        await _writeLock.WaitAsync();
        try { await w.WriteLineAsync(line); }
        finally { _writeLock.Release(); }
    }

    public Task SendAsync(string message)
    {
        if (!CanSend) return Task.CompletedTask;
        return SendRawAsync($"PRIVMSG #{_channel} :{message}");
    }
}