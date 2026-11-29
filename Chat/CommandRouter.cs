using Interactive8.Game;
using Interactive8.Overlay;

namespace Interactive8.Chat;

/// <summary>Parses chat messages into game actions, enforcing permissions, limits and cooldowns.</summary>
public sealed class CommandRouter
{
    private readonly Settings _settings;
    private readonly Ff8Game _game;
    private readonly Dictionary<string, DateTime> _userLast = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _globalLast = DateTime.MinValue;
    private readonly object _lock = new();
    private readonly EventFeed _feed;

    public CommandRouter(Settings settings, Ff8Game game, EventFeed feed)
    {
        _settings = settings;
        _game = game;
        _feed = feed;
    }

    /// <summary>Returns a reply for chat, or null if the message isn't one of our commands.</summary>
    public string? Handle(ChatUser user, string text)
    {
        text = text.Trim();
        if (!text.StartsWith('!')) return null;

        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var command = parts[0][1..].ToLowerInvariant();
        var args = parts.Skip(1).ToArray();

        if (command is "help" or "commands")
            return $"@{user.Name} commands: !givegil [n] | !takegil [n] | !heal [name|1-3|all] [%] | " +
                   "!damage [name|1-3|all] [%] | !encounters more|less|none|normal | !color 1-16|x|#hex";

        if (command is not ("givegil" or "takegil" or "heal" or "damage" or "encounters" or "color"))
            return null; // not ours (could be another bot's command)

        if (!_settings.IsEnabled(command))
            return $"@{user.Name} !{command} is turned off right now.";

        var required = RequiredLevel(command);
        if (user.Level < required)
            return $"@{user.Name} sorry, !{command} is only for {required} and above.";

        var wait = CheckCooldown(user);
        if (wait > 0) return $"@{user.Name} easy there! Try again in {wait}s.";

        var result = command switch
        {
            "givegil" => Gil(args, +1),
            "takegil" => Gil(args, -1),
            "heal" => Hp(args, heal: true),
            "damage" => Hp(args, heal: false),
            "color" => Color(args),
            _ => Encounters(args),
        };

        if (result.Ok)
        {
            StampCooldown(user);
            _feed.Add(user.Name, result.Message);
        }
        return $"@{user.Name} {result.Message}";
    }

    private PermissionLevel RequiredLevel(string command)
    {
        if (Enum.TryParse<PermissionLevel>(_settings.PermissionFor(command), ignoreCase: true, out var level))
            return level;
        return PermissionLevel.Everyone;
    }

    // ---- cooldowns (broadcaster is exempt) ----

    private int CheckCooldown(ChatUser user)
    {
        if (user.Level == PermissionLevel.Broadcaster) return 0;
        lock (_lock)
        {
            var now = DateTime.UtcNow;
            var wait = 0.0;
            wait = Math.Max(wait, (_globalLast.AddSeconds(_settings.GlobalCooldownSeconds) - now).TotalSeconds);
            if (_userLast.TryGetValue(user.Name, out var last))
                wait = Math.Max(wait, (last.AddSeconds(_settings.UserCooldownSeconds) - now).TotalSeconds);
            return wait > 0 ? (int)Math.Ceiling(wait) : 0;
        }
    }

    private void StampCooldown(ChatUser user)
    {
        if (user.Level == PermissionLevel.Broadcaster) return;
        lock (_lock)
        {
            var now = DateTime.UtcNow;
            _globalLast = now;
            _userLast[user.Name] = now;
        }
    }

    // ---- commands ----

    private GameResult Gil(string[] args, int sign)
    {
        var name = sign > 0 ? "givegil" : "takegil";
        var amount = _settings.DefaultGilAmount;
        if (args.Length > 0 && !int.TryParse(args[0].Replace(",", ""), out amount))
            return new GameResult(false, $"try !{name} 500 (max {_settings.MaxGilPerCommand:N0} per command).");
        if (amount <= 0)
            return new GameResult(false, $"pick a positive amount, like !{name} 500.");

        var capped = amount > _settings.MaxGilPerCommand;
        if (capped) amount = _settings.MaxGilPerCommand;

        var result = _game.ChangeGil(sign * amount);
        if (capped && result.Ok)
            result = new GameResult(true, result.Message + $" (max {_settings.MaxGilPerCommand:N0} per command)");
        return result;
    }

    private GameResult Hp(string[] args, bool heal)
    {
        var percent = heal ? 100 : _settings.DefaultDamagePercent;
        Target target = Target.Everyone;

        foreach (var arg in args)
        {
            var a = arg.TrimEnd('%');
            if (int.TryParse(a, out var n) && (arg.EndsWith('%') || n > 3))
            {
                percent = n;
            }
            else if (!Target.TryParse(arg, out target))
            {
                return new GameResult(false, $"I don't know '{arg}'. Try a name (Squall, Zell...), a party slot 1-3, or all.");
            }
        }
        return _game.ChangeHp(target, heal, percent);
    }

    private GameResult Color(string[] args)
    {
        var usage = ColorPresets.Usage;
        if (args.Length == 0)
            return new GameResult(false, $"the window color is {ColorPresets.Describe(_settings.WindowColor)}; {usage}");
        var value = ColorPresets.Normalize(args[0]);
        if (value == null) return new GameResult(false, $"I don't know '{args[0]}'. {usage}");
        _settings.WindowColor = value;
        return new GameResult(true, $"overlay window color set to {ColorPresets.Describe(value)}.");
    }

    private GameResult Encounters(string[] args)
    {
        var mode = args.Length > 0 ? args[0].ToLowerInvariant() : "";
        var duration = TimeSpan.FromSeconds(Math.Max(5, _settings.EncounterEffectSeconds));
        return mode switch
        {
            "more" or "up" or "raise" or "high" => _game.SetEncounters(EncounterMode.Double, duration),
            "less" or "down" or "lower" or "half" => _game.SetEncounters(EncounterMode.Half, duration),
            "none" or "off" => _game.SetEncounters(EncounterMode.None, duration),
            "normal" or "reset" => _game.SetEncounters(EncounterMode.Normal, duration),
            _ => new GameResult(false, "try !encounters more, less, none or normal."),
        };
    }
}