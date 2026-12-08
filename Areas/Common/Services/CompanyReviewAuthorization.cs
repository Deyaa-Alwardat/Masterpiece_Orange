namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

// Created only after the company's protected review form has been verified.
public sealed record CompanyReviewAuthorization(int CompanyId, string SecurityStamp, int TargetId,
    string Kind, byte[] Version, DateTime ExpiresAt);
