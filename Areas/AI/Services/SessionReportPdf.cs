using System.Diagnostics;
using System.ComponentModel;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

/// <summary>Print a self-contained, authorised report to PDF using Chromium's native bilingual layout.</summary>
public static class SessionReportPdf
{
    private static readonly SemaphoreSlim Slots = new(2, 2);
    private static string FindBrowser()
    {
        var paths = new[]
        {
            Environment.GetEnvironmentVariable("NEXUS_PDF_BROWSER_PATH"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Google", "Chrome", "Application", "chrome.exe"),
            "/usr/bin/chromium", "/usr/bin/chromium-browser", "/usr/bin/google-chrome"
        };
        return paths.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p) && Path.IsPathFullyQualified(p) && File.Exists(p))
            ?? throw new InvalidOperationException("PDF rendering browser is unavailable.");
    }

    public static async Task<byte[]> RenderAsync(byte[] html, CancellationToken ct)
    {
        await Slots.WaitAsync(ct);
        string? directory = null;
        try
        {
            var executable = FindBrowser();
            directory = Path.Combine(Path.GetTempPath(), "nexus-report-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var input = Path.Combine(directory, "report.html");
            var output = Path.Combine(directory, "report.pdf");
            await File.WriteAllBytesAsync(input, html, ct);
            var info = new ProcessStartInfo(executable)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            foreach (var arg in new[]{
                "--headless", "--disable-gpu", "--no-first-run", "--no-default-browser-check",
                "--disable-background-networking", "--disable-extensions", "--disable-sync",
                "--no-pdf-header-footer", "--user-data-dir=" + Path.Combine(directory,"profile"),
                "--print-to-pdf=" + output, new Uri(input).AbsoluteUri
            }) info.ArgumentList.Add(arg);
            using var process = Process.Start(info) ?? throw new InvalidOperationException("PDF generation could not start.");
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(25));
            try { await process.WaitForExitAsync(deadline.Token); }
            catch(OperationCanceledException)
            {
                try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch(InvalidOperationException) { }
                await process.WaitForExitAsync(CancellationToken.None);
                ct.ThrowIfCancellationRequested();
                throw new InvalidOperationException("PDF generation timed out.");
            }
            await Task.WhenAll(stdout, stderr);
            if (process.ExitCode != 0 || !File.Exists(output))
                throw new InvalidOperationException("PDF generation failed.");
            var bytes = await File.ReadAllBytesAsync(output, ct);
            if (bytes.Length < 10 || !bytes.AsSpan(0, 5).SequenceEqual("%PDF-"u8))
                throw new InvalidOperationException("PDF generation returned an invalid document.");
            return bytes;
        }
        catch (Win32Exception ex) { throw new InvalidOperationException("PDF rendering browser could not start.", ex); }
        catch (IOException ex) { throw new InvalidOperationException("PDF rendering could not complete.", ex); }
        finally
        {
            if (directory != null)
            {
                try { Directory.Delete(directory, recursive: true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            Slots.Release();
        }
    }
}