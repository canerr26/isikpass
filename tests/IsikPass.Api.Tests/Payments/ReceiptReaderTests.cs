using IsikPass.Api.Domain;
using IsikPass.Api.Features.Payments;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UglyToad.PdfPig.Writer;

namespace IsikPass.Api.Tests.Payments;

public sealed class ReceiptReaderTests : IDisposable
{
    private const string Code = "IP-2026-00012";
    private readonly string folder = Directory.CreateTempSubdirectory("isikpass-receipts").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private static ReceiptReader Reader(string ocrCommand = "") =>
        new(Options.Create(new AppOptions { OcrCommand = ocrCommand }), NullLogger<ReceiptReader>.Instance);

    // A real text PDF, like the e-receipts banks send.
    public static byte[] PdfWith(params string[] lines)
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
        var font = builder.AddStandard14Font(UglyToad.PdfPig.Fonts.Standard14Fonts.Standard14Font.Helvetica);
        for (var i = 0; i < lines.Length; i++) page.AddText(lines[i], 11, new(50, 780 - i * 20), font);
        return builder.Build();
    }

    private string Save(string name, byte[] content)
    {
        var path = Path.Combine(folder, name);
        File.WriteAllBytes(path, content);
        return path;
    }

    [Theory]
    [InlineData("Açıklama: IP-2026-00012 Etkinlik")]
    [InlineData("ACIKLAMA IP 2026 00012")]
    [InlineData("aciklama ip202600012 bilet")]
    [InlineData("IP-2026-OOO12")]
    public void Code_is_found_however_the_bank_writes_it(string text) =>
        Assert.True(ReceiptReader.ContainsCode(text, Code));

    [Theory]
    [InlineData("IP-2026-00013")]
    [InlineData("IP-2025-00012")]
    [InlineData("")]
    public void Other_codes_do_not_match(string text) =>
        Assert.False(ReceiptReader.ContainsCode(text, Code));

    [Fact]
    public async Task Pdf_receipt_is_read_directly()
    {
        var found = Save("a.pdf", PdfWith("Ziraat Bankasi - Dekont", "Tutar: 150,00 TL", "Aciklama: IP-2026-00012"));
        var missing = Save("b.pdf", PdfWith("Ziraat Bankasi - Dekont", "Aciklama: bilet"));

        Assert.Equal(ReceiptCheck.CodeFound, await Reader().CheckAsync(found, Code, default));
        Assert.Equal(ReceiptCheck.CodeNotFound, await Reader().CheckAsync(missing, Code, default));
    }

    [Fact]
    public async Task Broken_pdf_and_images_without_ocr_are_unreadable()
    {
        var broken = Save("c.pdf", "%PDF-1.4 not really"u8.ToArray());
        var image = Save("d.png", [0x89, 0x50, 0x4E, 0x47]);

        Assert.Equal(ReceiptCheck.Unreadable, await Reader().CheckAsync(broken, Code, default));
        Assert.Equal(ReceiptCheck.Unreadable, await Reader().CheckAsync(image, Code, default));
        Assert.Equal(ReceiptCheck.Unreadable, await Reader("no-such-ocr-program").CheckAsync(image, Code, default));
    }

    // Stands in for Tesseract: prints the text of the "image" the way "tesseract <image> stdout" would.
    [Fact]
    public async Task Image_receipt_is_read_through_the_ocr_program()
    {
        if (OperatingSystem.IsWindows()) return;
        var ocr = Save("fake-ocr.sh", "#!/bin/sh\ncat \"$1\"\n"u8.ToArray());
        File.SetUnixFileMode(ocr, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var image = Save("e.jpg", "Havale aciklamasi: IP 2026 00012"u8.ToArray());

        Assert.Equal(ReceiptCheck.CodeFound, await Reader(ocr).CheckAsync(image, Code, default));
    }
}
