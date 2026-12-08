namespace NEXUS_Masterpiece_Orange.Core.Entities.Users;

public class User
{
    public int Id { get; set; }
    public int? CompanyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");
    public string Role { get; set; } = "user";
    public string? Phone { get; set; }
    public string? City { get; set; }
    public string? Bio { get; set; }
    public byte[]? AvatarImage { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public string Status { get; set; } = "active";
    public DateTime CreatedAt { get; set; }
}
