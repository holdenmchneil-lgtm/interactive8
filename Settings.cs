using System.IO;
using System.Text.Json;

namespace Interactive8;

public sealed class Settings
{
    /// <summary>Twitch channel to join (without the #).</summary>
    public string Channel { get; set; } = "";

    /// <summary>Account the bot speaks as. Empty = the channel's own name.</summary>
    public string BotUsername { get; set; } = "";

    /// <summary>"oauth:xxxx" chat token. Empty = read-only (commands work, no chat replies).</summary>
    public string OAuthToken { get; set; } = "";

    public bool ReplyInChat { get; set; } = true;

    /// <summary>Serve the OBS browser-source overlay at http://localhost:OverlayPort/.</summary>
    public bool OverlayEnabled { get; set; } = true;
    public int OverlayPort { get; set; } = 8008;
    /// <summary>"Vertical" (stacked panels) or "Horizontal" (wide bar like Interactive Seven).</summary>
    public string OverlayLayout { get; set; } = "Vertical";

    /// <summary>Serve the fixed-size chat box at /chat.</summary>
    public bool ChatBoxEnabled { get; set; } = true;
    /// <summary>Serve an empty window panel at /blank, for people who want their own backdrop.</summary>
    public bool BlankSourceEnabled { get; set; } = false;
    /// <summary>Window color: a game preset key ("7", "9-blue", "10-2"...) or a custom "#rrggbb". Chat's !color changes this.</summary>
    public string WindowColor { get; set; } = "7";
    /// <summary>Opacity (0-100) of a custom window color. Presets use their own.</summary>
    public int WindowOpacity { get; set; } = 90;

    public int UserCooldownSeconds { get; set; } = 30;
    public int GlobalCooldownSeconds { get; set; } = 3;

    public int MaxGilPerCommand { get; set; } = 50_000;
    public int DefaultGilAmount { get; set; } = 1_000;
    public int DefaultDamagePercent { get; set; } = 25;
    public int EncounterEffectSeconds { get; set; } = 60;

    /// <summary>Per-command switch. Missing = enabled.</summary>
    public Dictionary<string, bool> Enabled { get; set; } = new();

    /// <summary>Minimum viewer level per command: Everyone, Subscriber, Vip, Moderator, Broadcaster. Missing = Everyone.</summary>
    public Dictionary<string, string> Permissions { get; set; } = new();

    /// <summary>Required viewer level for a command. !color defaults to moderators so chat can't spam it.</summary>
    public string PermissionFor(string command) =>
        Permissions.TryGetValue(command, out var p) ? p
        : command == "color" ? nameof(Chat.PermissionLevel.Moderator) : nameof(Chat.PermissionLevel.Everyone);

    public bool IsEnabled(string command) => !Enabled.TryGetValue(command, out var on) || on;

    // Stored per user so it works even when the exe lives somewhere read-only.
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Interactive8", "settings.json");

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true,
    };

    public static Settings LoadOrCreate(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Options) ?? new Settings();
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            AppLog.Write($"Couldn't read settings ({ex.Message}); using defaults.");
        }
        return new Settings();
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, Options));
    }
}