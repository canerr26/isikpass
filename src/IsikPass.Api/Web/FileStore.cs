namespace IsikPass.Api.Web;

// Keeps uploaded files on disk under random names. The type is read from the file's first bytes, never from its name.
public abstract class FileStore(string folder, long maxBytes)
{
    protected sealed record FileType(string Extension, string ContentType, Func<byte[], bool> Matches);

    protected static readonly FileType Pdf = new(".pdf", "application/pdf", h => StartsWith(h, 0, "%PDF"u8));
    protected static readonly FileType Png = new(".png", "image/png", h => StartsWith(h, 0, [0x89, 0x50, 0x4E, 0x47]));
    protected static readonly FileType Jpg = new(".jpg", "image/jpeg", h => StartsWith(h, 0, [0xFF, 0xD8, 0xFF]));
    protected static readonly FileType Webp = new(".webp", "image/webp", h => StartsWith(h, 0, "RIFF"u8) && StartsWith(h, 8, "WEBP"u8));

    protected abstract IReadOnlyList<FileType> Types { get; }

    // Non-empty, not too large and of an accepted type.
    public async Task<bool> IsAcceptedAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length is <= 0 || file.Length > maxBytes) return false;
        await using var stream = file.OpenReadStream();
        return await DetectAsync(stream, ct) is not null;
    }

    // Returns the stored name. Check the file with IsAcceptedAsync first.
    public async Task<string> SaveAsync(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await SaveAsync(stream, ct);
    }

    // The stream must be seekable: its first bytes are read twice.
    public async Task<string> SaveAsync(Stream content, CancellationToken ct)
    {
        var type = await DetectAsync(content, ct) ?? throw new InvalidOperationException("Unknown file type.");
        content.Position = 0;
        Directory.CreateDirectory(folder);
        var name = Guid.NewGuid().ToString("N") + type.Extension;
        await using var target = File.Create(PathOf(name));
        await content.CopyToAsync(target, ct);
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

    private async Task<FileType?> DetectAsync(Stream stream, CancellationToken ct)
    {
        var head = new byte[12];
        var read = await stream.ReadAtLeastAsync(head, head.Length, throwOnEndOfStream: false, ct);
        return Types.FirstOrDefault(t => t.Matches(head[..read]));
    }

    private static bool StartsWith(byte[] head, int offset, ReadOnlySpan<byte> magic) =>
        head.Length >= offset + magic.Length && head.AsSpan(offset, magic.Length).SequenceEqual(magic);
}
