using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Navigation;
using System.Windows.Threading;
using Interactive8.Chat;
using Interactive8.Overlay;

namespace Interactive8;

public partial class MainWindow : Window
{
    private static readonly string[] CommandNames = { "givegil", "takegil", "heal", "damage", "encounters", "color" };
    private static readonly string[] Levels = Enum.GetNames<PermissionLevel>();

    private readonly string _settingsPath = Settings.DefaultPath;
    private readonly Settings _settings;
    private readonly BotService _bot = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly Dictionary<string, (CheckBox On, ComboBox Level)> _rows = new();
    private bool _loading = true;
    private string _lastColor = "";

    public MainWindow()
    {
        InitializeComponent();

        AppLog.Message += line => Dispatcher.InvokeAsync(() => AppendLog(line));
        _settings = Settings.LoadOrCreate(_settingsPath);

        BuildCommandRows();
        LoadIntoUi();
        _loading = false;
        UpdateUrl();

        _timer.Tick += (_, _) => RefreshStatus();
        Loaded += (_, _) =>
        {
            _bot.StartMonitor();
            _timer.Start();
            AppLog.Write($"Settings: {_settingsPath}");
        };
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _timer.Stop();
        _bot.Shutdown();
        base.OnClosing(e);
    }

    // ---------- settings <-> UI ----------

    private void BuildCommandRows()
    {
        foreach (var name in CommandNames)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3) };
            var on = new CheckBox { Width = 90, VerticalAlignment = VerticalAlignment.Center };
            var label = new TextBlock { Text = "!" + name, Width = 110, VerticalAlignment = VerticalAlignment.Center };
            var level = new ComboBox { Width = 130, ItemsSource = Levels };
            row.Children.Add(on);
            row.Children.Add(label);
            row.Children.Add(level);
            CommandRows.Children.Add(row);
            _rows[name] = (on, level);
        }
    }

    private void LoadIntoUi()
    {
        ChannelBox.Text = _settings.Channel;
        BotBox.Text = _settings.BotUsername;
        TokenBox.Password = _settings.OAuthToken;
        ReplyBox.IsChecked = _settings.ReplyInChat;

        foreach (var (name, (on, level)) in _rows)
        {
            on.IsChecked = _settings.IsEnabled(name);
            var current = Enum.TryParse<PermissionLevel>(_settings.PermissionFor(name), true, out var parsed)
                ? parsed
                : PermissionLevel.Everyone;
            level.SelectedItem = current.ToString();
        }

        UserCdBox.Text = _settings.UserCooldownSeconds.ToString();
        GlobalCdBox.Text = _settings.GlobalCooldownSeconds.ToString();
        MaxGilBox.Text = _settings.MaxGilPerCommand.ToString();
        DefaultGilBox.Text = _settings.DefaultGilAmount.ToString();
        DamagePctBox.Text = _settings.DefaultDamagePercent.ToString();
        EncSecondsBox.Text = _settings.EncounterEffectSeconds.ToString();

        OverlayBox.IsChecked = _settings.OverlayEnabled;
        PortBox.Text = _settings.OverlayPort.ToString();
        LayoutBox.SelectedIndex = string.Equals(_settings.OverlayLayout, "Horizontal", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        ChatBoxCheck.IsChecked = _settings.ChatBoxEnabled;
        BlankCheck.IsChecked = _settings.BlankSourceEnabled;
        ColorBox.ItemsSource = ColorPresets.All.Select(p => $"{p.Label}   ({p.ChatNames})").Append("Custom").ToList();
        OpacitySlider.Value = _settings.WindowOpacity;
        ShowColor(_settings.WindowColor);
    }

    private bool TryNumber(TextBox box, string label, int min, int max, out int value)
    {
        if (int.TryParse(box.Text.Trim().Replace(",", ""), out value) && value >= min && value <= max)
            return true;
        MessageBox.Show(this, $"{label} must be a number between {min:N0} and {max:N0}.", "Interactive8",
            MessageBoxButton.OK, MessageBoxImage.Warning);
        return false;
    }

    /// <summary>Validates the UI and copies it into the shared Settings object (which the running bot also uses).</summary>
    private bool CollectFromUi()
    {
        if (!TryNumber(UserCdBox, "Viewer cooldown", 0, 86400, out var userCd)) return false;
        if (!TryNumber(GlobalCdBox, "Global cooldown", 0, 86400, out var globalCd)) return false;
        if (!TryNumber(MaxGilBox, "Max gil per command", 1, 99_999_999, out var maxGil)) return false;
        if (!TryNumber(DefaultGilBox, "Default gil amount", 1, 99_999_999, out var defGil)) return false;
        if (!TryNumber(DamagePctBox, "Default damage percent", 1, 100, out var dmg)) return false;
        if (!TryNumber(EncSecondsBox, "Encounter effect duration", 5, 3600, out var encSec)) return false;
        if (!TryNumber(PortBox, "Overlay port", 1024, 65535, out var port)) return false;

        _settings.Channel = ChannelBox.Text.Trim().TrimStart('#');
        _settings.BotUsername = BotBox.Text.Trim();
        _settings.OAuthToken = TokenBox.Password.Trim();
        _settings.ReplyInChat = ReplyBox.IsChecked == true;

        // Build fresh dictionaries and swap them in, so the chat thread never sees one mid-edit.
        var enabled = new Dictionary<string, bool>();
        var permissions = new Dictionary<string, string>();
        foreach (var (name, (on, level)) in _rows)
        {
            enabled[name] = on.IsChecked == true;
            permissions[name] = level.SelectedItem as string ?? nameof(PermissionLevel.Everyone);
        }
        _settings.Enabled = enabled;
        _settings.Permissions = permissions;

        _settings.UserCooldownSeconds = userCd;
        _settings.GlobalCooldownSeconds = globalCd;
        _settings.MaxGilPerCommand = maxGil;
        _settings.DefaultGilAmount = defGil;
        _settings.DefaultDamagePercent = dmg;
        _settings.EncounterEffectSeconds = encSec;
        _settings.OverlayEnabled = OverlayBox.IsChecked == true;
        _settings.OverlayPort = port;
        _settings.ChatBoxEnabled = ChatBoxCheck.IsChecked == true;
        _settings.BlankSourceEnabled = BlankCheck.IsChecked == true;
        if (ColorBox.SelectedIndex >= 0 && ColorBox.SelectedIndex < ColorPresets.All.Count)
            _settings.WindowColor = ColorPresets.All[ColorBox.SelectedIndex].Key;
        else
        {
            var custom = ColorPresets.Normalize(CustomColorBox.Text);
            if (custom == null || !custom.StartsWith('#'))
            {
                MessageBox.Show(this, "Custom window color must be a hex color like #ff8800.", "Interactive8",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            _settings.WindowColor = custom;
        }
        _settings.WindowOpacity = (int)OpacitySlider.Value;
        _lastColor = _settings.WindowColor;
        _settings.OverlayLayout = LayoutBox.SelectedIndex == 1 ? "Horizontal" : "Vertical";
        return true;
    }

    private bool SaveSettings()
    {
        if (!CollectFromUi()) return false;
        try
        {
            _settings.Save(_settingsPath);
            SaveStatus.Text = $"Saved {DateTime.Now:HH:mm:ss}";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Couldn't save settings: " + ex.Message, "Interactive8",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    // ---------- events ----------

    private void Save_Click(object sender, RoutedEventArgs e) => SaveSettings();

    private void Connect_Click(object sender, RoutedEventArgs e)
    {
        if (!SaveSettings()) return;
        if (string.IsNullOrWhiteSpace(_settings.Channel))
        {
            MessageBox.Show(this, "Enter your Twitch channel on the Twitch tab first.", "Interactive8",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        _bot.Connect(_settings);
        RefreshStatus();
    }

    private async void Disconnect_Click(object sender, RoutedEventArgs e)
    {
        DisconnectBtn.IsEnabled = false;
        await _bot.DisconnectAsync();
        RefreshStatus();
    }

    private async void Probe_Click(object sender, RoutedEventArgs e)
    {
        var text = await Task.Run(() => _bot.Game.Probe());
        AppendLog("--- probe ---\n" + text.TrimEnd() + "\n--- end probe ---");
    }

    private void ClearLog_Click(object sender, RoutedEventArgs e) => LogBox.Clear();

    private void Link_Navigate(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    private void OverlayInput_Changed(object sender, RoutedEventArgs e)
    {
        if (!_loading) UpdateUrl();
    }

    private void ShowColor(string value)
    {
        _lastColor = value;
        var i = ColorPresets.All.ToList().FindIndex(p => p.Key == value);
        if (i >= 0) { ColorBox.SelectedIndex = i; CustomColorBox.Text = ""; }
        else { ColorBox.SelectedIndex = ColorPresets.All.Count; CustomColorBox.Text = value; }
    }

    private void ColorBox_Changed(object sender, SelectionChangedEventArgs e)
    {
        // The custom color field and opacity slider only appear when "Custom" is selected.
        var custom = ColorBox.SelectedIndex == ColorPresets.All.Count;
        CustomPanel.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        if (custom && string.IsNullOrWhiteSpace(CustomColorBox.Text)) CustomColorBox.Text = "#2848b0";
    }

    private void UpdateUrl()
    {
        var ok = int.TryParse(PortBox.Text.Trim(), out var port);
        var root = ok ? $"http://localhost:{port}" : null;
        UrlBox.Text = root != null ? root + "/" : "(enter a valid port)";
        ChatUrlBox.Text = root == null ? "" : ChatBoxCheck.IsChecked == true ? root + "/chat" : "(turned off)";
        BlankUrlBox.Text = root == null ? "" : BlankCheck.IsChecked == true ? root + "/blank" : "(turned off)";
    }

    private void CopyUrl_Click(object sender, RoutedEventArgs e)
    {
        var box = FindName((string)((FrameworkElement)sender).Tag) as TextBox;
        if (box == null || !box.Text.StartsWith("http")) return;
        try { Clipboard.SetText(box.Text); } catch (System.Runtime.InteropServices.COMException) { }
    }

    // ---------- status ----------

    private void AppendLog(string line)
    {
        if (LogBox.Text.Length > 60_000) LogBox.Text = LogBox.Text[^30_000..];
        LogBox.AppendText(line + Environment.NewLine);
        LogBox.ScrollToEnd();
    }

    private void RefreshStatus()
    {
        var snap = _bot.Game.Snapshot();

        GameDot.Fill = snap.Attached ? Brushes.LimeGreen : Brushes.Gray;
        GameText.Text = snap.Attached ? "FF8: attached" : "FF8: not running";

        if (_bot.ChatConnected)
        {
            ChatDot.Fill = Brushes.LimeGreen;
            ChatText.Text = "Twitch: connected";
        }
        else if (_bot.IsRunning)
        {
            ChatDot.Fill = Brushes.Orange;
            ChatText.Text = "Twitch: connecting...";
        }
        else
        {
            ChatDot.Fill = Brushes.Gray;
            ChatText.Text = "Twitch: disconnected";
        }

        if (_settings.WindowColor != _lastColor) ShowColor(_settings.WindowColor); // changed by chat

        GilText.Text = snap.Attached ? $"Gil: {snap.Gil:N0}" : "Gil: -";
        EffectText.Text = snap.Effect != null
            ? $"Active effect: {snap.Effect} ({snap.EffectSecondsLeft}s left)"
            : "No active effect";

        ConnectBtn.IsEnabled = !_bot.IsRunning;
        DisconnectBtn.IsEnabled = _bot.IsRunning;
    }
}