namespace Interactive8.Overlay;

public sealed record FeedEntry(string User, string Text, long UnixSeconds);

/// <summary>Thread-safe ring of the most recent successful chat actions, shown on the overlay.</summary>
public sealed class EventFeed
{
    private readonly object _lock = new();
    private readonly LinkedList<FeedEntry> _entries = new();
    private const int Capacity = 20;

    public void Add(string user, string text)
    {
        lock (_lock)
        {
            _entries.AddFirst(new FeedEntry(user, text, DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
            while (_entries.Count > Capacity) _entries.RemoveLast();
        }
    }

    public List<FeedEntry> Recent(int count)
    {
        lock (_lock) return _entries.Take(count).ToList();
    }
}