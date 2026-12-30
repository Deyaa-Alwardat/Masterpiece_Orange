namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

/// <summary>Original platform mark embedded in generated records, without any network dependency.</summary>
public static class NexusDocumentBrand
{
    public static Stream OpenLogo() => typeof(NexusDocumentBrand).Assembly.GetManifestResourceStream("Nexus.DocumentLogo")
        ?? throw new InvalidOperationException("The NEXUS document logo is missing.");
    public static string LogoDataUri()
    {
        using var source=OpenLogo(); using var bytes=new MemoryStream(); source.CopyTo(bytes);
        return "data:image/png;base64,"+Convert.ToBase64String(bytes.ToArray());
    }
}
