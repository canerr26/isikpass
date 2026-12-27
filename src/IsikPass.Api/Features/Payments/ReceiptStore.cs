using Microsoft.Extensions.Options;

namespace IsikPass.Api.Features.Payments;

// Keeps uploaded receipts on disk under random names. The type is read from the file's first bytes.
public sealed class ReceiptStore(IOptions<AppOptions> options, IWebHostEnvironment env)
{
    public const long MaxBytes = 5 * 1024 * 1024;

    private sealed record FileType(string Extension, string ContentType, byte[] Magic);

    private static readonly FileType[] Types =
    [
        new(".pdf", "application/pdf", "%PDF"u8.ToArray()),
        new(".png", "image/png", [0x89, 0x50, 0x4E, 0x47]),
        new(".jpg", "image/jpeg", [0xFF, 0xD8, 0xFF])
    ];

    private readonly string folder = Path.GetFullPath(options.Value.ReceiptFolder, env.ContentRootPath);

    // Non-empty, at most 5 MB and really a PDF, PNG or JPG.
    public static async Task<bool> IsAcceptedAsync(IFormFile file, CancellationToken ct) =>
        file.Length is > 0 and <= MaxBytes && await DetectAsync(file, ct) is not null;

    // Returns the stored name. Check the file with IsAcceptedAsync first.
    public async Task<string> SaveAsync(IFormFile file, CancellationToken ct)
    {
        var type = await DetectAsync(file, ct) ?? throw new InvalidOperationException("Unknown receipt type.");
        Directory.CreateDirectory(folder);
        var name = Guid.NewGuid().ToString("N") + type.Extension;
        await using var target = File.Create(Path.Combine(folder, name));
        await file.CopyToAsync(target, ct);
        return name;
    }

    public (Stream Content, string ContentType)? Open(string name)
    {
        var path = PathOf(name);
        var type = Types.FirstOrDefault(t => t.Extension == Path.GetExtension(path));
        return type is not null && File.Exists(path) ? (File.OpenRead(path), type.ContentType) : null;
    }

    public void Delete(string name) => File.Delete(PathOf(name));

    // Only the file name is used, so a stored name can never point outside the folder.
    public string PathOf(string name) => Path.Combine(folder, Path.GetFileName(name));

    private static async Task<FileType?> DetectAsync(IFormFile file, CancellationToken ct)
    {
        var head = new byte[4];
        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAtLeastAsync(head, head.Length, throwOnEndOfStream: false, ct);
        return Types.FirstOrDefault(t => read >= t.Magic.Length && head.AsSpan(0, t.Magic.Length).SequenceEqual(t.Magic));
    }
}
