using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.AspNetCore.WebUtilities;

namespace NEXUS_Masterpiece_Orange.Infrastructure.TagHelpers;

// Version local assets even in standalone role layouts. Never rewrite external URLs.
[HtmlTargetElement("script", Attributes = "src")]
[HtmlTargetElement("link", Attributes = "href", TagStructure = TagStructure.WithoutEndTag)]
public sealed class LocalAssetTagHelper(IFileVersionProvider versions, IWebHostEnvironment environment) : TagHelper
{
    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;
    public override int Order => int.MaxValue;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var attribute = output.TagName == "script" ? "src" : "href";
        var raw = output.Attributes[attribute]?.Value?.ToString();
        if (string.IsNullOrEmpty(raw) || !(raw.StartsWith("~/") || raw.StartsWith('/') && !raw.StartsWith("//"))) return;
        var path = raw.Split('?', '#')[0].TrimStart('~');
        if (!(path.EndsWith(".css", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".js", StringComparison.OrdinalIgnoreCase))) return;
        if (!environment.WebRootFileProvider.GetFileInfo(path).Exists) return;
        output.Attributes.SetAttribute(attribute, Version(raw));
        if (path.EndsWith(".css") && !path.EndsWith(".rtl.css"))
        {
            var rtl = path[..^4] + ".rtl.css";
            if (environment.WebRootFileProvider.GetFileInfo(rtl).Exists)
                output.Attributes.SetAttribute("data-nx-rtl-href", Version(rtl));
        }
        if (path != "/shared/js/i18n-boot.js") return;

        // These assets are requested by shared JS after parsing. Give them the same
        // content-based versioning as Razor assets, including the Arabic dictionary.
        string[] dynamicAssets = [
            "/shared/js/i18n-ar.js", "/shared/css/rtl-extra.css", "/shared/css/appearance.css",
            "/js/desk-service-preview.js",
            "/shared/components/form-controls.css", "/shared/components/member-forms.css",
            "/shared/components/member-navbar.css", "/shared/components/portal.css",
            "/js/workspace-controls.js", "/js/platform-assistant.js", "/css/platform-assistant.css",
            "/js/nexus-companion.js", "/css/home-sections.css", "/js/home-sections.js"
        ];
        var manifest = new Dictionary<string, string>();
        foreach (var asset in dynamicAssets)
        {
            manifest[asset] = Version(asset);
            if (!asset.EndsWith(".css")) continue;
            var rtl = asset[..^4] + ".rtl.css";
            if (environment.WebRootFileProvider.GetFileInfo(rtl).Exists) manifest[rtl] = Version(rtl);
        }
        output.PreElement.AppendHtml("<script id=\"nx-asset-versions\" type=\"application/json\">");
        output.PreElement.AppendHtml(JsonSerializer.Serialize(manifest));
        output.PreElement.AppendHtml("</script>");
    }

    private string Version(string raw)
    {
        var parts = raw.TrimStart('~').Split('#', 2);
        var pathAndQuery = parts[0].Split('?', 2);
        var url = pathAndQuery[0];
        if (pathAndQuery.Length == 2)
            foreach (var pair in QueryHelpers.ParseQuery(pathAndQuery[1]))
                if (!pair.Key.Equals("v", StringComparison.OrdinalIgnoreCase))
                    foreach (var value in pair.Value) url = QueryHelpers.AddQueryString(url, pair.Key, value ?? string.Empty);
        url = versions.AddFileVersionToPath(ViewContext.HttpContext.Request.PathBase, url);
        return parts.Length == 2 ? url + "#" + parts[1] : url;
    }
}
