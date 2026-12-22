namespace NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

internal sealed record AdminInvoiceReviewChecks(string Number, string Status, decimal Total, string Currency,
    bool LinesMatch, bool HasReference, bool ReferenceReused, bool PriorSuccess, bool IsSimulated);
internal sealed record AdminInvoiceReviewEntry(int Id, string AttemptStatus, decimal Amount, string Currency,
    bool CanApprove, string? Issue, AdminInvoiceReviewChecks Checks);
internal sealed record AdminInvoiceReviewResult(int Count, IReadOnlyList<AdminInvoiceReviewEntry> Entries);
