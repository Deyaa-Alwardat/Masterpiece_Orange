namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public sealed class JoPaccCliQOptions(IConfiguration configuration, IHostEnvironment environment)
{
    public string Environment => configuration["JoPACC:Environment"]?.Trim() ?? "Sandbox";
    public bool Sandbox => string.Equals(Environment, "Sandbox", StringComparison.OrdinalIgnoreCase);
    // This integration is sandbox-only. Never enable live bank transfers here.
    public bool Enabled => configuration.GetValue("JoPACC:Enabled", environment.IsDevelopment()) && Sandbox;
    // The remote contract must be verified against authorized JoPACC/provider documentation before enabling.
    public bool RemoteApiEnabled => configuration.GetValue("JoPACC:RemoteApiEnabled", false);
    public string BaseUrl => (configuration["JoPACC:BaseUrl"] ?? "").Trim().TrimEnd('/');
    public string TokenUrl => (configuration["JoPACC:TokenUrl"] ?? "").Trim();
    public string ClientId => (configuration["JoPACC:ClientId"] ?? "").Trim();
    public string ClientSecret => (configuration["JoPACC:ClientSecret"] ?? "").Trim();
    public string CreditorIban => (configuration["JoPACC:CreditorIban"] ?? "JO03ABCO00000000123456789012").Trim();
    public string CreditorAlias => (configuration["JoPACC:CreditorAlias"] ?? "NEXUS.CO").Trim();
    public string PurposeCode => (configuration["JoPACC:PurposeCode"] ?? "GDS").Trim();
    public bool AllowLocalFallback => environment.IsDevelopment() && configuration.GetValue("JoPACC:AllowLocalFallback", true);

    public bool HasRemoteCredentials =>
        Uri.TryCreate(BaseUrl, UriKind.Absolute, out var apiUri) && apiUri.Scheme == Uri.UriSchemeHttps &&
        Uri.TryCreate(TokenUrl, UriKind.Absolute, out var tokenUri) && tokenUri.Scheme == Uri.UriSchemeHttps &&
        ClientId.Length > 0 && ClientSecret.Length > 0;

    private bool AnyRemoteConfiguration => BaseUrl.Length > 0 || TokenUrl.Length > 0 || ClientId.Length > 0 || ClientSecret.Length > 0 || RemoteApiEnabled;
    public bool Ready => Enabled && (AnyRemoteConfiguration ? RemoteApiEnabled && HasRemoteCredentials : AllowLocalFallback);
    public string EffectiveMode => HasRemoteCredentials ? "SandboxAPI" : "LocalSandbox";
}
