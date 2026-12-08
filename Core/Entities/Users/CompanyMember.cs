namespace NEXUS_Masterpiece_Orange.Core.Entities.Users;

public class CompanyMember
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public int? UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? JobTitle { get; set; }
    public bool IsAdmin { get; set; } = false;
}
