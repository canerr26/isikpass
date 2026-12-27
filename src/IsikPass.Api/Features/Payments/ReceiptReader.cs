using System.ComponentModel;
using System.Diagnostics;
using IsikPass.Api.Domain;
using Microsoft.Extensions.Options;
using UglyToad.PdfPig;

namespace IsikPass.Api.Features.Payments;

// Looks for the payment code in an uploaded receipt. PDFs are read directly; images go through the
// Tesseract OCR program when it is installed (IsikPass:OcrCommand), otherwise they count as unreadable.
public sealed class ReceiptReader(IOptions<AppOptions> options, ILogger<ReceiptReader> log)
{
    private const int MaxPdfPages = 5;

    public async Task<ReceiptCheck> CheckAsync(string path, string paymentCode, CancellationToken ct)
    {
        var text = Path.GetExtension(path) == ".pdf" ? ReadPdf(path) : await ReadImageAsync(path, ct);
        if (string.IsNullOrWhiteSpace(text)) return ReceiptCheck.Unreadable;
        return ContainsCode(text, paymentCode) ? ReceiptCheck.CodeFound : ReceiptCheck.CodeNotFound;
    }

    // Banks print the description in their own way, so spaces, dashes and case are ignored, and the letter O
    // counts as zero (a common OCR slip): "IP 2026 00012" and "ip-2026-OOO12" both match IP-2026-00012.
    public static bool ContainsCode(string text, string paymentCode) =>
        Squash(paymentCode).Length > 0 && Squash(text).Contains(Squash(paymentCode), StringComparison.Ordinal);

    private static string Squash(string text) =>
        new(text.ToUpperInvariant().Where(char.IsLetterOrDigit).Select(c => c == 'O' ? '0' : c).ToArray());

    private string? ReadPdf(string path)
    {
        try
        {
            using var pdf = PdfDocument.Open(path);
            return string.Join('\n', pdf.GetPages().Take(MaxPdfPages).Select(page => page.Text));
        }
        catch (Exception e)
        {
            log.LogInformation(e, "Receipt PDF could not be read"); // scanned or broken PDFs are checked by hand
            return null;
        }
    }

    // Runs "<OcrCommand> <image> stdout" and returns what it printed.
    private async Task<string?> ReadImageAsync(string path, CancellationToken ct)
    {
        var command = options.Value.OcrCommand;
        if (string.IsNullOrWhiteSpace(command)) return null;

        var start = new ProcessStartInfo(command) { RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(path);
        start.ArgumentList.Add("stdout");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(options.Value.OcrTimeout);
        try
        {
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            _ = process.StandardError.ReadToEndAsync(timeout.Token);
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                process.Kill(entireProcessTree: true);
                log.LogWarning("OCR took longer than {Timeout}", options.Value.OcrTimeout);
                return null;
            }
            return process.ExitCode == 0 ? await output : null;
        }
        catch (Win32Exception)
        {
            log.LogInformation("OCR program {Command} not found; image receipts are checked by hand", command);
            return null;
        }
    }
}
