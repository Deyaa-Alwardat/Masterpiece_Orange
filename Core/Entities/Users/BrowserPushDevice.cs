namespace NEXUS_Masterpiece_Orange.Core.Entities.Users;

// One subscription belongs to one account on one browser, never to the whole computer.
public sealed class BrowserPushDevice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int UserId { get; set; }
    public string EndpointHash { get; set; } = "";
    public string ProtectedSubscription { get; set; } = "";
    public string SecurityStamp { get; set; } = "";
    public string Locale { get; set; } = "en";
    public bool Enabled { get; set; }
    public int FirstNotificationId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

// A durable receipt tracks retries and prevents completed deliveries from being resent.
public sealed class BrowserPushDelivery
{
    public Guid DeviceId { get; set; }
    public int NotificationId { get; set; }
    public int Attempts { get; set; }
    public DateTime RetryAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int? StatusCode { get; set; }
}
