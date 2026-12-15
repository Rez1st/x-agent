namespace XAgent.Core.Notifications;

public sealed record Notification(Recipient Recipient, string Text, Guid? PostId = null);
