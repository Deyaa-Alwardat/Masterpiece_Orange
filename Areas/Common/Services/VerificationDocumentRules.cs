namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

public static class VerificationDocumentRules
{
    private const string PortfolioNotePrefix = "expert: Portfolio URL: ";

    public static string? ValidatePortfolioUrl(string role, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (role != "expert" || !TryPortfolioUrl(value.Trim(), out var url))
            throw new InvalidOperationException("Enter a valid HTTPS portfolio link.");
        return url;
    }

    public static string PortfolioNote(string url) => PortfolioNotePrefix + url;

    public static string? ReadPortfolioUrl(string? note) => note?.StartsWith(PortfolioNotePrefix, StringComparison.Ordinal) == true
        && TryPortfolioUrl(note[PortfolioNotePrefix.Length..], out var url) ? url : null;

    private static bool TryPortfolioUrl(string value, out string? url)
    {
        url = null;
        if (value.Length > 270 || value.Any(char.IsWhiteSpace) || value.Contains('\\') ||
            !Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrWhiteSpace(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo) || uri.AbsoluteUri.Length > 270) return false;
        url = uri.AbsoluteUri;
        return true;
    }

    public static IReadOnlyList<string> Resolve(string role, IReadOnlyList<string> types, string? legacyType, int count, bool hasPortfolioLink = false)
    {
        var resolved = types.Count > 0 ? types.ToArray()
            : role == "owner" ? [] : Enumerable.Repeat(legacyType ?? "", count).ToArray();
        var proofCount = count + (hasPortfolioLink && role == "expert" ? 1 : 0);
        if (role == "expert" && proofCount < 1)
            throw new InvalidOperationException("Attach a CV or professional certificate, or enter a portfolio link.");
        if (proofCount is < 1 or > 3 || resolved.Length != count)
            throw new InvalidOperationException("Choose a document type for each file.");
        foreach (var type in resolved)
        {
            var valid = role switch
            {
                "owner" => type is "Property ownership deed" or "Lease contract" or "Business licence" or "Other",
                "expert" => type is "CV" or "Portfolio" or "Professional certificate",
                "company" => type is "Commercial registration" or "Tax certificate" or "Chamber of commerce card" or "Other",
                _ => false
            };
            if (!valid) throw new InvalidOperationException("Choose a valid document type for each file.");
        }
        if (role == "owner")
        {
            if (!resolved.Any(t => t is "Property ownership deed" or "Lease contract"))
                throw new InvalidOperationException("Upload a property ownership deed or lease contract.");
            if (!resolved.Contains("Business licence"))
                throw new InvalidOperationException("Upload a business licence as well as your property ownership deed or lease contract.");
        }
        return resolved;
    }
}
