using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

namespace NEXUS_Masterpiece_Orange.Areas.Spaces.Services;

public readonly record struct WorkspaceMapPin(decimal Latitude,decimal Longitude)
{
    public string Text=>Latitude.ToString("0.######",CultureInfo.InvariantCulture)+", "+Longitude.ToString("0.######",CultureInfo.InvariantCulture);
}

public sealed record WorkspaceMapPresentation(string Label, WorkspaceMapPin? Pin, string? GoogleUrl, string? EmbeddedMapUrl);

public static class WorkspaceLocation
{
    public const string ValidationMessage = "Paste latitude and longitude from your map, or a full Google Maps link containing a pinned location.";
    private const string Number = @"[+-]?[0-9]{1,3}(?:\.[0-9]{1,24})?";
    private static readonly Regex Pair = new(@"^\s*(?<lat>"+Number+@")\s*,\s*(?<lon>"+Number+@")\s*$",RegexOptions.CultureInvariant);
    private static readonly Regex PlacePin = new(@"!3d(?<lat>"+Number+@")!4d(?<lon>"+Number+@")(?![\d.])",RegexOptions.CultureInvariant);
    private static readonly HashSet<string> GoogleHosts = new(StringComparer.OrdinalIgnoreCase)
    { "www.google.com", "google.com", "maps.google.com", "www.google.jo", "maps.google.jo" };

    // Google copies up to 16+ fractional digits. Accept up to 24 (within decimal precision)
    // and round only after the original pair has passed its range checks.
    private static string Normalize(string s)
    {
        s = Regex.Replace(s, @"[\u061c\u200e\u200f\u202a-\u202e\u2066-\u2069\ufeff]", "");
        s = s.Replace('\u060c', ',').Replace('\u066b', '.').Replace('\u2212', '-');
        return Regex.Replace(s, @"[\u0660-\u0669\u06f0-\u06f9]",
            m => ((char)('0' + CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]))).ToString());
    }

    public static bool TryParse(string? input,out WorkspaceMapPin? pin)
    {
        pin=null;
        if(string.IsNullOrWhiteSpace(input))return true;
        if(input.Length>1000 || input.Trim().Any(char.IsControl))return false;
        var raw=Normalize(input.Trim()).Trim();
        var match=Pair.Match(raw);
        if(!match.Success)
        {
            if(!Uri.TryCreate(raw,UriKind.Absolute,out var uri)||uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo.Length>0)return false;
            var query=QueryHelpers.ParseQuery(uri.Query);
            if(GoogleHosts.Contains(uri.Host) && (uri.Host.StartsWith("maps.",StringComparison.OrdinalIgnoreCase)||uri.AbsolutePath.StartsWith("/maps",StringComparison.OrdinalIgnoreCase)))
            {
                // A directions URL is not a map pin, even when it carries an endpoint.
                if(uri.AbsolutePath.StartsWith("/maps/dir",StringComparison.OrdinalIgnoreCase)||query.ContainsKey("destination"))return false;
                foreach(var key in new[]{"query","q"})
                    if(query.TryGetValue(key,out var value)&&value.Count==1&&(match=Pair.Match(Normalize(value.ToString()))).Success)break;
                // An @lat,lon segment merely centers the viewport. Do not treat it as a confirmed marker.
                if(!match.Success && uri.AbsolutePath.StartsWith("/maps/place/",StringComparison.OrdinalIgnoreCase))
                {
                    var embedded=PlacePin.Matches(Normalize(Uri.UnescapeDataString(uri.AbsolutePath)));
                    if(embedded.Count==1)match=embedded[0];
                }
            }
            else if(uri.Host is "www.openstreetmap.org" or "openstreetmap.org")
            {
                if(query.TryGetValue("mlat",out var lat)&&lat.Count==1&&query.TryGetValue("mlon",out var lon)&&lon.Count==1)
                    match=Pair.Match(Normalize(lat.ToString()+","+lon.ToString()));
            }
        }
        if(!match.Success||
            !decimal.TryParse(match.Groups["lat"].Value,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var latitude)||
            !decimal.TryParse(match.Groups["lon"].Value,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var longitude))return false;
        if(latitude is < -85 or > 85||longitude is < -180 or > 180)return false;
        latitude=Math.Round(latitude,6,MidpointRounding.AwayFromZero);
        longitude=Math.Round(longitude,6,MidpointRounding.AwayFromZero);
        if(latitude==0m&&longitude==0m)return false;
        pin=new(latitude,longitude);
        return true;
    }

    public static WorkspaceMapPin? SavedPin(Space space) =>
        space.MapLatitude is {} lat && space.MapLongitude is {} lon && lat is >= -85 and <= 85 && lon is >= -180 and <= 180 &&
        (lat!=0 || lon!=0) ? new(lat,lon) : null;

    public static WorkspaceMapPresentation Present(Space space)
    {
        var place=string.Join(", ",new[]{space.Address,space.Area,space.City}
            .Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase));
        var pin=SavedPin(space);
        if(pin is not {} point)
            return new(place,null,place.Length==0?null:QueryHelpers.AddQueryString("https://www.google.com/maps/search/",new Dictionary<string,string?>
                {["api"]="1",["query"]=place+", Jordan"}),null);
        string N(decimal x)=>x.ToString("0.######",CultureInfo.InvariantCulture);
        string bounds=string.Join(",",N(Math.Max(-180,point.Longitude-.006m)),N(Math.Max(-85,point.Latitude-.004m)),
            N(Math.Min(180,point.Longitude+.006m)),N(Math.Min(85,point.Latitude+.004m)));
        return new(place,point,
            QueryHelpers.AddQueryString("https://www.google.com/maps/dir/",new Dictionary<string,string?> {["api"]="1",["destination"]=N(point.Latitude)+","+N(point.Longitude)}),
            QueryHelpers.AddQueryString("https://www.openstreetmap.org/export/embed.html",new Dictionary<string,string?>
            {["bbox"]=bounds,["layer"]="mapnik",["marker"]=N(point.Latitude)+","+N(point.Longitude)}));
    }
}

