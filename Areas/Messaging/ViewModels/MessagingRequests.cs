using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Messaging.ViewModels;

public class StartConversationRequest
{
    [Range(1, int.MaxValue)]
    public int SpaceId { get; set; }

    [Range(1, int.MaxValue)]
    public int OtherUserId { get; set; }

    [Required, StringLength(150, MinimumLength = 3)]
    public string Subject { get; set; } = string.Empty;
}

public class SendMessageRequest
{
    [Required, StringLength(2000, MinimumLength = 1)]
    public string Body { get; set; } = string.Empty;
}

public record MessagingThreadResponse(int Id, int? SpaceId, string Subject, DateTime CreatedAt,
    string? LastMessage, DateTime? LastMessageAt, int UnreadCount);
public record ThreadMessageResponse(int Id, int SenderId, string SenderName, string Body, DateTime SentAt);
public record StartedConversationResponse(int Id, int SpaceId, string Subject, DateTime CreatedAt);
