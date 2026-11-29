namespace Interactive8;

/// <summary>Process-wide log sink. The UI subscribes and shows lines on the Dashboard tab.</summary>
public static class AppLog
{
    public static event Action<string>? Message;

    public static void Write(string text) => Message?.Invoke($"{DateTime.Now:HH:mm:ss}  {text}");
}