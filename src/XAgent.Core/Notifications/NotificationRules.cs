using XAgent.Core.Events;
using XAgent.Core.Orchestration;
using XAgent.Core.Posts;

namespace XAgent.Core.Notifications;

public static class NotificationRules
{
    // previousOutcome: the run before this one for the same agent and post (or the same scheduled agent).
    public static Notification? For(AgentEvent record, StepOutcome? previousOutcome = null)
    {
        ArgumentNullException.ThrowIfNull(record);
        return record.Outcome switch
        {
            StepOutcome.Done when record.ToStatus == PostStatus.Reviewed =>
                new Notification(Recipient.Marketer, $"Черновик ждёт одобрения: пост {record.PostId}.", record.PostId),

            // A failing step repeats every tick; only the first failure in a row is worth a message.
            StepOutcome.Failed when previousOutcome != StepOutcome.Failed =>
                new Notification(Recipient.Developer, FailureText(record), record.PostId),

            _ => null
        };
    }

    private static string FailureText(AgentEvent record)
    {
        var where = record.PostId is { } postId ? $" на посте {postId}" : "";
        var error = record.Detail ?? "без текста ошибки";
        return $"{record.AgentKind} «{record.AgentName}» упал{where}: {error}";
    }
}
