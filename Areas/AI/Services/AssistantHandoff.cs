using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;
public sealed class AssistantHandoff(IDataProtectionProvider protection)
{
    private readonly IDataProtector tokens=protection.CreateProtector("NEXUS.Assistant.Handoff.v1");
    private sealed record Payload(int Actor,string Stamp,string Target,string Prompt,DateTime Expires);
    public string Create(int actor,string stamp,string target,string prompt)
    {
        if(prompt.Length is <4 or >1200)throw new ArgumentException("Invalid handoff length.");
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new Payload(actor,stamp,target,prompt,DateTime.UtcNow.AddMinutes(10)),new JsonSerializerOptions{Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping});
        // Compression keeps long Arabic requests safely below URL limits. The URL contains only protected data.
        using var buffer=new MemoryStream();
        using(var zip=new BrotliStream(buffer,CompressionLevel.Fastest,true))zip.Write(bytes);
        return WebEncoders.Base64UrlEncode(tokens.Protect(buffer.ToArray()));
    }
    public string? Read(int actor,string stamp,string target,string? token)
    {
        if(string.IsNullOrEmpty(token)||token.Length>6000)return null;
        try{
            using var input=new MemoryStream(tokens.Unprotect(WebEncoders.Base64UrlDecode(token)));
            using var zip=new BrotliStream(input,CompressionMode.Decompress);
            using var output=new MemoryStream();var chunk=new byte[2048];int read;
            while((read=zip.Read(chunk))>0){if(output.Length+read>16384)return null;output.Write(chunk,0,read);}
            var data=JsonSerializer.Deserialize<Payload>(output.ToArray());
            return data is not null&&data.Actor==actor&&data.Stamp==stamp&&data.Target==target&&data.Expires>DateTime.UtcNow&&data.Expires<DateTime.UtcNow.AddMinutes(11)&&data.Prompt.Length is >=4 and <=1200?data.Prompt:null;
        }
        catch(Exception e)when(e is CryptographicException or JsonException or FormatException or IOException){return null;}
    }
}
