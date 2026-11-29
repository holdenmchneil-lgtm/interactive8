namespace Interactive8.Overlay;

public sealed record ChatLine(string User, string Text);

/// <summary>The last few chat messages, shown by the chat-box overlay.</summary>
public sealed class ChatLog
{
    private readonly object _lock = new();
    private readonly List<ChatLine> _lines = new();
    private const int Capacity = 60;

    public void Add(string user, string text)
    {
        lock (_lock)
        {
            _lines.Add(new ChatLine(user, text));
            if (_lines.Count > Capacity) _lines.RemoveAt(0);
        }
    }

    /// <summary>Oldest first.</summary>
    public List<ChatLine> Recent(int count)
    {
        lock (_lock) return _lines.TakeLast(count).ToList();
    }
}