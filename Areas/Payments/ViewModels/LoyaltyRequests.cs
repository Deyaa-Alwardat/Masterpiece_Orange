using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

public class SaveOfferRequest
{
    [StringLength(30), RegularExpression("^[A-Za-z0-9-]+$")]
    public string? Code { get; set; }

    [Required, StringLength(100, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Description { get; set; }

    [Required, RegularExpression("^(public|member|reward)$")]
    public string Audience { get; set; } = "public";

    [Required, RegularExpression("^(percent|fixed)$")]
    public string DiscountType { get; set; } = "percent";

    [Range(typeof(decimal), "0.01", "1000000")]
    public decimal DiscountValue { get; set; }

    [Range(typeof(decimal), "0", "1000000")]
    public decimal MaxDiscount { get; set; }

    [Range(typeof(decimal), "0", "1000000")]
    public decimal MinSpend { get; set; }

    [Required, RegularExpression("^(space|consultation|any)$")]
    public string AppliesTo { get; set; } = "any";

    [Required, RegularExpression("^(nexus|owner)$")]
    public string ProviderType { get; set; } = "nexus";

    [Range(1, 1000000)]
    public int? PointsCost { get; set; }

    [Range(0, 1000)]
    public int PerUserLimit { get; set; } = 1;

    [Range(0, 1000000)]
    public int TotalLimit { get; set; }

    [Range(0, 10000)]
    public int MinCompletedBookings { get; set; }

    [Range(1, int.MaxValue)]
    public int? SpaceId { get; set; }

    [Range(1, int.MaxValue)]
    public int? ExpertId { get; set; }

    public DateOnly? ExpiresAt { get; set; }
    public bool IsActive { get; set; } = true;
}

public class ValidateOfferRequest
{
    [Required, StringLength(30)]
    public string Code { get; set; } = string.Empty;

    [Required, RegularExpression("^(space|consultation)$")]
    public string Kind { get; set; } = "space";

    [Range(typeof(decimal), "0.01", "1000000")]
    public decimal Amount { get; set; }

    [Range(1, int.MaxValue)]
    public int? SpaceId { get; set; }

    [Range(1, int.MaxValue)]
    public int? ExpertId { get; set; }
}

public record OfferResponse(int Id, string? Code, string Title, string? Description, string Audience,
    string DiscountType, decimal DiscountValue, decimal MaxDiscount, decimal MinSpend, string AppliesTo,
    string ProviderType, int? PointsCost, int PerUserLimit, int TotalLimit, int MinCompletedBookings,
    int? SpaceId, int? ExpertId, bool IsActive, DateOnly? ExpiresAt, string State, string? StateReason, int UsedCount);
public record CouponResponse(int Id, int OfferId, string Code, string Title, string? Description,
    string Status, DateOnly? ExpiresAt, DateTime CreatedAt, DateTime? UsedAt);
public record PointsLedgerResponse(int Id, int Points, string Reason, string Description, DateTime CreatedAt);
public record PassSnapshotResponse(int Balance, int Earned, int Redeemed, int Reversed, int Completed,
    int PointsPerJod, IReadOnlyList<OfferResponse> Offers, IReadOnlyList<CouponResponse> Coupons,
    IReadOnlyList<PointsLedgerResponse> Ledger);
public record OfferValidationResponse(int OfferId, int? CouponId, string Code, string Title,
    decimal Discount, decimal PayableAmount, string ProviderType);
