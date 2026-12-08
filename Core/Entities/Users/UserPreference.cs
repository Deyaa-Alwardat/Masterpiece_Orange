namespace NEXUS_Masterpiece_Orange.Core.Entities.Users;

public class UserPreference
{
    public int UserId { get; set; }
    public bool EmailNotifications { get; set; } = true;
    public bool PushNotifications { get; set; } = false;
    public bool BookingAlerts { get; set; } = true;
    public bool MarketingEmails { get; set; } = false;
    public string TimeZone { get; set; } = "Asia/Amman";
    public byte[] RowVersion { get; set; } = [];
}
