namespace Interactive8.Chat;

public enum PermissionLevel { Everyone, Subscriber, Vip, Moderator, Broadcaster }

public sealed record ChatUser(string Name, PermissionLevel Level);