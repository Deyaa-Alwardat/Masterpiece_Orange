using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

public sealed class MemberMessagesPage : MemberBookingsPage
{
    public MemberMessagesPage() { Title = "Messages"; Subtitle = "Your workspace owners and experts, in one inbox."; }
    public string PortalRole { get; set; } = "user";
    public bool CanSend { get; set; } = true;
    public string MeetingsUrl => PortalRole switch { "company" => "/Companies/Bookings", "expert" => "/Experts/Meetings", "owner" => "/Owners/Bookings", _ => "/Users/Bookings" };
    public string SupportUrl => PortalRole switch { "company" => "/Companies/Settings#contact-support", "expert" => "/Experts/Settings#contact-support", "owner" => "/Owners/Settings", _ => "/Users/Settings#contact-support" };
    public bool CanReply => CanSend && Selected?.Writable != false;
    public string ReplyUnavailableReason => !CanSend ? "Your expert profile must be approved before sending messages. Your history is still available to read." : "This contact is currently unavailable. Your conversation is still available to read.";
    public int UserId { get; set; }
    public string Q { get; set; } = "";
    public bool UnreadOnly { get; set; }
    public int Page { get; set; } = 1;
    public bool HasNext { get; set; }
    public int UnreadCount { get; set; }
    public List<MemberThread> Threads { get; set; } = [];
    public MemberThread? Selected { get; set; }
    public List<MemberMessage> Messages { get; set; } = [];
    public List<MemberMessageContact> Contacts { get; set; } = [];
    public bool HasEarlier { get; set; }
    public bool BrowsingEarlier { get; set; }
    public string Draft { get; set; } = "";
    public string? Error { get; set; }
    public MemberStartMessage StartForm { get; set; } = new() { RequestId = Guid.NewGuid() };
    public bool OpenStart { get; set; }
    public Guid SendRequestId { get; set; } = Guid.NewGuid();
}
public sealed class MemberThread
{
    public int Id { get; set; }
    public string Subject { get; set; } = "";
    public string OtherName { get; set; } = "";
    public string OtherRole { get; set; } = "";
    public string? Workspace { get; set; }
    public string? Preview { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int LastMessageId { get; set; }
    public int Unread { get; set; }
    public bool Writable { get; set; } = true;
}
public sealed record MemberMessage(int Id, int SenderId, string SenderName, string Body, DateTime SentAt);
public sealed record MemberMessageContact(string Key, string Name, string Context);
public sealed class MemberSendMessage
{
    [Range(1, int.MaxValue)] public int ThreadId { get; set; }
    public Guid RequestId { get; set; }
    [Required, StringLength(2000, MinimumLength = 1)] public string Body { get; set; } = "";
}
public sealed class MemberStartMessage
{
    [Required, RegularExpression("^(spaces|sessions|clients|guests):[1-9][0-9]{0,9}$")] public string Contact { get; set; } = "";
    [Required, StringLength(150, MinimumLength = 3)] public string Subject { get; set; } = "";
    [Required, StringLength(2000, MinimumLength = 1)] public string Body { get; set; } = "";
    public Guid RequestId { get; set; }
}
public sealed class MemberMessageException(string message) : Exception(message);
