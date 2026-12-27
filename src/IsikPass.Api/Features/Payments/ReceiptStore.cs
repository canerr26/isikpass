using IsikPass.Api.Web;
using Microsoft.Extensions.Options;

namespace IsikPass.Api.Features.Payments;

// Bank transfer receipts: PDF, PNG or JPG, at most 5 MB.
public sealed class ReceiptStore(IOptions<AppOptions> options, IWebHostEnvironment env)
    : FileStore(Path.GetFullPath(options.Value.ReceiptFolder, env.ContentRootPath), MaxBytes)
{
    public const long MaxBytes = 5 * 1024 * 1024;

    protected override IReadOnlyList<FileType> Types { get; } = [Pdf, Png, Jpg];
}
