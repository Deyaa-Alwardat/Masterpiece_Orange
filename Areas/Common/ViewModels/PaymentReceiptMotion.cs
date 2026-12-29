namespace NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;

// Presentation only: callers construct this model only after an authoritative paid status.
public sealed record PaymentReceiptMotion(string Reference, string Purpose, string Provider,
    string Amount, string Currency, string ConfirmationLabel, string Notice,
    string? SecondaryLabel = null, string? SecondaryValue = null, DateTime? CompletedAt = null,
    IReadOnlyList<(string Description, string Value, bool Translate)>? Items = null,
    string? Discount = null, string? Rate = null);
