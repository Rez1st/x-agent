namespace XAgent.Core.Notifications;

public interface INotifier
{
    Task NotifyAsync(Notification notification, CancellationToken cancellationToken);
}
