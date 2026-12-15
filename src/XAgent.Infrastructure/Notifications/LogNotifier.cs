using Microsoft.Extensions.Logging;
using XAgent.Core.Notifications;

namespace XAgent.Infrastructure.Notifications;

// First channel: the Worker log. Telegram replaces it in E10.4.
public sealed partial class LogNotifier(ILogger<LogNotifier> logger) : INotifier
{
    public Task NotifyAsync(Notification notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        LogNotification(logger, notification.Recipient, notification.Text);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Notify {Recipient}: {Text}")]
    private static partial void LogNotification(ILogger logger, Recipient recipient, string text);
}
